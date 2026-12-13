"""Bake the hinged-wing poses for Butterflies.cs. Required only when rebuilding art."""
from math import pi, cos, sin, radians, exp
from pathlib import Path
from PIL import Image, ImageDraw

OUT = Path(__file__).resolve().parent / "assets"
SS, TILE, FLAPS, VIEWS = 5, 96, 17, 13
N = TILE * SS
TAU = pi * 2

def outline(a, *curves):
    """Two numbers mark a corner, four a quadratic segment."""
    out = [a]
    for segment in curves:
        if len(segment) == 2:
            out.append(segment)
            continue
        x, y = out[-1]
        cx, cy, ex, ey = segment
        for n in range(1, 9):
            s = n / 8
            t = 1-s
            out.append((t*t*x + 2*t*s*cx + s*s*ex, t*t*y + 2*t*s*cy + s*s*ey))
    return out

def dot(x,y,rx,ry):
    return [(x+rx*cos(i*TAU/14), y+ry*sin(i*TAU/14)) for i in range(14)]

def markings(species):
    """Right half in anatomical coordinates: chord along x, span along y."""
    shapes = []
    def fill(col, *points):
        shapes.append((col, outline(*points), 0))
    def vein(col, width, *points):
        shapes.append((col, outline(*points), width))
    def spot(col, *xy):
        shapes.append((col,dot(*xy),0))
    ink = (32,30,41)
    gold, cream = (255,209,87),(255,247,175)
    if species == 0:  # Papilio. Scalloped hind wings, blue crescents and orange eyes.
        fill(ink,(.03,.055),(-.37,.014,-.49,.19),(-.57,.20,-.55,.31),
              (-.64,.34,-.59,.46),(-.66,.51,-.58,.57),(-.78,.72),
              (-.81,.78,-.73,.76),(-.55,.64,-.49,.66),(-.47,.77,-.36,.75),
              (-.33,.83,-.20,.82),(-.06,.80,.04,.56))
        fill(gold,(.02,.09),(-.35,.04,-.44,.23),(-.47,.43,-.34,.55),
             (-.23,.66,-.10,.64),(-.02,.56))
        fill(cream,(-.15,.18),(-.33,.11,-.41,.26),(-.44,.52,-.17,.58),(-.04,.46))
        for end in [(-.55,.26),(-.57,.46),(-.41,.62),(-.24,.70)]:
            vein(ink,.018,(0,.08),(-.13,.16,*end))
        for x,y in [(-.57,.51),(-.44,.68),(-.29,.764),(-.51,.37)]:
            spot((92,180,228),x+.046,y-.057,.04,.033)
            spot(cream,x,y,.028,.021)
        spot(ink,-.449,.236,.094,.078)
        spot((255,104,45),-.459,.235,.060,.053)
        spot(ink,-.423,.218,.038,.032)
        spot((249,99,47),-.42,.618,.043,.029)
        fill(ink, (.08,.006),(.37,.40,.494,.925),(.51,.98,.425,.978),
             (.16,.987,.055,.894),(-.02,.91,-.094,.816),(-.147,.838,-.2,.732),
             (-.27,.742,-.289,.65),(-.13,.17),(-.09,.048))
        fill(gold,(.063,.052),(.262,.35,.4,.825),(.176,.866,-.044,.735),(-.204,.628),(-.04,.08))
        fill(cream, (.045,.07),(.236,.40,.345,.793),(.118,.786,-.165,.602),(-.015,.09))
        fill(ink,(.139,.173),(.212,.272),(.061,.33))
        fill(ink,(.242,.369),(.316,.485),(.085,.47))
        fill(ink,(.34,.575),(.41,.687),(.20,.64))
        vein(ink,.021,(.017,.054),(.064,.295,.159,.553),(.39,.84))
        for edge in [(-.229,.687),(-.133,.795),(.011,.854),(.178,.938)]:
            vein(ink,.020,(-.035,.111),(.034,.46,*edge))
        for x,y in [(-.236,.653),(-.13,.76),(-.005,.833),(.126,.891),(.255,.926),(.387,.932)]:
            spot(cream,x,y,.037,.022)
    else:
        # Pieris, Eurema and a small blue. Separate hind wing articulation and venation.
        color,light,edge,veins = [
            ((246,246,219),(255,255,253),(49,54,63),(200,204,182)),
            ((255,203,42),(255,239,100),(57,45,30),(220,161,31)),
            ((47,136,226),(108,217,255),(36,35,56),(37,102,182))
        ][species-1]
        fill(edge,(-.01,.05),(-.5,.031,-.561,.395),(-.575,.66,-.35,.776),
             (-.177,.861,.095,.632),(.101,.153))
        fill(color,(-.025,.067),(-.465,.086,-.518,.381),(-.56,.628,-.338,.73),
             (-.151,.783,.064,.59),(.085,.193))
        fill(light,(-.04,.128),(-.40,.15,-.481,.43),(-.462,.662,-.281,.685),(-.118,.682,.041,.531))
        for x,y in [(-.51,.32),(-.49,.50),(-.39,.68),(-.23,.75)]:
            vein(veins,.01,(0,.095),(-.132,.201,x,y))
        if species==3:
            for x,y in [(-.48,.43),(-.444,.565),(-.366,.666),(-.246,.709)]:
                spot((255,152,71),x,y,.031,.031)
                spot(edge,x+.022,y-.014,.024,.024)
        fill(edge,(.083,.025),(.487,.45,.514,.826),(.536,1.07,.222,.980),
             (.07,.939,-.18,.734),(-.145,.178,-.065,.036))
        fill(color,(.06,.055),(.421,.443,.448,.826),(.455,.994,.254,.94),
              (.113,.892,-.129,.707),(-.119,.333,-.027,.078))
        fill(light,(.05,.088),(.388,.479,.413,.811),(.397,.945,.269,.907),
             (.144,.878,-.105,.683),(-.06,.388))
        for x,y in [(-.146,.698),(.038,.854),(.209,.932),(.377,.937)]:
            vein(veins,.009,(-.02,.083),(.16,.516,x,y))
        if species in (1,2):
            fill(edge,(.416,.53),(.581,.948,.399,.979),(.28,.99,.102,.882),
                 (.278,.935,.321,.777),(.429,.782,.416,.53))
            if species==1:
                spot(edge,.165,.622,.069,.055)
                spot(edge,-.023,.556,.039,.043)
            else:
                fill(edge,(.337,.887),(.129,.957,-.166,.699),(.202,.821))
        else:
            vein((223,218,206),.011,(.479,.772),(.551,1.06,.217,.961),(.045,.895,-.153,.721))
    return shapes

def bake(pattern, yaw, flap):
    # Camera elevation over the meadow. The two wing normals rotate about the thorax.
    c, s = cos(yaw), sin(yaw)
    h, b = sin(radians(33)), cos(radians(33))
    image = Image.new("RGBA",(N,N))
    pen = ImageDraw.Draw(image)
    def project(x,y,z):
        return (round(N*(.5+.393*(x*c-y*s))),round(N*(.5+.393*((x*s+y*c)*h-z*b))))
    def stroke(points,col,width):
        pen.line([project(*p) for p in points],col,width=max(1,round(N*.393*width)),joint="curve")
    def ball(p,r,col):
        x,y = project(*p)
        u = round(N*.393*r)
        pen.ellipse((x-u,y-u,x+u,y+u),col)
    ink=(37,30,38)
    for side in [-1,1]:
        for j in range(3):
            stroke([(.08-.08*j,0,0),(.1-.109*j,side*.083,-.067),(.164-.168*j,side*.13,-.151)],ink,.012)
    def wings(side):
        u,v=cos(flap),sin(flap)
        # Warm key at upper right, cooler reflected light on the underside.
        diffuse = .78+.26*(.81*u+side*v*(.44*s+.22*c))
        underside = (h*u-side*c*b*v)<0
        tint = (1,.973,.858) if underside else (1.025,1.005,1.025)
        for col,points,width in pattern:
            xy=[]
            for x,y in points:
                # Flexible trailing margin bows a little less than the leading edge.
                bend = .085 * (x-.15) * y
                xy.append(project(x,side*(.016+y*(u-bend*v)),y*(v+bend*u)+.045*x))
            rgb = tuple(min(255,round(a*diffuse*t)) for a,t in zip(col,tint))
            if width:
                pen.line(xy,rgb,width=max(1,round(N*.393*width)),joint='curve')
            else:
                pen.polygon(xy,rgb,outline=rgb)
    wings(-1)
    stroke([(-.38,0,-.041),(-.12,0,0),(.158,0,.03)],ink,.057)
    for i in range(7):
        ball((-.09-.045*i,0,-.006*i), .043-.003*i, (49,41,40))
        ball((-.09-.045*i,-.004,.027-.008*i),.013,(224,188,108))
    ball((.004,0,.008),.063,ink)
    ball((.144,0,.038),.057,ink)
    for side in [-1,1]:
        ball((.155,side*.04,.049),.026,(47,45,45))
        ball((.166,side*.045,.064),.010,(240,246,232))
        tip=(.372,side*.127,.146)
        stroke([(.171,side*.025,.059),(.30,side*.077,.147),tip],ink,.014)
        ball(tip,.019,ink)
    wings(1)
    return image.resize((TILE,TILE),Image.Resampling.LANCZOS)

def main():
    OUT.mkdir(exist_ok=True)
    for species in range(4):
        sheet = Image.new('RGBA',(TILE*FLAPS,TILE*VIEWS))
        pattern = markings(species)
        for j in range(VIEWS):
            yaw = radians(-90+15*j)
            for i in range(FLAPS):
                pose = bake(pattern,yaw,radians(-32+7*i))
                sheet.paste(pose,(i*TILE,j*TILE))
        sheet.save(OUT / ("bfly%d.png" % species))
    shadow=Image.new("RGBA",(64,64))
    shadow.putdata([(30,34,17,round(210*exp(-.006*((x-31.5)**2+(y-31.5)**2)))) for y in range(64) for x in range(64)])
    shadow.save(OUT / 'bflyshade.png')

if __name__=="__main__":
    main()
