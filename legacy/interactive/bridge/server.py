"""Local scene controller and Ollama gateway for Tidal Observatory."""
import argparse
import collections
import http.client
import json
import mimetypes
import os
from pathlib import Path
import socket
import threading
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import unquote, urlsplit

HOST, PORT = "127.0.0.1", 17863
OLLAMA_PORT = 11434
DEFAULTS = {"waves": 0.48, "stars": 0.52, "warmth": 0.50, "mist": 0.23}
EVENT_TYPES = {"ripple", "meteor"}
DEFAULT_MODEL_PREFIXES = ("qwen2.5:", "qwen3:", "gemma3:", "llama3.2:", "gemma4:")
MAX_BODY = 32768
BASE = Path(__file__).resolve().parent.parent
SCENE_PATH = BASE / "wallpaper"
if not SCENE_PATH.is_dir():
    SCENE_PATH = BASE / "scene"


class ApiError(Exception):
    def __init__(self, status, message):
        super().__init__(message)
        self.status = status


def decode_json(data):
    def reject(value):
        raise ValueError("non-finite number")
    return json.loads(data, parse_constant=reject)


def changes(raw):
    if not isinstance(raw, dict) or set(raw) - DEFAULTS.keys():
        raise ValueError("场景参数有误。")
    for value in raw.values():
        if type(value) not in (int, float) or not 0 <= value <= 1:
            raise ValueError("场景参数必须是 0 到 1 之间的数字。")
    return {key: round(value, 4) for key, value in raw.items()}


class Scene:
    def __init__(self, config=None):
        self.lock = threading.RLock()
        self.state = dict(DEFAULTS)
        self.seq = 0
        self.events = collections.deque(maxlen=24)
        self.config = config
        if config:
            try:
                self.state.update(changes(decode_json(config.read_bytes())))
            except (OSError, ValueError):
                pass

    def snapshot(self):
        with self.lock:
            return {"state": dict(self.state), "seq": self.seq, "events": list(self.events)}

    def apply(self, updates, event):
        if event is not None and (not isinstance(event, str) or event not in EVENT_TYPES):
            raise ValueError("不支持此画面动作。")
        delta = changes(updates)
        with self.lock:
            dirty = any(self.state[key] != value for key, value in delta.items())
            if dirty:
                self.state.update(delta)
                if self.config:
                    try:
                        self.config.parent.mkdir(parents=True, exist_ok=True)
                        temp = self.config.with_suffix(".tmp")
                        temp.write_text(json.dumps(self.state), encoding="ascii")
                        os.replace(temp, self.config)
                    except OSError:
                        pass  # A read-only profile can still use the live session.
            if dirty or event:
                self.seq += 1
            if event:
                self.events.append({"seq": self.seq, "kind": event})
            result = self.snapshot()
            if event:
                result["event"] = event
            return result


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
    "type": "object", "additionalProperties": False,
    "properties": {
        "reply": {"type": "string"},
        "state": {"type": "object", "additionalProperties": False,
                  "properties": {k: {"type": "number", "minimum": 0, "maximum": 1} for k in DEFAULTS}},
        "event": {"type": "string", "enum": ["none", "ripple", "meteor"]},
    },
    "required": ["reply", "state", "event"],
}
SYSTEM_PROMPT = (
    "你是潮汐观测站的中文 AI。用简洁自然的中文回答提问，亦可应用户要求调整桌面。"
    "你可以改变 waves 海浪强度、stars 星光、warmth 冷暖（越高越暖）、mist 薄雾，数值 0 到 1。"
    "当用户要求营造氛围时，根据含义主动调节合适的参数。需要执行时在 state 中只填这次要改的键。"
    "普通聊天时 state 为空对象。可触发流星 meteor 或涟漪 ripple，平时 event 请填 none。"
    "没有联网、设备或文件操作能力。严格以 JSON 输出 reply（给用户的答复）、state 和 event。"
)
CHAT_SLOT = threading.BoundedSemaphore(1)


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
        messages = [{"role": "system", "content": SYSTEM_PROMPT + " 当前场景参数 " + json.dumps(context)}]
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
            adjusted = scene.apply(parsed.get("state", {}), None if event == "none" else event)
        except (KeyError, TypeError, ValueError):
            raise ApiError(502, "模型未返回可用的场景指令，请换个说法或选择其他本地模型。") from None
        return {**adjusted, "model": model, "reply": reply.strip()[:4800]}
    finally:
        CHAT_SLOT.release()


class Handler(BaseHTTPRequestHandler):
    server_version = "TidalStation/1"
    timeout = 12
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
            if path == "/api/identity":
                return self.send_json(200, {"app": "tidal-observatory-v1"})
            if path == "/api/status":
                return self.send_json(200, model_status())
            if path == "/api/state":
                return self.send_json(200, self.server.scene.snapshot())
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
        if self.command != "POST" or path not in ("/api/chat", "/api/action"):
            raise ApiError(404, "此接口不存在。")
        if self.headers.get("Sec-Fetch-Site") == "cross-site":
            raise ApiError(403, "请从本地控制台操作。")
        if self.headers.get_content_type() != "application/json":
            raise ApiError(415, "请使用 JSON。")
        try:
            length = int(self.headers.get("Content-Length", -1))
            if not 0 < length <= MAX_BODY:
                raise ApiError(413, "请求为空或太长。")
            data = decode_json(self.rfile.read(length))
            if not isinstance(data, dict):
                raise ValueError("JSON object expected")
        except (ValueError, UnicodeError):
            raise ApiError(400, "请求格式有误。") from None
        if path == "/api/chat":
            response = chat(self.server.scene, data)
        else:
            try:
                response = self.server.scene.apply(data.get("state", {}), data.get("event"))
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
            ours = decode_json(peer.getresponse().read(1024)).get("app") == "tidal-observatory-v1"
        except (OSError, ValueError, AttributeError, http.client.HTTPException):
            ours = False
        finally:
            peer.close()
        if ours and args.open:
            os.startfile(url + "/control")
            return
        raise SystemExit("The station is already running." if ours else "Port 17863 is in use by another program.")
    server.root = args.root.resolve()
    config_parent = Path(os.environ.get("LOCALAPPDATA") or Path.home()) / "TidalObservatory"
    server.scene = Scene(None if args.ephemeral else config_parent / "scene.json")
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
