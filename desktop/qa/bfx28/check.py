"""Native-scale GPU alpha overlap probe. Build a temporary instrumented copy only."""
from pathlib import Path
import os,sys,subprocess,hashlib
qa=Path(__file__).resolve().parent
root=qa.parent.parent
os.chdir(qa)
src=root/"src" if sys.argv[1]=="live" else qa/sys.argv[1]
out=qa/("run"+sys.argv[1])
out.mkdir(exist_ok=True)
files=[]
for path in sorted(src.glob("*.cs")):
    s=path.read_text(encoding="utf-8-sig")
    if path.name=="Gpu.cs":
        for tex in ('matte','skyline','fuji','atmos','horizon','banks','scuds'):
            s=s.replace('textures["'+tex+'"]','textures["dog"]')
    if path.name=="Scene.cs":
        key="IP view=textures[id];"
        assert key in s
        s=s.replace(key,'''if (layer==9 || id=="bflyshade")return;
        if(layer==12){
            insects[bugs++]=new Bug{x=x,y=y,r=.71*Math.Abs(width),name=id};
            if(x<2048-Math.Abs(width)||x>3968+Math.Abs(width)||y<2432-Math.Abs(height)||y>3840+Math.Abs(height))return;
        }
        '''+key)
        s=s.replace("p[20]=headTurn;", "p[20]=layer==12?(inspectFront?1f:0f):headTurn;")
    p=out/path.name;p.write_text(s,encoding="utf-8"); files.append(str(p))
hlsl=(src/"Scene.hlsl").read_text(encoding="utf-8-sig")
assert hlsl.count("float4 Pixel(")==1
hlsl=hlsl.replace("float4 Pixel(","float4 BasePixel(")+"""
// Draw the puppy first, using its original premultiplied alpha blending.
// Fore- and background butterflies use independent channels with additive alpha masks.
float4 Pixel(Interpolated i):SV_Target {
    float a=BasePixel(i).a;
    if(frame.z==12)return pose.x>0.5?float4(0,a,0,0):float4(a,0,0,0);
    return float4(0,0,a,a);
}
"""
h=out/'Scene.hlsl';h.write_text(hlsl,encoding="utf-8")
csc=Path(os.environ["WINDIR"])/"Microsoft.NET/Framework64/v4.0.30319/csc.exe"
exe=out/"MaskCheck.exe"
args=[str(csc),"/nologo","/unsafe","/optimize+","/platform:x64","/codepage:65001","/main:Renderer","/out:"+str(exe),"/resource:"+str(h)+",Scene.hlsl","/r:System.Drawing.dll","/r:System.Windows.Forms.dll","/r:System.Core.dll",str(qa/"MaskCheck.cs")]+files
for a in sorted((root/"assets").glob("*.png")):
    if a.name.startswith(('dog','bfly','ear','schnauzer','tutu')):args.append('/resource:'+str(a)+','+a.name)
for f in ['Scene.cs','Scene.hlsl','Butterflies.cs','Schnauzer.cs','Stand.cs']:
    print(f,hashlib.sha256((src/f).read_bytes()).hexdigest(),flush=True)
subprocess.run(args,check=True)
sys.exit(subprocess.run([str(exe)]+sys.argv[2:],cwd=out).returncode)
