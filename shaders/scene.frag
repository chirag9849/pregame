// scene.frag: one-pass blurry warehouse rave. Hall haze, strobes, shafts, hung cloth, bokeh, crowd. Linear HDR out.
in vec2 vUv; out vec4 oCol;
uniform vec2 uRes;
uniform float uTime,uFlash,uFlashPos,uBeams,uBass,uMid,uHigh,uKick,uEnergy,uBuild,uDrop,uHue,uColorAmt,uShakeX,uShakeY,uRoll,uZoom,
  uClothPhase,uClothAmp,uCrowd,uCrowdLift,uBeatPhase,uSpan,uSlow,uHaze,uCalm,
  uStage,uTop,uLeft,uRight,uBack,uStreak,uStreakSeed,uWash,uRed,uBlue,uSharp,uBalloon,uBalloonSeed;   // the separate lamps; uFlash is the brightest of them
uniform float uSweep,uSweepAmt;   // a wave along the roof: 0 = off, 0..1 = front to back, 0..-1 = back to front; brightness 0..1
uniform float uRoof0,uRoof1,uRoof2,uRoof3,uRoof4,uRoof5,uRoof6,uRoof7,uRoof8,uWall0,uWall1,uWall2,uWall3,uWall4,uWall5;   // single lamps: see Look in Director.cs
uniform float uFog;   // how much smoke has gathered in the hall: 0 = clear air, 1 = a full concert
const vec3 LAMP=vec3(1.0,0.80,0.58);

vec2 h12(float p){vec3 a=fract(vec3(p)*vec3(0.1031,0.1030,0.0973));a+=dot(a,a.yzx+33.33);return fract((a.xx+a.yz)*a.zy);}
float h21(vec2 p){vec3 a=fract(p.xyx*0.1031);a+=dot(a,a.yzx+33.33);return fract((a.x+a.y)*a.z);}
vec4 h24(vec2 p){vec4 a=fract(p.xyxy*vec4(0.1031,0.1030,0.0973,0.1099));a+=dot(a,a.wzxy+33.33);return fract((a.xxyz+a.yzzw)*a.zywx);}
float vn(vec2 p){vec2 i=floor(p),f=p-i;f=f*f*(3.0-2.0*f);
  return mix(mix(h21(i),h21(i+vec2(1.0,0.0)),f.x),mix(h21(i+vec2(0.0,1.0)),h21(i+vec2(1.0,1.0)),f.x),f.y);}
float ss(float a,float b,float x){x=clamp((x-a)/(b-a),0.0,1.0);return x*x*(3.0-2.0*x);} // edges may run either way
float smin(float a,float b,float k){float h=max(k-abs(a-b),0.0)/k;return min(a,b)-h*h*k*0.25;}
// Smoke that flows: two copies of it are carried back along slow swirls, which pulls it into threads, and faded over each other so it never smears out.
vec2 curl(vec2 p,float t){const float e=0.08;   // swirls without sources or sinks: the slope of a height field, turned by 90 degrees
  return vec2(vn(p+vec2(0.0,e)+t)-vn(p-vec2(0.0,e)+t),vn(p-vec2(e,0.0)+t)-vn(p+vec2(e,0.0)+t))/(2.0*e);}
vec2 air(vec2 p,float t){return 0.60*curl(p*1.1,t*0.03)+0.22*curl(p*2.9+7.0,t*0.05)+vec2(0.0,0.30);}
float flowSmoke(vec2 p,float t){
  float s=0.0,off=0.35*vn(p*2.0+3.0);                                             // off: not renewed everywhere at the same moment
  for(int i=0;i<2;i++){float ph=t*0.08+0.5*float(i)+off,f=fract(ph),k=floor(ph); vec2 q=p; for(int j=0;j<3;j++) q-=air(q,t)*(0.15+0.35*f);
    q+=vec2(k*3.7,k*1.9+float(i)*5.3); s+=(vn(q*2.0)*0.50+vn(q*4.3+1.7)*0.27+vn(q*9.1+4.1)*0.15+vn(q*19.0+8.3)*0.08)*(1.0-abs(2.0*f-1.0));}
  return s;
}
float smk(vec2 p,float s){return ss(0.35,0.67,flowSmoke(p*0.85+s*3.1,uTime));}   // s picks the layer
// tapered capsule
float cap(vec2 p,vec2 a,vec2 b,float ra,float rb){vec2 u=p-a,v=b-a;float h=clamp(dot(u,v)/dot(v,v),0.0,1.0);return length(u-v*h)-mix(ra,rb,h);}
vec3 tintOf(float h){vec3 w=max(cos(6.2832*(h-vec3(0.5,0.83,0.17)))+0.35,0.0);w/=w.x+w.y+w.z;
  return w.x*vec3(0.42,0.92,0.95)+w.y*vec3(1.0,0.66,0.70)+w.z*vec3(1.0,0.76,0.48);}

// Roof cloth, far to near. a = first hanging point, distance between them, height, sag; b = sag of the upper edge, width where it is gathered, depth (0 far..1 near), edge softness
void sheet(int i,out vec4 a,out vec4 b){
  if(i==0){a=vec4(-0.37,0.72,0.655,0.070);b=vec4(0.012,0.034,0.0,0.0016);}
  else if(i==1){a=vec4(0.10,0.95,0.745,0.125);b=vec4(0.020,0.045,0.2,0.0018);}
  else if(i==2){a=vec4(-0.52,1.10,0.830,0.175);b=vec4(0.030,0.060,0.4,0.0022);}
  else if(i==3){a=vec4(0.0,1.45,0.930,0.250);b=vec4(0.030,0.085,0.65,0.0035);}
  else {a=vec4(-0.875,1.75,1.060,0.250);b=vec4(0.020,0.140,1.0,0.0140);}
}

// Balloons, a rare guest: one or two cross the room, knocked up by the crowd, rising fast and floating down slowly. Dark against the fog, lit on whichever side a lamp fires.
vec3 balloons(vec3 c,vec2 g,vec3 col,float back,vec2 size,vec2 hands){   // size and height of the hands that knock it up, for a far and a near one
  if(uBalloon<=0.0) return c;
  for(int i=0;i<2;i++){
    float fi=float(i); vec4 z=h24(vec2(uBalloonSeed+fi*7.0,fi*3.0+9.0)); if(i==1&&z.y>0.4) break;                 // usually just one
    float n=3.0+2.0*z.x,ph=uBalloon*n+fi*0.45,k=floor(ph),f=ph-k; vec4 a=h24(vec2(k+uBalloonSeed,fi+20.0));
    float dep=fract(z.w*7.3+z.x*3.1),R=mix(size.x,size.y,dep)*(0.88+0.24*z.z),e=pow(f,0.62),dir=fract(uBalloonSeed*0.37)<0.5?-1.0:1.0;
    vec2 o=vec2(dir*mix(-1.05-fi*0.22,1.05+(1.0-fi)*0.1,uBalloon)+0.012*sin(uTime*1.7+fi),mix(hands.x,hands.y,dep)+R*17.0*(0.45+0.6*a.z)*4.0*e*(1.0-e));
    vec2 u=(g-o)/R; float d=length(u*vec2(1.0,0.96)); if(d>1.6) continue;
    float w=0.8*sin(uTime*0.6+fi*2.0)+(a.w-0.5)*2.0*f,s=sin(w),q=cos(w); vec2 v=mat2(q,s,-s,q)*u; float soft=mix(0.10,0.045,uSharp)*0.03/R*1.2;
    float kn=max(abs(v.x)-0.10*(v.y+1.18)*4.0*0.5-0.02,abs(v.y+1.05)-0.09),cov=max(ss(1.0+soft,1.0-soft,d),ss(0.05,-0.03,kn)); if(cov<0.003) continue;
    float nz=sqrt(max(1.0-d*d,0.0)); vec3 skin=z.w<0.45?vec3(1.0,0.95,0.90):z.w<0.72?vec3(1.0,0.42,0.34):vec3(0.55,0.80,1.0);
    float lit=uLeft*pow(max(-u.x*0.85+nz*0.25,0.0),1.5)+uRight*pow(max(u.x*0.85+nz*0.25,0.0),1.5)+uTop*0.8*pow(max(u.y*0.9+nz*0.2,0.0),1.4)+uStage*0.25*nz;
    float rim=pow(1.0-nz,3.0)*ss(1.05,0.9,d),spec=exp(-dot(u-vec2(-0.34,0.40),u-vec2(-0.34,0.40))*40.0);
    vec3 b3=c*0.10+col*skin*(lit*0.34+back*(0.035+0.30*rim*(0.5+0.5*max(-u.y,0.0)))+spec*(0.02+0.20*(uTop+uLeft+uStage*0.4)))+vec3(0.0008);
    c=mix(c,b3,cov*0.98);
  }
  return c;
}
const float HOR=0.375;   // eye line: the far edge of the crowd, where the stage stands
// signed distance across a limb, in limb widths: which side of an arm a pixel is on
float across(vec2 p,vec2 a,vec2 b){vec2 v=b-a;return dot(p-a,vec2(v.y,-v.x))*3.4/max(length(v),0.01);}
// How one person moves to the music. b: the crowd's clock in beats, s: who it is. Most people only give in the knees, on every beat or every second one.
// Now and then someone jumps for some eight beats: feet land on the beat, knees give, then a flight no longer than a real jump takes. Nobody is quite in time.
float dance(float b,float s){
  b-=0.03+0.11*fract(s*7.31)+0.035*sin(uTime*(0.2+0.3*fract(s*3.17))+s*50.0);
  float p=fract(b),k=0.5+0.5*cos(6.28318*b*(fract(s*5.73)<0.4?0.5:1.0)),knee=-0.34*k*k;
  float air=min(0.76,0.42/uSpan),g=1.0-air,jump=p<g?-0.42*sin(3.1416*p/g):(0.60+0.55*h21(vec2(floor(b),s*91.0)))*4.0*(p-g)*(1.0-p)/(air*air);
  float q=b/8.0+s*13.0,i=floor(q),share=(0.10+0.36*uEnergy+0.45*uDrop)*(1.0-uSlow)-0.07*uSlow,on=mix(ss(0.06,-0.06,h21(vec2(i-1.0,s*37.0))-share),ss(0.06,-0.06,h21(vec2(i,s*37.0))-share),ss(0.0,0.18,q-i));
  return mix(knee,jump,on)*(fract(s*11.37)<0.18?0.25:1.0);
}
// Smoke throws light forwards: a beam that leans towards us burns, one that leans away is faint. mu: -1 away .. 0 across .. 1 at us; 1.0 for a beam across.
float towards(float mu){return pow(1.3025/(1.3025-1.1*mu),1.5);}
void main(){
  float asp=uRes.x/max(uRes.y,1.0),t=uTime,cp=uClothPhase;
  vec2 q=(vUv-0.5)*vec2(asp,1.0);
  float cr=cos(uRoll),sr=sin(uRoll);
  q=mat2(cr,sr,-sr,cr)*q/max(uZoom,0.5); q.y+=0.5;
  vec2 sh=vec2(uShakeX,uShakeY);
  vec3 tint=mix(vec3(1.0),tintOf(uHue),clamp(uColorAmt*1.1,0.0,0.6));
  // white light; colour only comes from uRed or uBlue, on some drops
  vec3 cool=vec3(1.0,0.985,0.965)*tint;
  cool=mix(cool,vec3(1.20,0.26,0.17),uRed*(0.80-0.30*uFlash*uFlash));          // a drop turns the air red; the strobe itself stays paler
  cool=mix(cool,vec3(0.13,0.42,1.08),uBlue*(0.80-0.30*uFlash*uFlash));         // or, less often, a cold deep blue
  float live=1.0-uCalm,coc=0.0;   // coc: how far out of focus this pixel is, 0..1. The lens is focused on the stage.

  // ---- lights: glow, irradiance and mean direction in one loop
  vec2 p=q+sh*0.6;
  // rolling cloud: three octaves, the finer ones pushed around by the coarse one
  float f0=vn(p*vec2(1.5,2.4)+vec2(t*0.06,-t*0.03));
  vec2 wp=p+vec2(f0-0.5,0.5-f0)*0.35;
  float f1=vn(wp*vec2(3.4,5.2)+vec2(-t*0.10,t*0.05)+3.7),f2=vn(wp*vec2(8.0,11.0)+vec2(t*0.16,t*0.07)+9.1);
  float fog=f0*0.50+f1*0.33+f2*0.17,cloud=smk(p*vec2(1.25,1.7)+vec2(t*0.022,-t*0.012),5.0); cloud=0.10+1.30*cloud*cloud;
  float fog2=f1;
  float glow=0.0,irr=0.0,core=0.0,ray=0.0; vec2 ld=vec2(0.0);
  for(int i=0;i<8;i++){
    float fi=float(i),w; vec2 s;
    if(i<6){
      s=i<4?vec2(-0.48+fi*0.32,HOR+0.012):vec2(fi<4.5?-0.35:0.35,0.57);   // the strobes fire in mirrored pairs, sometimes the inner lamps, sometimes the outer
      float e=abs(s.x)/0.85-abs(uFlashPos),pr=i<4?min(fi,3.0-fi):2.0; w=uStage*(1.0-0.45*uStage)*(0.07+exp(-e*e*3.5)*(0.8+0.65*sin(uFlashPos*17.0+pr*2.4)));
      w+=uBeams*(0.016+0.035*uDrop)*max(sin(t*0.7+fi*2.0),0.0)+uKick*0.016*live;
    } else { s=vec2(i==6?-1.02:1.02,0.50+0.05*sin(t*0.4+fi)); w=(i==6?uLeft:uRight)*1.35; }   // floods just outside the picture
    vec2 d=p-s; float r2=dot(d,d)+0.0004,ir=inversesqrt(r2);
    core+=w*exp(-r2*3200.0)*9.0+w*0.012/(r2+0.004);
    glow+=w*0.080/(r2+0.055);
    ray+=w*vn(d*ir*(i<6?5.5:9.0)+fi*9.0+vec2(t*0.1,0.0))/(1.0+r2*(i<6?5.0:2.6));
    irr+=w*(i<6?1.0:0.8)/(0.22+r2*(i<6?4.2:3.0)); ld-=d*ir*w;
  }
  // wide wall of light behind the crowd
  float bd=p.y-HOR-0.015,bw=uBack*1.25+uWash*(0.32-0.24*uCalm);
  float back=bw*(0.95*exp(-bd*bd*70.0)+0.42*exp(-max(bd,0.0)*5.5))*(0.45+0.65*exp(-p.x*p.x*2.2)+0.25*cos(p.x*7.0)*sin(uFlashPos*9.0));
  irr+=bw*0.75; ld+=vec2(0.0,-0.8)*bw;
  // rows of lamps in the roof, above the cloth, running away from us
  float tw=uTop+uWash*(0.22-0.12*uCalm)+uKick*0.05*live,lamp=0.0;
  for(int i=0;i<4;i++){
    vec2 a=i==0?vec2(-0.87,0.98):i==1?vec2(-0.32,1.02):i==2?vec2(0.32,1.02):vec2(0.87,0.98),b=i==0?vec2(-0.22,0.60):i==1?vec2(-0.085,0.60):i==2?vec2(0.085,0.60):vec2(0.22,0.60),v=b-a;
    vec2 g=p-a-v*clamp(dot(p-a,v)/dot(v,v),0.0,1.0); lamp+=0.020/(dot(g,g)+0.020);
  }
  // the wave: eight rows of four lamps above the cloth fire one after another. Each snaps on and falls away; the row before it still glows.
  const vec3 SWW=vec3(1.0,0.985,0.965);
  float sG=0.0,sC=0.0,sB=0.0,sA=0.0,sD=0.0;   // glow, bare lamps, beams, total light, nearness of the lit row (1 = above us, 0 = at the stage)
  if(uSweepAmt>0.002&&abs(uSweep)>0.0001){
    float x8=min(abs(uSweep),0.9999)*8.0,k8=floor(x8),f8=x8-k8;
    for(int r=0;r<2;r++){
      float j=k8-float(r); if(j<0.0) break; if(uSweep<0.0) j=7.0-j;
      float w=uSweepAmt*1.75*exp(-3.4*(f8+float(r))),n=min(floor(j*1.857+0.5)/13.0,1.0),h=1.0-pow(max(1.0-n,0.0),1.4286),Z=1.0-0.74*h;
      sA+=w; sD+=w*(1.0-h);
      for(int i=0;i<4;i++){
        vec2 P=i==0?mix(vec2(-0.87,0.98),vec2(-0.22,0.60),h):i==1?mix(vec2(-0.32,1.02),vec2(-0.085,0.60),h):i==2?mix(vec2(0.32,1.02),vec2(0.085,0.60),h):mix(vec2(0.87,0.98),vec2(0.22,0.60),h);
        vec2 e=(p-P)/Z; float r2=dot(e,e),al=max(-e.y,0.0),wd=0.05+0.36*al,pe=(e.x+0.10*P.x/Z*al)/wd;
        sG+=w*(exp(-r2*7.0)+0.10/(1.0+r2*12.0));
        sC+=w*(ss(0.030,0.018,sqrt(r2))+0.30*exp(-abs(e.x)*70.0-abs(e.y)*9.0)+0.0016/(r2+0.0016));
        sB+=w*exp(-pe*pe)*ss(0.0,0.05,al)/(0.55+2.1*al)*(0.55+0.90*vn(vec2(pe*3.2+float(i)*7.0+j*3.0,t*0.4+al*0.7)));
      }
    }
    sD/=max(sA,0.001);
  }
  // single lamps that fire on their own, here and there: two bulbs each above the cloth, and one on each stretch of the side walls. Each lights its own patch only.
  vec3 rG=vec3(0.0); float rC=0.0,rB=0.0,wB=0.0,roof[9]=float[9](uRoof0,uRoof1,uRoof2,uRoof3,uRoof4,uRoof5,uRoof6,uRoof7,uRoof8),wall[6]=float[6](uWall0,uWall1,uWall2,uWall3,uWall4,uWall5);   // rG: light on the cloth, one part per row
  for(int i=0;i<9;i++){
    float w=roof[i]; if(w<0.003) continue; int row=i/3; float h=row==0?0.88:row==1?0.60:0.22,Z=1.0-0.74*h,co=float(i-3*row)-1.0;
    vec2 e=(p-vec2(co*mix(0.70,0.21,h)+0.03*sin(float(i)*2.7)*Z,mix(1.00,0.60,h)))/Z; float r2=dot(e*vec2(0.75,1.0),e*vec2(0.75,1.0)),al=max(-e.y,0.0),pe=(e.x+0.25*co*al)/(0.05+0.30*al);
    rG[row]+=w*(exp(-r2*16.0)+0.16*exp(-r2*3.5));
    vec2 b=vec2(abs(e.x)-0.055,e.y); float b2=dot(b,b); rC+=w*(ss(0.017,0.009,sqrt(b2))+0.0009/(b2+0.0012));
    rB+=w*exp(-pe*pe)*ss(0.0,0.05,al)/(0.45+4.0*al)*exp(-al*2.2)*(0.35+1.10*vn(vec2(pe*2.6+float(i)*7.0,t*0.4+al*2.0)));
  }
  for(int i=0;i<6;i++){
    float w=wall[i]; if(w<0.003) continue; int k=i%3; float sd=i<3?-1.0:1.0,Z=k==0?0.42:k==1?0.66:1.0;
    vec2 d=p-vec2(sd*(k==0?0.50:k==1?0.66:0.905),k==0?0.475:k==1?0.505:0.560),e=d/Z; float r2=dot(e,e),al=max(-sd*e.x,0.0),pe=(e.y+0.22*al)/(0.030+0.34*al);
    vec2 b=vec2(e.x,abs(e.y)-0.026); float b2=dot(b,b); rC+=w*(ss(0.016,0.008,sqrt(b2))+0.0009/(b2+0.0012));
    wB+=w*(exp(-pe*pe)*ss(0.0,0.04,al)/(0.30+3.0*al)*exp(-al*1.6)*(0.35+1.10*vn(vec2(pe*2.4+float(i)*5.0,al*3.0-t*0.3)))+0.28*exp(-r2*22.0));
    float ir=w*0.9*exp(-r2*5.0); irr+=ir*1.6; ld-=d*inversesqrt(dot(d,d)+0.0004)*ir;
  }
  ld/=length(ld)+0.02;

  // ---- hall and haze
  float hz=uHaze*(0.25+1.15*cloud)*(0.62+0.40*uFog);
  // the smoke that gathers over the evening. sf hangs over the stage and rises, sn rolls low and wide in front of us.
  float yy=p.y-HOR,sf=smk(vec2(p.x*2.1,yy*2.4-t*0.018),3.0),sn=smk(vec2(p.x*1.7-t*0.022,yy*2.8+0.10*sin(p.x*1.4+t*0.05)),11.0);
  // never an even veil: a coarse field opens holes and packs the rest into clumps with torn edges
  vec2 cw=vec2(p.x*0.83+yy*0.56,yy*0.83-p.x*0.56)+vec2(f1-0.5,f2-0.5)*0.22;
  sf=ss(0.52,1.22,sf*0.72+0.95*vn(cw*vec2(2.9,3.6)+vec2(7.3+t*0.015,-t*0.022))); sn=ss(0.56,1.24,sn*0.72+0.95*vn(cw*vec2(2.6,4.6)+vec2(21.7-t*0.026,t*0.014)));
  hz*=mix(1.0,0.20+1.05*sf,uFog*0.85);
  // light standing in it: god rays from low behind the stage, narrow and hot at the foot, opening up to the cloth, dark air between them
  float rest=0.050*uCalm+0.26*uBeams+0.85*uWash,hit=uStage*0.85+uBack*0.45+(uTop+uLeft+uRight)*0.10,fan=0.0,pin=0.0;   // pin: the bare lamps at the feet of the fans, tiny and burning when the room is quiet
  if(uFog>0.003&&yy>-0.02){
    for(int i=0;i<5;i++){
      float fi=float(i),k=fi-2.0,m=abs(k),sd=sign(k); vec4 z=h24(vec2(m,41.0));   // mirrored left and right, so the light stands between the speaker towers
      float an=sd*(m*0.27+(z.x-0.5)*0.22+0.07*sin(t*(0.05+0.04*z.y)+z.z*6.3)); vec2 dir=vec2(sin(an),cos(an)),d=vec2(p.x-sd*(m*0.125+(z.y-0.5)*0.07),yy+0.030);
      {float x=d.x-0.0425*tan(an),r2=x*x+(yy-0.0125)*(yy-0.0125); pin+=(0.35+0.65*sin(t*(0.10+0.04*z.y)+z.w*6.3)*sin(t*(0.10+0.04*z.y)+z.w*6.3))*(exp(-r2*420000.0)*14.0+0.0000035/(r2+0.0000060));}
      float al=dot(d,dir); if(al<=0.0) continue;
      float pe=(d.x*dir.y-d.y*dir.x)/(0.007+al*(0.15+0.10*z.z)),b=exp(-pe*pe*2.2); if(b<0.004) continue;
      float br=0.60+0.40*sin(t*(0.09+0.05*z.w)+z.x*6.3); b*=towards(0.62*sin(t*(0.10+0.04*z.y)+z.w*6.3));   // mirrored pairs lean together
      fan+=b*exp(-al*2.0)/(0.07+al)*(0.30+0.70*br*br)*(0.62+0.45*z.w)*(0.10+1.45*vn(vec2(pe*1.7+fi*5.0+0.5*sin(al*9.0-t*0.2),al*6.0-t*0.10))*vn(vec2(pe*0.8+fi*3.0,al*15.0-t*0.16))*1.7);
    }
  }
  // now and then a machine beside the stage lets out a jet: it shoots up, curls, widens and thins away
  float jt=0.0;
  {
    float n=floor(t/40.0); vec4 z=h24(vec2(n,63.0)); float a=t-n*40.0-20.0*z.x,sd=z.y<0.5?-1.0:1.0;
    if(a>0.0&&a<10.0&&yy>-0.01&&yy<0.55){
      float H=0.36*(1.0-exp(-a*0.55)),x=p.x-sd*(0.29+0.12*z.z)-yy*(z.w-0.5)*0.5-0.35*yy*sin(yy*13.0-a*0.9+z.x*6.0)*min(a*0.12,0.6),w=0.007+yy*(0.10+0.035*a)+0.004*a;
      vec2 jp=vec2(x/w*0.8+yy*7.0,yy*15.0-x/w*0.6-a*0.9)+n; float tx=vn(jp)*0.6+vn(jp.yx*vec2(2.1,-2.3)+9.0)*0.4;
      jt=exp(-x*x/(w*w)*1.4)*ss(H+0.05,H-0.10,yy+0.06*tx)*ss(-0.04,0.06,yy-max(a-3.5,0.0)*0.035+0.03)*ss(0.0,0.35,a)*ss(10.0,3.0,a)*ss(0.12,0.75,tx)*1.3/(1.0+a*0.12);
    }
  }
  fan*=ss(-0.018,0.006,yy);
  float pool=exp(-p.x*p.x*2.6-yy*yy*7.0);   // the air above the stage glows as a whole
  // slow curtains of light, folding as they cross the hall like an aurora
  float aur=0.0;
  if(uFog>0.02&&yy>-0.02){
    for(int i=0;i<3;i++){
      float fi=float(i),x=p.x*(1.1+0.35*fi)+fi*3.7+t*(i==1?-0.017:0.013),fold=0.10*sin(x*2.3+t*0.05+fi)+0.05*sin(x*5.1-t*0.08+fi*2.0);
      float h=yy-(0.050+0.085*fi)-fold,len=0.17+0.16*vn(vec2(x*1.8,t*0.05+fi*9.0));
      float st=vn(vec2((x+h*0.25*sin(x*1.3+t*0.03))*9.0+2.5*sin(x*2.1+t*0.06),t*0.09+fi*5.0)),big=ss(0.30,0.75,vn(vec2(x*0.9+fi*7.0,t*0.035)));
      aur+=ss(-0.030,0.045,h)*exp(-max(h,0.0)/len)*(0.24+1.08*st*st)*big*(1.0-0.20*fi);
    }
  }
  aur*=ss(-0.018,0.010,yy);
  // two hard lamps wide of the stage throw flat wedges outwards and up under the cloth, only on the side hits
  float wdg=0.0;
  if(uLeft+uRight>0.003){
    for(int i=0;i<2;i++){
      float sd=i==0?-1.0:1.0,w=i==0?uLeft:uRight; vec2 d=vec2((p.x-sd*0.40)*sd,yy-0.022); float r2=dot(d,d),v=d.y/max(d.x,0.001);
      wdg+=w*(step(0.0,d.x)*ss(0.02,0.09,v)*ss(0.80,0.34,v)/(0.10+sqrt(r2))*(0.45+0.9*vn(vec2(v*7.0+3.0*sd,sqrt(r2)*6.0-t*0.15)))*0.80+0.0014/(r2+0.0004));
    }
  }
  float lf=uFog*(fan*(rest*(0.85+0.85*uEnergy)+uStage*0.42+uBack*0.30)*(0.30+1.0*sf)+pool*(rest*0.45+hit*0.10)*(0.12+1.45*sf)+aur*(rest*(0.9+1.1*uEnergy)+0.30*hit+0.12*sA)*(0.08+1.25*sf));
  lf+=jt*(0.30+0.70*uFog)*(0.030+rest*2.2+hit*0.9+uTop*0.3)+wdg*(0.30+0.70*uFog);
  vec3 c=vec3(0.0024)*(0.6+fog)*(1.0-0.5*uCalm);
  float hall=mix(1.0,0.40,ss(0.45,0.80,p.y));     // the roof space stays darker than the cloth
  float air=ss(0.18,0.42,p.y)*(1.0-0.55*ss(0.50,0.95,p.y));
  c+=cool*(((glow*1.7+ray*ray*1.0)*hall+back)*hz+core);
  c+=cool*cloud*cloud*air*(0.002+0.004*live+0.030*uHaze*live+0.016*uKick)*(0.55+0.45*exp(-p.x*p.x*3.0));                   // fog you can see even between flashes
  c+=cool*tw*lamp*0.16*hz*ss(0.50,0.95,p.y);
  float band=(p.y-0.60-0.05*sin(p.x*2.0+t*0.05))*9.0; band=exp(-band*band);
  c+=vec3(0.018)*(1.0-0.5*uCalm)*band*fog2*fog2*ss(0.0,0.9,abs(p.x));

  c+=cool*lf;
  // the wave in the air: beams from the lit row, and the curtain of fog under it. Far away it is small and low, near us it fills the room.
  float sW=0.17+0.95*sD,sF=0.0;
  if(sA>0.0){
    float ex=p.x/sW,ty8=mix(0.60,1.0,sD);
    sF=sA*exp(-ex*ex*1.3)*ss(HOR-0.05,HOR+0.03,p.y)*ss(ty8+0.05,ty8-0.12,p.y)*(0.55+0.75*cloud)*(mix(0.55,0.10,sD)+2.3*sD*(1.0-sD));
    float lo8=mix(1.0,mix(0.10,1.0,ss(0.50,0.90,p.y)),sD*sD);   // a row above our heads leaves the far end of the hall dark
    c+=SWW*((sB*(0.75+0.45*cloud)+sG*0.30*(0.4+cloud))*lo8+sF*0.80+sC*1.6);
  }
  c+=SWW*((rB*0.55+wB*0.60)*(0.45+0.75*cloud)*(0.35+0.65*uHaze)+rC*1.5);
  // ---- soft shafts falling from the roof lamps, through and past the cloth
  float shaft=0.0;
  for(int i=0;i<6;i++){
    float fi=float(i);
    vec2 o=vec2(-0.85+fi*0.34,1.10); float an=0.40*sin(t*(0.11+0.03*fi)+fi*1.9)-0.30*o.x;
    vec2 dir=vec2(sin(an),-cos(an)),d=p-o; float al=dot(d,dir),pe=dot(d,vec2(-dir.y,dir.x))/(0.030+abs(al)*0.13);
    shaft+=(uBeams*(0.5+0.5*sin(t*0.5+fi*2.6))*(0.06+0.20*uDrop+0.06*uKick)+uTop*0.20)*exp(-pe*pe*2.0)*step(0.0,al)/(0.6+abs(al));
  }
  c+=cool*shaft*hz;

  // ---- thin streaks from random places: a few drift in and out, a burst fires with the strobe
  float streak=0.0;
  for(int i=0;i<8;i++){
    float fi=float(i),amp; vec4 r;
    if(i<2){float ph=t/(2.2+fi*0.7)+fi*0.37,id=floor(ph); r=h24(vec2(id*3.0+17.0,fi*13.0+5.0)); amp=sin(3.1416*(ph-id)); amp*=amp*(uBeams*0.20+uKick*0.10)*live*step(0.35,fract(r.x*9.7)+uBeams);}
    else {float j=float(i/2); r=h24(vec2(uStreakSeed+j*7.0,j*3.0+1.0)); amp=uStreak*(0.6+0.8*fract(r.z*5.3));}
    if(amp<0.004) continue;
    vec2 o,g=vec2(mix(-0.8,0.8,r.z),mix(0.25,0.75,r.w));
    if(r.x<0.40) o=vec2(mix(-0.95,0.95,r.y),1.06);
    else if(r.x<0.72) o=vec2(r.x<0.56?-1.0:1.0,mix(0.35,0.98,r.y));
    else {o=vec2(mix(-0.75,0.75,r.y),HOR); g=vec2(mix(-1.1,1.1,r.z),1.0);}
    if(i>1&&i%2==1){o.x=-o.x; g.x=-g.x;}   // a burst comes in mirrored pairs
    vec2 v=normalize(g-o),d=p-o; float al=dot(d,v); if(al<0.0) {streak+=amp*exp(-dot(d,d)*4000.0); continue;}
    float pe=dot(d,vec2(-v.y,v.x))/(0.0030+al*(0.005+0.016*r.w*r.w));
    streak+=amp*(exp(-pe*pe)+0.18*exp(-pe*pe*0.12))/(0.45+al*1.1)*(0.35+0.75*cloud);
  }

  // the lamps nearest to us hang above and in front of the focus
  coc=0.9*ss(0.72,0.98,p.y);

  // ---- small lights at the far end
  if(p.y>0.34&&p.y<0.66){
    vec3 bk=vec3(0.0);
    // faces caught by a lamp: one short stretch of the front row on either side, the rest of the hall stays black
    {
      float x=p.x*34.0+0.8*sin(p.x*9.0),id=floor(x),gr=0.6*exp(-(abs(p.x)-0.42)*(abs(p.x)-0.42)*16.0); vec2 r=h12(id+200.0),r2=h12(id+400.0);
      vec2 f=vec2((x-id-0.5-(r.x-0.5)*0.4)*(3.0+2.5*r2.x)+(p.y-HOR-0.006)*18.0*(r2.y-0.5),(p.y-HOR-0.006-0.018*(r.y-0.5)-0.004*sin(t*0.8+r.x*30.0))*90.0*(0.7+0.7*r2.y));
      bk+=mix(vec3(1.0,0.50,0.24),LAMP,0.35+0.5*r2.x)*exp(-dot(f,f)*4.5)*ss(-0.45,0.25,f.x*(r2.y<0.5?-1.0:1.0)+0.2)*gr*(r.x*r.x*r.x*1.1+0.02);
    }
    c+=bk*(0.55+0.15*uKick)*(1.0-0.6*uFlash);
  }

  // ---- hung cloth, far to near: thin sheets gathered at their hanging points and sagging in between. Each dims what is behind it and glows with the light above it.
  // It moves by uClothPhase alone: slow waves run along the hems and the folds slide through the cloth. The music only changes the light on it.
  if(p.y>0.50){
    // now and then one lamp hangs over a single gather and lights only the tip of that cloth: another place every 26 s, slow to come and go, clearest when the room is quiet
    float lt=t/26.0,li=floor(lt),lf=lt-li,pk=0.0,nc=0.0; vec2 lh=h12(li+70.0),lg=h12(li+90.0);
    float le=ss(0.0,0.22,lf-0.18*lh.y)*ss(1.0,0.72,lf)*(0.12+0.88*uCalm)*(1.0-uFlash),ll=lg.x<0.4?1.0:2.0,lx=(lg.y<0.5?-1.0:1.0)*(0.30+0.50*lh.x);
    for(int i=0;i<5;i++){
      vec4 a,b; sheet(i,a,b); float fi=float(i),z=b.z;
      vec2 g=q+sh*(0.5+z*0.9); float x=g.x+0.016*sin(cp*0.31+fi*2.1+g.x*2.0);
      float u=(x-a.x)/a.y+0.11*sin(x*3.1/a.y+fi*1.7),id=floor(u),s=u-id,cat=4.0*s*(1.0-s); cat=mix(cat,cat*cat*(1.4-0.4*cat),0.45+0.35*sin(fi*2.4));   // some gathers are sharp peaks, some are round
      vec2 h0=h12(id+fi*17.0+40.0),h1=h12(id+fi*17.0+41.0); if(i==0){h0=vec2(h12(abs(id-0.5)+40.5).x,h12(abs(id)+40.0).y); h1.x=h12(abs(id+0.5)+40.5).x;}   // the farthest sheet hangs level over the stage
      float w1=x*(5.2-2.2*z)-cp*1.45+fi*1.9,w2=x*(9.5-4.0*z)+cp*0.95+fi*3.1,wv=0.60*sin(w1)+0.40*sin(w2);
      float line=mix(h0.x,h1.x,s)*0.055+a.z-0.030-0.05*x*x*(1.0-z)+wv*(0.013+0.012*z);
      float deep=a.w*(0.75+0.55*h0.y)*cat+wv*0.036*(0.7+z)*cat,up=line+b.y-b.x*cat,lo=line-deep,th=max(up-lo,0.01),v=(up-g.y)/th;
      if(ll==fi&&le>0.0){
        float du=(u-floor((lx-a.x)/a.y+0.11*sin(lx*3.1/a.y+fi*1.7)+0.5))*a.y,dy=g.y-line-b.y-0.012;
        if(v>0.0&&v<1.0) pk+=le*0.20*exp(-abs(du)*13.0-max(-dy,0.0)*9.0)*(0.25+0.75*ss(0.25,0.75,vn(vec2(v*17.0+cp*0.05,u*2.0+fi))))*ss(0.0,0.12,v)*ss(1.0,0.90,v);
      }
      if(v<0.0||v>1.40) continue;
      float so=b.w,al=ss(lo-so,lo+so,g.y)*ss(0.0,0.30-0.20*(1.0-z),v);
      if(al<=0.002&&z<0.9) continue;
      // folds run from one hanging point to the next, so they fan out of the gathers and follow the sag
      float bend=vn(vec2(u*2.3+cp*0.10,v*1.4+fi*7.0)),v2=v+0.34*(bend-0.5)*cat;
      float n1=vn(vec2(v2*(5.0-1.5*z)-cp*0.22,u*1.3+fi*11.0)),n2=vn(vec2(v2*(11.0-4.0*z)+u*1.1+cp*0.12,u*2.1+fi*5.0+2.0));
      float ga=exp(-cat*4.5),fd=0.62*n1+0.38*n2+(0.06+0.36*ga)*(vn(vec2(v2*(19.0-7.0*z)+u*0.7,u*3.7-cp*0.10+fi*3.0))-0.5),cr=1.0-abs(2.0*fd-1.0); cr=ss(0.55,1.0,cr);                      // cr: the crease between two folds
      float sl=(n1-vn(vec2((v2+0.05)*(5.0-1.5*z)-cp*0.22,u*1.3+fi*11.0)))*3.0;                  // slope of the fold, for light from above
      float he=exp(-(1.0-v)*th*(1.0-v)*th*(z>0.9?900.0:9000.0));
      float dens=clamp(0.46+0.32*fd+0.28*cr+0.16*ga+0.24*he-0.16*bend,0.0,1.0),ts=1.0-dens; dens=mix(dens*0.80,1.0-(1.0-dens)*0.16,ss(0.25,1.0,z));                  // how much cloth the light has to pass
      float dif=clamp(0.42+sl*(0.8-ld.y*0.4)+0.35*(fd-0.5)+0.12*wv,0.0,1.3),tr=(1.0-dens); dif*=dif;
      vec3 k=cool*irr*(0.006+0.11*dif)*(1.0-0.82*z);
      k+=vec3(0.0030)*(1.0-0.5*uCalm)*(0.4+dif)+vec3(1.0,0.93,0.85)*0.020*dif*dif*ss(0.30,0.80,bend)*ss(1.0,0.72,v)*(1.0-0.8*ga)*(1.0-uFlash)*(1.0-0.5*z);   // calm: a little light rests on some folds
      k+=cool*glow*hz*0.30*(1.0-z)*(1.0-z);
      k+=cool*tw*(lamp*0.95*tr*tr+0.30*tr*tr)*(1.0-0.30*z);
      if(sA>0.0){   // the roof wave shines through the sheet it passes over
        float dz=z-sD,rc=exp(-dz*dz*(dz>0.0?3.2:2.6));
        k+=SWW*(sG*rc*4.2*ts*ts+sC*ts*ss(-0.35,0.0,dz)*0.8)*(1.0-0.45*z);
      }
      {vec3 dz=z-vec3(0.05,0.40,0.80),rc=exp(-dz*dz*5.0); k+=SWW*dot(rG,rc)*(3.2*ts*ts*(z>0.9?0.30+0.90*fd*fd:1.0)+0.10*dif)*(1.0-0.55*z);}   // a single lamp shines through the sheets under it
      float rim=(lo-g.y+so*0.6+0.0012)/(so*0.7+0.0012); rim=exp(-rim*rim)*ss(0.30,0.65,z);         // light creeps round the hem of the near, dark sheets
      c=mix(c,c*(1.0-0.97*dens*(1.0-0.65*rim))+k,al); nc=max(nc,al*ss(0.30,1.0,z)); if(ll<fi) pk*=1.0-0.75*al*dens;
      if(z>0.9) coc=max(coc,ss(lo-0.050,lo+0.045,g.y)); else coc=mix(coc,z>0.5?0.55*ss(-0.40,-1.0,g.x*uZoom):0.0,al);   // the near sheet is soft, the next one eases into softness on one side, the far ones are crisp
    }
    c+=vec3(1.0,0.96,0.90)*pk; hz*=1.0-0.80*nc;   // little fog lies between us and the nearest sheets, so they stay dark
  }
  // haze in front of the cloth
  c+=cool*((glow*0.16+ray*0.12)*hall+back*0.22+shaft*0.40)*hz+mix(cool,vec3(1.0),0.35)*streak*(0.30+0.9*uHaze);

  if(sA>0.0) c+=SWW*(sB*(0.10+0.16*sD)+sF*0.16+sG*0.10*sD)*(0.5+0.6*cloud);   // and the fog on our side of the cloth
  // smoke between us and the far end: it takes the light of the stage and hides what is behind it
  if(uFog>0.003){
    float ve=uFog*(0.05+0.80*sf)*exp(-max(yy,0.0)*2.6)*ss(0.0,0.016,yy);
    c=c*(1.0-0.80*ve)+cool*ve*(lf*0.75+(irr*0.09+glow*0.12+back*0.16)*(0.05+0.85*sf)+0.12*shaft);
  }
  // ---- stage: small and far away, dead centre: a glowing edge, two towers and a line of small people
  {
    vec2 g=q+sh*0.7-vec2(0.0,HOR); float D=9.0,ax=abs(g.x),ed=(g.y-0.010)/0.006;
    if(abs(g.y-0.02)<0.075&&ax<0.62){
      c+=cool*(rest*1.3+hit*0.9)*ss(-0.050,0.004,g.y)*(exp(-ed*ed)*ss(0.50,0.36,ax)*(0.55+0.45*vn(vec2(g.x*60.0,t*0.2)))+0.35*exp(-max(g.y-0.008,0.0)*42.0)*exp(-g.x*g.x*9.0));
      vec2 k=vec2(ax-0.235,g.y);
      float bw2=0.0052+0.0016*ss(0.045,0.012,k.y); D=min(D,max(abs(k.x-0.10*max(k.y-0.035,0.0))-bw2,abs(k.y-0.033)-0.024)); D=min(D,max(abs(k.x-0.0125)-0.0009,abs(k.y-0.030)-0.040)); D=min(D,max(abs(k.x-0.004)-0.0115,abs(k.y-0.0655)-0.0009));   // a slim hanging column of loudspeakers on its mast
      float dn=0.020*ss(0.24,0.36,ax+0.03*vn(vec2(g.x*30.0,5.0))),mass=0.0090-dn+0.0050*vn(vec2(g.x*41.0,3.0))+0.0030*vn(vec2(g.x*170.0,8.0)); D=min(D,(g.y-mass)*0.7);                 // a packed row; only heads and arms stand out of it
      for(int m=-1;m<=1;m++){
        float id=floor(g.x*118.0)+float(m); vec4 z=h24(vec2(id,8.0)); if(z.w>0.72) continue;
        vec2 u=g-vec2((id+0.5+(z.x-0.5)*0.9)/118.0,0.0125-dn+0.0060*z.y*z.y+0.0010*max(sin(t*(1.6+z.z)+z.x*40.0),0.0)*(0.3+uEnergy));
        D=min(D,smin(length(u*vec2(1.2,1.0))-0.0021-0.0006*z.x,cap(u,vec2(-0.0024,-0.0062),vec2(0.0024,-0.0066),0.0030,0.0030),0.0022));
        if(z.z>0.72){float sd=z.x<0.5?-1.0:1.0; D=min(D,cap(u,vec2(sd*0.0034,-0.005),vec2(sd*(0.0040+0.0050*z.y),0.0060+0.0050*z.x),0.0011,0.0008));}
      }
      D=max(D,ax-0.40);
    }
    c=mix(c,c*0.02+cool*(irr*0.002+lf*0.10*uFog),ss(0.0011,-0.0011,D)*ss(-0.016,0.001,g.y)*(0.96-0.16*uFog*sf));
  }
  c+=cool*pin*min((uBeams+uWash)*7.0,1.0)*(0.25+0.75*uCalm)*(1.0-uFlash);   // gone when the music stops, drowned when the strobe fires
  // ---- crowd: a full floor in perspective, seen from behind. Rows are drawn from the nearest to the farthest and stop once the pixel is covered.
  if(q.y<HOR+0.07){
    const float A=0.0034,B=0.066,K=B/A,G=B*1.35;                    // head size at the stage, and how fast it grows towards us
    float gx=q.x+sh.x,gy=q.y+sh.y,u0=log(1.0+K*max(HOR-gy,0.0))/G,n0=floor(u0),T=1.0; vec3 acc=vec3(0.0);
    float front=uTop*0.9+uLeft*0.8+uRight*0.8+uStage*0.4+uWash*0.35;
    for(int j=6;j>=-3;j--){
      float n=n0+float(j); if(n<0.0||T<0.02) continue;
      float ty=(exp(n*G)-1.0)/K,R=A+B*ty; if(ty>0.62) continue;
      float near=ty/0.40,cw=R*3.0,ox=fract(n*0.618)*40.0,xx=gx+sh.x*near*1.5,x=xx/cw+ox,id0=floor(x),y0=HOR-ty-sh.y*near*1.5+R*2.2*(vn(vec2(xx*(5.0+0.9/(near+0.12)),n*1.7))-0.5);
      float yy=(gy-y0)/R,D=yy+2.0+0.5*sin(x*2.3+n),arm=0.0,ph=0.0,sv=0.0,lx=clamp(-gx*5.0,-1.0,1.0),la=gx<0.0?1.0:-1.0; vec2 U=vec2(xx/R,yy); vec4 Z=vec4(0.0);
      if(yy>7.6) continue;
      float film=0.09*ss(0.56,0.82,vn(vec2(xx*4.5+n*0.31,n*0.37+7.0)));       // where people are filming
      for(int m=-1;m<=1;m++){
        float id=id0+float(m); vec4 r=h24(vec2(id,n*7.0+3.0)),r2=h24(vec2(id+91.0,n*5.0+11.0)),r3=h24(vec2(id+17.0,n*3.0+57.0));
        if(r3.w<0.06) continue;                                     // a gap in the row
        float hop=dance(uBeatPhase,r.x)*(uCrowd*0.30+uEnergy*0.35+uDrop*0.45)*live*(1.0-0.65*uSlow)*step(0.30,r2.w)*(0.4+0.9*r3.x);
        float sz=0.74+0.46*r2.x,sd=r2.z<0.5?-1.0:1.0,ride=step(0.982,r3.y)*3.0;                 // ride: someone on another one's shoulders
        vec2 u=vec2((x-id-0.5-(r.y-0.5)*0.6)*3.0,yy-(r.z-0.5)*1.9-hop-ride)/sz;
        if(abs(u.x)>4.6||u.y>5.6) continue;
        float sway=0.14*sin(t*(0.7+r.x)+r.y*20.0); u.x-=sway*(1.0+u.y*0.25);
        vec2 h=u; h.x+=(sd*0.18*(r3.z-0.5)-1.2*sway*uSlow)*(u.y+1.0);     // the head leans on its own; in a slow song it tips to the side the body goes
        // head: never a plain ball. Short hair, long hair, bun, ponytail, cap, curls; some look sideways
        float w=0.70+0.10*r2.y,k=r3.x,tl=step(0.55,r3.z),d=(length(vec2(h.x/w,(h.y-0.05)/0.98))-1.0)*0.76,ds;
        d=smin(d,cap(h,vec2(0.0,-0.35),vec2(-sd*0.06,-0.72),0.56,0.42),0.25);                                              // jaw
        if(tl>0.5) d=smin(d,length((h-vec2(sd*(w+0.02),-0.08))*vec2(1.0,0.75))-0.13,0.22);                                 // nose, seen from the side
        else d=min(d,length((vec2(abs(h.x),h.y)-vec2(w,-0.10))*vec2(1.0,0.6))-0.12);                                       // ears
        float curl=0.05;
        if(k<0.30) d=smin(d,cap(h,vec2(-sd*0.10*tl,0.15),vec2(-sd*0.16,-1.75),w+0.06,0.66),0.20);
        else if(k<0.40) d=smin(d,length(h-vec2(-sd*(0.15+0.55*tl),1.12-0.35*tl))-0.36,0.12);
        else if(k<0.52) d=smin(d,cap(h,vec2(-sd*0.62,0.42),vec2(-sd*(0.95+0.3*sway),-1.45),0.24,0.13),0.15);
        else if(k<0.68){ d=smin(d,max(length(vec2(h.x/(w+0.06),(h.y-0.12)/1.0))-1.0,-h.y+0.18)*0.8,0.06); if(tl>0.5) d=min(d,cap(h,vec2(sd*0.55,0.26),vec2(sd*1.42,0.12),0.10,0.06)); }
        else if(k<0.80){ d=smin(d,length((h-vec2(-sd*0.08,0.22))*vec2(0.93,0.95))-0.98,0.25); curl=0.20; }
        else curl=0.12;
        // neck and shoulders, wide enough to run into the neighbours
        d=smin(d,cap(u,vec2(0.0,-0.75),vec2(0.0,-1.6),0.46,0.62),0.30); float tilt=(r.w-0.5)*0.7;
        ds=smin(cap(u,vec2(-1.45,-2.35-tilt*0.6),vec2(1.45,-2.35+tilt*0.6),0.66,0.66),cap(u,vec2(0.0,-1.45),vec2(0.0,-2.7),0.55,1.4),0.8);
        d=smin(d,max(ds,-9.0),0.35); if(ride>0.0) d=smin(d,cap(u,vec2(0.0,-3.0),vec2(0.0,-7.0),1.5,1.3),0.6);
        // arms: raised by some, more as the crowd lifts, never two alike
        float as=0.0,up=ss(0.0,0.22,0.02+0.12*live+uCrowdLift*(0.26+0.36*min(near,1.0))-r2.y),da=9.0;
        if(up>0.02){
          float an=0.05+0.50*r.w,bd2=0.25+1.3*r3.w,wv=0.12*sin(t*(1.6+2.0*r.x)+r.y*30.0)+0.10*hop; vec2 S=vec2(sd*1.62,-2.25),E=S+up*(1.9+0.8*r.x)*vec2(sd*sin(an),cos(an)),e1=vec2(-sd*sin(bd2*0.6-an*0.4+wv),cos(bd2*0.6-an*0.4+wv)),H=E+up*2.35*e1;
          float c1=cap(u,S,E,0.44,0.29),c2=cap(u,E,H,0.30,0.17); da=min(c1,c2); as=c1<c2?across(u,S,E):across(u,E,H); vec2 F=u-H; float fx=dot(F,vec2(e1.y,-e1.x)),fy=dot(F,e1);
          float fist=step(0.62,r.z),hl=mix(0.95,0.42,fist)*up; da=smin(da,cap(vec2(fx,fy),vec2(0.0,0.10),vec2(0.05,hl*0.55),0.20,0.26),0.12);
          if(fist<0.5){ da=min(da,max(cap(vec2(fx,fy),vec2(0.0,0.4*up),vec2(0.12*sd,1.10*up),0.25,0.28),0.050-abs(fract(fx*5.4+0.5)-0.5)*0.29)); da=min(da,cap(vec2(fx,fy),vec2(-0.2*sd,0.15),vec2(-0.55*sd,0.55*up),0.10,0.08)); }
          if(r.w>0.60){ S.x=-S.x; float a2=0.05+0.45*r.y; E=S+up*2.3*vec2(-sd*sin(a2),cos(a2)); H=E+up*(1.7+0.9*r3.x)*vec2(sd*sin(0.5*r3.z-wv),cos(0.5*r3.z-wv)); c1=cap(u,S,E,0.42,0.28); c2=cap(u,E,H,0.29,0.17); if(min(c1,c2)<da) as=c1<c2?across(u,S,E):across(u,E,H); da=min(da,min(c1,c2)); da=smin(da,length((u-H-vec2(0.0,0.25))*vec2(1.2,0.8))-0.30,0.12); }
        }
        // someone films: a phone goes up, stays 5 to 20 s with a small sway, and comes down again. In loose groups.
        if(film>0.0){
          float len=8.0+14.0*r3.y,sl=t/len+r2.y*7.0,s0=floor(sl),f=(sl-s0)*len,e=ss(0.0,1.2,f)*ss(len,len-1.2,f);
          if(h21(vec2(id*1.7+s0*13.0,n*3.0+s0))<film&&e>0.02){
            vec2 P=vec2(sd*(0.75+0.10*sin(t*1.1+r.y*20.0)),mix(-2.0,1.0+1.5*r3.z+0.06*sin(t*1.7+r.x*20.0),e)),K=vec2(sd*1.75,mix(-3.0,-0.5,e)); float c3=cap(u,vec2(sd*1.65,-2.5),K,0.44,0.30),c4=cap(u,K,P-vec2(0.0,0.35),0.30,0.18);
            if(min(c3,c4)<da) as=c3<c4?across(u,vec2(sd*1.65,-2.5),K):across(u,K,P); da=min(da,min(c3,c4));
            float pr=(0.0011+0.085*R)*(0.75+0.5*r.z)/R/sz; ph+=e*ss(pr*1.35,pr*0.55,length(u-P))*(0.25+0.75*r.x*r.x)*(0.35+0.65*min(near*2.0,1.0));   // a small soft point, a little out of focus
          }
        }
        d-=curl*(vn(u*(3.2+4.0*r2.w)+r.xy*50.0)-0.42);             // hair and cloth never have a clean outline
        d=min(d,da);
        if(d<D){ D=d; sv=as; U=u; Z=vec4(r.x,r2.w,r3.x,r3.z); arm=ss(0.10,-0.05,da-d-0.02)*step(da,0.4); }
      }
      float bl=clamp(1.2/(R*uRes.y*max(uZoom,0.5)),0.05,0.40),cov=ss(bl,-bl,D); if(cov<0.004&&ph<=0.0) continue;
      // light: hair in strands, cloth in folds, bare arms. Nothing smooth.
      float hd=ss(-1.35,-0.75,U.y)*(1.0-arm),st=0.38+0.25*vn(vec2(U.x*(7.0+4.0*Z.y)+Z.x*40.0,U.y*2.6+U.x*U.x*2.0+Z.z*30.0))+0.45*vn(U*2.1+Z.zx*30.0),fo=vn(vec2(U.x*2.4+U.y*0.9+Z.y*60.0,U.y*1.6-abs(U.x)*0.8));
      float top=mix(ss(-3.9,-2.0,U.y)*(0.10+0.90*fo*fo)*(0.25+0.75*ss(-0.2,-0.7,D)),ss(-0.2,1.0,U.y+0.5*(Z.x-0.5)*U.x)*st*st*0.38,hd); top=mix(top,0.10+1.7*ss(0.30,1.0,sv*la)*ss(-0.17,-0.03,D),arm);   // a bare arm is dark, with one thin line of light along the side of the lamp
      float alb=mix(mix(0.04+0.42*Z.x*Z.x*Z.x,0.05+0.16*Z.y*Z.y,hd),0.07+0.13*Z.y*Z.y,arm);
      float rim=ss(-0.26,0.02,D)*mix(ss(-0.3,0.8,U.y)*(0.25+0.9*st),0.95*ss(0.30,1.0,sv*la)*ss(-0.17,-0.03,D),arm)*(0.06+0.94*Z.z*Z.z*Z.z)*mix(ss(-1.0,0.9,U.x*lx+0.3*(1.0-abs(lx))),1.0,arm)+0.30*ss(-0.30,0.0,D)*(1.0-hd)*(1.0-arm)*fo*fo*ss(-3.4,-2.2,U.y);
      float far=exp(-ty*13.0);
      vec3 body=vec3(0.0008,0.0009,0.0011)+cool*(irr*(0.003+0.045*far*(0.5+fog)+rim*(0.045+0.24*far))+front*top*alb*0.55*(0.10+0.90*exp(-ty*6.0)));
      if(sA>0.0){ float cn=min(ty/0.36,1.0)-sD,ex=gx/(sW+0.25*sD); cn=exp(-cn*cn*(cn<0.0?3.0:14.0)); body+=SWW*sA*exp(-ex*ex*0.9)*(cn*(0.006+top*alb*0.60+0.10*rim)*(0.8+1.0*sD)+rim*0.35*far*(1.0-sD)); }   // heads under the lit row
      body=mix(body,c,exp(-ty*mix(26.0,11.0,uFog))*(0.28+0.50*uFog));       // the far rows dissolve into the lit fog behind them
      acc+=T*cov*body; T*=1.0-cov;
      acc+=ph*mix(vec3(1.0),Z.y<0.5?vec3(0.88,0.95,1.0):vec3(1.0,0.93,0.84),0.6)*(0.26+0.14*uFlash)*(T+cov);
    }
    c=c*T*mix(1.0,0.28+0.50*uFog,ss(HOR+0.001,HOR-0.006,gy))+acc;
  }
  c=balloons(c,q+sh*1.2,cool,bw*0.8+glow*0.10+0.02*uBeams,vec2(0.0103,0.0232),vec2(HOR-0.038,HOR-0.150));
  coc=max(coc,0.42*ss(0.16,-0.06,q.y));                                    // heads just below the lens
  // smoke rolling over the heads, thick at the far end and in torn puffs nearer us
  if(uFog>0.003&&yy<0.10){
    float ro=ss(0.10,-0.01,yy)*exp(-max(-yy,0.0)*10.0),de=uFog*ro*(0.02+0.86*sn)*(0.45+0.55*ss(0.0,-0.05,yy));
    c=c*(1.0-0.78*de)+cool*de*((irr*0.042+glow*0.04+back*0.06+rest*0.20)*(0.15+1.0*sn)+0.10*sA*(1.0-sD));
  }
  // thin cloud drifting in front of everyone
  float lo=ss(0.62,0.30,p.y)*ss(-0.10,0.34,p.y);
  c+=cool*mix(cloud,0.55,0.45)*lo*hz*(0.012*live+0.10*back+0.045*glow+0.05*shaft);
  oCol=vec4(max(c,0.0),clamp(coc,0.0,1.0));
}
