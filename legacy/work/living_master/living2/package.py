from pathlib import Path
from zipfile import ZipFile,ZIP_STORED,ZIP_DEFLATED
import shutil,json,hashlib,subprocess
here=Path(__file__).resolve().parent
out=here.parents[2]/'outputs'
old=here.parent/'smooth'/'package'
stage=here/'package'
stage.mkdir(exist_ok=True)
items={}
def put(name,src):
    dst=stage/name;dst.parent.mkdir(parents=True,exist_ok=True);shutil.copyfile(src,dst);items[name]=dst
for f in old.rglob('*'):
    if f.is_file() and f.suffix.lower() in {'.cmd','.dll','.exe'} or f.name=='WebView2-LICENSE.txt':
        put(f.relative_to(old).as_posix(),f)
put('index.html',here/'player'/'index.html')
put('scene.mp4',out/'Mizube_Living_7680x2160_60fps.mp4')
put('scene120.mp4',out/'Mizube_Living_7680x2160_120fps.mp4')
cover=here/'inspection'/'cover.jpg'
ffmpeg=r'ffmpeg.exe'
subprocess.run([ffmpeg,'-y','-nostdin','-v','error','-ss','15.5','-threads','2','-i',str(items['scene.mp4']),'-frames:v','1',
    '-vf','scale=1280:360:flags=lanczos','-q:v','2',str(cover)],check=True)
put('cover.jpg',cover)
for name in ['project.json','LivelyInfo.json']:
    obj=json.loads((old/name).read_text(encoding='utf-8-sig'))
    if name=='project.json':obj.update(title='水边的电车 · 夏日池畔',description='7680 × 2160 · 60 / 120 fps · 32 秒')
    else:obj.update(Title='水边的电车 · 夏日池畔',Desc='7680 × 2160 · 60 / 120 fps · 32 秒')
    path=stage/name;path.write_text(json.dumps(obj,ensure_ascii=False,indent=2),encoding='utf8');items[name]=path
guide=stage/'Windows使用说明.txt'
guide.write_text('''水边的电车 · 夏日池畔

在 Windows 上将整个 ZIP 解压到一个新文件夹，双击 Apply-Wallpaper.cmd。桌面图标后会自动播放整幅 32 秒的夏日池畔。想换回原来的壁纸，运行 Restore-Wallpaper.cmd。

壁纸为 7680 × 2160。屏幕刷新率和硬件解码支持时，播放器选择 120 帧。常规屏幕采用 60 帧。两种速率都保留同一幅全景与同一段动作。若旧版是通过 Apply-Wallpaper.cmd 启用，新版就绪后会通知旧便携播放器退出。

可以双击 Preview.cmd 在浏览器中看全景，也可以在视频播放器中打开 scene120.mp4（120 帧）或 scene.mp4（60 帧）。使用 Lively Wallpaper 时可导入完整 ZIP，然后选中目标显示器。使用 Wallpaper Engine 时可选中 G9 并加载此包。第三方壁纸软件里原有的项目可在该软件中切换。

便携播放器使用 Windows 10/11 x64 和 Microsoft Edge WebView2 Runtime。多显示器可在 Lively 或 Wallpaper Engine 中指定屏幕。''',encoding='utf-8-sig')
items[guide.name]=guide
target=out/'Mizube_Living_Desktop.zip'
with ZipFile(target,'w') as a:
    for name,p in sorted(items.items()): a.write(p,name,ZIP_STORED if p.suffix in {'.mp4','.jpg'} else ZIP_DEFLATED)
with ZipFile(target) as a:
    assert a.testzip() is None and len(a.namelist())==len(items)
    for name in ['scene.mp4','scene120.mp4']:
        with a.open(name) as f,items[name].open('rb') as g:assert hashlib.file_digest(f,'sha256').digest()==hashlib.file_digest(g,'sha256').digest()
print('Verified',len(items),'files;',target.stat().st_size,'bytes')
