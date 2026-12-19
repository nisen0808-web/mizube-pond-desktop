from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory

here=Path(__file__).resolve().parent
build=here/'build'
csc='C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe'
def test(args):
    run=subprocess.run(args,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,
                       creationflags=subprocess.CREATE_NO_WINDOW)
    print(run.stdout.decode('utf-8',errors='replace'),end='',flush=True)
    run.check_returncode()
for name,files in [('Fixture',['Fixture.cs']),('Verify',['Verify.cs','Upgrade.cs'])]:
    test([csc,'/nologo','/target:exe','/platform:x64','/main:'+name,
          '/out:'+str(build/(name+'.exe')),*[str(here/p) for p in files]])
with TemporaryDirectory(prefix='isolated-',dir=build) as root:
    test([str(build/'Verify.exe'),root,str(build/'Fixture.exe')])
with TemporaryDirectory(prefix='offscreen-',dir=build) as root:
    (Path(root)/'index.html').write_text('<!doctype html><html data-wallpaper-ready="1"><title>Offscreen upgrade test</title></html>',encoding='utf-8')
    test([str(here/'release/smooth-host-v1/MizubeDesktop.exe'),'selftest',root])
