"""Keep the portable HTTP/Ollama implementation shared with the previous desktop."""
from pathlib import Path

original = Path("interactive/package/bridge/server.py").read_text(encoding="utf-8")
head = '''"""Local Windows control and Ollama bridge for Willow Pond."""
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

HOST, PORT = "127.0.0.1", 17865
OLLAMA_PORT = 11434
DEFAULT_MODEL_PREFIXES = ("qwen2.5:", "qwen3:", "gemma3:", "llama3.2:", "gemma4:")
MAX_BODY = 49152
SCENE_PATH = Path(__file__).resolve().parent.parent / "wallpaper"


def decode_json(data):
    def reject(value): raise ValueError("non-finite number")
    def to_float(s):
        v = float(s)
        return v if math.isfinite(v) else reject(v)
    return json.loads(data, parse_constant=reject, parse_float=to_float)


'''
transport = original[original.index('def ollama('):original.index('REPLY_SCHEMA =')]
chat = original[original.index('def chat('):original.index('class Handler')].replace(
    '        messages = [{"role": "system", "content": SYSTEM_PROMPT + " 当前环境参数 " + json.dumps(context)}]', 'NOT_APPLICABLE')
lines = chat.splitlines()
start = next(i for i,v in enumerate(lines) if 'messages = [{"role": "system"' in v)
lines[start:start+1] = [
    '        stats = scene.checkpoint()["stats"] or clean_stats(data.get("observations"))',
    '        measured = json.dumps({"controls":context,"observations":stats},ensure_ascii=False)',
    '        messages = [{"role":"system","content":SYSTEM_PROMPT+"\\n当前模拟观测 "+measured}]',
]
chat = '\n'.join(lines)+'\n\n'
chat = chat.replace('            adjusted = scene.apply(parsed.get("state", {}), None if event == "none" else event)',
'''            updates = parsed.get("state", {})
            if action_requested(message):
                with scene.lock:
                    # A later manual adjustment takes precedence over slow inference.
                    recent = scene.snapshot()["state"]
                    if isinstance(updates, dict):
                        updates = {k:v for k,v in updates.items() if k in context and recent[k]==context[k]}
                    adjusted = scene.apply(updates, None if event=="none" else event)
            else:
                adjusted = scene.snapshot()''')
handler = original[original.index('class Handler'):]
handler = handler.replace('TidalStation/1','WillowPond/1').replace('tidal-observatory-v1','willow-pond-v1').replace('TidalObservatory','WillowPondDesktop').replace('Port 17863','Port 17865')
handler = handler.replace('server.scene = Scene(None if args.ephemeral else config_parent / "scene.json")','server.scene = Pond(None if args.ephemeral else config_parent / "pond-v1.json")')
handler = handler.replace('            if path.rstrip("/") == "/control":','            if path == "/api/world":\n                return self.send_json(200,self.server.scene.checkpoint())\n            if path.rstrip("/") == "/control":')
handler = handler.replace('path not in ("/api/chat", "/api/action")','path not in ("/api/chat","/api/action","/api/world","/api/world/lease")')
handler = handler.replace('if not 0 < length <= MAX_BODY:', 'if not 0 < length <= (3_000_000 if path=="/api/world" else MAX_BODY):')
handler = handler.replace('        if path == "/api/chat":\n            response','        if path == "/api/world/lease":\n            response = self.server.scene.lease(data)\n        elif path == "/api/world":\n            response = self.server.scene.store(data)\n        elif path == "/api/chat":\n            response')
handler = handler.replace('data.get("state", {}), data.get("event"))','data.get("state", {}), data.get("event"),data.get("x"),data.get("y"))')
handler = handler.replace('except (ValueError, UnicodeError):','except (ValueError, UnicodeError, RecursionError):')
policy = '''REPLY_SCHEMA = {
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


def action_requested(message):
    phrase = message.lower().strip()
    if re.search(r"如果|假如|假设|为什么|为何|怎么样|会怎样|有多少|几只|几条|how many|what if|why ",phrase):
        return False
    return bool(re.search(r"请|帮我|换|切|调|设置|设为|加速|放慢|暂停|恢复|继续|投喂|喂食|撒点|来一|来场|来点|下场|降雨|下点雨|掀起|我想|增加|减小|放大|打开|make |set |feed|pause|switch|turn |show me|speed up",phrase))


'''
Path("pond/backend/bridge/server.py").write_text(head+transport+policy+chat+handler,encoding="utf-8")
