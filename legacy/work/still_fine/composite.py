"""Register native repaint panels to their base and join their overlapping brushwork."""
from pathlib import Path
import argparse
import json
import time

import cv2
import numpy as np


ROOT = Path(__file__).resolve().parent
cv2.setNumThreads(4)
cv2.setRNGSeed(967)


def read(path, flags=cv2.IMREAD_COLOR):
    im = cv2.imread(str(path), flags)
    if im is None:
        raise OSError(f"Cannot open {path}")
    return im


def write(path, image):
    path.parent.mkdir(exist_ok=True, parents=True)
    if not cv2.imwrite(str(path), image, [cv2.IMWRITE_PNG_COMPRESSION, 2]):
        raise OSError(f"Cannot write {path}")


def as_u8(a):
    return np.clip(np.rint(a), 0, 255).astype(np.uint8)


def blur(a, sigma):
    return cv2.GaussianBlur(a, (0, 0), sigma, borderType=cv2.BORDER_REPLICATE)


def resize(a, shape):
    h, w = shape[:2]
    return cv2.resize(a, (w, h), interpolation=cv2.INTER_AREA if a.shape[1] > w else cv2.INTER_LINEAR)


def gray(a):
    return cv2.cvtColor(a, cv2.COLOR_BGR2GRAY)


def smoothstep(x):
    x = np.clip(x, 0, 1)
    return x * x * (3.0 - 2.0 * x)


def affine_sample(a, mat):
    return cv2.warpAffine(a, mat, (a.shape[1], a.shape[0]), flags=cv2.INTER_LINEAR | cv2.WARP_INVERSE_MAP,
                          borderMode=cv2.BORDER_REFLECT_101)


def grade(a, b, validity=None):
    """Robust objective emphasizing low/medium-frequency edges and local contrast."""
    scores = []
    for sigma in (2.0, 8.0):
        x = blur(a.astype(np.float32), sigma)
        y = blur(b.astype(np.float32), sigma)
        x -= blur(x, 18)
        y -= blur(y, 18)
        if validity is not None:
            sel = validity > 0.55
            x = x[sel]
            y = y[sel]
        prod = max(1.0, float(np.linalg.norm(x)) * float(np.linalg.norm(y)))
        scores.append(float(np.sum(x * y)) / prod)
    return float(np.mean(scores))


def plausible(mat, w, h):
    if mat is None or not np.all(np.isfinite(mat)):
        return False
    scales = np.linalg.svd(mat[:, :2], compute_uv=False)
    centre = np.array([w / 2, h / 2])
    drift = mat[:, :2] @ centre + mat[:, 2] - centre
    return (scales.min() > 0.63 and scales.max() < 1.50 and np.linalg.det(mat[:, :2]) > 0 and
            abs(drift[0]) < w * 0.29 and abs(drift[1]) < h * 0.29 and
            abs(mat[0, 1]) < .29 and abs(mat[1, 0]) < .29)


def find_affine(a, b):
    h, w = a.shape
    one = np.ones_like(a, np.float32)
    identity = np.eye(2, 3, dtype=np.float32)
    candidates = [("identity", identity)]
    sfe = cv2.SIFT_create(nfeatures=5000, contrastThreshold=.016)
    ka, da = sfe.detectAndCompute(a, None)
    kb, db = sfe.detectAndCompute(b, None)
    n_inliers = 0
    if da is not None and db is not None and min(len(da), len(db)) >= 2:
        pairs = cv2.BFMatcher().knnMatch(da, db, k=2)
        pairs = [m for (m, n) in pairs if m.distance < .83 * n.distance]
        if len(pairs) >= 6:
            pa = np.float32([ka[m.queryIdx].pt for m in pairs])
            pb = np.float32([kb[m.trainIdx].pt for m in pairs])
            bounded = np.all(np.abs((pa - pb) / np.array([w, h])) < .34, axis=1)
            pa, pb = pa[bounded], pb[bounded]
            if len(pa) >= 6:
                for estimator in (cv2.estimateAffinePartial2D, cv2.estimateAffine2D):
                    m, inl = estimator(pa, pb, method=cv2.RANSAC, ransacReprojThreshold=4.0,
                                       maxIters=3500, confidence=.995)
                    if plausible(m, w, h) and int(inl.sum()) >= 6:
                        n_inliers = max(n_inliers, int(inl.sum()))
                        candidates.append(("features", np.float32(m)))
    def score(m):
        valid = cv2.warpAffine(one, m, (w,h), flags=cv2.INTER_NEAREST | cv2.WARP_INVERSE_MAP)
        return grade(a, affine_sample(b, m), valid) - 0.14 * (1 - float(valid.mean()))
    scored = [(score(m), name, m) for name, m in candidates]
    initial = max(scored, key=lambda v:v[0])
    for name, seed in [(initial[1], initial[2])]:
        try:
            _, refined = cv2.findTransformECC(a, b, seed.copy(), cv2.MOTION_AFFINE,
                                             (cv2.TERM_CRITERIA_COUNT | cv2.TERM_CRITERIA_EPS, 55, .00004),
                                             None, 7)
            if plausible(refined, w, h):
                scored.append((score(refined), "ecc", refined))
        except cv2.error:
            pass
    value, method, best = max(scored, key=lambda v:v[0])
    return best, dict(affine=best.tolist(), affine_method=method, feature_inliers=n_inliers,
                      raw_score=round(scored[0][0],4), affine_score=round(value,4))


def dis_flow(a, b):
    h,w = a.shape
    yy, xx = np.mgrid[:h,:w].astype(np.float32)
    dis = cv2.DISOpticalFlow_create(cv2.DISOPTICAL_FLOW_PRESET_MEDIUM)
    dis.setFinestScale(1)
    dis.setPatchSize(14)
    dis.setPatchStride(5)
    flow = blur(dis.calc(a, b, None), 3.5)
    rev = blur(dis.calc(b, a, None), 3.5)
    rev = cv2.remap(rev, xx+flow[:,:,0], yy+flow[:,:,1], cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT_101)
    confidence = 1 - .7 * smoothstep((np.linalg.norm(flow + rev, axis=2) - 2) / 10)
    flow *= confidence[:,:,None]
    norm = np.linalg.norm(flow,axis=2)
    flow *= np.minimum(1.0, .085*min(h,w) / np.maximum(norm, .01))[:,:,None]
    # Where artwork differs, use the smoothest displacement field that improves registration.
    best = (grade(a,b), np.zeros_like(flow))
    for strength in (.55, 1.0):
        f = flow * strength
        moved = cv2.remap(b, xx+f[:,:,0], yy+f[:,:,1], cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT_101)
        result = grade(a,moved)
        if result > best[0] + .001:
            best = result, f
    return best


def low_frequency_color(canvas, guide):
    # Subsampling keeps the support of the colour adjustment broad enough to retain fine contrast.
    hw = max(2,canvas.shape[0]//8), max(2,canvas.shape[1]//8)
    ca, gu = resize(canvas,hw).astype(np.float32), resize(guide,hw).astype(np.float32)
    # Broad corrections keep the original scene's changing sunlight while unifying panel temperatures.
    adjustment = blur(gu-ca, 7) * .73
    correction = resize(np.clip(adjustment, -34, 34), canvas.shape)
    return as_u8(canvas + correction)


def preserve_powerlines(field):
    """Use a coherent low-order warp over the rigid pole and the three suspended wires."""
    h,w=field.shape[:2]
    yy,xx=np.mgrid[:h,:w].astype(np.float32)
    u,v=xx/w,yy/h
    line=.193 - .30 * np.maximum(u-.46,0)**2
    wire_area=(1-smoothstep((np.abs(v-line)-.044)/.077))*smoothstep((u-.35)/.065)
    # Fit sparse, broad medians to the vector field along the conductors.
    centers=np.linspace(.445,.986,15)
    samples=[]
    for x in centers:
        yc=.193-.30*max(x-.46,0)**2
        area=field[max(0,int((yc-.013)*h)):int((yc+.013)*h),
                   max(0,int((x-.012)*w)):min(w,int((x+.012)*w)+1)]
        samples.append(np.median(area.reshape(-1,2),axis=0))
    domain=np.clip(u,.36,1)
    wiring=np.stack([np.polyval(np.polyfit(centers,np.asarray(samples)[:,k],2),domain)
                     for k in (0,1)],axis=2).astype(np.float32)
    # A vertical support remains collinear from its crossarm down to the embankment.
    pole_area=(1-smoothstep((np.abs(u-.46)-.014)/.035))*(1-smoothstep((v-.75)/.10))
    levels=np.linspace(.17,.74,12)
    med=[np.median(field[int((z-.014)*h):int((z+.014)*h)+1,int(.451*w):int(.47*w)+1]
                   .reshape(-1,2),axis=0) for z in levels]
    pole=np.stack([np.polyval(np.polyfit(levels,np.asarray(med)[:,k],1),np.clip(v,.13,.79))
                   for k in (0,1)],axis=2).astype(np.float32)
    field=field*(1-pole_area[:,:,None])+pole*pole_area[:,:,None]
    return field*(1-wire_area[:,:,None])+wiring*wire_area[:,:,None]


def register(raw, base, tile_id=None):
    H,W = base.shape[:2]
    h,w = round(H * min(1, 950 / W)), min(W,950)
    ar = gray(resize(base,(h,w)))
    br = gray(resize(raw,(h,w)))
    m, info = find_affine(ar,br)
    affine = affine_sample(br,m)
    quality, field = dis_flow(ar,affine)
    if tile_id=="t03":
        field=preserve_powerlines(field)
    f = resize(field,(H,W))
    # Work with pixel centres throughout to prevent a half-pixel bias at tile edges.
    x = (np.arange(W,dtype=np.float32) + .5) * (w/W) - .5 + f[:,:,0]
    y = (np.arange(H,dtype=np.float32)[:,None] + .5) * (h/H) - .5 + f[:,:,1]
    raw_h, raw_w = raw.shape[:2]
    mx = ((m[0,0]*x + m[0,1]*y + m[0,2]) + .5) * (raw_w/w) - .5
    my = ((m[1,0]*x + m[1,1]*y + m[1,2]) + .5) * (raw_h/h) - .5
    canvas = cv2.remap(raw, mx, my, cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_REFLECT_101)
    # Allow the natural image boundary if its guide also terminates there. Only fade genuine uncovered area.
    dx = np.maximum.reduce([-mx, mx-(raw_w-1), np.zeros_like(mx)]) * (W/raw_w)
    dy = np.maximum.reduce([-my, my-(raw_h-1), np.zeros_like(my)]) * (H/raw_h)
    validity = 1 - smoothstep(np.maximum(dx,dy) / 24)
    canvas = low_frequency_color(canvas, base)
    nav = np.linalg.norm(field,axis=2)
    info.update(native=[raw_w,raw_h], dense_score=round(quality,4), median_flow_analysis_px=round(float(np.median(nav)),2),
                p95_flow_analysis_px=round(float(np.percentile(nav,95)),2),
                coverage=round(float(validity.mean()),4))
    return canvas, as_u8(validity*255), info


def get_panel(tile, base, root, no_cache):
    name = tile["id"]
    path = root / "render" / (name + ".png")
    if not path.exists():
        return None
    cached = root / "registered"
    file = cached / (name+".png")
    mk = cached / (name+"-coverage.png")
    stats = cached / (name+".json")
    signature = [path.stat().st_mtime_ns, path.stat().st_size, (root/"base.jpg").stat().st_mtime_ns,
                 Path(__file__).stat().st_mtime_ns, tile["box"]]
    if not no_cache and file.exists() and mk.exists() and stats.exists():
        v = json.loads(stats.read_text())
        if v.get("signature") == signature:
            print(f"{name} cached",flush=True)
            return read(file),read(mk, cv2.IMREAD_GRAYSCALE),v["metrics"]
    x,y,x1,y1 = tile["box"]
    start = time.monotonic()
    art, mask, report = register(read(path), base[y:y1,x:x1], name)
    write(file,art)
    write(mk,mask)
    stats.write_text(json.dumps({"signature":signature,"metrics":report},indent=2))
    print(name, round(time.monotonic()-start,1), report, flush=True)
    return art, mask, report


def weighted_panel(base, tile, data):
    x,y,x1,y1 = tile["box"]
    original = base[y:y1,x:x1]
    if data is None:
        return original.copy()
    canvas, valid, _ = data
    a = valid.astype(np.float32)[:,:,None] / 255
    return as_u8(canvas * a + original * (1-a))


def edgepath(a, b, horizontal=False):
    if horizontal:
        return edgepath(np.swapaxes(a,0,1),np.swapaxes(b,0,1))
    # Find a connected seam through pixels where both repaints describe the same material.
    h,w = a.shape[:2]
    scale = max(.20, min(.6, 115 / w))
    th, tw = max(2,round(h*scale)), max(2,round(w*scale))
    aa, bb = resize(a,(th,tw)).astype(np.float32), resize(b,(th,tw)).astype(np.float32)
    mismatch = np.mean(np.abs(blur(aa,1.2)-blur(bb,1.2)),axis=2)
    edge_a, edge_b = cv2.Laplacian(gray(as_u8(aa)),cv2.CV_32F), cv2.Laplacian(gray(as_u8(bb)),cv2.CV_32F)
    mismatch += .09 * (np.abs(edge_a) + np.abs(edge_b))
    v = np.linspace(-1.,1.,tw,dtype=np.float32)
    mismatch += (v**4*35 + v*v*3)[None,:]
    margin = max(1,round(tw*.12))
    mismatch[:,:margin] += 500; mismatch[:,-margin:] += 500
    cost = mismatch[0].copy()
    back = np.zeros((th,tw),np.int8)
    for yy in range(1,th):
        left = np.r_[1.e7, cost[:-1]] + .75
        right = np.r_[cost[1:],1.e7] + .75
        stack = np.stack([left,cost,right])
        p = np.argmin(stack,axis=0)
        back[yy] = p - 1
        cost = np.min(stack,axis=0) + mismatch[yy]
    path = np.empty(th,np.float32)
    idx = int(np.argmin(cost))
    for yy in range(th-1,-1,-1):
        path[yy] = idx
        idx += int(back[yy,idx])
    return cv2.resize(path[:,None],(1,h),interpolation=cv2.INTER_LINEAR)[:,0] / (tw/w)


def fuse(a, b, horizontal=False):
    if horizontal:
        return np.swapaxes(fuse(np.swapaxes(a,0,1).copy(),np.swapaxes(b,0,1).copy()),0,1)
    h,w = a.shape[:2]
    path = edgepath(a,b)
    dist = np.arange(w,dtype=np.float32)[None,:] - path[:,None]
    def fade(radius):
        # At every row the first and last pixel must fully belong to the exterior panel.
        den = np.where(dist < 0, np.minimum(radius, path)[:,None], np.minimum(radius, w-1-path)[:,None])
        return smoothstep(.5+.5*dist/np.maximum(den,1))[:,:,None]
    broad, fine = fade(min(w*.43,97)), fade(min(w*.12,22))
    al,bl = blur(a.astype(np.float32),8),blur(b.astype(np.float32),8)
    return as_u8(al*(1-broad)+bl*broad+(a-al)*(1-fine)+(b-bl)*fine)


def combine(base,tiles,panels):
    H,W=base.shape[:2]
    left,right=panels.get("t03"),panels.get("t04")
    if left and right and left[2]["native"]==[1402,1122] and left[2]["dense_score"]<.9:
        from join_wires import bridge
        panels=dict(panels)
        panels["t03"]=(bridge(left[0],right[0]),left[1],left[2])
    rows = sorted(set(t["box"][1] for t in tiles))
    assembled=[]
    for y in rows:
        ts=sorted([t for t in tiles if t["box"][1]==y],key=lambda t:t["box"][0])
        bottom=ts[0]["box"][3]
        row=base[y:bottom].copy()
        end=0
        for tile in ts:
            x,_,x1,_=tile["box"]
            art=weighted_panel(base,tile,panels[tile["id"]])
            if x<end:
                n=end-x
                row[:,x:end]=fuse(row[:,x:end],art[:,:n])
                row[:,end:x1]=art[:,n:]
            else:
                row[:,x:x1]=art
            end=x1
        assembled.append((y,bottom,row))
    canvas=base.copy()
    end=0
    for y,y1,row in assembled:
        if y<end:
            n=end-y
            canvas[y:end]=fuse(canvas[y:end],row[:n],True)
            canvas[end:y1]=row[n:]
        else:
            canvas[y:y1]=row
        end=y1
    return canvas


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--root",type=Path,default=ROOT)
    p.add_argument("--only",help="Register comma-separated tiles and stop before composition")
    p.add_argument("--partial",action="store_true",help="Use the guide for pending tiles")
    p.add_argument("--force",action="store_true",help="Re-register replaced or cached tiles")
    p.add_argument("--out",type=Path,help="Output image; default composite.png or partial.png")
    args=p.parse_args()
    root=args.root
    manifest=json.loads((root/"manifest.json").read_text())
    base=read(root/"base.jpg")
    tiles=manifest["tiles"]
    if base.shape[:2]!=(manifest["height"],manifest["width"]):
        raise ValueError("Base dimensions do not agree with manifest")
    selected=set(args.only.split(",")) if args.only else set(t["id"] for t in tiles)
    if selected - {t["id"] for t in tiles}:
        raise ValueError("Unknown tile ID")
    panels={t["id"]:get_panel(t,base,root,args.force) for t in tiles if t["id"] in selected}
    if args.only:
        missing=[k for k,v in panels.items() if v is None]
        if missing:
            raise FileNotFoundError(f"Missing requested panels {missing}")
        return
    # Do not silently stitch a full-frame reference or a newly invented landscape into one tile.
    rejected={n:{"reason":"guide mismatch","metrics":v[2]} for n,v in panels.items()
              if v is not None and v[2]["dense_score"] < .55}
    if rejected and not args.partial:
        raise ValueError(f"Guide mismatch: {[(n,r['metrics']['dense_score']) for n,r in rejected.items()]}")
    for n in rejected:
        panels[n]=None
    missing=[n for n,v in panels.items() if v is None]
    if missing and not args.partial:
        raise FileNotFoundError(f"Missing native paintings: {missing}")
    image=combine(base,tiles,panels)
    out=args.out or root / ("partial.png" if missing else "composite.png")
    write(out,image)
    thumb=resize(image,(540,1920))
    write(out.with_name(out.stem+"-overview.jpg"),thumb)
    report={"output":str(out),"output_size":[image.shape[1],image.shape[0]],"pending":missing,"rejected":rejected,
            "panels":{n:v[2] for n,v in panels.items() if v is not None}}
    (root/("partial.json" if missing else "registration.json")).write_text(json.dumps(report,indent=2))
    print(f"{out} {image.shape[1]}x{image.shape[0]}, pending {missing}",flush=True)


if __name__=="__main__":
    main()
