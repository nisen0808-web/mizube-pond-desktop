from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED, ZIP_STORED
import json
import shutil
import hashlib

here=Path(__file__).resolve().parent
outputs=here.parents[2]/'outputs'
original=here.parent/'pkg'
stage=here/'package'
stage.mkdir(exist_ok=True)
video=outputs/'Mizube_Smooth_7680x2160_60fps.mp4'
archive=outputs/'Mizube_Smooth_Desktop_60fps.zip'
files={}

def add(name, source):
    path=stage/name
    path.parent.mkdir(parents=True,exist_ok=True)
    if not source.is_file(): raise FileNotFoundError(source)
    shutil.copyfile(source,path)
    files[name]=path

for root in [here/'player',here/'upgrade'/'release']:
    assert root.is_dir(),root
    for src in root.rglob('*'):
        if src.is_file():
            name=src.relative_to(root).as_posix()
            assert src.suffix.lower() in {'.exe','.dll','.cmd','.txt','.html','.js','.css','.json'},name
            assert name not in files,name
            add(name,src)
for name in ['Preview.cmd','cover.jpg']:
    add(name,original/name)
add('scene.mp4',video)
guide=next(original.glob('Windows*.txt'))
text=guide.read_text(encoding='utf-8-sig')
text=text.replace('在 57 英寸 Odyssey Neo G9 上使用','此版使用 7680 × 2160、每秒 60 帧的无声视频，32 秒自动循环。\n\n在 57 英寸 Odyssey Neo G9 上使用')
text=text.replace('双击 Apply-Wallpaper.cmd，','将新版解压到单独文件夹后，双击 Apply-Wallpaper.cmd，')
text=text.replace('可以全屏预览。','可以全屏预览。也可用视频播放器直接打开 scene.mp4。')
text=text.replace('恢复原来的桌面','如果旧版由 Apply-Wallpaper.cmd 启动，新版开始播放后，会自动关闭旧播放器。如果旧版是手动导入 Lively 或 Wallpaper Engine 的，在对应软件中选中新版。\n\n恢复原来的桌面')
guide_out=stage/guide.name
guide_out.write_text(text,encoding='utf-8-sig');files[guide.name]=guide_out
for manifest in ['project.json','LivelyInfo.json']:
    meta=json.loads((original/manifest).read_text(encoding='utf-8-sig'))
    if manifest=='project.json':
        meta.update(title='水边的电车 · 60 帧',description='7680 × 2160 · 60 fps · 32 秒')
    else:
        meta.update(Title='水边的电车 · 60 帧',Desc='7680 × 2160 · 60 fps · 32 秒')
    path=stage/manifest
    path.write_text(json.dumps(meta,ensure_ascii=False,indent=2)+'\n',encoding='utf8')
    files[manifest]=path
for required in ['Apply-Wallpaper.cmd','Restore-Wallpaper.cmd','Preview.cmd','index.html','scene.mp4','project.json','LivelyInfo.json']:
    assert required in files,required
assert any(n.lower().endswith('/mizubedesktop.exe') for n in files)
with ZipFile(archive,'w') as archive_file:
    for name,path in sorted(files.items()):
        compression=ZIP_STORED if path.suffix in {'.mp4','.jpg'} else ZIP_DEFLATED
        archive_file.write(path,name,compress_type=compression)
with ZipFile(archive) as a:
    assert a.testzip() is None
    assert set(a.namelist())==set(files)
    assert a.getinfo('scene.mp4').file_size==video.stat().st_size
    with a.open('scene.mp4') as f, video.open('rb') as source:
        assert hashlib.file_digest(f,'sha256').digest()==hashlib.file_digest(source,'sha256').digest()
print(archive.name,archive.stat().st_size,'bytes,',len(files),'verified entries; video bytes identical')
