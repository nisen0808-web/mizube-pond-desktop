"""Build the namespace-isolated host and stage only its runtime under release/."""
from pathlib import Path
import hashlib
import shutil
import subprocess

HERE=Path(__file__).resolve().parent
WORK=HERE.parent.parent
RELEASE=HERE/'release'
HOST=RELEASE/'smooth-host-v1'
BUILD=HERE/'build'
CSC=Path('C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe')
ORIGINAL=WORK/'pkg/host'
EXPECTED='fe7db5ad4dce2a2a712ff18eac84d7d18e47116904765a16f81fc1c14bfbe0cf'
assert hashlib.sha256((ORIGINAL/'MizubeDesktop.exe').read_bytes()).hexdigest()==EXPECTED
HOST.mkdir(parents=True,exist_ok=True)
BUILD.mkdir(exist_ok=True)
src=(WORK/'desktop/RailwayHost.cs').read_text(encoding='utf-8-sig')
def swap(old,new):
    global src
    assert old in src,old
    src=src.replace(old,new)
swap('@"Local\\MizubePondRailway-"','SceneUpgrade.NewProtocol')
swap('Path.Combine(Data,"WebView2")','Path.Combine(Data,"WebView2SmoothV1")')
swap('"startup.txt"','"startup-smooth-v1.txt"')
swap('mizube.test','mizube-smooth-v1.test')
entry='''[STAThread] static int Main(string[] args) {
        try {
            return SceneUpgrade.Dispatch(args,Execute,Stop,Path.Combine(Base,"MizubeDesktop.exe"));
        } catch(Exception ex) {
            Console.Error.WriteLine(ex.Message);return 1;
        }
    }
    static int Execute(string[] args)'''
swap('[STAThread] static int Main(string[] args)',entry)
gen=BUILD/'SmoothRailwayHost.cs'
gen.write_text(src,encoding='utf-8-sig')
for asset in ('Microsoft.Web.WebView2.Core.dll','WebView2Loader.dll','WebView2-LICENSE.txt'):
    shutil.copyfile(ORIGINAL/asset,HOST/asset)
subprocess.run([str(CSC),'/nologo','/target:exe','/platform:x64','/optimize+','/main:RailwayHost',
                '/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Web.Extensions.dll',
                '/r:'+str(HOST/'Microsoft.Web.WebView2.Core.dll'),'/out:'+str(HOST/'MizubeDesktop.exe'),
                str(gen),str(HERE/'Upgrade.cs')],check=True)
for action in ('apply','restore'):
    filename=action.capitalize()+'-Wallpaper.cmd'
    cmd=(WORK/'pkg'/filename).read_text(encoding='ascii')
    cmd=cmd.replace('%~dp0host\\', '%~dp0smooth-host-v1\\')
    if action=='apply':
        cmd=cmd.replace('if not exist "%~dp0index.html" goto :unpack',
                        'if not exist "%~dp0index.html" goto :unpack\nif not exist "%~dp0scene.mp4" goto :unpack')
    (RELEASE/filename).write_bytes(cmd.replace('\r\n','\n').replace('\n','\r\n').encode('ascii'))
print(HOST/'MizubeDesktop.exe')
