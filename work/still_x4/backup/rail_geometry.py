"""Source-space local rail alignment, retaining painted steel, ballast and road texture."""
from pathlib import Path
import bisect
from statistics import median
from PIL import Image, ImageDraw, ImageFilter


BASE = Path(__file__).resolve().parent
SOURCE = BASE.parents[2] / "outputs/Mizube_Daylight_Fine_15360x4320.png"
BOX = (9770, 1570, 12210, 1785)
X, Y, R, B = BOX


def lerp(points, x):
    j = max(1, min(bisect.bisect_right([p[0] for p in points], x),len(points)-1))
    (a,u),(b,v) = points[j-1:j+1]
    t = max(0,min(1,(x-a)/(b-a)))
    return u + (v-u)*t


def smooth(points, x):
    j = max(1,min(bisect.bisect_right([p[0] for p in points],x),len(points)-1))
    (a,u),(b,v)= points[j-1:j+1]
    t=max(0,min(1,(x-a)/(b-a)))
    return u + (v-u)*t*t*(3-2*t)


def fine_track(im, points, x0, x1, search=7):
    """Track each metallic crest by looking for the lit rim and dark web below it."""
    px=im.load()
    def at(x,y):
        r,g,b=px[x-X,y-Y][:3]
        return .25*r+.55*g+.2*b
    half=search
    offsets=list(range(-half,half+1)); path=[];prev=None; costs=[]
    for x in range(x0,x1+1):
        expected=round(lerp(points,x)); states=[expected+o for o in offsets]
        each=[]
        for y,o in zip(states,offsets):
            contrast=at(x,y)-.68*at(x,y+4)-.32*at(x,y+7)
            each.append(-.09*contrast + .3*abs(o))
        if prev is None: costs=each;prev=states;continue
        parents=[]; new=[]
        for i,y in enumerate(states):
            candidates=[(c + .9*abs(y-py) + .35*(y-py)**2,j) for j,(c,py) in enumerate(zip(costs,prev)) if abs(y-py)<=3]
            best,j=min(candidates);parents.append(j);new.append(best+each[i])
        path.append((prev,parents)); costs=new;prev=states
    idx=min(range(len(costs)),key=costs.__getitem__); rows=[prev[idx]]
    for prev,parents in reversed(path):
        idx=parents[idx];rows.append(prev[idx])
    rows=rows[::-1]
    medians=[median(rows[max(0,i-4):i+5]) for i in range(len(rows))]
    return [(x0+i, sum(medians[max(0,i-5):i+6])/len(medians[max(0,i-5):i+6])) for i in range(len(rows))]


def main():
    source=Image.open(SOURCE).crop(BOX).convert("RGB")
    old_far=[(9770,1681),(9850,1677),(10040,1678),(10450,1675),(10545,1674),
        (10585,1672),(10610,1666),(10650,1657),(10685,1653),(10725,1651),(10755,1652),
        (10785,1656),(10818,1666),(10850,1679),(10872,1686),(10898,1686),
        (10930,1685),(10960,1678),(10989,1674),(11035,1671),(11060,1670),
        (11090,1674),(11125,1675),(11300,1675),(11480,1683),(11525,1683),
        (11600,1679),(11650,1679),(11715,1681),(11770,1682),(11820,1680),
        (11870,1678),(12080,1679),(12210,1679)]
    old_near=[(9770,1694),(9850,1693),(10040,1693),(10450,1694),(10545,1693),
        (10585,1689),(10610,1683),(10650,1667),(10685,1663),(10725,1661),(10755,1662),
        (10785,1672),(10818,1686),(10850,1700),(10872,1705),(10898,1706),
        (10930,1704),(10960,1694),(10989,1693),(11035,1687),(11060,1686),
        (11090,1691),(11125,1694),(11220,1698),(11300,1707),(11470,1721),(11525,1721),
        (11575,1718),(11615,1712),(11660,1711),(11705,1713),(11758,1718),
        (11788,1717),(11820,1714),(11831,1714),(11860,1709),(11895,1698),
        (12080,1699),(12210,1700)]
    # Measure real painted features where they are visible, retaining guide paths behind occluders.
    sections=[(9800,10855),(10918,11135),(11145,11235),(11265,11295),
              (11482,11660),(11678,11730),(11758,11815)]
    fdict=dict(old_far);ndict=dict(old_near)
    for left,right in sections:
        fdict.update(fine_track(source,old_far,left,right))
        # Road channels have a black incision with white bordering paint above.
        ndict.update(fine_track(source,old_near,left,right,search=6))
    # At the main deformation the rail separation contracts strongly. A free tracker can
    # jump from one metallic crest to its neighbor. These subpixel-ish landmarks follow
    # each of the two observed paint ridges through the tightest part of the arch.
    marks = [
        (10545,1676,1694),(10569,1675,1694),(10601,1674,1691),(10610,1673,1689),
        (10617,1671,1687),(10625,1669,1685),(10633,1666,1682),(10641,1662,1678),
        (10649,1659,1673),(10657,1657,1669),(10665,1655,1667),(10673,1653,1664),
        (10681,1652,1662),(10689,1651,1661),(10705,1650,1660),(10713,1649,1659),
        (10729,1649,1660),(10737,1649,1660),(10745,1650,1661),(10753,1650,1662),
        (10761,1652,1665),(10769,1654,1668),(10777,1657,1672),(10785,1661,1677),
        (10793,1664,1682),(10801,1668,1687),(10809,1672,1692),(10817,1676,1697),
        (10825,1679,1701),(10833,1682,1703),(10841,1684,1704),(10849,1685,1705),
        (10857,1686,1705)]
    for col,series in [(1,fdict),(2,ndict)]:
        anchors=[(m[0],m[col]) for m in marks]
        for x in range(marks[0][0], marks[-1][0]+1):
            series[x]=lerp(anchors,x)
    far_samples=sorted(fdict.items());near_samples=sorted(ndict.items())
    fk=[x for x,y in far_samples]; nk=[x for x,y in near_samples]
    def lookup(samples,keys,x):
        j=max(1,min(bisect.bisect_right(keys,x),len(keys)-1))
        (a,u),(b,v)=samples[j-1:j+1];return u+(v-u)*(x-a)/(b-a)
    def nodes(x):
        far=1675.7+.0012*(x-10300);near=far+19
        f0=lookup(far_samples,fk,x);n0=lookup(near_samples,nk,x)
        w=smooth([(X,0),(9850,1),(12065,1),(R,0)],x)
        f1=f0+(far-f0)*w; n1=n0+(near-n0)*w
        return [Y,f0,n0,B], [Y,f1,n1,B]
    field=[]
    for x0 in range(X,R,3):
        x1=min(R,x0+3);a0,b0=nodes(x0);a1,b1=nodes(x1)
        # PIL MESH requires rectangular target chunks, so sample inverse per scanline.
        for y0 in range(Y,B,4):
            y1=min(B,y0+4);p=[(x0-X,lerp(list(zip(b0,a0)),y0)-Y),
                               (x0-X,lerp(list(zip(b0,a0)),y1)-Y),
                               (x1-X,lerp(list(zip(b1,a1)),y1)-Y),
                               (x1-X,lerp(list(zip(b1,a1)),y0)-Y)]
            field.append(((x0-X,y0-Y,x1-X,y1-Y),tuple(k for xy in p for k in xy)))
    result=source.transform(source.size,Image.Transform.MESH,field, Image.Resampling.BICUBIC)
    # Reuse the undeformed actual steel and fastenings from the same track. The render
    # retains its own vegetation, graded sub-ballast and crossing. Masks spare actual
    # leaves interrupting the rails, including fine yellow-green foliage over the crest.
    donor=Image.open(SOURCE).crop((6270,1660,6630,1730)).convert("RGB")
    donor_px=donor.load(); registered=result.copy(); here=registered.load()
    def clamp(v,a=0,b=1): return max(a,min(b,v))
    for x in range(9790,11332):
        dx=x-X; phase=(x-9790)%718
        sx=phase if phase<359 else 718-phase
        f0=1675.7+.0012*(x-10300)
        far_donor=1673.65+.0017*sx
        xmix=min(clamp((x-9790)/80),clamp((11332-x)/24))
        for y in range(int(f0)-6,int(f0)+36):
            r,g,b=here[dx,y-Y]
            # Hue-based holdout allows the sky-lit blade tips to cross the rail naturally.
            green=clamp((g-r-2)/12)*clamp((g-b-16)/29)
            yellow=clamp((min(r,g)-b-82)/38)*clamp((g-r+6)/13)
            blend=xmix*(1-max(green,yellow))*min(clamp((y-f0+5)/4),clamp((f0+34-y)/6))
            if blend<=0.001: continue
            sy=far_donor+(y-f0)-1660;sy0=max(0,min(donor.height-2,int(sy)));fy=sy-sy0
            c0=donor_px[sx,sy0];c1=donor_px[sx,sy0+1]
            dr,dg,db=(a+(b-a)*fy for a,b in zip(c0,c1))
            # The stone embankment provides a slightly warmer light on the right.
            dr=min(255,dr*1.025+2);dg=dg*.98;db=db*.97
            here[dx,y-Y]=tuple(round(v*(1-blend)+u*blend) for v,u in zip((r,g,b),(dr,dg,db)))
    result=registered
    # The existing asphalt lines were laid like bent cables. Move intact road surface
    # back to its original geometry, restore the pavement beneath both old curves and
    # cut two quiet rail-and-groove details through the deck. Copy pavement texture
    # along the local road-edge direction so its border stays sharply diagonal.
    edge=[(1635,11453),(1649,11537),(1660,11602),(1670,11668),(1675,11691),
          (1680,11701),(1685,11709),(1690,11719),(1695,11736),(1700,11758),
          (1705,11785),(1710,11809),(1715,11825),(1720,11837),(1725,11854),
          (1730,11872),(1740,11908),(1750,11946),(1770,12010)]
    op=source.load(); dp=result.load()
    def mix(c,d,w):
        return tuple(round(a*(1-w)+b*w) for a,b in zip(c,d))
    def sample_road(x,y,delta):
        return op[min(R-1,max(X,round(x+lerp(edge,y+delta)-lerp(edge,y))))-X,y+delta-Y]
    for x in range(11480,11891):
        src_f=lerp(old_far,x);src_n=lerp(old_near,x)
        for y in range(1651,1735):
            curb=lerp(edge,y); dist=x-curb; off=y-Y
            if dist>9: continue
            rb=op[x-X,off]
            old_dist=min(abs(y-src_f),abs(y-src_n))
            erase=clamp((12-old_dist)/4)
            if erase:
                # An independent brighter edge is not required for the steel to read.
                # Preserve the original asphalt noise and the uninterrupted white marking.
                delta=22 if abs(y-src_n)<abs(y-src_f) else 16
                rd=sample_road(x,y,delta);rb=mix(rb,rd,erase)
            visible=clamp((8-dist)/8)*clamp((x-11479)/3)
            dp[x-X,off]=mix(dp[x-X,off],rb,visible)
    # Subpixel metal/glancing-light and shadow profile, with varying density toward the verge.
    # Far and near steel receive exactly the same projected grade through the road.
    for x in range(11480,11900):
        f=1675.7+.0012*(x-10300)
        for idx,c in enumerate((f,f+19)):
            curb=lerp(edge,c); dist=x-curb
            if idx==0 and dist>7:continue
            if idx==1 and dist>92:continue
            xalpha=clamp((x-11479)/3)*(clamp((7-dist)/5) if idx==0 else clamp((92-dist)/15))
            for y in range(int(c)-4,int(c)+6):
                off=y-c
                if off<0: levels=[(-4,0,(0,0,0)),(-1.8,.72,(92,96,104)),(-.75,.96,(204,205,199)),(0,.98,(233,228,210))]
                else: levels=[(0,.98,(233,228,210)),(.8,.93,(173,168,159)),(1.7,.96,(70,64,64)),(2.7,.90,(83,77,77)),(3.8,.53,(135,130,132)),(5,0,(0,0,0))]
                if off<levels[0][0] or off>levels[-1][0]:continue
                alpha=lerp([(v[0],v[1]) for v in levels],off)*xalpha
                color=[lerp([(v[0],v[2][k]) for v in levels],off) for k in range(3)]
                oc=dp[x-X,y-Y]
                if idx==1 and dist>4:
                    # Near rail fades through grass, before its far abutment.
                    r,g,b=oc;alpha*=1-.75*clamp((g-r-2)/22)*clamp((g-b-15)/38)
                dp[x-X,y-Y]=mix(oc,color,alpha)
    # Copy foreground structures precisely. Their verticals and bases are independent of the track.
    guard=Image.new('L',source.size);draw=ImageDraw.Draw(guard)
    def poly(vertices):
        draw.polygon([(i-X,j-Y) for i,j in vertices], fill=255)
    for a,b in [(10859,10889),(11130,11147),(11191,11196),(11242,11260),(11352,11479),
                (11905,11995),(12012,12043),(12121,R)]:
        poly([(a,Y),(b,Y),(b,B),(a,B)])
    # The crossing deck lies below the distant bollards. Keep only the visible paint on them.
    poly([(11734,1639),(11755,1639),(11754,1678),(11738,1678)])
    poly([(11826,1635),(11846,1635),(11850,1696),(11831,1696)])
    # Barrier arm and its independent shadow occupy the upper part of the frame.
    poly([(11390,1617),(R,1621),(R,1653),(11880,1653),(11390,1649)])
    result=Image.composite(source,result,guard.filter(ImageFilter.GaussianBlur(.7)))
    result.save(BASE/"rail_geometry_patch.png")
    result.resize((1830,161),Image.Resampling.LANCZOS).save(BASE/"rail_geometry_review.jpg",quality=96)
    print(BOX)


if __name__ == "__main__":
    main()
