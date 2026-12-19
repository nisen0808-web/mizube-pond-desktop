// All coordinates are frame-normalized, with (0,0) at screen top left.
// The mask is white on open water and black on foreground silhouette.
const float horizon = .704;
const vec2 planetCenter = vec2(.732,.502);
const vec2 planetRadius = vec2(.111,.394);
const float PI2=6.283185307;
const float waterMotion=1.65;
const float waveDetail=1.;
const float skyLight=1.;

float hash(vec2 p) {
    vec3 z=fract(vec3(p.xyx)*vec3(.1031,.11369,.13787));
    z+=dot(z,z.yzx+19.19);
    return fract((z.x+z.y)*z.z);
}

float stars(vec2 p, float a) {
    // Uniform apparent size across the full ultra-wide frame.
    vec2 grid=p*vec2(74.,21.);
    vec2 cell=floor(grid);
    float seed=hash(cell);
    vec2 center=.16+.68*vec2(hash(cell+4.12),hash(cell-7.49));
    vec2 q=(fract(grid)-center)*vec2(1.,1.008);
    float r=length(q);
    float strength=.45+.55*pow(.5+.5*sin(a*(1.+floor(2.99*seed))+seed*61.),2.);
    return step(.949,seed)*strength*(.25*exp(-r*r*560.)+.56*exp(-r*r*7900.));
}

float meteor(vec2 p,float cycle,vec2 from,vec2 to,float start,float duration) {
    float u=fract(cycle-start);
    if(u>=duration) return 0.;
    float t=u/duration;
    float progress=t*t*(3.-2.*t);
    const vec2 aspect=vec2(3.55556,1.);
    vec2 span=(to-from)*aspect;
    vec2 dir=normalize(span);
    vec2 q=(p-mix(from,to,progress))*aspect;
    float behind=-dot(q,dir);
    float perp=abs(q.x*dir.y-q.y*dir.x);
    float gate=smoothstep(0.,.18,t)*(1.-smoothstep(.60,1.,t));
    float lengthTail=.005+.046*gate;
    float tail=exp(-perp*perp/.00000037)*exp(-max(behind,0.)/lengthTail)
              *smoothstep(-.001,.0006,behind)*(1.-smoothstep(lengthTail*2.,lengthTail*4.,behind));
    float core=exp(-dot(q,q)/.0000018);
    return gate*(.44*tail+.60*core);
}

vec3 scene(vec2 p, float a) {
    vec3 base=texture(image,p).rgb;
    float depth=clamp((p.y-horizon)/(1.-horizon),0.,1.);
    float openWater=texture(waterMask,p).r*smoothstep(.0,.035,depth);
    float perspective=mix(.16,1.,sqrt(depth));
    float y=log(1.+depth*3.7);
    // Integer temporal frequencies make each traveling wave truly periodic.
    float w1=sin(78.*y+3.3*sin(11.*p.x)+5.5*p.x-2.*a);
    float w2=sin(144.*y-17.2*p.x+1.4*sin(6.2*p.x+20.*y)+3.*a);
    float w3=sin(226.*y+25.*p.x-1.7*sin(5.8*p.x+8.*y)-4.*a);
    float swell=sin(32.*y+6.*p.x+2.2*sin(9.*p.x)-a);
    vec2 delta=vec2((.00043*w2+.00038*swell)*(1.+depth),
                    (.0024*w1+.0014*w2+.00055*w3+.0015*swell)*perspective);
    float skyMatte=texture(skyMask,p).r;
    vec2 e=(p-planetCenter)/planetRadius;
    float innerPlanet=1.-smoothstep(.55,.87,dot(e,e));
    float ringAxis=1.071-.934*p.x;
    float ringGuard=smoothstep(.023,.073,abs(p.y-ringAxis));
    float band=sin(31.*p.y+1.5*sin(p.x*27.)-a);
    vec2 atmosphere=vec2(.00062*band,.00021*sin(44.*p.y+2.*a));
    atmosphere*=innerPlanet*ringGuard*smoothstep(.15,.22,p.y)*(1.-smoothstep(.50,.615,p.y));
    vec2 cirrus=skyMatte*vec2(.00085*sin(14.*p.y+a)+.00022*sin(18.*p.x-a),
                               .00048*sin(9.*p.x+2.*a));
    vec3 c=texture(image,clamp(p+openWater*waterMotion*delta+atmosphere+cirrus,.00001,.99999)).rgb;
    float lum=dot(c,vec3(.2126,.7152,.0722));
    float crest=pow(max(0.,.70*w1+.22*w2+.08*w3),4.);
    float activity=(.038*w1+.028*w2+.020*swell)*openWater*waveDetail;
    c*=1.+activity;
    c+=vec3(.022,.072,.086)*openWater*waveDetail*crest*
        (.12+.78*smoothstep(.055,.47,lum))*perspective;
    // Irregular veils close to the distant-water line, kept out of land.
    float veil=exp(-pow((depth-.09)/.14,2.))*openWater;
    float fog=.50+.26*sin(12.8*p.x+3.8*depth+a)+.24*sin(18.*p.x-9.*depth-2.*a);
    c+=vec3(.004,.012,.015)*veil*fog;
    float sky=(1.-smoothstep(horizon-.18,horizon-.035,p.y))*
        (1.-smoothstep(.13,.46,dot(base,vec3(.23,.67,.10))));
    sky*=skyMatte*smoothstep(.90,1.18,dot(e,e));
    float glint=stars(p,a);
    float cycle=a/PI2;
    float comet=meteor(p,cycle,vec2(.23,.14),vec2(.32,.28),.30,.075)
               +.7*meteor(p,cycle,vec2(.53,.09),vec2(.57,.16),.80,.06);
    c+=skyLight*sky*(vec3(.56,.74,.91)*glint+vec3(.56,.78,.94)*comet);
    // Bright amber windows acquire a small, slow atmospheric shimmer.
    float warm=smoothstep(.11,.31,base.r-base.b)*smoothstep(.29,.64,base.r);
    c+=vec3(.037,.020,.004)*warm*(.5+.5*sin(2.*a+8.*p.x))*skyLight;
    return clamp(c,0.,1.);
}
