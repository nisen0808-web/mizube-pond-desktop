from pathlib import Path
import os,subprocess,sys
os.chdir(Path(__file__).resolve().parent)
test='--test' in sys.argv
files=sorted(Path('src').glob('*.cs'))
options=['/nologo','/unsafe','/optimize+','/platform:x64','/codepage:65001','/win32manifest:app.manifest','/win32icon:mizube.ico','/resource:src\\Scene.hlsl,Scene.hlsl','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Core.dll']
if test:
 options+=['/target:exe','/define:TEST','/out:Check.exe','Test.cs']
 if not Path('src/Aquatic.cs').exists():options.append('/define:EARLY')
else:options+=['/target:winexe','/out:Mizube.exe']
for f in sorted(Path('assets').glob('*.png')):
 baked=Path('assets/bc7')/(f.stem+'.dds.gz')
 options.append('/resource:'+str(baked)+','+baked.name if baked.exists() else '/resource:'+str(f)+','+f.name)
sys.exit(subprocess.call([str(Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe'),*options,*map(str,files)]))
