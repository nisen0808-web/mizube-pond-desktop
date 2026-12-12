"""Interactive Windows setup actions for the Willow Pond portable pack."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import time
import urllib.request
import webbrowser


ROOT = Path(__file__).resolve().parent
STATION = "http://127.0.0.1:17867"
OLLAMA = "http://127.0.0.1:11434"
LIVELY_SITE = "https://github.com/lively-community/lively/releases"
OLLAMA_SITE = "https://ollama.com/download/windows"
MODEL = "qwen2.5:3b"
LOCAL_OPENER = urllib.request.build_opener(urllib.request.ProxyHandler({}))


def get_json(url, data=None, timeout=2):
    body = None if data is None else json.dumps(data).encode()
    request = urllib.request.Request(url, data=body, headers={"Content-Type": "application/json"})
    with LOCAL_OPENER.open(request, timeout=timeout) as response:
        return json.load(response)


def station_ready():
    try:
        payload = get_json(STATION + "/api/identity", timeout=0.8)
        return payload.get("app") == "willow-pond-film-eco-v1"
    except (OSError, ValueError, KeyError, TypeError):
        return False


def ensure_station():
    if station_ready():
        return
    bridge = ROOT / "bridge"
    if not (bridge / "runtime" / "python.exe").is_file() or not (bridge / "start.cmd").is_file():
        raise RuntimeError("请先将整个 ZIP 解压，再启动。")
    startup = subprocess.STARTUPINFO()
    startup.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    startup.wShowWindow = 7  # SW_SHOWMINNOACTIVE. Closing that console stops the station.
    subprocess.Popen([os.environ.get("COMSPEC", "cmd.exe"), "/d", "/c", "call start.cmd --no-browser"],
                     cwd=bridge, creationflags=subprocess.CREATE_NEW_CONSOLE, startupinfo=startup)
    for _ in range(36):
        if station_ready():
            return
        time.sleep(0.25)
    raise RuntimeError("本地控制台未能启动。请运行 Start.cmd 查看启动信息。")


def existing_path(command, candidates):
    found = shutil.which(command)
    if found:
        return Path(found)
    return next((p for p in candidates if p.is_file()), None)


def wait_for_enter(message):
    try:
        input(message)
    except EOFError:
        pass


def confirm(message):
    try:
        return input(message + " [y/N] ").strip().lower() in {"y", "yes", "是"}
    except EOFError:
        return False


def lively_projects(local):
    library = local / "Lively Wallpaper" / "Library" / "wallpapers"
    store_library = (local / "Packages" / "12030rocksdanister.LivelyWallpaper_97hta09mmv6hy"
                     / "LocalCache" / "Local" / "Lively Wallpaper" / "Library" / "wallpapers")
    for folder in (library, store_library):
        for metadata in folder.glob("*/LivelyInfo.json"):
            try:
                project = json.loads(metadata.read_text(encoding="utf-8-sig"))
                location = str(project["FileName"]).rstrip("/")
            except (OSError, ValueError, TypeError, KeyError):
                continue
            if location == STATION:
                # Store builds expose their virtual LocalAppData path to the CLI.
                yield library / metadata.parent.name


def store_lively_id():
    shell = shutil.which("powershell.exe")
    if not shell:
        return ""
    code = ("Get-StartApps | Where-Object {$_.AppID -like "
            "'12030rocksdanister.LivelyWallpaper_*!*'} | "
            "Select-Object -First 1 -ExpandProperty AppID")
    try:
        run = subprocess.run([shell, "-NoLogo", "-NoProfile", "-Command", code],
                             capture_output=True, timeout=8, creationflags=subprocess.CREATE_NO_WINDOW)
        ident = run.stdout.decode("ascii", errors="ignore").strip()
        if ident.startswith("12030rocksdanister.LivelyWallpaper_") and "!" in ident:
            return ident
    except (OSError, subprocess.TimeoutExpired):
        pass
    return ""


def wallpaper():
    ensure_station()
    local = Path(os.environ["LOCALAPPDATA"])
    roots = [local / "Programs", Path(os.environ["ProgramFiles"])]
    if "ProgramFiles(x86)" in os.environ:
        roots.append(Path(os.environ["ProgramFiles(x86)"]))
    lively = existing_path("Lively.exe", [d / "Lively Wallpaper" / "Lively.exe" for d in roots])
    cli = shutil.which("livelycu.exe") or lively
    project = next(lively_projects(local), None)
    flags = {"creationflags": subprocess.CREATE_NO_WINDOW}
    if project and cli:
        subprocess.Popen([str(cli), "setwp", "--file", str(project)], **flags)
        print("已请求 Lively 在主显示器打开水塘。其他屏幕可在 Lively 中选择。")
        return
    if lively:
        subprocess.Popen([str(lively), "app", "--showApp", "true"], **flags)
    else:
        app_id = store_lively_id()
        if app_id:
            subprocess.Popen(["explorer.exe", "shell:AppsFolder\\" + app_id], **flags)
        elif cli:
            subprocess.Popen([str(cli), "app", "--showApp", "true"], **flags)
        else:
            print("请先安装或打开 Lively Wallpaper。安装地址", LIVELY_SITE)
            if confirm("现在打开 Lively 官方下载页？"):
                webbrowser.open(LIVELY_SITE)
    print("\n在 Lively 选择目标显示器，点「添加壁纸」，在网址栏粘贴以下地址并按 Enter。")
    print(STATION + "/")
    print("完成后可在浏览器控制台输入中文。", STATION + "/control")
    wait_for_enter("\n设好后按 Enter 关闭此窗口。")


def ollama_models():
    try:
        models = get_json(OLLAMA + "/api/tags", timeout=2)["models"]
        if not isinstance(models, list):
            return None
        return [str(m["name"]) for m in models if isinstance(m, dict) and m.get("name")]
    except (OSError, ValueError, KeyError, TypeError):
        return None


def is_chat_model(name):
    if "cloud" in name.rsplit(":", 1)[-1].lower():
        return False
    try:
        info = get_json(OLLAMA + "/api/show", {"model": name}, timeout=3)
        if info.get("remote_model") or info.get("remote_host"):
            return False
        if info.get("capabilities"):
            return "completion" in info["capabilities"]
    except (OSError, ValueError, TypeError):
        pass
    return not any(s in name.lower() for s in ("embed", "rerank", "bge-", "gte-"))


def model_setup():
    local = Path(os.environ["LOCALAPPDATA"])
    cli = existing_path("ollama.exe", [local / "Programs" / "Ollama" / "ollama.exe"])
    names = ollama_models()
    env = dict(os.environ, OLLAMA_HOST="127.0.0.1:11434")
    if names is None and not cli:
        print("启用本地对话需要 Ollama。Windows 官方安装地址", OLLAMA_SITE)
        if confirm("现在打开 Ollama 官方下载页？"):
            webbrowser.open(OLLAMA_SITE)
        print("安装完成后，再运行 Enable-Local-AI.cmd。")
        return
    if names is None:
        print("正在启动本机 Ollama 服务。")
        subprocess.Popen([str(cli), "serve"], env=env, creationflags=subprocess.CREATE_NO_WINDOW)
        for _ in range(20):
            names = ollama_models()
            if names is not None:
                break
            time.sleep(0.5)
        if names is None:
            raise RuntimeError("Ollama 服务没有响应。请从 Windows 开始菜单打开 Ollama 后重试。")
    chats = [n for n in names if is_chat_model(n)]
    if chats:
        print("可使用的本地模型", "、".join(chats))
        print("在水塘控制台的模型菜单里选择即可。", STATION + "/control")
        return
    if not cli:
        raise RuntimeError("本地服务中没有对话模型。请安装 Ollama 客户端后重试。")
    print("安装中文对话模型 Qwen2.5 3B 需要从 Ollama 下载约 1.9 GB。")
    if not confirm("现在下载 qwen2.5:3b？"):
        print("已保留离线场景控制。")
        return
    result = subprocess.run([str(cli), "pull", MODEL], env=env)
    if result.returncode:
        raise RuntimeError("模型下载未完成。可重新运行此入口继续下载。")
    current = ollama_models() or []
    if MODEL not in current:
        raise RuntimeError("客户端下载结束，但本机服务还未列出模型。请稍后重新启动此入口。")
    print("本地模型已就绪。请运行 Start.cmd，在模型菜单选择", MODEL)


def main():
    actions = {"wallpaper": wallpaper, "model": model_setup}
    if len(sys.argv) != 2 or sys.argv[1] not in actions:
        return 2
    try:
        actions[sys.argv[1]]()
    except (OSError, RuntimeError) as error:
        print(error, file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
