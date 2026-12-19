"""Run production shaders on the local Windows Chromium ANGLE/GLES2 implementation."""
import ctypes as C
import os
import re
from pathlib import Path
import numpy as np
from PIL import Image
import json

here=Path(__file__).resolve().parent
drv=Path(r"C:\Program Files (x86)\Microsoft\Edge\Application\131.0.2903.86")
dlls=os.add_dll_directory(str(drv));egl=C.WinDLL(str(drv/"libEGL.dll"));gl=C.WinDLL(str(drv/"libGLESv2.dll"))
P,I,U,F=C.c_void_p,C.c_int,C.c_uint,C.c_float
def fn(lib,name,ret,args):
 f=getattr(lib,name);f.restype=ret;f.argtypes=args;return f
def ptrargs(*vals): return (I*len(vals))(*vals)
def req(ok,msg):
 if not ok: raise RuntimeError(f"{msg}; EGL error {egl.eglGetError():x}")
display=fn(egl,"eglGetDisplay",P,[P])(None)
major,minor=I(),I()
req(fn(egl,"eglInitialize",U,[P,P,P])(display,C.byref(major),C.byref(minor)),"eglInitialize")
config,n=P(),I()
req(fn(egl,"eglChooseConfig",U,[P,P,P,I,P])(display,ptrargs(0x3033,1,0x3040,4,0x3024,8,0x3023,8,0x3022,8,0x3021,8,0x3038),C.byref(config),1,C.byref(n)) and n.value,"rgba config")
w,h=3072,478
surface=fn(egl,"eglCreatePbufferSurface",P,[P,P,P])(display,config,ptrargs(0x3057,w,0x3056,h,0x3038))
req(surface,"eglCreatePbufferSurface")
context=fn(egl,"eglCreateContext",P,[P,P,P,P])(display,config,None,ptrargs(0x3098,2,0x3038))
req(context,"eglCreateContext")
req(fn(egl,"eglMakeCurrent",U,[P,P,P,P])(display,surface,surface,context),"eglMakeCurrent")
get_string=fn(gl,"glGetString",C.c_char_p,[U])
print(get_string(0x1F01),get_string(0x1F02),flush=True)
src=(here.parent.parent/"water.js").read_text()
shaders=[re.search("const "+t+r" = \x60(.*?)\x60;",src,re.S).group(1).encode() for t in ["vertex","fragment"]]
program=fn(gl,"glCreateProgram",U,[])()
for stage,code in zip([0x8B31,0x8B30],shaders):
 shader=fn(gl,"glCreateShader",U,[U])(stage)
 text=(C.c_char_p*1)(code)
 fn(gl,"glShaderSource",None,[U,I,P,P])(shader,1,text,None)
 fn(gl,"glCompileShader",None,[U])(shader)
 out=I();fn(gl,"glGetShaderiv",None,[U,U,P])(shader,0x8B81,C.byref(out))
 if not out.value:
  log=C.create_string_buffer(10000);fn(gl,"glGetShaderInfoLog",None,[U,I,P,P])(shader,10000,None,log);raise RuntimeError(log.value)
 fn(gl,"glAttachShader",None,[U,U])(program,shader)
fn(gl,"glLinkProgram",None,[U])(program)
out=I();fn(gl,"glGetProgramiv",None,[U,U,P])(program,0x8B82,C.byref(out));req(out.value,"link")
fn(gl,"glUseProgram",None,[U])(program)
fn(gl,"glViewport",None,[I,I,I,I])(0,0,w,h)
fn(gl,"glDisable",None,[U])(0x0BE2)
loc=fn(gl,"glGetAttribLocation",I,[U,C.c_char_p])(program,b"pos")
verts=np.array([-1,-1,1,-1,-1,1,1,1],np.float32)
fn(gl,"glVertexAttribPointer",None,[U,I,U,U,I,P])(loc,2,0x1406,0,0,verts.ctypes.data)
fn(gl,"glEnableVertexAttribArray",None,[U])(loc)
site=here.parents[2]
base=Image.open(site/"native.png").convert("RGB").resize((3072,864),Image.Resampling.LANCZOS)
art=np.array(base.crop((0,386,3072,864)).convert("RGBA"))
mask=np.array(Image.open(here.parent/"shore.png").convert("RGBA"))
ids=(U*2)();fn(gl,"glGenTextures",None,[I,P])(2,ids)
uniform=fn(gl,"glGetUniformLocation",I,[U,C.c_char_p])
for k,(name,im) in enumerate([(b"painting",art),(b"shore",mask)]):
 fn(gl,"glActiveTexture",None,[U])(0x84C0+k);fn(gl,"glBindTexture",None,[U,U])(0x0DE1,ids[k])
 for pname,val in [(0x2802,0x812F),(0x2803,0x812F),(0x2801,0x2601),(0x2800,0x2601)]:
  fn(gl,"glTexParameteri",None,[U,U,I])(0x0DE1,pname,val)
 fn(gl,"glTexImage2D",None,[U,I,I,I,I,I,U,U,P])(0x0DE1,0,0x1908,w,h,0,0x1908,0x1401,im.ctypes.data)
 fn(gl,"glUniform1i",None,[I,I])(uniform(program,name),k)
stats={}
for sec in [0,4.25,9,16,23,31.988,32]:
 fn(gl,"glUniform1f",None,[I,F])(uniform(program,b"phase"),float(2*np.pi*sec/32))
 fn(gl,"glDrawArrays",None,[U,I,I])(0x0005,0,4)
 buf=np.zeros((h,w,4),np.uint8)
 fn(gl,"glReadPixels",None,[I,I,I,I,U,U,P])(0,0,w,h,0x1908,0x1401,buf.ctypes.data)
 pix=buf[::-1]
 # Simulate the premultiplied source-over operation to examine the full painted scene.
 result=np.clip(pix[:,:,:3]+art[:,:,:3].astype(float)*(1-pix[:,:,3,None]/255),0,255)
 diff=np.max(abs(result-art[:,:,:3]),axis=2)
 water=mask[:,:,3]>=220; land=mask[:,:,3]==0
 stats[str(sec)]={"mean":round(float(diff[water].mean()),3),"p95":float(np.percentile(diff[water],95)),
                  "moving_ratio":round(float((diff[water]>=3).mean()),3),"land_max":float(diff[land].max())}
 if sec==9:
  Image.fromarray(np.uint8(result+.5)).resize((1536,239)).save(here/"gpu-water-frame.jpg",quality=94)
print(json.dumps(stats),flush=True)
assert stats["9"]["land_max"]<.1 and .8<stats["9"]["mean"]<32 and stats["0"]["mean"]<.3
(here/"angle-report.json").write_text(json.dumps(stats,indent=2))
