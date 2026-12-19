"""Local Windows control and Ollama bridge for Willow Pond."""
import argparse
import http.client
import json
import math
import mimetypes
import os
from pathlib import Path
import re
import socket
import sys
import threading
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import unquote, urlsplit

# The private CPython runtime uses isolated mode and omits the script directory.
sys.path.insert(0, str(Path(__file__).resolve().parent))
from ecology import ApiError, DEFAULTS, EVENT_TYPES, FIELDS, Pond, clean_stats

HOST, PORT = "127.0.0.1", 17867
OLLAMA_PORT = 11434
DEFAULT_MODEL_PREFIXES = ("qwen2.5:", "qwen3:", "gemma3:", "llama3.2:", "gemma4:")
MAX_BODY = 49152
SCENE_PATH = Path(__file__).resolve().parent.parent / "wallpaper"
PACKAGE_ROOT = SCENE_PATH.parent.parent
MEDIA = {
    "/media/pond.mp4": PACKAGE_ROOT / "Pond.mp4",
    "/media/forest.mp4": PACKAGE_ROOT / "Forest.mp4",
    "/media/pond-compat.mp4": SCENE_PATH / "assets" / "pond-compat.mp4",
    "/media/forest-compat.mp4": SCENE_PATH / "assets" / "forest-compat.mp4",
}


def decode_json(data):
    def reject(value): raise ValueError("non-finite number")
    def to_float(s):
        v = float(s)
        return v if math.isfinite(v) else reject(v)
    return json.loads(data, parse_constant=reject, parse_float=to_float)


def ollama(endpoint, data=None, timeout=3):
    # Fixed loopback peer. Do not consult OS proxies or follow redirects.
    peer = http.client.HTTPConnection(HOST, OLLAMA_PORT, timeout=1.5)
    try:
        peer.connect()
        peer.sock.settimeout(timeout)
        body = json.dumps(data, ensure_ascii=False).encode("utf-8") if data is not None else None
        peer.request("POST" if body is not None else "GET", endpoint, body,
                     {"Content-Type": "application/json", "Accept": "application/json"})
        resp = peer.getresponse()
        raw = resp.read(2_000_001)
        if len(raw) > 2_000_000 or resp.status != 200:
            raise ApiError(502, f"Ollama 返回了错误（HTTP {resp.status}）。请检查模型是否支持对话。")
        value = decode_json(raw)
        if not isinstance(value, dict):
            raise ValueError("JSON object expected")
        return value
    except (TimeoutError, socket.timeout):
        raise ApiError(504, "等待 Ollama 超时。请检查本地服务，或尝试更小的模型。") from None
    except (OSError, http.client.HTTPException):
        raise ApiError(503, "未连接到本机 Ollama。请打开 Ollama 并确认已安装本地对话模型。") from None
    except ValueError:
        raise ApiError(502, "Ollama 返回了无法读取的结果。") from None
    finally:
        peer.close()


def model_status():
    try:
        data = ollama("/api/tags")
    except ApiError as exc:
        return {"connected": False, "models": [], "model": "", "message": str(exc)}
    items = data.get("models", [])
    names = []
    for item in items if isinstance(items, list) else []:
        if not isinstance(item, dict):
            continue
        name = item.get("name")
        if (isinstance(name, str) and 0 < len(name) <= 250
                and not item.get("remote_host") and not item.get("remote_model")
                and not any(word in name.lower() for word in ("cloud", "embed", "rerank"))):
            names.append(name)
    names = sorted(set(names), key=str.casefold)
    default = next((name for prefix in DEFAULT_MODEL_PREFIXES
                    for name in names if name.startswith(prefix)), names[0] if names else "")
    return {"connected": True, "models": names, "model": default,
            "message": "" if names else "已连接 Ollama。请先安装一个本地对话模型。"}


REPLY_SCHEMA = {
    "type":"object","additionalProperties":False,
    "properties":{
        "reply":{"type":"string"},
        "state":{"type":"object","properties":FIELDS,"additionalProperties":False},
        "event":{"type":"string","enum":["none",*EVENT_TYPES]},
    },
    "required":["reply","state","event"],
}
SYSTEM_PROMPT = (
    "你是一个模拟淡水池塘的中文观察员。用简明中文回答。"
    "当前模拟观测是唯一可引用的池中数据。population 是当前数量，juveniles 是幼体，births 是存档以来出生数。"
    "day 为模拟日而非现实日期。所有数字首先从观测读取，缺失就如实说尚无此项观察。"
    "没有逐个动物的观测时，不声称看到某对动物、某次交配或某只动物的确切行为。"
    "可解释模拟中鱼、虾、龟、兔、松鼠和蚂蚱长大后寻找伴侣与繁衍；微生物按模拟类型以分裂或产卵增加。"
    "光照、气温、时间流速和种群参数是艺术化的生态模拟；不要把模拟结果写成野外调查。"
    "正常观察或聊天时，返回空 state 和 event none。仅在用户明确要求操作时修改。"
    "环境允许 season: auto/spring/summer/autumn/winter，weather: auto/clear/wind/rain/storm，"
    "speed: 1/12/60，paused: true/false；操作 feed 投喂、water 水波、inspect 观察。"
    "只能调整用户点名的字段，不可替用户改变其余设置。"
    "只返回符合 JSON Schema 的对象 reply、state、event。不要列出工具或 JSON 代码。"
)
CHAT_SLOT = threading.BoundedSemaphore(1)
SYSTEM_PROMPT += (
    "桌面有三个视角：pond 是实拍锦鲤，forest 是实拍林溪，eco 是模拟生态图。"
    "视频内的动物和光照来自原片。投喂、生长、繁殖、季节和天气作用于本地模拟。"
    "观察计数属于模拟世界，不能用作录像中动物的数量。"
)


def action_requested(message):
    phrase = message.lower().strip()
    if re.search(r"如果|假如|假设|为什么|为何|怎么样|会怎样|有多少|几只|几条|how many|what if|why ",phrase):
        return False
    return bool(re.search(r"请|帮我|换|切|调|设置|设为|加速|放慢|暂停|恢复|继续|投喂|喂食|撒点|来一|来场|来点|下场|降雨|下点雨|掀起|我想|增加|减小|放大|打开|make |set |feed|pause|switch|turn |show me|speed up",phrase))


def chat(scene, data):
    message = data.get("message")
    if not isinstance(message, str) or not message.strip() or len(message) > 2400:
        raise ApiError(400, "请输入 1 到 2400 个字符。")
    if not CHAT_SLOT.acquire(blocking=False):
        raise ApiError(429, "观测站正在回复上一条消息，请稍等。")
    try:
        status = model_status()
        if not status["connected"] or not status["models"]:
            raise ApiError(503, status["message"])
        model = data.get("model") or status["model"]
        if model not in status["models"]:
            raise ApiError(400, "这个模型不在本地可用模型列表中。")
        info = ollama("/api/show", {"model": model}, timeout=5)
        if info.get("remote_model") or info.get("remote_host"):
            raise ApiError(400, "请选择本地运行的模型。")
        if info.get("capabilities") and "completion" not in info["capabilities"]:
            raise ApiError(400, "此模型不支持对话。")
        context = scene.snapshot()["state"]
        stats = scene.checkpoint()["stats"] or clean_stats(data.get("observations"))
        measured = json.dumps({"controls":context,"observations":stats},ensure_ascii=False)
        messages = [{"role":"system","content":SYSTEM_PROMPT+"\n当前模拟观测 "+measured}]
        history = data.get("history", [])
        if not isinstance(history, list):
            raise ApiError(400, "对话历史格式有误。")
        for item in history[-8:]:
            if (isinstance(item, dict) and item.get("role") in ("user", "assistant")
                    and isinstance(item.get("content"), str)):
                messages.append({"role": item["role"], "content": item["content"][:1600]})
        messages.append({"role": "user", "content": message.strip()})
        result = ollama("/api/chat", {"model": model, "messages": messages, "stream": False,
                                      "format": REPLY_SCHEMA,
                                      "options": {"temperature": 0.4, "num_predict": 480}}, timeout=150)
        try:
            parsed = decode_json(result["message"]["content"])
            reply = parsed["reply"]
            if not isinstance(reply, str) or not reply.strip():
                raise ValueError("empty reply")
            event = parsed.get("event")
            updates = parsed.get("state", {})
            if action_requested(message):
                with scene.lock:
                    # A later manual adjustment takes precedence over slow inference.
                    recent = scene.snapshot()["state"]
                    if isinstance(updates, dict):
                        updates = {k:v for k,v in updates.items() if k in context and recent[k]==context[k]}
                    adjusted = scene.apply(updates, None if event=="none" else event)
            else:
                adjusted = scene.snapshot()
        except (KeyError, TypeError, ValueError):
            raise ApiError(502, "模型未返回可用的场景指令，请换个说法或选择其他本地模型。") from None
        return {**adjusted, "model": model, "reply": reply.strip()[:4800]}
    finally:
        CHAT_SLOT.release()



class Handler(BaseHTTPRequestHandler):
    server_version = "WillowPond/1"
    def log_message(self, fmt, *args):
        pass  # Do not collect a history of control-panel or wallpaper activity.

    def send_bytes(self, code, payload, mime, **extra):
        self.send_response(code)
        self.send_header("Content-Type", mime)
        self.send_header("Content-Length", str(len(payload)))
        self.send_header("X-Content-Type-Options", "nosniff")
        self.send_header("Cache-Control", "no-store")
        for key, value in extra.items():
            self.send_header(key, value)
        self.end_headers()
        if self.command != "HEAD":
            self.wfile.write(payload)

    def send_json(self, code, value):
        self.send_bytes(code, json.dumps(value, ensure_ascii=False).encode("utf-8"),
                        "application/json; charset=utf-8")

    def send_media(self, target):
        if not target.is_file():
            raise ApiError(404, "未找到这个镜头。")
        total = target.stat().st_size
        start, end = 0, total - 1
        byte_range = self.headers.get("Range")
        if byte_range is not None:
            match = re.fullmatch(r"bytes=(\d*)-(\d*)", byte_range.strip())
            if not match or not any(match.groups()) or sum(len(v) for v in match.groups()) > 38:
                return self.send_bytes(416, b"", "video/mp4", **{"Content-Range": f"bytes */{total}"})
            first, last = match.groups()
            if first:
                start = int(first)
                if last:
                    end = min(int(last), end)
            else:
                start = max(0, total - int(last))
            if start > end:
                return self.send_bytes(416, b"", "video/mp4", **{"Content-Range": f"bytes */{total}"})
        self.send_response(206 if byte_range is not None else 200)
        self.send_header("Content-Type", "video/mp4")
        self.send_header("Accept-Ranges", "bytes")
        self.send_header("Content-Length", str(end - start + 1))
        if byte_range is not None:
            self.send_header("Content-Range", f"bytes {start}-{end}/{total}")
        self.send_header("X-Content-Type-Options", "nosniff")
        self.end_headers()
        if self.command == "HEAD":
            return
        with target.open("rb") as stream:
            stream.seek(start)
            amount = end - start + 1
            while amount:
                chunk = stream.read(min(amount, 256 * 1024))
                if not chunk:
                    break
                self.wfile.write(chunk)
                amount -= len(chunk)

    def dispatch(self):
        host = self.headers.get("Host", "")
        port = self.server.server_port
        if host not in (f"127.0.0.1:{port}", f"localhost:{port}"):
            raise ApiError(403, "主机地址无效。")
        if self.headers.get("Origin") not in (None, f"http://{host}"):
            raise ApiError(403, "请从本地控制台操作。")
        raw_path = urlsplit(self.path)
        path = unquote(raw_path.path)
        if raw_path.scheme or raw_path.netloc or not path.startswith("/") or "\\" in path:
            raise ApiError(400, "路径无效。")
        if self.command in ("GET", "HEAD"):
            if path in MEDIA:
                return self.send_media(MEDIA[path])
            if path == "/api/identity":
                return self.send_json(200, {"app": "willow-pond-film-eco-v1"})
            if path == "/api/status":
                return self.send_json(200, model_status())
            if path == "/api/state":
                return self.send_json(200, self.server.scene.snapshot())
            if path == "/api/world":
                return self.send_json(200,self.server.scene.checkpoint())
            if path.rstrip("/") == "/control":
                return self.send_bytes(302, b"", "text/plain", Location="/?mode=control")
            relative = path.lstrip("/") or "index.html"
            root = self.server.root
            target = (root / relative).resolve()
            if (not target.is_relative_to(root) or not target.is_file()
                    or target.suffix.lower() not in {".html", ".css", ".js", ".webp", ".png", ".jpg", ".jpeg", ".ico", ".svg", ".woff2", ".json"}):
                raise ApiError(404, "找不到这个文件。")
            mime = {".js": "text/javascript", ".css": "text/css", ".html": "text/html",
                    ".webp": "image/webp"}.get(target.suffix.lower()) or mimetypes.guess_type(target.name)[0] or "application/octet-stream"
            if mime.startswith("text/"):
                mime += "; charset=utf-8"
            return self.send_bytes(200, target.read_bytes(), mime)
        if self.command != "POST" or path not in ("/api/chat","/api/action","/api/world","/api/world/lease"):
            raise ApiError(404, "此接口不存在。")
        if self.headers.get("Sec-Fetch-Site") == "cross-site":
            raise ApiError(403, "请从本地控制台操作。")
        if self.headers.get_content_type() != "application/json":
            raise ApiError(415, "请使用 JSON。")
        try:
            length = int(self.headers.get("Content-Length", -1))
            if not 0 < length <= (3_000_000 if path=="/api/world" else MAX_BODY):
                raise ApiError(413, "请求为空或太长。")
            data = decode_json(self.rfile.read(length))
            if not isinstance(data, dict):
                raise ValueError("JSON object expected")
        except (ValueError, UnicodeError, RecursionError):
            raise ApiError(400, "请求格式有误。") from None
        if path == "/api/world/lease":
            response = self.server.scene.lease(data)
        elif path == "/api/world":
            response = self.server.scene.store(data)
        elif path == "/api/chat":
            response = chat(self.server.scene, data)
        else:
            try:
                response = self.server.scene.apply(data.get("state", {}), data.get("event"),data.get("x"),data.get("y"))
            except ValueError as exc:
                raise ApiError(400, str(exc)) from None
        return self.send_json(200, response)

    def guarded_dispatch(self):
        try:
            self.dispatch()
        except ApiError as exc:
            self.send_json(exc.status, {"error": str(exc), "message": str(exc)})
        except (ConnectionResetError, ConnectionAbortedError, BrokenPipeError, TimeoutError):
            pass
    do_GET = do_HEAD = do_POST = guarded_dispatch


def serve():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--open", action="store_true", help="Open the browser controller")
    parser.add_argument("--port", type=int, default=PORT)
    parser.add_argument("--root", type=Path, default=SCENE_PATH)
    parser.add_argument("--ephemeral", action="store_true", help="Keep test scene settings in memory")
    args = parser.parse_args()
    url = f"http://{HOST}:{args.port}"
    try:
        server = ThreadingHTTPServer((HOST, args.port), Handler)
    except OSError:
        peer = http.client.HTTPConnection(HOST, args.port, timeout=2)
        try:
            peer.request("GET", "/api/identity")
            ours = decode_json(peer.getresponse().read(1024)).get("app") == "willow-pond-film-eco-v1"
        except (OSError, ValueError, AttributeError, http.client.HTTPException):
            ours = False
        finally:
            peer.close()
        if ours and args.open:
            os.startfile(url + "/control")
            return
        raise SystemExit("The station is already running." if ours else "Port 17867 is in use by another program.")
    server.root = args.root.resolve()
    config_parent = Path(os.environ.get("LOCALAPPDATA") or Path.home()) / "WillowPondFilmEco"
    server.scene = Pond(None if args.ephemeral else config_parent / "pond-v1.json")
    print(f"Wallpaper      {url}/\nAI controller  {url}/control\nLeave this window open. Press Ctrl+C to stop.", flush=True)
    if args.open:
        os.startfile(url + "/control")
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        pass
    finally:
        server.server_close()


if __name__ == "__main__":
    serve()
