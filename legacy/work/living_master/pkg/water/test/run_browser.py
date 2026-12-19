from pathlib import Path
import json, os, re, subprocess, tempfile
from concurrent.futures import ThreadPoolExecutor
from html import unescape

HERE=Path(__file__).resolve().parent
EXE=Path(r"C:\Program Files\Google\Chrome\Application\chrome.exe")
def run(mode):
    with tempfile.TemporaryDirectory(prefix="still-water-browser-",ignore_cleanup_errors=True) as profile:
        args=[str(EXE),"--headless=new","--no-sandbox","--no-first-run","--no-default-browser-check",
              "--disable-background-networking","--disable-component-update","--disable-crash-reporter",
              "--disable-breakpad","--disable-crashpad","--disable-crashpad-for-testing",
              "--disable-dev-shm-usage","--use-gl=angle","--use-angle=swiftshader","--enable-unsafe-swiftshader",
              "--user-data-dir="+profile,"--allow-file-access-from-files","--virtual-time-budget=30000","--dump-dom",
              (HERE/"proof.html").as_uri()+"?"+mode]
        p=subprocess.run(args,capture_output=True,text=True,errors="replace",timeout=80,
                         creationflags=subprocess.CREATE_NO_WINDOW)
        match=re.search(r'<body>([^<]+)</body>',p.stdout)
        if not match:
            raise RuntimeError(mode+" "+str(p.returncode)+" "+p.stderr[-1200:]+" "+p.stdout[:150])
        values=json.loads(unescape(match.group(1)))
        if "problem" in values:
            raise AssertionError(values)
        return values
if __name__=="__main__":
    with ThreadPoolExecutor(max_workers=2) as workers:
        values=list(workers.map(run,["normal","force2d"]))
    print(json.dumps(values,indent=2))
    (HERE/"browser-report.json").write_text(json.dumps(values,indent=2))
