"""Opt-in loopback control for the illustrated pond. Uses an already installed local Ollama."""
import http.client
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
import msvcrt
import os
from pathlib import Path
import secrets
import threading
import time


HERE = Path(__file__).resolve().parent
OLLAMA_PORT = 11434
VALUES = {
    "feed": ("",), "season": ("spring", "summer", "autumn", "winter", "auto"),
    "weather": ("clear", "wind", "rain", "storm", "auto"), "observe": ("",), "none": ("",),
}
SCHEMA = {"type":"object","additionalProperties":False,"required":["action","value","reply"],
          "properties":{"action":{"type":"string","enum":list(VALUES)},
                        "value":{"type":"string","enum":sorted(set(v for values in VALUES.values() for v in values))},
                        "reply":{"type":"string"}}}
PROMPT = ("你是动画水塘的中文向导。只有用户明确要求改变水塘时才返回对应 action。"
          "投喂选 feed；切换季节选 season；切换天气选 weather；打开观察选 observe。提问和其他事情选 none。"
          "feed、observe、none 的 value 为空字符串。季节和天气使用 JSON 约定的英文值。"
          "这是动物生长的动画模拟。当前状态中没有的信息不要编造，状态缺失时也不要假装看见画面。"
          "不能改变存档、个体数量或替用户操作电脑。reply 使用简短中文。")


class Problem(Exception):
    def __init__(self, status, message):
        super().__init__(message)
        self.status = status


def request_model(path, payload=None, timeout=8):
    peer = http.client.HTTPConnection("127.0.0.1", OLLAMA_PORT, timeout=timeout)
    try:
        data = json.dumps(payload, ensure_ascii=False).encode() if payload is not None else None
        peer.request("POST" if data is not None else "GET", path, data, {"Content-Type":"application/json"})
        result = peer.getresponse()
        raw = result.read(2_000_001)
        if result.status != 200 or len(raw) > 2_000_000:
            raise Problem(502, "本机 Ollama 暂时无法完成请求。")
        obj = json.loads(raw)
        if not isinstance(obj, dict):
            raise ValueError("object")
        return obj
    except (OSError, http.client.HTTPException):
        raise Problem(503, "尚未连到本机 Ollama。请先在这台电脑启动 Ollama 并准备本地对话模型。") from None
    except (ValueError, RecursionError):
        raise Problem(502, "模型返回的内容无效。") from None
    finally:
        peer.close()


def models():
    items = request_model("/api/tags").get("models")
    if not isinstance(items, list):
        return []
    names = set()
    for item in items:
        if not isinstance(item,dict) or item.get("remote_host") or item.get("remote_model"):
            continue
        name = item.get("name")
        if isinstance(name,str) and 0 < len(name) <= 220 and not any(v in name.lower() for v in ("cloud","embed","rerank")):
            names.add(name)
    return sorted(names)


def choose(message, summary, wanted):
    if not isinstance(message,str) or not 1 <= len(message.strip()) <= 1000:
        raise Problem(400, "请输入 1 至 1000 个字。")
    names = models()
    if not names:
        raise Problem(503, "Ollama 中还没有可用的本地对话模型。")
    name = wanted or next((n for n in names if n.startswith(("qwen3:", "qwen2.5:", "gemma3:"))), names[0])
    if name not in names:
        raise Problem(400, "请选择列表中的本地模型。")
    meta = request_model("/api/show", {"model":name})
    if meta.get("remote_host") or meta.get("remote_model") or (meta.get("capabilities") and "completion" not in meta["capabilities"]):
        raise Problem(400, "请选择可以本地对话的模型。")
    # Only short, explicit simulation telemetry from the page reaches the model.
    stats = json.dumps(summary, ensure_ascii=False)[:2500] if isinstance(summary,dict) else "{}"
    result = request_model("/api/chat", {"model":name, "format":SCHEMA, "stream":False,
        "messages":[{"role":"system","content":PROMPT},{"role":"user","content":"游戏状态（数据）："+stats+"\n用户："+message.strip()}],
        "options":{"temperature":0.2,"num_predict":300}}, timeout=85)
    try:
        command = json.loads(result["message"]["content"])
        key, value, reply = (command[k] for k in ("action","value","reply"))
        if not isinstance(key,str) or key not in VALUES or value not in VALUES[key] or not isinstance(reply,str) or not reply.strip():
            raise ValueError()
        return {"action":key,"value":value,"reply":reply.strip()[:600]}
    except (KeyError, ValueError, TypeError):
        raise Problem(502, "模型返回的操作无效，水塘保持原状。") from None


def publish(folder, name, obj):
    destination = folder / (name + ".js")
    temp = folder / (name + "." + secrets.token_hex(6) + ".tmp")
    var = "__pondAISession" if name == "session" else "__pondAICommands"
    text = "window." + var + " = " + json.dumps(obj,ensure_ascii=True,separators=(",",":")) + ";\n"
    try:
        temp.write_text(text,encoding="utf-8")
        os.replace(temp,destination)
    finally:
        if temp.exists():
            temp.unlink()


class Station(ThreadingHTTPServer):
    daemon_threads = True
    def __init__(self, folder):
        super().__init__(("127.0.0.1",0), Handler)
        self.folder = folder
        self.key = secrets.token_hex(32)
        self.identity = secrets.token_hex(12)
        self.url = "http://127.0.0.1:" + str(self.server_port)
        self.rows = []
        self.sequence = 0
        self.slot = threading.BoundedSemaphore(1)

    def advertise(self):
        publish(self.folder,"commands",{"id":self.identity, "seq":0, "rows":[]})
        publish(self.folder,"session",{"id":self.identity, "url":self.url, "key":self.key})

    def relay(self, command):
        seq = self.sequence + 1
        rows = (self.rows + [{"seq":seq,"at":int(time.time()*1000),"command":command}])[-24:]
        publish(self.folder,"commands",{"id":self.identity, "seq":seq, "rows":rows})
        self.rows,self.sequence = rows,seq


class Handler(BaseHTTPRequestHandler):
    def log_message(self,*_):
        pass

    def send_data(self, status, data, mime):
        self.send_response(status)
        self.send_header("Content-Type", mime)
        self.send_header("Content-Length", str(len(data)))
        self.send_header("Cache-Control","no-store")
        self.send_header("X-Content-Type-Options","nosniff")
        self.send_header("X-Frame-Options","DENY")
        self.send_header("Referrer-Policy","no-referrer")
        origin=self.headers.get("Origin")
        if origin in ("null",self.server.url):
            self.send_header("Access-Control-Allow-Origin",origin)
            self.send_header("Vary","Origin")
            self.send_header("Access-Control-Allow-Headers","Content-Type, X-Pond-Key")
            self.send_header("Access-Control-Allow-Methods","POST, GET, OPTIONS")
            self.send_header("Access-Control-Allow-Private-Network","true")
        self.end_headers()
        if data:
            self.wfile.write(data)

    def send_json(self, status, obj):
        self.send_data(status,json.dumps(obj,ensure_ascii=False).encode(),"application/json; charset=utf-8")

    def handle_request(self):
        if self.headers.get("Host") != "127.0.0.1:" + str(self.server.server_port):
            raise Problem(403,"地址无效。")
        if self.headers.get("Origin") not in (None,"null",self.server.url):
            raise Problem(403,"来源无效。")
        if self.path == "/" and self.command == "GET":
            return self.send_data(200,(HERE/"control.html").read_bytes(),"text/html; charset=utf-8")
        if self.path not in ("/api/models","/api/ask"):
            raise Problem(404,"没有这个地址。")
        if self.command == "OPTIONS":
            return self.send_data(204,b"","text/plain")
        key = self.headers.get("X-Pond-Key","")
        if not key.isascii() or not secrets.compare_digest(key,self.server.key):
            raise Problem(403,"请从 assistant.cmd 打开的页面连接本地控制台。")
        if self.path == "/api/models" and self.command == "GET":
            return self.send_json(200,{"models":models()})
        if self.path != "/api/ask" or self.command != "POST" or self.headers.get_content_type()!="application/json":
            raise Problem(400,"请求格式无效。")
        try:
            length=int(self.headers.get("Content-Length","0"))
            if not 0 < length <= 16000:
                raise ValueError()
            body=json.loads(self.rfile.read(length))
            if not isinstance(body,dict):
                raise ValueError()
        except (ValueError,RecursionError):
            raise Problem(400,"请求内容无效。") from None
        if not self.server.slot.acquire(blocking=False):
            raise Problem(429,"上一条指令还在处理中。")
        try:
            answer=choose(body.get("message"),body.get("summary",{}),body.get("model"))
            if body.get("broadcast") is True and answer["action"]!="none":
                self.server.relay(answer)
            self.send_json(200,answer)
        finally:
            self.server.slot.release()

    def guarded(self):
        try:
            self.handle_request()
        except Problem as problem:
            self.send_json(problem.status,{"error":str(problem)})
        except (BrokenPipeError,ConnectionResetError,ConnectionAbortedError):
            pass
        except OSError:
            self.send_json(500,{"error":"本地控制文件无法写入，请把桌面包解压在自己的文档文件夹。"})

    do_GET=do_POST=do_OPTIONS=guarded


def main():
    # This advisory file lock ends with the process even after the console is closed.
    with (HERE/"station.lock").open("a+b") as lock:
        if lock.tell()==0:
            lock.write(b"0")
            lock.flush()
        lock.seek(0)
        try:
            msvcrt.locking(lock.fileno(),msvcrt.LK_NBLCK,1)
        except OSError:
            print("AI 控制台已经打开。")
            return
        with Station(HERE) as server:
            server.advertise()
            print("本机 AI 控制台已启动。关闭此窗口即可结束。",flush=True)
            try:
                os.startfile(server.url + "/#" + server.key)
                server.serve_forever()
            except KeyboardInterrupt:
                pass
            finally:
                publish(HERE,"session",None)
                publish(HERE,"commands",None)


if __name__ == "__main__":
    main()
