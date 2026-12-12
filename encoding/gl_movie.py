"""Render loopable desktop scenes on Windows GPU, then feed NV12 to FFmpeg."""
import argparse
import ctypes as C
from ctypes import wintypes as W
import math
import os
from pathlib import Path
import subprocess
import time

from PIL import Image, ImageOps

ptr = C.c_void_p
I, U, F, S = C.c_int32, C.c_uint32, C.c_float, C.c_char_p


def bind(lib, name, result, argtypes):
    fn = getattr(lib, name)
    fn.argtypes, fn.restype = argtypes, result
    return fn


def create_gl():
    user, gdi, gl = (C.WinDLL(n) for n in ("user32", "gdi32", "opengl32"))
    window = bind(user, "CreateWindowExW", ptr, [U, W.LPCWSTR, W.LPCWSTR, U, I, I, I, I, ptr, ptr, ptr, ptr])
    handle = window(0, "STATIC", "Offscreen movie render", 0x80000000, 0, 0, 1, 1, None, None, None, None)
    dc = bind(user, "GetDC", ptr, [ptr])(handle)
    pfd = C.create_string_buffer(40)
    import struct
    struct.pack_into("<HHIBB", pfd, 0, 40, 1, 0x24, 0, 32)
    fmt = bind(gdi, "ChoosePixelFormat", I, [ptr, ptr])(dc, pfd)
    okay = bind(gdi, "SetPixelFormat", I, [ptr, I, ptr])(dc, fmt, pfd)
    ctx = bind(gl, "wglCreateContext", ptr, [ptr])(dc)
    current = bind(gl, "wglMakeCurrent", I, [ptr, ptr])(dc, ctx)
    if not all([handle, dc, fmt, okay, ctx, current]):
        raise RuntimeError("WGL context setup failed")
    getproc = bind(gl, "wglGetProcAddress", ptr, [S])
    def fn(name, result, *args):
        address = getproc(name.encode())
        if address and address > 3 and address != ptr(-1).value:
            return C.WINFUNCTYPE(result, *args)(address)
        return bind(gl, name, result, args)
    return fn


VERTEX = b"""#version 330 compatibility
out vec2 uv;
void main() {
    vec2 p=vec2(float((gl_VertexID << 1) & 2),float(gl_VertexID & 2));
    uv=p; gl_Position=vec4(2.*p-1.,0,1);
}"""

HEADER = """#version 330 compatibility
uniform sampler2D image;
uniform sampler2D waterMask;
uniform sampler2D skyMask;
uniform vec2 screen;
uniform float phase;
in vec2 uv;
out vec4 color;
"""
DEFAULT_SCENE = """
vec3 scene(vec2 p, float a) {
    vec2 center=vec2(0.68,0.52);
    float k=exp(-dot((p-center)*vec2(3.,2.),(p-center)*vec2(3.,2.)));
    vec2 delta=k*vec2(.0012*sin(a+3.*p.y), .0025*cos(a+2.*p.x));
    vec3 c=texture(image,clamp(p+delta,.00001,.99999)).rgb;
    return c*(1.+.026*k*sin(a+4.*p.x));
}
"""
PACK = b"""#version 330 compatibility
uniform sampler2D image;
uniform vec2 screen;
out vec4 color;
const vec3 yWeights=vec3(.2126,.7152,.0722);
float yAt(ivec2 p){return (16.+219.*dot(texelFetch(image,p,0).rgb,yWeights))/255.;}
vec2 chroma(vec2 p){
    vec3 rgb=texture(image,p/screen).rgb;
    float y=dot(rgb,yWeights);
    return (128.+224.*vec2((rgb.b-y)/1.8556,(rgb.r-y)/1.5748))/255.;
}
void main(){
    ivec2 d=ivec2(gl_FragCoord.xy);
    int h=int(screen.y);
    int x=4*d.x;
    if(d.y<h){
        ivec2 p=ivec2(x,d.y);
        color=vec4(yAt(p),yAt(p+ivec2(1,0)),yAt(p+ivec2(2,0)),yAt(p+ivec2(3,0)));
    }else{
        float y=2.*float(d.y-h)+1.;
        color=vec4(chroma(vec2(float(x)+1.,y)),chroma(vec2(float(x)+3.,y)));
    }
}"""


class Surface:
    def __init__(self, size, source, shader, mask=None, sky_mask=None):
        self.w, self.h = size
        gl = create_gl()
        self.gl = gl
        renderer = gl("glGetString", S, U)(0x1f01)
        print("Renderer:", renderer.decode(), flush=True)
        create = gl("glCreateShader", U, U)
        source_fn = gl("glShaderSource", None, U, I, C.POINTER(S), C.POINTER(I))
        compile_fn = gl("glCompileShader", None, U)
        shader_iv = gl("glGetShaderiv", None, U, U, C.POINTER(I))
        log = gl("glGetShaderInfoLog", None, U, I, ptr, ptr)
        def compile_stage(kind, code):
            obj = create(kind)
            source_fn(obj, 1, C.byref(S(code)), None)
            compile_fn(obj)
            ok = I()
            shader_iv(obj, 0x8b81, C.byref(ok))
            if not ok.value:
                error = C.create_string_buffer(16384)
                log(obj, len(error), None, error)
                raise RuntimeError(error.value.decode())
            return obj
        vertex = compile_stage(0x8b31, VERTEX)
        def program(fragment):
            p = gl("glCreateProgram", U)()
            attach = gl("glAttachShader", None, U, U)
            attach(p, vertex)
            attach(p, compile_stage(0x8b30, fragment))
            gl("glLinkProgram", None, U)(p)
            ok = I()
            gl("glGetProgramiv", None, U, U, C.POINTER(I))(p, 0x8b82, C.byref(ok))
            if not ok.value:
                error = C.create_string_buffer(16384)
                gl("glGetProgramInfoLog", None, U, I, ptr, ptr)(p, len(error), None, error)
                raise RuntimeError(error.value.decode())
            return p
        self.scene = program((HEADER+shader+"\nvoid main(){color=vec4(scene(uv,phase),1.);}\n").encode())
        self.pack = program(PACK)
        self.use = gl("glUseProgram", None, U)
        loc = gl("glGetUniformLocation", I, U, S)
        self.setphase = gl("glUniform1f", None, I, F)
        self.locphase = loc(self.scene, b"phase")
        for prog in (self.scene,self.pack):
            self.use(prog)
            gl("glUniform1i", None, I, I)(loc(prog,b"image"),0)
            gl("glUniform2f", None, I, F, F)(loc(prog,b"screen"),self.w,self.h)
        self.use(self.scene)
        gl("glUniform1i", None, I, I)(loc(self.scene,b"waterMask"),1)
        gl("glUniform1i", None, I, I)(loc(self.scene,b"skyMask"),2)
        self.bindtex = gl("glBindTexture", None, U, U)
        def texture(w,h,data):
            name = U()
            gl("glGenTextures", None, I, C.POINTER(U))(1,C.byref(name))
            self.bindtex(0x0de1,name)
            for key,val in ((0x2800,0x2601),(0x2801,0x2601),(0x2802,0x812f),(0x2803,0x812f)):
                gl("glTexParameteri", None, U, U, I)(0x0de1,key,val)
            gl("glTexImage2D", None, U, I, I, I, I, I, U, U, ptr)(0x0de1,0,0x8058,w,h,0,0x1908,0x1401,data)
            return name
        self.base = texture(*source.size,source.tobytes())
        self.frame = texture(self.w,self.h,None)
        packed = texture(self.w//4,self.h*3//2,None)
        active = gl("glActiveTexture", None, U)
        active(0x84c1)
        if mask is None:
            mask = Image.new("RGBA", (1,1), "white")
        self.mask = texture(*mask.size,mask.convert("RGBA").tobytes())
        active(0x84c2)
        if sky_mask is None:
            sky_mask = Image.new("RGBA", (1,1), "white")
        self.sky_mask = texture(*sky_mask.size,sky_mask.convert("RGBA").tobytes())
        active(0x84c0)
        self.bindfb = gl("glBindFramebuffer", None, U, U)
        def framebuffer(tex):
            name=U()
            gl("glGenFramebuffers", None, I, C.POINTER(U))(1,C.byref(name))
            self.bindfb(0x8d40,name)
            gl("glFramebufferTexture2D", None, U,U,U,U,I)(0x8d40,0x8ce0,0x0de1,tex,0)
            if gl("glCheckFramebufferStatus", U,U)(0x8d40)!=0x8cd5:
                raise RuntimeError("Framebuffer incomplete")
            return name
        self.color_fbo, self.pack_fbo = framebuffer(self.frame), framebuffer(packed)
        gl("glDisable",None,U)(0x0bd0)
        self.viewport=gl("glViewport",None,I,I,I,I)
        self.draw=gl("glDrawArrays",None,U,I,I)
        self.read=gl("glReadPixels",None,I,I,I,I,U,U,ptr)
        self.data=C.create_string_buffer(self.w*self.h*3//2)
        self.view=memoryview(self.data).cast("B")

    def render(self, phase):
        self.bindfb(0x8d40,self.color_fbo)
        self.viewport(0,0,self.w,self.h)
        self.use(self.scene)
        self.setphase(self.locphase,phase)
        self.bindtex(0x0de1,self.base)
        self.draw(4,0,3)
        self.bindfb(0x8d40,self.pack_fbo)
        self.viewport(0,0,self.w//4,self.h*3//2)
        self.use(self.pack)
        self.bindtex(0x0de1,self.frame)
        self.draw(4,0,3)
        self.read(0,0,self.w//4,self.h*3//2,0x1908,0x1401,self.data)
        return self.view


def main():
    ap=argparse.ArgumentParser()
    ap.add_argument("source")
    ap.add_argument("output")
    ap.add_argument("--shader", help="GLSL vec3 scene(vec2 uv, float phase); y=0 at top")
    ap.add_argument("--mask", help="Optional grayscale water movement mask matched to frame")
    ap.add_argument("--sky-mask", help="Grayscale matte protecting structures, land and the planet")
    ap.add_argument("--size",default="7680x2160")
    ap.add_argument("--fps",type=int,default=30)
    ap.add_argument("--seconds",type=float,default=24.)
    ap.add_argument("--frames",type=int, help="Short partial render")
    ap.add_argument("--quality",type=int,default=19)
    ap.add_argument("--encoder",choices=["hevc_nvenc","h264_nvenc"],default="hevc_nvenc")
    ap.add_argument("--ffmpeg",default=r"ffmpeg.exe")
    args=ap.parse_args()
    w,h=(int(v) for v in args.size.split("x"))
    if w%4 or h%2:
        ap.error("width must be divisible by 4 and height by 2")
    shader=Path(args.shader).read_text(encoding="utf-8-sig") if args.shader else DEFAULT_SCENE
    base=Image.open(args.source).convert("RGBA")
    base=ImageOps.fit(base,(w,h),method=Image.Resampling.LANCZOS)
    mask=Image.open(args.mask).convert("L") if args.mask else None
    sky_mask=Image.open(args.sky_mask).convert("L") if args.sky_mask else None
    surface=Surface((w,h),base,shader,mask,sky_mask)
    count=int(round(args.seconds*args.fps))
    command=[args.ffmpeg,"-y","-hide_banner","-loglevel","warning","-f","rawvideo","-pix_fmt","nv12","-video_size",args.size,"-framerate",str(args.fps),"-i","pipe:0","-an","-c:v",args.encoder,"-preset","p5","-tune","hq","-rc","vbr","-cq",str(args.quality),"-b:v","0","-g",str(args.fps*2),"-colorspace","bt709","-color_primaries","bt709","-color_trc","bt709","-color_range","tv"]
    if args.encoder=="hevc_nvenc":
        command+=["-tag:v","hvc1"]
    command+=["-movflags","+faststart",args.output]
    start=time.perf_counter()
    proc=subprocess.Popen(command,stdin=subprocess.PIPE,bufsize=1024*1024)
    try:
        limit=min(args.frames or count,count)
        for i in range(limit):
            proc.stdin.write(surface.render(2*math.pi*i/count))
            if i%60==0 or i+1==limit:
                print(f"{i+1}/{limit} frames, {time.perf_counter()-start:.1f}s elapsed",flush=True)
        proc.stdin.close()
        if proc.wait():
            raise RuntimeError("FFmpeg encoding failed")
    finally:
        if proc.poll() is None:
            proc.kill()
            proc.wait()


if __name__ == "__main__":
    main()
