from pathlib import Path
import importlib.util
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import http.client
import json
import shutil
import subprocess
import sys
import tempfile
import threading

root = Path(__file__).resolve().parents[2]
spec = importlib.util.spec_from_file_location("station", root/"animated_pond/ai/station.py")
mod = importlib.util.module_from_spec(spec)
spec.loader.exec_module(mod)
captured = []

class LocalModel(BaseHTTPRequestHandler):
    def log_message(self,*_): pass
    def handle_model(self):
        payload = json.loads(self.rfile.read(int(self.headers.get("Content-Length", "0"))) or b"{}")
        captured.append((self.path,payload))
        if self.path == "/api/tags": result={"models":[{"name":"qwen3:test"},{"name":"cloud-model","remote_host":"x"}]}
        elif self.path == "/api/show": result={"capabilities":["completion"]}
        else:
            bad="deny-action" in payload["messages"][-1]["content"]
            result={"message":{"content":json.dumps({"action":"shell" if bad else "season","value":"autumn","reply":"秋天到了。"})}}
        raw=json.dumps(result).encode();self.send_response(200);self.send_header("Content-Length",str(len(raw)));self.end_headers();self.wfile.write(raw)
    do_GET=do_POST=handle_model

def bg(server):
    threading.Thread(target=server.serve_forever,daemon=True).start()

def req(port,path,key,origin=None,body=None,method=None):
    conn=http.client.HTTPConnection("127.0.0.1",port, timeout=6)
    headers={"X-Pond-Key":key,"Content-Type":"application/json"}
    if origin: headers["Origin"]=origin
    conn.request(method or ("POST" if body is not None else "GET"),path,None if body is None else json.dumps(body).encode(),headers)
    reply=conn.getresponse();raw=reply.read();status=reply.status;cors=reply.getheader("Access-Control-Allow-Origin");conn.close()
    return status,json.loads(raw) if raw else {},cors

def check(condition,msg):
    assert condition,msg
    print("PASS",msg,flush=True)

with tempfile.TemporaryDirectory(dir=Path(__file__).parent) as tmp:
    path=Path(tmp)
    with ThreadingHTTPServer(("127.0.0.1",0),LocalModel) as mock, mod.Station(path) as server:
        mod.OLLAMA_PORT=mock.server_port
        server.advertise();bg(mock);bg(server)
        key=server.key;port=server.server_port
        check(req(port,"/api/models","bad")[0]==403,"wrong capability denied")
        check(req(port,"/api/models",key,"https://random.example")[0]==403,"cross-site denied")
        check(req(port,"/api/models",key,server.url)[1]["models"]==["qwen3:test"],"remote models excluded")
        check(req(port,"/api/ask",key,"null",method="OPTIONS")[::2]==(204,"null"),"file origin CORS preflight allowed")
        check(req(port,"/api/ask",key,"null",{"message":"秋天","summary":{"turtles":2}})[1]["action"]=="season" and not server.rows,"ask returns once without relay")
        check("turtles" in captured[-1][1]["messages"][-1]["content"],"simulation observation delivered to local model")
        check(req(port,"/api/ask",key,server.url,{"message":"秋天","broadcast":True})[0]==200 and server.rows[-1]["seq"]==1,"controller relay published")
        check(req(port,"/api/ask",key,"null",{"message":"deny-action","broadcast":True})[0]==502 and len(server.rows)==1,"unsafe model output ignored")
        check(req(port,"/api/ask",key,"null",{"message":"hello","model":"cloud-model"})[0]==400,"cloud model rejected")
        check("window.__pondAICommands" in (path/"commands.js").read_text(),"local file bridge materialized")
        if "--browser" in sys.argv:
            game=path/"game";ai=game/"ai";ai.mkdir(parents=True)
            shutil.copy2(root/"animated_pond/assistant.js",game/"assistant.js")
            (game/"index.html").write_text('<meta charset=utf-8><script src="assistant.js"></script>', encoding="utf-8")
            server.folder=ai
            server.rows=[];server.sequence=0;server.advertise()
            subprocess.run(["node",str(Path(__file__).with_name("test_station_browser.mjs")),str(game),server.url,server.key],check=True,timeout=55)
        mock.shutdown();server.shutdown()
