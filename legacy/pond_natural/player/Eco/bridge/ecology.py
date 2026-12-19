"""Single-writer pond checkpoint, shared control values and observation summaries."""
from collections import deque
import json
import os
import re
from threading import RLock
import time

SEASONS = ("spring", "summer", "autumn", "winter")
WEATHERS = ("clear", "wind", "rain", "storm")
SPECIES = ("fish","shrimp","turtle","rabbit","squirrel","grasshopper",
           "algae","paramecium","rotifer")
DEFAULTS = {"season": "auto", "weather": "auto", "speed": 1, "paused": False, "view": "pond"}
FIELDS = {
    "view": {"type": "string", "enum": ["pond", "forest", "eco"]},
    "season": {"type": "string", "enum": ["auto", *SEASONS]},
    "weather": {"type": "string", "enum": ["auto", *WEATHERS]},
    "speed": {"type": "integer", "enum": [1, 12, 60]},
    "paused": {"type": "boolean"},
}
EVENT_TYPES = ("feed","water","inspect")
LEASE_SECONDS = 13


class ApiError(Exception):
    def __init__(self, status, message):
        self.status = status
        super().__init__(message)


def check(value, message):
    if not value:
        raise ApiError(400, message)


def changes(raw):
    check(isinstance(raw, dict) and not set(raw) - DEFAULTS.keys(), "不认识的环境参数。")
    for key, val in raw.items():
        schema = FIELDS[key]
        expected = {"string": str, "integer": int, "boolean": bool}[schema["type"]]
        check(type(val) is expected and ("enum" not in schema or val in schema["enum"]),
              "环境参数超出可选范围。")
    return dict(raw)


def number(value, hi, integer=False):
    if type(value) not in (int, float) or not 0 <= value <= hi:
        return False
    return not integer or int(value) == value


def clean_stats(raw):
    """Allow measured numeric counters and enumerated climate, never model instructions."""
    if not isinstance(raw, dict): return {}
    result = {}
    for key in ("day","days","year","totalAnimals","totalMicrobes"):
        if number(raw.get(key), 10**12): result[key] = raw[key]
    if raw.get("season") in SEASONS: result["season"] = raw["season"]
    if raw.get("weather") in WEATHERS: result["weather"] = raw["weather"]
    for key in ("population","births","juveniles"):
        data = raw.get(key)
        if isinstance(data, dict):
            result[key] = {s:int(data[s]) for s in SPECIES if number(data.get(s),10**12,True)}
    return result


def client_id(data):
    token = data.get("client")
    check(isinstance(token,str) and re.fullmatch(r"[a-zA-Z0-9_:.\-]{1,120}", token),
          "请刷新页面以获得新的观察窗口编号。")
    return token


class Pond:
    def __init__(self, config=None):
        self.lock = RLock()
        self.config = config
        self.state = dict(DEFAULTS)
        self.seq = self.revision = self.applied = 0
        self.events = deque(maxlen=512)
        self.world = None
        self.stats = {}
        self.owner = self.role = None
        self.until = 0
        if config:
            try:
                record = json.loads(config.read_bytes())
                st = changes(record["state"])
                seq, rev, applied = (record[k] for k in ("seq","revision","appliedSeq"))
                if not all(type(n) is int and n >= 0 for n in (seq,rev,applied)) or applied > seq:
                    raise ValueError("invalid revision")
                events = record.get("events",[])
                if not isinstance(events,list) or any(not isinstance(e,dict) or
                       not number(e.get("seq"),seq,True) or e.get("kind") not in EVENT_TYPES for e in events):
                    raise ValueError("invalid event journal")
                world = record.get("snapshot")
                if world is not None and not isinstance(world, dict):
                    raise ValueError("invalid world")
                self.state.update(st)
                self.seq,self.revision,self.applied = seq,rev,applied
                self.events.extend(events)
                self.world,self.stats = world,clean_stats(record.get("stats"))
            except (OSError,ApiError,ValueError,TypeError,KeyError):
                pass

    def snapshot(self):
        with self.lock:
            return {"state":dict(self.state),"seq":self.seq,"events":list(self.events)}

    def checkpoint(self):
        with self.lock:
            return {"revision":self.revision,"snapshot":self.world,"stats":self.stats,
                    "appliedSeq":self.applied}

    def save(self):
        if self.config is None: return
        try:
            self.config.parent.mkdir(exist_ok=True,parents=True)
            target = self.config.with_suffix(".tmp")
            with target.open("w",encoding="utf-8") as stream:
                json.dump({**self.snapshot(),**self.checkpoint()},stream,
                          ensure_ascii=False,separators=(",",":"),allow_nan=False)
            os.replace(target,self.config)
        except OSError:
            # The live session is still usable when the user's data directory is read-only.
            pass

    def apply(self, updates, event=None, x=None, y=None):
        delta = changes(updates)
        check(event is None or event in EVENT_TYPES, "不认识的水塘动作。")
        if x is not None or y is not None:
            check(number(x,1) and number(y,1),"点击坐标须位于水塘画布内。")
        with self.lock:
            dirty = any(self.state[k] != v for k,v in delta.items())
            if event or dirty:
                self.state.update(delta)
                self.seq += 1
                if event:
                    detail = {"seq":self.seq,"kind":event}
                    if x is not None: detail.update(x=x,y=y)
                    self.events.append(detail)
                self.save()
            return self.snapshot()

    def lease(self,data):
        client = client_id(data)
        role = data.get("role")
        check(role in ("control","wallpaper"),"观察窗口类型不正确。")
        with self.lock:
            now = time.monotonic()
            preferred = self.role == "control" and role == "wallpaper"
            leader = now >= self.until or self.owner == client or preferred
            if leader:
                self.owner,self.role,self.until = client,role,now+LEASE_SECONDS
            result = {**self.snapshot(),"revision":self.revision,"stats":self.stats,
                      "appliedSeq":self.applied,"leader":leader}
            if self.revision != data.get("since"):
                result["snapshot"] = self.world
            return result

    def store(self,data):
        token = client_id(data)
        with self.lock:
            if (token != self.owner or time.monotonic() >= self.until or
                    type(data.get("revision")) is not int or data["revision"] != self.revision):
                raise ApiError(409, "当前世界由另一个窗口推进，请恢复最新存档。")
            raw, seq = data.get("snapshot"), data.get("appliedSeq")
            check(isinstance(raw,dict) and raw.get("version")==1 and number(raw.get("days"),10**12)
                  and all(isinstance(raw.get(k),list) and len(raw[k])<=1600
                          for k in ("animals","microbes")), "水塘存档格式不正确。")
            check(type(seq) is int and self.applied <= seq <= self.seq, "动作记录序号不正确。")
            self.world,self.stats,self.applied = raw,clean_stats(data.get("stats")),seq
            self.revision += 1
            self.until = time.monotonic()+LEASE_SECONDS
            self.save()
            return {"leader":True,"revision":self.revision,"appliedSeq":self.applied}
