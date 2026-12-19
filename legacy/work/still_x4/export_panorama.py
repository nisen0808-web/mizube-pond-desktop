"""Write one baseline, RGB 4:4:4 JPEG using bounded strips and standard restart markers.

Pillow supplies identical quantization/Huffman tables to every strip. JPEG restart
intervals reset the DC predictors at these exact MCU boundaries, so the joined
file decodes as one scan with no boundary pixels added or removed.
"""
from argparse import ArgumentParser
from ctypes import (CDLL, POINTER, addressof, byref, c_int, c_size_t, c_uint, c_ulong,
                    c_void_p, cast, create_string_buffer)
from hashlib import blake2b
from io import BytesIO
from pathlib import Path
import json
import logging
import os
import struct
import subprocess
import sys
import time

import numpy as np
from PIL import Image, ImageCms, JpegImagePlugin


ROOT = Path(__file__).resolve().parent
SOURCE = ROOT.parent.parent / "outputs" / "Mizube_Daylight_Fine_15360x4320.png"
NATIVE = (15360, 4320)
SCALE = 4
QUALITY = 94
Image.MAX_IMAGE_PIXELS = None


def split_header(data):
    if data[:2] != b"\xff\xd8" or data[-2:] != b"\xff\xd9":
        raise ValueError("Invalid JPEG boundaries")
    j = 2
    segments = []
    while True:
        if data[j] != 255:
            raise ValueError("Invalid JPEG marker")
        kind = data[j+1]
        end = j+2+int.from_bytes(data[j+2:j+4],"big")
        if end > len(data):
            raise ValueError("Truncated JPEG segment")
        segments.append((kind, data[j:end]))
        if kind==218:
            return segments, memoryview(data)[end:-2]
        j=end


def global_strip(image, width, y0, y1, output_height=None):
    height = output_height if output_height is not None else image.height*SCALE
    return image.resize((width, y1-y0), Image.Resampling.LANCZOS,
                        box=(0, y0*image.height/height, image.width, y1*image.height/height))


def stream_encode(image, output, icc, quality=QUALITY, target_size=None):
    width,height=target_size or (image.width*SCALE,image.height*SCALE)
    if max(width,height)>65500:
        raise ValueError("JPEG dimension exceeds libjpeg limits")
    if width%8:
        raise ValueError("Source horizontal span must produce complete MCUs")
    mcu_across=width//8
    strip_size=8*min(8,65535//mcu_across)
    restart_interval=mcu_across*(strip_size//8)
    coding=None
    total=(height+strip_size-1)//strip_size
    with output.open("wb") as dest:
        for i,y in enumerate(range(0,height,strip_size)):
            with global_strip(image, width,y,min(height,y+strip_size),height) as stripe, BytesIO() as buffer:
                stripe.save(buffer,format="JPEG",subsampling=0,quality=quality,optimize=False,
                            progressive=False,icc_profile=icc if i==0 else None)
                encoded=buffer.getvalue()
            header, entropy=split_header(encoded)
            tables=[segment for code,segment in header if code in (196,219,218)]
            if i==0:
                coding=tables
                dest.write(b"\xff\xd8")
                for marker,segment in header:
                    if marker==192:
                        if segment[9:] != bytes.fromhex("03011100021101031101"):
                            raise ValueError("Unexpected baseline JPEG component/sampling factors")
                        segment=segment[:5]+struct.pack(">HH",height,width)+segment[9:]
                    if marker==218:
                        dest.write(b"\xff\xdd"+struct.pack(">HH",4,restart_interval))
                    dest.write(segment)
            else:
                if tables!=coding:
                    raise ValueError("JPEG strip coding parameters changed")
                dest.write(bytes([255,208+((i-1)%8)]))
            dest.write(entropy)
            if i and i%32==0:
                logging.info("Encoded %s/%s scanline bands",i,total)
        dest.write(b"\xff\xd9")
    return {"width":width,"height":height,"quality":quality,"subsampling":"4:4:4",
            "restart_interval_mcus":restart_interval,"bands":total,"strip_height":strip_size,
            "bytes":output.stat().st_size}


def decoder():
    # The bundled libjpeg-turbo 8 ABI has a 624-byte win64 decompression struct.
    native=Path(sys.executable).parent.parent/"Lib/site-packages/torchvision/jpeg8.dll"
    library=CDLL(str(native))
    proto={
        "jpeg_std_error":(c_void_p,[c_void_p]),
        "jpeg_CreateDecompress":(None,[c_void_p,c_int,c_size_t]),
        "jpeg_mem_src":(None,[c_void_p,c_void_p,c_ulong]),
        "jpeg_read_header":(c_int,[c_void_p,c_int]),
        "jpeg_start_decompress":(c_int,[c_void_p]),
        "jpeg_read_scanlines":(c_uint,[c_void_p,POINTER(c_void_p),c_uint]),
        "jpeg_finish_decompress":(c_int,[c_void_p]),
        "jpeg_destroy_decompress":(None,[c_void_p]),
    }
    for symbol,(res,args) in proto.items():
        func=getattr(library,symbol)
        func.restype=res
        func.argtypes=args
    return library


def decode_all(path,expected=None):
    with Image.open(path) as header:
        width,height=header.size
        if expected is not None and (width,height)!=expected:
            raise ValueError(f"JPEG has dimensions {header.size}, expected {expected}")
        if (header.format!="JPEG" or header.mode!="RGB" or header.info.get("progressive",False)
                or JpegImagePlugin.get_sampling(header)!=0 or not header.info.get("icc_profile")):
            raise ValueError("Expected sRGB baseline 4:4:4 JPEG")
        icc=ImageCms.ImageCmsProfile(BytesIO(header.info["icc_profile"]))
        profile=ImageCms.getProfileName(icc).strip()
    if path.stat().st_size >= 2**32:
        raise ValueError("Compressed file exceeds libjpeg 8 memory source limit")
    mapped=np.memmap(str(path),dtype=np.uint8,mode="r")
    lib=decoder()
    err=create_string_buffer(1024)
    ctx=create_string_buffer(624)
    cast(ctx,POINTER(c_void_p))[0]=lib.jpeg_std_error(byref(err))
    lib.jpeg_CreateDecompress(byref(ctx),80,624)
    lib.jpeg_mem_src(byref(ctx),mapped.ctypes.data,len(mapped))
    if lib.jpeg_read_header(byref(ctx),1)!=1 or not lib.jpeg_start_decompress(byref(ctx)):
        raise OSError("Full decoder failed to start")
    row_bytes=width*3
    chunk=64
    block=np.empty((chunk,row_bytes),dtype=np.uint8)
    ptrs=(c_void_p*chunk)(*[block[i].ctypes.data for i in range(chunk)])
    rows=0
    digest=blake2b(digest_size=16)
    last=None
    while rows<height:
        n=lib.jpeg_read_scanlines(byref(ctx),ptrs,min(chunk,height-rows))
        if n==0:
            raise OSError(f"Unexpected EOF at row {rows}")
        # Sample every decoded scanline directly, including the final one.
        digest.update(block[:n,::983].tobytes())
        last=bytes(block[n-1,-12:])
        rows+=n
    if not lib.jpeg_finish_decompress(byref(ctx)):
        raise OSError("Error finishing the final scan")
    lib.jpeg_destroy_decompress(byref(ctx))
    return {"width":width,"height":height,"actual_rows_decoded":rows,"last_rgb_bytes":last.hex(),
            "all_rows_sample_hash":digest.hexdigest(),"icc_profile":profile}


def checked_decode(path,expected):
    # Libjpeg's severe-error callback exits its process. Isolate it and reject all decoder warnings.
    check=subprocess.run([sys.executable,__file__,"--decode",str(path),
                          "--expected",str(expected[0]),str(expected[1])],
                         capture_output=True,text=True,check=False)
    if check.returncode!=0 or check.stderr.strip():
        raise OSError(f"JPEG failed full validation ({check.returncode}): {check.stderr or check.stdout}")
    return json.loads(check.stdout)


def get_icc(image):
    return image.info.get("icc_profile") or ImageCms.ImageCmsProfile(ImageCms.createProfile("sRGB")).tobytes()


def resolve_file(name):
    for candidate in (ROOT/name, ROOT.parent.parent/name):
        path=candidate.resolve()
        if ROOT in path.parents and path.is_file():
            return path
    raise FileNotFoundError(f"Patch file not found in the working folder: {name}")


def apply_edits(image):
    count=0
    for manifest in ("rail.json","animals.json","turtle.json"):
        items=json.loads((ROOT/manifest).read_text(encoding="utf-8-sig"))
        if not isinstance(items,list) or not items:
            raise ValueError(f"Expected at least one patch in {manifest}")
        for entry in items:
            x,y,u,v=entry["box"]
            if not all(isinstance(z,int) for z in (x,y,u,v)) or not (0<=x<u<=image.width and 0<=y<v<=image.height):
                raise ValueError(f"Invalid patch bounds in {manifest}")
            size=(u-x,v-y)
            with Image.open(resolve_file(entry["image"])) as inp, Image.open(resolve_file(entry["mask"])) as alpha:
                if inp.size!=alpha.size:
                    raise ValueError(f"Patch and mask dimensions disagree in {manifest}")
                art=inp.convert("RGB")
                mask=alpha.convert("L")
                if art.size!=size:
                    art=art.resize(size,Image.Resampling.LANCZOS)
                    mask=mask.resize(size,Image.Resampling.LANCZOS)
                if not mask.getbbox():
                    raise ValueError(f"Patch has no visible pixels in {manifest}")
                image.paste(art,(x,y),mask)
                count+=1
    return count


def preflight(source):
    scratch=ROOT/"preflight"
    scratch.mkdir(exist_ok=True)
    with Image.open(source) as img:
        if img.size!=NATIVE:
            raise ValueError("Unexpected source dimensions")
        icc=get_icc(img)
        band=img.crop((0,1190,img.width,1254)).convert("RGB")
        tall=img.crop((6200,0,6328,img.height)).convert("RGB")
        exact=img.crop((2420,1220,2676,1316)).convert("RGB")
    partial=scratch/"full-width-test.jpg"
    report=stream_encode(band,partial,icc)
    report["decode"]=checked_decode(partial,(61440,256))
    full_height=scratch/"full-height-test.jpg"
    stream_encode(tall,full_height,icc)
    report["restart_wrap_and_full_height"]=checked_decode(full_height,(512,17280))
    tiny=scratch/"seam-test.jpg"
    stream_encode(exact,tiny,icc)
    expected=exact.resize((exact.width*SCALE,exact.height*SCALE),Image.Resampling.LANCZOS)
    with BytesIO() as stream:
        expected.save(stream,"JPEG",subsampling=0,quality=QUALITY,optimize=False,progressive=False)
        stream.seek(0)
        direct=np.array(Image.open(stream))
    actual=np.array(Image.open(tiny))
    if not np.array_equal(actual,direct):
        raise ValueError(f"Strip/full JPEG decoding differ, max component delta={np.abs(actual.astype(int)-direct).max()}")
    report["full_reference_rgb_equal"]=True
    report["reference_pixels"]=actual.shape[0]*actual.shape[1]
    (scratch/"report.json").write_text(json.dumps(report,indent=2))
    print(json.dumps(report,indent=2),flush=True)


def main():
    p=ArgumentParser(description=__doc__)
    p.add_argument("--source",type=Path,default=SOURCE)
    modes=p.add_mutually_exclusive_group(required=True)
    modes.add_argument("--preflight",action="store_true")
    modes.add_argument("--decode",type=Path)
    modes.add_argument("--export",type=Path)
    p.add_argument("--expected",nargs=2,type=int)
    a=p.parse_args()
    if a.decode:
        print(json.dumps(decode_all(a.decode,tuple(a.expected) if a.expected else None)))
        return
    if a.preflight:
        preflight(a.source)
        return
    out=a.export.resolve()
    if out.exists():
        raise FileExistsError(f"Choose a new output path to preserve the existing file: {out}")
    logging.basicConfig(format="%(message)s",level=logging.INFO)
    started=time.monotonic()
    tmp=out.with_name(out.stem+".pending.jpg")
    with Image.open(a.source) as img:
        if img.size!=NATIVE or img.mode!="RGB":
            raise ValueError("Expected 15360x4320 RGB source")
        icc=get_icc(img)
        img.load()
        patches=apply_edits(img)
        report=stream_encode(img,tmp,icc)
    report["patches"]=patches
    report["decode"]=checked_decode(tmp,(61440,17280))
    report["seconds"]=round(time.monotonic()-started,1)
    if tmp.stat().st_size>=400_000_000:
        raise OSError("Compressed image is over 400 MB")
    os.replace(tmp,out)
    (ROOT/"export-verification.json").write_text(json.dumps(report,indent=2))
    print(json.dumps(report,indent=2),flush=True)


if __name__=="__main__":
    main()
