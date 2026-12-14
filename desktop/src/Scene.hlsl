cbuffer Params : register(b0) {
    float4 position; // pivot on screen, signed scene dimensions
    float4 geometry; // pivot fraction + cos/sin
    float4 crop;
    float4 frame;   // phase, opacity, layer id, panorama mode
    float4 view;    // screen transform and footprint
    float4 pose;    // head yaw, ear lag, shoulder and pelvis lift
    float4 jointA;
    float4 jointB;
    float4 coat27;
};
Texture2D paint : register(t0);
Texture2D matte : register(t1);
Texture2D skyline : register(t2);
Texture2D volcano : register(t3);
Texture2D atmosphere : register(t4);
Texture2D highCloud : register(t5);
Texture2D nearCloud : register(t6);
Texture2D scuds : register(t7);
Texture2D skyCache : register(t8);
Texture2D nextSkyCache : register(t9);
SamplerState linearClamp : register(s0);
SamplerState cloudWrap : register(s1); // tile horizontally, clamp vertically
struct Interpolated { float4 pos : SV_Position; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; };
Interpolated Vertex(uint id:SV_VertexID) {
    Interpolated o;
    float2 quad=float2(id&1,id>>1);
    float2 d=(quad-geometry.xy)*position.zw;
    float2 p=position.xy+float2(geometry.z*d.x-geometry.w*d.y,geometry.w*d.x+geometry.z*d.y);
    float2 ndc=(p/float2(15360,4320)-.5)*float2(2,-2)*view.xy;
    o.pos=float4(ndc,0,1);
    o.uv=crop.xy+quad*crop.zw;
    o.world=p;
    return o;
}
float3 ripple(float2 p,float t){
    float z=saturate((p.y-2020)*.000455);
    float h=(p.y-2020)*(.095-.000016*(p.y-2020));
    float a= .61*h-p.x*.0036+1.2*sin(.0012*p.x+.064*h-t)+4*t;
    float b=1.33*h-p.x*.0055+.69*sin(.0025*p.x-.088*h+2*t)+6*t;
    float c=.275*h+.0008*p.x+.76*sin(.0008*p.x+t)-2*t;
    float3 wave=sin(float3(a,b,c))*(.83+.17*sin(.0009*p.x-.022*h-2*t));
    return float3(dot(wave,float3(10+12*z,4+5*z,6+9*z)),dot(wave,float3(2.8+4.2*z,-1.1-1.8*z,1.4+3*z)),dot(wave,float3(.49,.28,.23)));
}
float3 over(float3 under,float4 front) { return under*(1-front.a)+front.rgb; }
// The rim is narrower than the skirt. Place the painted northern face behind
// the first ridge and fade its low, wooded slopes into the valley air.
float4 mountFuji(float2 p, float level) {
    // North-side view. The visible shoulder is about 2.5 km below the rim.
    // Keep the summit narrow relative to its relief. Avoid a stretched-out plateau.
    float dx=p.x-4280;
    float x=1106 + dx*1.40 + (dx*106)/sqrt(dx*dx+16*16);
    float outside=max(-x,x-2171);
    float y=102+(p.y-137)/.718-.28*max(0,outside);
    // The near face drops to the tree line sooner than the two distant shoulders.
    float inset=y-(102+.49*max(0,abs(x-1106)-115));
    y+=109*smoothstep(6,202,inset)*smoothstep(95,344,y);
    // Continue the lower flank into the haze where it disappears behind the valley.
    x=clamp(x,0,2171)-sign(dx)*max(0,outside)*.29;
    float2 at=float2(x,y)/float2(2172,724);
    float4 fuji=volcano.SampleLevel(linearClamp,at,max(0,level+.32));
    float haze=.075+.48*smoothstep(195,504,p.y);
    fuji.rgb=lerp(fuji.rgb*float3(.993,1.015,1.023),fuji.a*float3(.365,.724,.946),haze);
    return fuji*(1-smoothstep(230,385,outside));
}
// p is a point on the 7680-wide painted stage. Sample this same world above and below the shore.
float3 skyAt(float2 p,float level) {
    float2 uv = p/float2(7680,576);
    float3 air = atmosphere.SampleLevel(linearClamp,uv,level).rgb;
    float phase = view.w;
    float2 farUV = float2(p.x/2870-phase,uv.y);
    float2 nearUV = float2(p.x/5060-phase,uv.y);
    float2 mistUV = float2(p.x/3750-phase,uv.y);
    air=over(air,highCloud.SampleLevel(cloudWrap,farUV,level)*.87);
    air=over(air,nearCloud.SampleLevel(cloudWrap,nearUV,level));
    // Even on the wider shoulder |dx| >= 1050 is beyond the 385 px fade.
    [branch] if(abs(p.x-4280)<1050)air=over(air,mountFuji(p,level));
    return over(air,scuds.SampleLevel(cloudWrap,mistUV,level)*.56);
}
float dogShade(float2 uv,float2 center,float2 dim){
    float2 v=(uv-center)/dim;
    return 1-smoothstep(.17,1,dot(v,v));
}
float4 portrait(float2 q,int k) {
    // Align the eye line of the three wake cels.
    int column=k%3;
    float x0=column==0?0:(column==1?402:798);
    float x1=column==0?402:(column==1?798:1199);
    float y0=k<3?463:871;
    float y1=k<3?868:1312;
    float2 xy=q+float2(column==0?0:(column==1?398:795),y0);
    float2 pad=min(xy-float2(x0,y0),float2(x1,y1)-xy);
    float4 a=paint.SampleLevel(linearClamp,xy/float2(1199,1312),max(0,view.z+.9));
    return a*saturate(min(pad.x,pad.y)/2);
}
// The two lids meet at the dark lash line of the sleeping portrait. Peel
// them apart over the intact iris, so the catchlight never cross-dissolves.
float4 pupEyes25(float2 q,float4 c,float f) {
    float side=q.x<206 ? -1:1;
    float d=(q.x-(side<0 ? 142.5:269))*side;
    float ad=abs(d);
    if(ad>61 || q.y<74 || q.y>219) return c;
    float a=saturate(f);
    a+=side*.045*a*(1-a);
    float lash=171.3+.147*d+.0087*d*d;
    float corner=1-smoothstep(20,31,ad);
    float arch=saturate(1-d*d/510.0);
    float axis=166.75-.12*d+.002*d*d;
    float gape=a*corner*sqrt(arch)*17.5;
    float upper=lerp(lash,axis,a*corner)-gape;
    float lower=lerp(lash,axis,a*corner)+gape;
    float brow=6*a*(1-smoothstep(22,57,ad))*smoothstep(77,122,q.y);
    float topFold=smoothstep(upper-41,upper,q.y);
    float botFold=1-smoothstep(lower,lower+34,q.y);
    float dy=lerp(lerp(brow,lash-upper,topFold),(lash-lower)*botFold,smoothstep(upper,lower+1,q.y));
    float4 skin=portrait(q+float2(0,dy),0);
    float opening=smoothstep(-1.0,1.35,q.y-upper)*smoothstep(-1.25,1.25,lower-q.y);
    float4 iris=portrait(q,2);
    iris.rgb*=.58+.42*smoothstep(.0,9.5,q.y-upper);
    return lerp(c,lerp(skin,iris,opening*smoothstep(0,1.25,lower-upper)),
                (1-smoothstep(57,61,ad))*smoothstep(74,78,q.y)*(1-smoothstep(215,219,q.y)));
}

// Project the snout and mandible separately. Their hinge angles control the
// opening of the lips. The tongue sits inside and slips forward later in the yawn.
// The painted closed head supplies the coat. Cel 5 supplies oral surface detail.
float4 yawn(float2 q,float jaw,float tongue) {
    float x=q.x-212;
    float ax=abs(x);
    float pitch=.382*jaw;
    float hinge=.535*jaw;
    float topLift=171*sin(pitch);
    float drop=104*sin(hinge);
    float cheek=1-smoothstep(22,145,ax);
    float seam=299+.38*ax;
    float upper=seam-topLift*cheek;
    float lower=seam+drop*cheek;
    float noseY=255-topLift;
    float y=q.y;
    // The forehead moves less than the nose as the head tips back.
    float upperDepth=lerp(0.0,1.0,smoothstep(36,noseY-26,y));
    float2 face=float2(q.x,y+topLift*cheek*upperDepth);
    float2 chin=float2(q.x,312+(y-312-drop*cheek)/cos(hinge*cheek*.71));
    // The whiskers part around the cheeks while the short chin tuft follows
    // the lower jaw. Keep the coat's grain running in one direction at the sides.
    float beard=smoothstep(upper-8,lower+10,y);
    float2 fur=lerp(face,chin,beard);
    float4 coat=portrait(fur,0);
    // Rounded opening and the rolled lower lip. The corners slide inwards as
    // the hinge closes. Clamp the throat at zero aperture before shading it.
    float h=max(.001,drop+topLift);
    float center=299+(drop-topLift)*.5;
    float v=(y-center)/(h*.5);
    float halfWidth=42*sqrt(jaw)*(1+.07*sin(3.14159*jaw));
    float shape=sqrt(saturate(1-v*v))*(1-.115*clamp(v,-1,1));
    float rim=min(halfWidth*shape-ax,(1-abs(v))*h*.5);
    float coverage=smoothstep(-1.6,1.4,rim)*smoothstep(.002,.066,jaw);
    // Expose the painted inner whiskers as the lips separate. They never
    // stretch the closed mouth's fur across the gap between the two jaws.
    float openTop=299-topLift,openEnd=299+drop;
    float whiskerX=213+sign(x)*max(43,ax+(42-halfWidth)*(1-smoothstep(35,105,ax)));
    float whiskerY=226+145*saturate((y-openTop)/max(6,h))
                    +min(0,y-openTop)+max(0,y-openEnd);
    float reveal=smoothstep(.045,.48,jaw)*(1-smoothstep(80,131,ax))*
                 smoothstep(openTop-21,openTop+12,y)*(1-smoothstep(openEnd+3,openEnd+37,y));
    reveal*=smoothstep(halfWidth*.3,halfWidth*.93+.1,ax);
    float4 whiskers=portrait(float2(whiskerX,whiskerY),5);
    coat=lerp(coat,whiskers,reveal*smoothstep(.96,1,whiskers.a));
    // Recessed palate, gum and the curved surface of the tongue, with a later
    // release on the upstroke. The tip follows the jaw, with its own protrusion.
    float tipY=299+drop+11*tongue;
    float rootY=299-topLift+.09*h;
    float2 st=float2(x/(max(6,halfWidth)),(y-rootY)/max(1,tipY-rootY));
    float roll=smoothstep(.3,1,st.y);
    float tongueWidth=halfWidth*(.68+.17*sin(saturate(st.y)*3.14159));
    float tongueX=x/max(1,tongueWidth);
    float tube=sqrt(saturate(1-tongueX*tongueX));
    float tongueMask=min(tongueWidth-ax,tipY-y-(1-tube)*25*tongue);
    float protrude=smoothstep(-1.6,1.4,tongueMask)*roll*tongue;
    float u=213+clamp(lerp(st.x,tongueX,roll),-1,1)*(26+roll*5);
    float vv=239+128*saturate(st.y)+4*(1-tube)*roll;
    float3 oral=portrait(float2(u,vv),5).rgb;
    float3 lip=float3(.123,.072,.079);
    oral=lerp(oral,lip,smoothstep(.74,1.02,abs(tongueX))*smoothstep(.12,.53,st.y));
    oral=lerp(lip,oral,smoothstep(-.2,3.3,max(rim,tongueMask*roll*tongue)));
    oral*=.58+.42*smoothstep(.02,.60,jaw);
    return lerp(coat,float4(oral,1),max(coverage,protrude));
}
// The free ear has its own rigid frame, hinged at the fold. Build the mask
// in the unrotated portrait, not on the final screen where the brow moves.
float flapMask(float2 q,float side) {
    float x=side<0?q.x:410-q.x;
    float seam=128-.217*q.y-10*smoothstep(98,170,q.y)
               -12*smoothstep(158,202,q.y);
    return (1-smoothstep(seam-3,seam+3,x))*(1-smoothstep(186,201,q.y));
}
float4 earLayer(float2 q,float4 face) {
    float side=q.x<206?-1:1;
    float lag=side<0?pose.y:pose.z;
    if(abs(lag)<.0001 || q.y>263 || abs(q.x-205)<40)return face;
    float2 root=float2(205+side*91,67);
    float2 d=q-root;
    // The outside ear opens out, while the opposite ear folds in over the cheek.
    float swing=lag*(.80-.15*side*sign(lag));
    float2 local=root+cos(swing)*d+sin(swing)*float2(d.y,-d.x);
    float4 moving=portrait(local,0)*flapMask(local,side);
    float4 still=face*(1-flapMask(q,side));
    // A narrow dark rim of fur behind the hinge covers the attachment.
    float2 bridge=(q-float2(205+side*70,118))/float2(64,89);
    float2 fold=(q-root)/float2(27,47);
    float under=(1-smoothstep(.82,1,min(dot(bridge,bridge),dot(fold,fold))))*(1-still.a);
    float4 fur=portrait(float2(205+side*31,76)+.19*d,0);
    still+=float4(.74*fur.rgb,fur.a)*under;
    float4 both=moving+still*(1-moving.a);
    return lerp(face,both,smoothstep(.0,.12,abs(lag)));
}
float4 pupPart(float2 uv,float part,float heightValue) {
    if(part>8.5) {
        float s=.46*dogShade(uv,float2(.497,.53),float2(.53,.48))
               +.30*dogShade(uv,float2(.695,.686),float2(.31,.258))
               +.25*dogShade(uv,float2(.206,.526),float2(.238,.21));
        return float4(.065,.117,.052,1)*s;
    }
    float4 c;
    if(part>7.5) {
        float2 q=(uv-crop.xy)*float2(408,448);
        if(crop.z>1.1){
            q-=float2(72,42);
            // Project the skull, cheeks and long muzzle at different depths.
            // Floppy ear tips trail the roots and overrun the stopping head.
            float ear=smoothstep(101,153,abs(q.x-207))*(1-smoothstep(145,208,q.y));
            // Inertia increases from the whisker roots to the tips. The
            // nose and eye line remain locked to the turning skull.
            float freeHair=smoothstep(233,367,q.y);
            q.x+=pose.w*freeHair*87;
            q.y+=pose.w*freeHair*(212-q.x)*.26;
            float breadth=(q.x-208)/193;
            float cranium=sqrt(saturate(1-.89*breadth*breadth));
            float muzzle=1-smoothstep(.33,1.25,length((q-float2(211+94*pose.x,257))/float2(147,123)));
            float depth=56*cranium*(1-.72*ear)+39*muzzle;
            q.x-=sin(pose.x)*depth;
            q.x+=.42*(q.x-208)*(1-cos(pose.x));
            q.y+=6*pose.x*breadth-jointA.x*(7*cranium+10*muzzle);
        }
        if(view.w<0) c=yawn(q,-view.w,crop.y);
        else {
            float2 axis=float2(145,94);
            float2 rel=q-axis;
            float angle=crop.x*(1-smoothstep(101,163,q.x))*(1-smoothstep(148,221,q.y));
            float2 local=axis+cos(angle)*rel+sin(angle)*float2(rel.y,-rel.x);
            if(crop.z>1.1 && jointA.y>.5) {
                // A continuous fold field pins the ear to the skull. Sample the
                // lids AFTER the ear, also when its angular velocity reverses.
                float side=local.x<206?-1:1;
                float drag=side<0?pose.y:pose.z;
                float2 root=float2(205+side*91,67);
                float2 delta=local-root;
                float free=smoothstep(79,154,abs(local.x-205))*(1-smoothstep(131,191,local.y));
                float angle=free*drag*(.80-.15*side*sign(drag));
                local=root+cos(angle)*delta+sin(angle)*float2(delta.y,-delta.x);
            }
            c=portrait(local,0);
            if(view.w>0) c=pupEyes25(local,c,view.w*.5);
            if(crop.z>1.1 && jointA.y<.5)c=earLayer(local,c);
        }
    } else {
        float2 p=uv*float2(1199,1312);
        c=paint.Sample(linearClamp,uv);
        if(part>6.5){
            float thorax=smoothstep(310,441,p.x)*(1-smoothstep(558,610,p.x))
                         *(1-smoothstep(181,285,p.y));
            c*=thorax;
        } else {
            // Carry the grey shoulder round to the back of the lifted head. The
            // fur at the base of the neck stays behind the independently drawn cheek.
            float2 neck=float2(p.x-103,p.y+12+.65*(p.x-600));
            float4 fur=paint.SampleLevel(linearClamp,neck/float2(1199,1312),view.z+.9);
            fur.rgb*=1-.32*smoothstep(598,690,p.x);
            float bridge=smoothstep(586,619,p.x)*(1-smoothstep(730,769,p.x))
                          *(1-smoothstep(190,254,p.y));
            c=lerp(c,fur,bridge);
            float edge=126-42*smoothstep(592,700,p.x)+184*smoothstep(690,769,p.x)
                         +38*smoothstep(933,988,p.x);
            c*=1-smoothstep(591,609,p.x)*(1-smoothstep(edge,edge+4,p.y));
            float chin=dogShade(p,float2(843,355),float2(187,62));
            c.rgb*=1-(.36-.0039*heightValue)*chin;
            // The paws settle into the existing meadow. Small clumps of blades
            // interrupt the edge only where the animal touches the ground.
            float foot=417-7*smoothstep(273,440,p.x)+20*smoothstep(507,689,p.x)
                       +10*smoothstep(760,897,p.x)-11*smoothstep(913,1020,p.x);
            float d=foot-p.y;
            float u=p.x+.39*d+7*sin(.065*p.x+.02*d);
            float tuft=saturate(.51+.42*cos(u*.035)+.16*sin(u*.102));
            float blade=saturate(.48+.36*sin(.61*u)+.28*cos(u*.957));
            float grass=(1-smoothstep(-2,2,d-(22*tuft*blade-3)))*smoothstep(.25,.7,tuft);
            float3 green=lerp(float3(.184,.331,.093),float3(.62,.78,.12),
                         saturate(.52+.27*sin(.015*u)+.19*sin(.14*u)+.014*d));
            c.rgb=lerp(c.rgb,green*c.a,grass*.91);
        }
    }
    c.rgb*=float3(1.035,1.038,1.012);
    return c;
}
// Layers 16/17 are the head and carapace, 18 the submerged limbs, 19 the
// reflected image. The waterline is in world units, independent of the pivot.
float4 turtleWater(Interpolated i) {
    float2 p=i.world;
    float w=sin(.043*p.x+.008*p.y+frame.x*7)+.67*sin(.086*p.x-.044*p.y-frame.x*9);
    float turtleLine=view.w+1.65*w;
    float dx=(p.x-position.x)/172;
    if(frame.z>16.5 && frame.z<17.5)turtleLine-=9*dx*dx;
    float d=p.y-turtleLine;
    float beam=sin(.415*p.y-.013*p.x+frame.x*6+.82*w);
    float2 bend=float2(1.4*w+beam,.71*beam+.4*w);
    if(frame.z>18.5){
        float2 st=i.uv+float2(3.4*bend.x,5*beam)/position.zw;
        float4 reflected=paint.Sample(linearClamp,st);
        float band=smoothstep(-.54,.9,beam+.39*w);
        return reflected*float4(.58,.88,1,1)*band*smoothstep(-1,3,d)*(1-smoothstep(5,68,d));
    }
    float under=(frame.z>17.5)?1:smoothstep(-1.8,2.8,d);
    float4 c=paint.Sample(linearClamp,i.uv+bend*(under/position.zw));
    float film=smoothstep(0,68,d);
    float3 filtered=c.rgb*float3(.53,.87,.99)+c.a*float3(.01,.085,.16);
    c.rgb=lerp(c.rgb,filtered,under);
    float edge=(frame.z>17.5)?0:1-smoothstep(.15,2.65,abs(d+.95));
    c.rgb+=c.a*float3(.52,.73,.76)*edge*(.67+.29*beam);
    return c*(1-under*(.19+.33*film-.039*beam));
}
// Analytic, orthographic swallow. The torso and head are ellipsoids. Each
// wing has a shoulder, wrist and swept primaries, with per-pixel occlusion.
struct SwallowHit { float4 premul; float depth; };
void swCoat(inout SwallowHit h,float distanceToEdge,float aa,float z,float3 col) {
    float coverage=smoothstep(-aa,aa,distanceToEdge);
    float overFront=smoothstep(-.78,.78,z-h.depth);
    float m=coverage*(1-h.premul.a*(1-overFront));
    h.premul=float4(h.premul.rgb*(1-coverage*overFront)+col*m,
                    h.premul.a+(1-h.premul.a)*coverage);
    h.depth=lerp(h.depth,max(h.depth,z),smoothstep(.035,.46,coverage));
}
void swCore(inout SwallowHit h,float2 p,float aa,float3 f,float3 u,float3 center,
            float halfLen,float radius,float head) {
    float2 d=p-center.xy;
    float pitch2=radius*radius/(halfLen*halfLen)-1;
    float denom=1/(1+pitch2*f.z*f.z);
    float k=dot(d,f.xy);
    float d2=max(0,dot(d,d)+pitch2*denom*k*k);
    float z=-pitch2*k*f.z*denom+sqrt(max(0,(radius*radius-d2)*denom));
    float3 surface=float3(d,z);
    float under=-dot(surface,u)/radius;
    float forward=dot(surface,f)/halfLen;
    float3 blue=float3(.17,.245,.356)+.118*saturate(dot(surface,u)/radius);
    float3 chest=lerp(float3(.555,.618,.667),float3(.974,.955,.896),saturate(forward+.47));
    chest=lerp(chest,float3(.678,.38,.248),head);
    float band=under-.58*head+.15*forward;
    float3 color=lerp(blue,chest,smoothstep(-.16,.19,band));
    color*=.74+.28*saturate(.62-.31*surface.y/radius-.15*d.x/radius);
    color*=.89+.11*smoothstep(0,max(.5,aa*1.5),radius-sqrt(d2));
    color+=.092*saturate(-d.y/radius);
    swCoat(h,radius-sqrt(d2),aa,z+center.z,color);
}
void swStroke(inout SwallowHit h,float2 p,float aa,float3 a,float3 b,
              float baseR,float endR,float3 col) {
    float2 seg=b.xy-a.xy;
    float t=saturate(dot(p-a.xy,seg)/max(.05,dot(seg,seg)));
    float3 point3=lerp(a,b,t);
    float dist=lerp(baseR,endR,t)-length(p-point3.xy);
    swCoat(h,dist,aa,point3.z,col);
}
void swFeather(inout SwallowHit h,float2 p,float aa,float3 f,float3 u,
               float3 a,float3 b,float3 normal,float outer) {
    // Sweep a foil along each of the two bones. Even edge-on, a folded
    // wing retains the thickness of its leading edge.
    float3 bone=b-a;
    float2 v=bone.xy;
    float inv=rsqrt(max(.81,dot(v,v)));
    float2 crossV=float2(-v.y,v.x)*inv;
    float xChord=dot(crossV,f.xy);
    float t=saturate(dot(p-a.xy,v)*inv*inv);
    float curve=t*(1-t);
    float sweep=outer*curve*7.25;
    float3 mid=a+t*bone+sweep*f;
    float projected=abs(xChord);
    float span=lerp(6.4-.9*t+3.8*curve,5.5*(1-t)+2.8*curve,outer);
    float thick=span*projected+(1.09-.87*outer*t)*(1-projected);
    float2 delta=p-mid.xy;
    float radius=length(delta);
    float chord=dot(delta,crossV)*xChord/(max(.03,projected)*max(.25,thick));
    float edge=thick-radius;
    float underside=smoothstep(-.36,.36,-normal.z);
    float3 back=lerp(float3(.202,.276,.396),float3(.37,.441,.546),underside);
    float3 feather=lerp(float3(.31,.38,.483),float3(.638,.671,.697),underside);
    float3 color=lerp(back,feather,saturate(.28-.76*chord+.14*outer));
    float quills=.50+.50*cos((t+.08*chord)*lerp(32,56,outer));
    float fringe=1-smoothstep(-.88,.23,chord);
    color+=.11*fringe*quills;
    color+=.086*smoothstep(.47,.98,chord);
    color*=.83+.17*smoothstep(-.04,.49,edge);
    float z=mid.z+clamp(chord,-1,1)*span*f.z;
    swCoat(h,edge-.24*fringe*quills,aa,z,color);
}
float4 swallow25(Interpolated i) {
    float2 p=(i.world-position.xy)*88/position.z;
    float aa=clamp(1.65*exp2(view.z)*88/position.z,.56,3.8);
    float4 sn=sin(crop),cs=cos(crop);
    float3 f=float3(cs.x*cs.y,-sn.y,sn.x*cs.y);
    float3 horizontal=float3(-sn.x,0,cs.x);
    float3 zenith=float3(-sn.y*cs.x,-cs.y,-sn.y*sn.x);
    float3 r=horizontal*cs.z+zenith*sn.z;
    float3 u=zenith*cs.z-horizontal*sn.z;
    float w=view.w, sw=sin(w),cw=cos(w);
    SwallowHit h;
    h.premul=0;
    h.depth=-90;
    float3 tail=-f*8+u*.36;
    float3 throat=lerp(float3(.15,.205,.313),float3(.288,.362,.438),saturate(.43-.61*u.z));
    swStroke(h,p,aa,tail,-18*f+.98*u,2.05,1.18,throat);
    [unroll] for(int signIdx=0;signIdx<2;signIdx++) {
        float3 side=signIdx==0?r:-r;
        float3 fork=-16*f+side*2.34+u*.86;
        swStroke(h,p,aa,tail+side*.9,fork,1.94,1.73,throat+.042);
        swStroke(h,p,aa,fork,-28.8*f+side*6.71+u*1.58,1.46,.045,throat-.043);
    }
    swCore(h,p,aa,f,u,f*1.34,12.84,4.33,0);
    swCore(h,p,aa,f,u,f*10.6+u*1.42,4.14,3.36,1);
    swStroke(h,p,aa,12.77*f+1.08*u,17.02*f+.62*u,1.25,.045,float3(.117,.15,.212));
    [unroll] for(int j=0;j<2;j++) {
        float3 side=j==0?r:-r;
        float3 shoulder=f*3.18+side*2.3+u*.8;
        float3 wrist=shoulder+(side*cs.w+u*sn.w)*11.52-f*.85;
        float3 tip=wrist+(side*cw+u*sw)*20.82-f*(15.78+3.6*(sn.w-sw));
        swFeather(h,p,aa,f,u,shoulder,wrist,u*cs.w-side*sn.w,0);
        swFeather(h,p,aa,f,u,wrist,tip,u*cw-side*sw,1);
    }
    return h.premul;
}

// Project a tapered bone onto the view plane. Retain the lateral component
// and depth of its surface normal so the coat catches light as the joints fold.
float3 dogBone27(float2 p,float2 a,float2 b,float r,float r1){
    float2 ab=b-a;
    float t=saturate(dot(p-a,ab)/max(.001,dot(ab,ab)));
    float2 d=p-a-t*ab;
    float radius=lerp(r,r1,t);
    float z=sqrt(saturate(1-dot(d,d)/(radius*radius)));
    return float3(radius-length(d),d.x/radius,z);
}
float3 join27(float3 a,float3 b,float r){
    float w=saturate(.5+.5*(a.x-b.x)/r);
    return lerp(b,a,w)+float3(w*(1-w)*r,0,0);
}
float4 dogTail27(float2 p) {
    // Closest point on a gently curved, tapering tail. Two Newton iterations
    // give a continuous tangent from the tail set all the way to the tip.
    float2 ab=jointA.zw-jointA.xy, ac=jointB.xy-jointA.xy;
    float2 q=p-jointA.xy;
    float2 k=ac-2*ab;
    float t=saturate(dot(q,ac)/max(1,dot(ac,ac)));
    [unroll]for(int m=0;m<3;m++){
        float2 dir=2*(ab+k*t);
        float2 diff=t*(2*ab+k*t)-q;
        t=saturate(t-dot(diff,dir)/max(2500,dot(dir,dir)+2*dot(diff,k)));
    }
    float2 tangent=normalize(ab+k*t+float2(.001,.001));
    float2 delta=q-t*(2*ab+k*t);
    float lateral=dot(delta,float2(-tangent.y,tangent.x));
    float radius=lerp(46,13,t)+4*sin(t*3.14159);
    float comb=.44*sin(lateral*.7+17*t)+.38*cos(.25*lateral+8*t)+.36*sin(lateral*1.73+12*t);
    float edge=radius-length(delta)+comb*2.1;
    float2 uv=float2(519-124*t,261+.9*lateral);
    float3 c=paint.SampleLevel(linearClamp,uv/float2(1199,1312),max(.0,view.z+.63)).rgb;
    c*=.75+.24*sqrt(saturate(1-dot(delta,delta)/(radius*radius)))-.16*lateral/radius+.063*comb;
    c+=float3(.51,.371,.134)*(1-smoothstep(1,9,edge))*saturate(.59-lateral/radius);
    return float4(c,1)*smoothstep(-1.6,1.6,edge);
}
float4 dogNeck27(float2 p) {
    float3 neck=dogBone27(p,jointA.xy,jointA.zw,103+32*pose.z,106+9*pose.z);
    float2 coord=p-jointA.xy;
    if(jointB.x>.5)neck=dogBone27(p,jointA.xy,jointA.zw,70+24*pose.z,87+19*pose.z);
    float edge=neck.x+1.9*sin(.4*coord.x+.27*coord.y)+1.8*cos(.31*coord.x-.12*coord.y);
    float mask=smoothstep(-2,2,edge)*smoothstep(0,43,coord.x);
    if(jointB.x>.5) {
        // Cap the neckline with geometry. The shoulder edge is behind the ear.
        float width=jointB.y;
        float end=edge;
        mask=smoothstep(-1.7,1.7,min(end,344*width-length(coord-float2(54,20))));
    }
    float2 fur=float2(480,245)+coord*float2(.51,.66);
    float3 color=paint.SampleLevel(linearClamp,clamp(fur,float2(403,161),float2(635,390))/float2(1199,1312),max(0,view.z+.7)).rgb;
    float3 rim=float3(.88,.59,.29);
    color=lerp(color,rim,(1-smoothstep(0,10,edge))*smoothstep(30,75,-coord.y)*.7);
    color*=1-.39*smoothstep(-22,194,coord.x);
    if(jointB.x<.5)mask*=1-smoothstep(37,97,coord.y);
    return float4(color,1)*mask;
}
float4 dogLeg27(float2 p) {
    float2 top=jointA.xy,knee=jointA.zw,wrist=jointB.xy,paw=jointB.zw;
    float front=coat27.x,farLeg=coat27.y,roll=coat27.z;
    float open=coat27.w;
    float s=lerp(pose.w,pose.z,front);
    float size=(1-(.137-.045*front)*farLeg)*(.002+.998*open);
    // The front legs take weight at the elbows, the rear legs at the
    // stifle and hocks. Both the shafts and the furnishings carry volume.
    float3 a=dogBone27(p,top,knee,lerp(147,128,front)*size,lerp(103,84,front)*size);
    float3 b=dogBone27(p,knee,wrist,lerp(85,79,front)*size,65*size);
    float3 c=dogBone27(p,wrist,paw+float2(-20,-4),65*size,59*size);
    float2 rel=(p-paw)/size;
    float3 toe=dogBone27(rel*float2(.68,1.04),float2(-10,-4),float2(16,0),51,46);
    toe.x*=size;
    float3 skin=join27(join27(a,b,32*size),join27(c,toe,13*size),20*size);
    float2 at=p-top;
    float down=saturate((p.y-top.y)/max(50,paw.y-top.y));
    float off=at.x+.22*at.y+.00036*at.y*at.y+roll*9*(1-down);
    float comb=.52*sin(.214*off+sin(.049*at.y))+.36*cos(.67*off+.12*at.y)+.16*sin(1.71*off);
    float edge=skin.x+comb*(3+4*abs(roll)*(1-down));
    float aa=max(1,exp2(view.z)*1.55);
    // The radius floor keeps the normal finite. Retract the last sliver of
    // fur beyond the AA width before the host stops issuing the folded leg.
    edge-=(aa+5+4.5*abs(roll))*(1-smoothstep(0,.06,open));
    float mask=smoothstep(-aa,aa,edge);
    if(mask<=0)return 0;
    float across=at.x-lerp(0,wrist.x-top.x,down);
    float2 stripe=float2(492+79*sin(.0074*across)+9*sin(.021*at.y),217+.42*at.y+5*sin(.043*at.x));
    stripe=clamp(stripe,float2(405,161),float2(610,382));
    float3 gray=paint.SampleLevel(linearClamp,stripe/float2(1199,1312),max(0,view.z+.65)).rgb;
    float2 wool=float2(128+40*sin(.0117*across)+6*sin(.045*at.y)+1.2*comb,
                       215+down*86+6*sin(at.x*.05+.021*at.y));
    float3 silver=portrait(wool,0).rgb;
    float stocking=smoothstep(.32-.05*front,.89-.07*front,down+.031*comb);
    stocking*=.74+.26*s;
    float3 color=lerp(gray,silver,stocking*.92);
    float thread=sin(.55*off+.39*sin(.18*at.y))+cos(1.1*off-.16*at.y);
    float lighting=.74+.29*skin.z-.134*skin.y+.042*comb+.018*thread;
    color*=lighting*(.996-.105*smoothstep(0,1,1-skin.z));
    color+=float3(.24,.145,.043)*smoothstep(.74,1,-skin.y)*(.50+.50*s)*(1-farLeg);
    float2 source=float2(886,389)+float2(rel.x*1.12,rel.y*.99);
    float4 pad=paint.SampleLevel(linearClamp,source/float2(1199,1312),max(0,view.z+.88));
    color=lerp(color,pad.rgb,smoothstep(-53,-8,rel.y)*smoothstep(.93,1,pad.a));
    float fluff=1-smoothstep(-17,57,rel.y);
    color*=1-.064*fluff*(1-smoothstep(-1,1,skin.y));
    color*=1-.31*farLeg;
    // Conceal the upper leg with coat colour only, never a translucent limb.
    float reach=smoothstep(-18,114,at.y+at.x*.06+comb*8);
    float2 coatUV=float2(472+97*sin(at.x*.00533),232+103*sin(at.y*.00582)+3*sin(.041*at.x));
    float3 attached=paint.SampleLevel(linearClamp,coatUV/float2(1199,1312),max(0,view.z+.63)).rgb;
    color=lerp(attached*(1-.28*farLeg),color,reach);
    // The top of the hip and the scapula are curved in projection.
    float2 cap=float2(at.x,min(0,at.y)*lerp(1.42,1.13,front));
    float capEdge=lerp(147,128,front)*size-length(cap)+comb*2;
    mask=smoothstep(-aa,aa,min(edge,capEdge+max(at.y,0)*2));
    float2 hipUV=float2(245+143*sin(at.x*.00651)+comb,249+85*sin(.00772*at.y)+5*sin(.037*at.x));
    float4 hip=paint.SampleLevel(linearClamp,hipUV/float2(1199,1312),max(0,view.z+.79));
    float coatLight=saturate(.40-.0049*at.x-.0034*at.y);
    float hipEdge=1-smoothstep(1,17,min(capEdge,edge));
    float3 thigh=hip.rgb*(.84+.16*skin.z)+float3(.52,.32,.102)*hipEdge*coatLight;
    color=lerp(color,thigh,(1-front)*(1-farLeg)*(1-smoothstep(12,115,at.y+comb*12))*smoothstep(.78,.98,hip.a));
    // Folded end points are inside the existing coat; roll the underside
    // around the toes instead of fading a second set of paws into view.
    float2 foldUV=p+float2(lerp(307,872,front)-paw.x,lerp(374,388,front)-paw.y);
    if(farLeg>.5)foldUV.x+=lerp(43,185,front);
    float4 felt=paint.SampleLevel(linearClamp,clamp(foldUV,float2(96,160),float2(1160,438))/float2(1199,1312),max(0,view.z+.9));
    float fold=(1-smoothstep(.36,1,open))*smoothstep(.91,1,felt.a);
    color=lerp(color,felt.rgb,fold);
    color*=1-.14*smoothstep(.48,1,open)*reach*(1-smoothstep(0,4.1,edge));
    return float4(color,1)*mask;
}
// Each cross-section is a solid oval with a deep brisket. Its upper edge
// stays under the painted ridge, its lower edge rolls out from the grass.
// Support changes the extent of the section, never the material's opacity.
float4 thorax30(float2 q,float lift,float roll,float breath,float s,float plant) {
    float x=q.x;
    float ribs=smoothstep(234,580,x);
    float spine=162-17*ribs;
    float sternum=413+65*ribs-16*smoothstep(642,816,x)+4.5*breath*ribs;
    float grow=1-(1-smoothstep(0,.82,s))*(1-smoothstep(0,.97,plant));
    float top=lerp(207,spine,grow);
    float floorY=lerp(342,sternum,grow);
    float center=.5*(top+floorY);
    float radius=.5*(floorY-top);
    float cap=(x-clamp(x,235,620))/(x<235?lerp(67,155,grow):lerp(15,194,grow));
    float v=(q.y-center)/radius;
    float d2=v*v+cap*cap;
    float z=sqrt(saturate(1-d2));
    float strand=x+.23*q.y+roll*7*smoothstep(193,451,q.y);
    float tufts=.57*sin(.27*strand)+.32*cos(.86*strand+.21*q.y)+.25*sin(.47*strand-.31*q.y);
    float edge=(1-sqrt(d2))*radius+tufts*(2+5*smoothstep(.42,1,v));
    float a=smoothstep(-2.2,2.2,min(edge,424+tufts*3-(q.y-lift)));
    float2 uv=float2(434+.47*(x-404)+tufts*1.6,242+v*72+sin(.055*x)*5);
    float3 color=paint.SampleLevel(linearClamp,clamp(uv,float2(165,151),float2(588,362))/float2(1199,1312),max(0,view.z+.64)).rgb;
    color*=.78+.24*z-.113*v+.051*tufts;
    color+=float3(.19,.118,.054)*smoothstep(.88,1,-v);
    float3 furnishings=portrait(float2(146+59*sin(.009*x)+tufts*2,265+75*v),0).rgb;
    color=lerp(color,furnishings*float3(.67,.66,.67),.70*ribs*smoothstep(.57,.99,v+.06*tufts));
    return float4(color,1)*a;
}
float4 dogBack27(float2 p) {
    float front=pose.z,rear=pose.w;
    float spine=smoothstep(272,715,p.x);
    float roll=lerp(jointA.y,jointA.x,spine);
    float lift=lerp(coat27.z*rear,coat27.y*front,spine);
    float s=lerp(rear,front,spine);
    float dy=lift+roll*8+jointA.z*3.7*spine*s;
    float2 q=p+float2(-lerp(66*rear,7*front,spine)-11*roll,dy);
    q.x+=roll*.042*(q.y-243);
    float fuzz=sin(.23*q.x+.14*q.y)+.54*sin(.72*q.x-.5*q.y);
    q.y+=roll*(fuzz*1.18+3*sin(.065*q.x+.022*q.y));
    // Deeper muscular shoulder, broader loin. Preserve the painted sunlit
    // hairs on the back, while the rib cage supplies the hanging coat.
    float2 at=q;
    at.y+=(1-smoothstep(109,337,q.y))*s*(30+12*spine);
    float farPaw=smoothstep(858,1018,at.x);
    float hand=lerp(jointB.y,jointB.w,farPaw);
    float plant=lerp(jointB.x,hand,smoothstep(367,579,at.x));
    float feet=smoothstep(496,806,at.x)*smoothstep(237,351,at.y);
    float fold=coat27.x;
    // The folded forepaw wraps below the rolling chest and into the
    // proximal leg. Its horizontal footprint shrinks inside the elbow.
    at.x+=fold*730*smoothstep(626,965,q.x)*smoothstep(170,265,q.y);
    at.y+=fold*132*smoothstep(604,797,q.x)*smoothstep(219,373,q.y);
    at+=feet*float2(lerp(204,222,farPaw)*hand,lerp(18,14,farPaw)*sin(3.141593*hand));
    float2 box=float2(1199,1312);
    float4 base=pupPart(at/box,6,jointA.w);
    float angle=.006*jointA.z*(1-s);
    float2 v=at-float2(606,282-jointA.z*5.2*(1-s));
    float2 chiffon=float2(606,282)+v*cos(angle)+float2(v.y,-v.x)*sin(angle);
    float4 breathing=pupPart(chiffon/box,7,jointA.w);
    float4 coat=breathing+base*(1-breathing.a);
    float3 underChest=paint.SampleLevel(linearClamp,(float2(467,226)+clamp(q-float2(722,274),-97,86)*.7)/box,max(0,view.z+.77)).rgb;
    float rollIn=fold*smoothstep(579,715,q.x)*smoothstep(199,270,q.y);
    coat.rgb=lerp(coat.rgb,underChest*coat.a,rollIn);
    // Slide the folded forearms underneath the chest. Trim to a moving
    // geometric edge without erasing any part of the new rib volume.
    float gather=1-(1-plant)*(1-s);
    float belly=338+29*smoothstep(273,559,q.x)-114*smoothstep(578,835,q.x);
    float rim=lerp(456,belly+fuzz*1.8,smoothstep(0,.9,gather));
    float hock=jointB.z*smoothstep(52,118,q.x)*(1-smoothstep(346,469,q.x));
    float curl=lerp(457,331+fuzz*2.1-27*smoothstep(142,313,q.x),hock);
    rim=min(rim,curl);
    float3 flank=paint.SampleLevel(linearClamp,(float2(457,257)+float2(.38*(q.x-290),.43*(q.y-232)))/box,max(0,view.z+.7)).rgb;
    coat.rgb=lerp(coat.rgb,flank*coat.a,hock*smoothstep(266,334,q.y));
    float right=lerp(1205,719,fold);
    float left=lerp(-3,126,smoothstep(0,.62,rear))*smoothstep(177,329,q.y);
    float trim=min(min(rim-q.y,right-q.x),min(455-at.y,1197-at.x));
    trim=min(trim,min(q.x-left,at.y));
    coat*=smoothstep(-2,2,trim);
    float4 ribs=thorax30(q,dy,roll,jointA.z,s,plant);
    float support=coat27.w;
    float2 seat=(q-float2(408,276))*float2(.6,1);
    ribs*=smoothstep(-3,3,197*support-4-length(seat)+400*s);
    // At low head angles keep the underside of the cheek connected to the chest.
    float2 pad=(p-float2(913-76*fold,293-dy))*float2(.82,1);
    float seal=50*smoothstep(0,.66,support)*(1-smoothstep(.03,.31,front));
    float padMask=smoothstep(-2,2,seal-3-length(pad));
    ribs+=float4(underChest*.73,1)*(padMask*(1-ribs.a));
    // Both volumes are opaque. Mix the pigments only where they meet.
    // Occlusion is a geometric union even in a folded elbow or haunch.
    float wrap=smoothstep(222,338,q.y)*smoothstep(178,391,q.x);
    float blend=wrap*smoothstep(0,.89,gather);
    float4 c=lerp(coat+ribs*(1-coat.a),ribs+coat*(1-ribs.a),blend);
    c.rgb*=1-.17*dogShade(q,float2(740,216),float2(164,150))*front;
    return c;
}
// A freshwater turtle in body coordinates (nose, flank, up). The 252 x 232
// footprint contains a lit carapace and independently articulated limbs.
struct ShoreHit {float3 color; float depth,alpha;};
void shoreMix(inout ShoreHit h,float3 col,float z,float edge,float aa){
    float a=smoothstep(-aa,aa,edge);
    float top=smoothstep(-.48,.48,z-h.depth);
    float m=a*(1-h.alpha*(1-top));
    h.color=h.color*(1-a*top)+m*col;
    h.depth=lerp(h.depth,max(h.depth,z),smoothstep(.02,.27,a));
    h.alpha+=a*(1-h.alpha);
}
void shoreJoint(inout ShoreHit h,float3 p,float3 v,float3 sun,float aa,
                float3 a,float3 b,float r,float q,float3 tint){
    float3 l=b-a,t=l-v*dot(v,l);
    float s=saturate(dot(p-a,t)/max(.01,dot(t,t)));
    float3 mid=a+l*s;
    float rad=lerp(r,q,s),d=dot(mid,v);
    float3 side=p-mid+d*v;
    float far2=dot(side,side);
    float rise=sqrt(max(0,rad*rad-far2));
    float ld=dot((side+v*rise)/rad,sun);
    float3 col=tint*(.58+.23*smoothstep(-.24,.16,ld)+.29*saturate(ld));
    col+=float3(.26,.21,.12)*smoothstep(.64,.92,ld);
    col*=.65+.35*smoothstep(.1,aa+1,rad-sqrt(far2));
    shoreMix(h,col,d+rise,rad-sqrt(far2),aa);
}
void shoreLeg(inout ShoreHit h,float3 p,float3 v,float3 sun,float aa,
              float fore,float side,float beat,float drive,float wet,float yaw){
    float f=frac(beat+(fore*side>0?.25:.75));
    float swing=smoothstep(0,.5,f)-smoothstep(.5,1,f);
    float lift=sin(3.14159265*saturate(f*2));
    float3 root=float3(fore*35,side*21,21);
    float3 elbow=float3(fore*(31+4*drive*(swing-.5)),side*42,17+drive*lift*7);
    float3 toe=float3(fore*45+(swing-.5)*drive*(22+wet*21+side*yaw*19),
                      side*(49+wet*(9-16*lift)-drive*3*lift),3.2+lift*lift*drive*11+wet*drive*6);
    float3 hide=float3(.285,.304,.186);
    shoreJoint(h,p,v,sun,aa,root,elbow,11.5,8.5,hide*.84);
    shoreJoint(h,p,v,sun,aa,elbow,toe,9.2,6.1,hide);
    [unroll] for(int k=-1;k<=1;k++){
        float3 nail=toe+float3(fore*8+k*2,side*(4-k*3),-2.0);
        shoreJoint(h,p,v,sun,aa,toe,nail,2.8,.75,float3(.68,.61,.40));
    }
}
void shoreShell(inout ShoreHit h,float3 p,float3 v,float3 sun,float aa,float bob){
    float3 center=float3(0,0,20+bob),radii=float3(64,47,42);
    float3 u=(p-center)/radii,d=v/radii;
    float t=-dot(u,d)/dot(d,d);
    float3 closest=u+t*d;
    float z=t+sqrt(max(0,(1-dot(closest,closest))/dot(d,d)));
    float3 hit=u+z*d;
    float rim=hit.z*42;
    float3 n=normalize(hit/radii);
    float ld=dot(n,sun);
    float3 shell=lerp(float3(.195,.17,.098),float3(.493,.425,.205),smoothstep(-.6,.5,ld));
    shell+=float3(.17,.139,.074)*smoothstep(.28,.84,ld);
    // Vertebral plates, two flank rows, and a narrow marginal ring.
    float xx=hit.x*2.75;
    float ridge=abs(hit.y)-.388+.265*abs(frac(xx+.5)-.5);
    float gap=abs(frac(xx+(ridge>0?.48:0))-.5)*23;
    gap=min(gap,min(abs(ridge)*46,abs(rim-6.6)));
    float theta=atan2(hit.y,hit.x+.00001);
    if(rim<6.6){
        gap=min(abs(rim-6.6),abs(frac(theta*3.82)-.5)*13);
        shell*=float3(.74,.82,.89);
        shell+=.24*smoothstep(3,6.8,rim);
    }
    float grain=sin(17*gap*.24+2*sin(13*hit.y))+sin(37*hit.x+12*hit.z);
    float gloss=dot(n,normalize(sun+v));
    shell+=.016*grain+.052*sin(gap*1.14+theta*.59)*saturate(gap*.36);
    shell*=.56+.44*smoothstep(.02,.98,gap);
    shell+=float3(.21,.176,.089)*(1-smoothstep(.1,.85,abs(gap-1.35)))*saturate(.44+ld);
    shell+=float3(.417,.378,.286)*smoothstep(.886,.986,gloss)*smoothstep(.8,1.8,gap);
    float edge=min((1-length(closest))*47,rim+3);
    shell*=.55+.45*smoothstep(.2,1.3,edge);
    shoreMix(h,shell,z,edge,aa);
}
float4 shorePet(Interpolated i){
    float2 world=i.world,off=world-position.xy;
    float2 q=float2(dot(off,geometry.zw),dot(off,float2(-geometry.w,geometry.z)));
    [branch] if(abs(q.x)>115 || q.y>44 || q.y< -105)return 0;
    float a=crop.x,drive=crop.y,water=crop.z,neck=crop.w;
    float wet=smoothstep(-18,25,water);
    float2 dir=float2(cos(a),sin(a));
    float3 right=float3(dir.x,-dir.y,0),front=float3(dir.y,dir.x,0);
    float3 v=front*.882666+.47*float3(0,0,1);
    float3 p=q.x*right+q.y*(.47*front-float3(0,0,.882666));
    float3 sun=normalize(-.52*right+.14*front+float3(0,0,.91));
    float aa=max(.75,exp2(view.z)*1.25);
    float beat=view.w,yaw=frame.y*2-1;
    float bob=drive*(1.4+.83*cos(beat*12.56637061))+.52*sin(frame.x*9);
    ShoreHit h;h.color=0;h.depth=-200;h.alpha=0;
    shoreJoint(h,p,v,sun,aa,float3(-46,0,16),float3(-77,2.5*sin(beat*6.283185307)*drive,7),8,1,float3(.28,.26,.134));
    shoreJoint(h,p,v,sun,aa,float3(-35,0,19),float3(36,0,19),14,15,float3(.211,.201,.104));
    [unroll] for(int f=-1;f<=1;f+=2){
        [unroll] for(int s=-1;s<=1;s+=2)shoreLeg(h,p,v,sun,aa,f,s,beat,drive,wet,yaw);
    }
    shoreShell(h,p,v,sun,aa,bob);
    float3 cheek=float3(.403,.411,.216);
    float3 head=float3(76+neck*4+3*sin(beat*6.283185307)*drive,10*yaw,34+neck*18+1.3*sin(beat*12.56637061)*drive+bob);
    float3 basePt=float3(47,1,17+bob),chin=lerp(basePt,head,.52)-float3(0,0,4);
    shoreJoint(h,p,v,sun,aa,basePt,chin,13,11,cheek*.79);
    shoreJoint(h,p,v,sun,aa,chin,head,11.7,13,cheek*.97);
    shoreJoint(h,p,v,sun,aa,head-float3(6,0,0),head+float3(11,0,0),16.3,11.8,cheek);
    [unroll] for(int j=-1;j<=1;j+=2){
        float3 eye=head+float3(6,12*j,5);
        shoreJoint(h,p,v,sun,aa,head+float3(-14,13*j,2),eye,1.6,3,float3(.83,.75,.36));
        shoreJoint(h,p,v,sun,aa,eye,eye+float3(.1,0,.1),5.1,5.1,float3(.893,.751,.399));
        shoreJoint(h,p,v,sun,aa,eye+float3(1,j*2,0),eye+float3(1,j*2,1),3.9,3.9,float3(.042,.035,.021));
        float3 glint=eye+float3(1,5*j,1.9)-1.2*right;
        shoreJoint(h,p,v,sun,aa,glint,glint+float3(.22,0,0),1.18,1.18,float3(1,1,.93));
    }
    float4 c=float4(h.color,h.alpha);
    float r=sin(world.x*.082+frame.x*8)+.41*sin(world.y*.17-frame.x*15);
    float waterEdge=off.y+water-1.1*r;
    float waterMask=smoothstep(-1,2,waterEdge);
    c.rgb=lerp(c.rgb,c.rgb*float3(.46,.76,.88)+float3(.01,.092,.173)*c.a,waterMask);
    c.rgb+=c.a*float3(.4,.64,.65)*(1-smoothstep(.1,2.3,abs(waterEdge+.78)))*(.71+.16*r);
    c*=1-waterMask*(.22+.54*smoothstep(4,39,waterEdge));
    // Only darker foreground leaves from the original plate occlude the trail.
    float4 grass=paint.SampleLevel(linearClamp,world/float2(15360,4320),max(0,view.z));
    float foliage=smoothstep(.10,.225,grass.g-grass.r);
    float reeds=smoothstep(4750,4890,world.x)*(1-smoothstep(5200,5320,world.x));
    float mask=smoothstep(-31-51*reeds,-23-37*reeds,off.y)*foliage*(1-smoothstep(5220,5310,world.x));
    return c*(1-mask);
}

void ClipStage(Interpolated i) {
    if(frame.w>.5)clip(min(i.world,float2(15360,4320)-i.world));
}
float4 PupPixel(Interpolated i):SV_Target {
    ClipStage(i);
    if(frame.z>27.5)return dogTail27((i.world-float2(2400,3110))/1.08)*frame.y;
    if(frame.z>26.5)return dogNeck27((i.world-float2(2400,3110))/1.08)*frame.y;
    if(frame.z>24.5 && frame.z<26.5) {
        float2 dog=(i.world-float2(2400,3110))/1.08;
        if(frame.z>25.5)return dogLeg27(dog)*frame.y;
        return dogBack27(dog)*frame.y;
    }
    return pupPart(i.uv,frame.z,view.w)*frame.y;
}
float4 ShorePixel(Interpolated i):SV_Target {
    ClipStage(i);
    return shorePet(i);
}
float4 SwimPixel(Interpolated i):SV_Target {
    ClipStage(i);
    return turtleWater(i)*frame.y;
}
// pose.xyz on the ground and leaf passes holds the cached interval's
// origin, inverse span and the source LOD already baked into its first mip.
float3 SceneSky(float2 p,float level,bool useCache){
    [branch] if(useCache){
        float2 uv=float2((p.x-pose.x)*pose.y,p.y/576);
        float mip=max(0,level-pose.z);
        return lerp(skyCache.SampleLevel(linearClamp,uv,mip).rgb,
                    nextSkyCache.SampleLevel(linearClamp,uv,mip).rgb,pose.w);
    }
    return skyAt(p,level);
}
float4 KeyLeaves(float4 leaf,float3 sky,float amount) {
    float3 rgb=leaf.rgb/max(.003,leaf.a);
    float key=smoothstep(.43,.74,rgb.b)*(1-smoothstep(-.03,.115,max(rgb.r,rgb.g)-rgb.b));
    return float4(lerp(leaf.rgb,sky*leaf.a,key*amount),leaf.a);
}
// Reconstruct fractional train positions at native scale. Combine the two
// positive Catmull-Rom weights in the linear sampler. Drop the four small
// corner products and normalize, preserving DC. No negative lobes on alpha.
float4 TrainPixel(Interpolated i):SV_Target {
    ClipStage(i);
    float2 uv=i.uv;
    float4 base=paint.SampleLevel(linearClamp,uv,0);
    float mask=1-matte.SampleLevel(linearClamp,i.world/float2(15360,4320),view.z).g;
    [branch] if(base.a>0 && mask>0){
        float2 dim=position.zw*.5;
        float2 cell=uv*dim-.5;
        float2 f=frac(cell), center=floor(cell)+.5;
        float2 a=-.5*f*(1-f)*(1-f);
        float2 d=-.5*f*f*(1-f);
        float2 bc=1-a-d;
        float2 c=f*(.5+f*(2-1.5*f));
        float2 mid=(center+c/bc)/dim, lo=(center-1)/dim, hi=(center+2)/dim;
        float4 sum=paint.SampleLevel(linearClamp,mid,0)*(bc.x*bc.y)
            +paint.SampleLevel(linearClamp,float2(lo.x,mid.y),0)*(a.x*bc.y)
            +paint.SampleLevel(linearClamp,float2(hi.x,mid.y),0)*(d.x*bc.y)
            +paint.SampleLevel(linearClamp,float2(mid.x,lo.y),0)*(bc.x*a.y)
            +paint.SampleLevel(linearClamp,float2(mid.x,hi.y),0)*(bc.x*d.y);
        // Correct the colour only where the reconstruction is supported by
        // coverage. Bound the correction and preserve the silhouette exactly.
        float3 detail=(sum.rgb*base.a-base.rgb*sum.a)/max(sum.a,.25);
        base.rgb=clamp(base.rgb+clamp(detail,-.04*base.a,.04*base.a),0,base.a);
    }
    return base*(mask*frame.y);
}
float4 SpritePixel(Interpolated i):SV_Target {
    const float2 size=float2(15360,4320);
    float2 uv=i.uv;
    if (frame.w>.5 && (frame.z<3.5 || frame.z>4.5)) {
        clip(min(i.world,size-i.world));
    }
    if(frame.z<.5) return paint.Sample(linearClamp,uv)*frame.y;
    float2 p=i.world;
    if(frame.z==5 || frame.z==21){
        // Interpolate premultiplied cells before a single source-over. Key
        // each leaf pose independently while sharing one sky lookup.
        float4 a=paint.Sample(linearClamp,uv);
        float4 b=paint.Sample(linearClamp,uv+jointA.xy);
        [branch] if(frame.z==5 && (a.a+b.a)>0){
            float h=p.x<1750?575:(p.x<5350?955:1110);
            float amount=1-smoothstep(h-20,h+26,p.y);
            // KeyLeaves has a zero key below a blue/alpha ratio of .43.
            [branch] if(amount>0 && (a.b>.43*a.a || b.b>.43*b.a)){
                float3 sky=SceneSky(p*.5,view.z,pose.y>0);
                a=KeyLeaves(a,sky,amount);
                b=KeyLeaves(b,sky,amount);
            }
        }
        return lerp(a,b,jointA.z)*frame.y;
    }
    if(frame.z>19.5 && frame.z<20.5){
        float2 delta=crop.x+2*crop.z>1.0001?float2(-crop.x,crop.w):float2(crop.z,0);
        float4 a=paint.Sample(linearClamp,uv);
        float4 b=paint.Sample(linearClamp,uv+delta);
        return lerp(a,b,saturate(view.w))*frame.y;
    }
    if(frame.z>22.5 && frame.z<23.5)return swallow25(i)*frame.y;
    if(frame.z>11.5) {
        float4 c0=paint.Sample(linearClamp,uv);
        float4 c1=paint.Sample(linearClamp,uv+float2(crop.z,0));
        float4 c2=paint.Sample(linearClamp,uv+float2(0,crop.w));
        float4 c3=paint.Sample(linearClamp,uv+crop.zw);
        return lerp(lerp(c0,c1,view.w),lerp(c2,c3,view.w),frame.x)*frame.y;
    }
    float2 wp=p/size;
    float3 weights=matte.SampleLevel(linearClamp,wp,view.z).rgb;
    if(frame.z<2.5) return paint.Sample(linearClamp,uv)*(1-weights.y)*frame.y;
    if(frame.z<3.5){
        float3 delta=ripple(p,frame.x);
        float2 coord=uv+delta.xy/position.zw;
        float fade=saturate(min(coord.x,1-coord.x)*position.z*.24);
        return paint.SampleLevel(linearClamp,coord,view.z)*(1-weights.z)*weights.x*fade*frame.y;
    }
    // Non-panoramic display: a soft extension behind the full original composition.
    float2 borderUV=(uv-.5)*float2(.73,.97)+.5;
    return float4(paint.SampleLevel(linearClamp,borderUV,6.2).rgb*float3(.30,.38,.42),1);
}

// Shared by the sky and water. The origin and phase match the painted stage.
float4 SkyPixel(Interpolated i):SV_Target {
    float2 coordSky=float2(pose.x+i.uv.x*pose.y,i.uv.y*576);
    return float4(skyAt(coordSky,view.z),1);
}
float4 Ground(Interpolated i,bool useCache,bool nativeScale){
    // At exactly 7680 x 2160 each undistorted background lookup is
    // one-to-one. Water displacement still needs fractional sampling.
    if(!nativeScale)ClipStage(i);
    int3 pixel=int3(i.pos.xy,0);
    const float2 size=float2(15360,4320);
    float2 p=nativeScale?i.pos.xy*2:i.world;
    float2 wp=p/size;
    float3 col;
    [branch] if(p.y<1152){
        float4 land=nativeScale?skyline.Load(pixel):skyline.SampleLevel(linearClamp,p/float2(15360,1152),view.z);
        [branch] if(land.a>=1)return float4(land.rgb,1);
        if(nativeScale && useCache){
            int3 at=pixel-int3(pose.x,0,0);
            float3 air=lerp(skyCache.Load(at).rgb,nextSkyCache.Load(at).rgb,pose.w);
            return float4(over(air,land),1);
        }
        return float4(over(SceneSky(.5*p,view.z,useCache),land),1);
    }
    [branch] if(p.y<=1920)return float4(nativeScale?paint.Load(pixel).rgb:paint.SampleLevel(linearClamp,wp,view.z).rgb,1);
    float3 weights=nativeScale?matte.Load(pixel).rgb:matte.SampleLevel(linearClamp,wp,view.z).rgb;
    [branch] if(weights.x>.002){
        float3 w=ripple(p,frame.x);
        float2 v=wp+w.xy*weights.x/size;
        col=paint.SampleLevel(linearClamp,v,view.z).rgb;
        [branch] if(p.y>2480 && p.y<3930){
            float stripe=sin(.36*p.y-.0035*p.x+frame.x*3.0+.9*sin(p.x*.008-.081*p.y+frame.x*4.0));
            float fine=sin(.94*p.y+.008*p.x+frame.x*5+.75*cos(.014*p.x-.11*p.y+frame.x));
            float2 reflected=float2(.5*p.x,1888-.5*p.y)+w.xy*float2(.66,2.6);
            reflected+=float2(4*stripe,18*stripe+9*fine);
            float2 suv=reflected/float2(7680,576);
            float occ=skyline.SampleLevel(linearClamp,suv,view.z+1.1).a;
            float f=smoothstep(-8,120,reflected.y)*(1-smoothstep(486,575,reflected.y));
            [branch] if(occ<1 && f>0){
                float3 glints=col-paint.SampleLevel(linearClamp,v,max(3.6,view.z+1)).rgb;
                float3 sky=SceneSky(reflected,view.z+1.28,useCache);
                float3 tint=sky*float3(.66,.54,.35)+float3(.0,.277,.53);
                col=lerp(col,tint+glints*.94,f*(1-occ)*weights.x*(.72+.095*stripe+.06*fine));
            }
        }
        float crest=saturate((w.z-.48)*2.45);
        float flicker=sin(.013*p.x+.09*p.y+3*frame.x)+sin(.006*p.x-.07*p.y+frame.x);
        float light=.053*w.z+.125*crest*crest*saturate(flicker-.3);
        col+=weights.x*light*float3(.59,.84,.95);
    } else {
        col=nativeScale?paint.Load(pixel).rgb:paint.SampleLevel(linearClamp,wp,view.z).rgb;
    }
    return float4(col,1);
}
float4 BackgroundPixel(Interpolated i):SV_Target { return Ground(i,false,false); }
float4 CachedPixel(Interpolated i):SV_Target { return Ground(i,true,false); }
float4 NativePixel(Interpolated i):SV_Target { return Ground(i,false,true); }
float4 NativeCachedPixel(Interpolated i):SV_Target { return Ground(i,true,true); }
