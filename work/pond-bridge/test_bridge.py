"""Local HTTP integration exercise. Both server peers run on temporary loopback ports."""
import http.client
from http.server import BaseHTTPRequestHandler,ThreadingHTTPServer
import json
from pathlib import Path
import sys
from tempfile import TemporaryDirectory
from threading import Thread

root=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(root/"pond/backend/bridge"))
import server as s
from ecology import Pond,DEFAULTS


def run(server):
    Thread(target=server.serve_forever,daemon=True).start()
    return server.server_port


def request(port,path,payload=None,*,headers=None):
    conn=http.client.HTTPConnection("127.0.0.1",port,timeout=8)
    body=json.dumps(payload).encode() if payload is not None else None
    conn.request("POST" if body is not None else "GET",path,body,{
        "Content-Type":"application/json",**(headers or {})})
    resp=conn.getresponse()
    raw=resp.read()
    conn.close()
    return resp.status,(json.loads(raw) if raw.startswith(b"{") else raw)


class Fixture(BaseHTTPRequestHandler):
    content=None
    model_action={}
    def log_message(self,*_): pass
    def do_GET(self):
        assert self.path=="/api/tags"
        self.reply({"models":[{"name":"qwen2.5:3b"},{"name":"demo:cloud"},
                              {"name":"bge-embed:latest"}]})
    def do_POST(self):
        msg=json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        if self.path=="/api/show":
            self.reply({"capabilities":["completion"]})
        else:
            assert self.path=="/api/chat" and msg["stream"] is False
            Fixture.content=msg
            self.reply({"message":{"content":json.dumps(Fixture.model_action)}})
    def reply(self,doc):
        b=json.dumps(doc).encode()
        self.send_response(200);self.send_header("Content-Length",str(len(b)))
        self.end_headers();self.wfile.write(b)


def main():
    mock=ThreadingHTTPServer(("127.0.0.1",0),Fixture)
    live=ThreadingHTTPServer(("127.0.0.1",0),s.Handler)
    with TemporaryDirectory(dir=root/"work/pond-bridge") as td:
        live.root=Path(td)
        cfg=Path(td)/"state.json"
        live.scene=Pond(cfg)
        s.OLLAMA_PORT=run(mock)
        port=run(live)
        def call(path,data=None,code=200,**kwargs):
            status,value=request(port,"/api/"+path,data,**kwargs)
            assert status==code, (path,status,value)
            return value
        assert call("identity")["app"]=="willow-pond-v1"
        assert call("state")=={"state":DEFAULTS,"events":[],"seq":0}
        assert call("world")["snapshot"] is None
        assert call("status")["models"]==["qwen2.5:3b"]
        assert call("world/lease",{"client":"control","role":"control"})["leader"]
        action=call("action",{"state":{"speed":12},"event":"feed","x":.35,"y":.8})
        assert action["events"]==[{"seq":1,"kind":"feed","x":.35,"y":.8}]
        call("action",{"state":{"paused":1}},400)
        call("action",{"state":{"speed":12.1}},400)
        call("action",{"event":"delete"},400)
        call("action",{"event":"feed","x":1.3,"y":0},400)
        call("action",{"event":"feed"},403,headers={"Origin":"https://other.invalid"})
        call("state",code=403,headers={"Host":"other.invalid"})
        raw={"version":1,"days":2.5,"animals":[{"id":8,"species":"turtle"}],"microbes":[]}
        stats={"population":{"turtle":7,"fish":12},"juveniles":{"turtle":1},
               "births":{"shrimp":3},"season":"spring","weather":"clear","day":3,
               "hidden":"never forward","events":[{"text":"hidden free text"}]}
        data={"client":"control","revision":0,"appliedSeq":1,"snapshot":raw,"stats":stats}
        assert call("world",data)["revision"]==1
        takeover=call("world/lease",{"client":"desktop","role":"wallpaper","since":0})
        assert takeover["leader"] and takeover["snapshot"]==raw and takeover["appliedSeq"]==1
        assert "hidden" not in takeover["stats"] and "events" not in takeover["stats"]
        assert not call("world/lease",{"client":"control","role":"control","since":1})["leader"]
        call("world",dict(data,revision=1),409)
        race=dict(data,client="desktop",revision=1)
        out=[]
        racers=[Thread(target=lambda:out.append(request(port,"/api/world",race)[0])) for i in range(2)]
        for th in racers: th.start()
        for th in racers: th.join()
        assert sorted(out)==[200,409]
        assert call("world")["revision"]==2
        # A fresh process reads exactly the owner's last checkpoint and in-order event journal.
        restarted=Pond(cfg)
        assert restarted.checkpoint()==call("world") and restarted.snapshot()==call("state")
        Fixture.model_action={"reply":"水塘里有七只龟。","state":{"weather":"storm"},"event":"feed"}
        answer=call("chat",{"message":"现在池里有多少乌龟？","model":"qwen2.5:3b",
                            "observations":{"population":{"turtle":999}}})
        assert answer["seq"]==1 and answer["state"]["weather"]=="auto"
        prompt=Fixture.content["messages"][0]["content"]
        assert '"turtle": 7' in prompt and "999" not in prompt and "never forward" not in prompt
        assert "分裂" in prompt and Fixture.content["format"]["type"]=="object"
        assert Fixture.content["model"]=="qwen2.5:3b"
        answer=call("chat",{"message":"请把天气调成雷雨，再投喂。"})
        assert answer["state"]["weather"]=="storm" and answer["events"][-1]["kind"]=="feed"
        call("chat",{"message":"你好","model":"demo:cloud"},400)
        live.scene.until=0
        assert call("world/lease",{"client":"control","role":"control"})["leader"]
        mock.shutdown();mock.server_close()
        assert not call("status")["connected"]
        call("chat",{"message":"你好"},503)
        assert call("action",{"event":"water"})["events"][-1]["kind"]=="water"
        live.shutdown();live.server_close()
    print("PASS: loopback-only HTTP, persisted shared simulation, leader priority, "
          "cross-view event and save conflict, restored checkpoint, clean observed counts, "
          "read-only chat, structured action, unavailable Ollama and offline interaction.")

if __name__=="__main__": main()
