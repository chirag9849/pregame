// crowd.frag: a cut into the middle of the crowd, head height, long lens, soft. Drawn instead of scene.frag. Linear HDR out.
in vec2 vUv; out vec4 oCol;
uniform vec2 uRes;
uniform float uTime,uFlash,uFlashPos,uBeams,uBass,uMid,uHigh,uKick,uEnergy,uBuild,uDrop,uHue,uColorAmt,uShakeX,uShakeY,uRoll,uZoom,
  uClothPhase,uClothAmp,uCrowd,uCrowdLift,uBeatPhase,uSpan,uSlow,uHaze,uCalm,
  uRoof0,uRoof1,uRoof2,uRoof3,uRoof4,uRoof5,uRoof6,uRoof7,uRoof8,uWall0,uWall1,uWall2,uWall3,uWall4,uWall5,   // single lamps above the cloth and on the side walls
  uStage,uTop,uLeft,uRight,uBack,uStreak,uStreakSeed,uWash,uRed,uBlue,uSharp,uCutSeed,
  uType,uFog,uDrive;   // uDrive 0..1: a hard, fast song people jump to. uType: 0 the dancers up close, 1 inside the crowd, looking past raised hands at a stage lost in fog, 2 the hall over people's shoulders. uFog 0..1: how much smoke has gathered

vec2 h12(float p){vec3 a=fract(vec3(p)*vec3(0.1031,0.1030,0.0973));a+=dot(a,a.yzx+33.33);return fract((a.xx+a.yz)*a.zy);}
float h21(vec2 p){vec3 a=fract(p.xyx*0.1031);a+=dot(a,a.yzx+33.33);return fract((a.x+a.y)*a.z);}
vec4 h24(vec2 p){vec4 a=fract(p.xyxy*vec4(0.1031,0.1030,0.0973,0.1099));a+=dot(a,a.wzxy+33.33);return fract((a.xxyz+a.yzzw)*a.zywx);}
float vn(vec2 p){vec2 i=floor(p),f=p-i;f=f*f*(3.0-2.0*f);
  return mix(mix(h21(i),h21(i+vec2(1.0,0.0)),f.x),mix(h21(i+vec2(0.0,1.0)),h21(i+vec2(1.0,1.0)),f.x),f.y);}
float ss(float a,float b,float x){x=clamp((x-a)/(b-a),0.0,1.0);return x*x*(3.0-2.0*x);} // edges may run either way
float smin(float a,float b,float k){float h=max(k-abs(a-b),0.0)/k;return min(a,b)-h*h*k*0.25;}
float cap(vec2 p,vec2 a,vec2 b,float ra,float rb){vec2 u=p-a,v=b-a;float h=clamp(dot(u,v)/dot(v,v),0.0,1.0);return length(u-v*h)-mix(ra,rb,h);}
float ell(vec2 p,vec2 r){return (length(p/r)-1.0)*min(r.x,r.y);}

// Who stands where. A: x, height of the neck, head length (all in picture heights), nearness. B: yaw, left arm, right arm, unused.
// Arms: 0 stays low, 1 up and bent, 2 reaching, 3 elbow out and forearm up, 4 pointing. Far to near; head length 0 = nobody.
const int N=7;
const vec4 A[35]=vec4[35](
  // 0: behind three dancers
  vec4(-0.46,0.37,0.140,0.10),vec4(0.76,0.35,0.150,0.15),vec4(0.42,0.33,0.170,0.25),vec4(-0.04,0.30,0.195,0.35),vec4(-0.70,-0.02,0.44,1.0),vec4(0.27,-0.30,0.46,0.9),vec4(1.00,0.00,0.52,1.0),
  // 1: a dancer side-on, close
  vec4(-0.60,0.37,0.130,0.10),vec4(-0.33,0.34,0.160,0.2),vec4(0.62,0.35,0.150,0.15),vec4(0.10,0.17,0.34,0.55),vec4(-0.86,-0.24,0.52,1.0),vec4(0.80,-0.32,0.48,0.9),vec4(0.0),
  // 2: hands, looking up
  vec4(0.03,0.13,0.150,0.10),vec4(-0.68,0.10,0.165,0.15),vec4(0.66,0.08,0.170,0.2),vec4(-0.31,0.02,0.210,0.35),vec4(0.33,-0.02,0.225,0.4),vec4(-0.78,-0.38,0.36,0.9),vec4(0.72,-0.46,0.40,1.0),
  // 3: two against the flood
  vec4(-0.68,0.37,0.125,0.05),vec4(0.10,0.36,0.130,0.1),vec4(0.76,0.36,0.140,0.12),vec4(-0.27,0.24,0.250,0.45),vec4(0.37,0.19,0.275,0.55),vec4(-0.95,-0.18,0.50,1.0),vec4(0.0),
  // 4: a gap between two big heads
  vec4(-0.30,0.37,0.125,0.05),vec4(0.36,0.36,0.135,0.10),vec4(0.02,0.27,0.215,0.4),vec4(-0.74,0.04,0.56,1.0),vec4(0.15,-0.42,0.42,0.85),vec4(0.80,-0.06,0.52,1.0),vec4(0.0));
const vec4 B[35]=vec4[35](
  vec4(0.4,1,2,0),vec4(-0.5,3,1,0),vec4(0.3,0,2,0),vec4(-0.25,3,1,0),vec4(0.2,0,0,0),vec4(-0.3,0,0,0),vec4(-0.5,0,0,0),
  vec4(0.5,2,0,0),vec4(-0.3,1,3,0),vec4(-0.6,1,2,0),vec4(1.25,0,1,0),vec4(0.5,0,0,0),vec4(-0.4,0,0,0),vec4(0),
  vec4(0.2,2,1,0),vec4(0.4,1,2,0),vec4(-0.4,2,4,0),vec4(0.2,3,2,0),vec4(-0.2,2,1,0),vec4(0.3,0,2,0),vec4(-0.2,1,0,0),
  vec4(0.3,1,1,0),vec4(0.1,2,0,0),vec4(-0.4,0,1,0),vec4(0.75,2,0,0),vec4(-1.05,1,0,0),vec4(0.4,0,0,0),vec4(0),
  vec4(0.4,2,1,0),vec4(-0.3,0,2,0),vec4(0.15,1,2,0),vec4(0.3,0,0,0),vec4(0.1,0,0,0),vec4(-0.4,0,0,0),vec4(0));

// The same table for the other two shots, thrown by the cut's own dice. Far to near; e.x = 1 for somebody riding on shoulders.
void who(int i,float ty,out vec4 a,out vec4 b,out float sit){
  float fi=float(i),k=0.0,n=1.0,z=0.1,y=0.3,nr=0.1; sit=0.0;
  vec4 r=h24(vec2(floor(uCutSeed)*3.1+fi*7.0,fi*11.0+2.0)),e=h24(vec2(floor(uCutSeed)*1.3+fi*17.0,fi*5.0+40.0));
  if(ty<1.5){ if(i<4){k=fi;n=4.0;z=0.072;y=0.330;nr=0.05;} else if(i<8){k=fi-4.0;n=4.0;z=0.105;y=0.255;nr=0.22;} else {k=fi-8.0;n=4.0;z=0.205;y=0.005;nr=0.72;} }
  else { if(i<7){k=fi;n=7.0;z=0.050;y=0.385;nr=0.02;} else if(i<13){k=fi-7.0;n=6.0;z=0.076;y=0.332;nr=0.12;} else if(i<18){k=fi-13.0;n=5.0;z=0.122;y=0.225;nr=0.34;} else {k=fi-18.0;n=3.0;z=0.190;y=0.045;nr=0.60;} }
  float x=((k+0.5+(r.x-0.5)*0.62)/n-0.5)*2.05;
  float p1=r.z<0.36?0.0:r.z<0.60?1.0:r.z<0.80?2.0:r.z<0.92?3.0:4.0,p2=e.z<0.36?0.0:e.z<0.60?1.0:e.z<0.80?2.0:e.z<0.92?3.0:4.0;
  float yaw=e.x<0.62?(e.y-0.5)*1.1:(e.y<0.5?-1.0:1.0)*(0.95+0.45*fract(e.y*7.3));
  if(ty<1.5&&i>7) p1=p2=0.0; if(ty>1.5&&i>17){ p1=k<1.5?0.0:p1; p2=k>0.5?0.0:p2; }
  a=vec4(x,y+(e.w-0.5)*0.16*z/0.10*0.35,z*(0.90+0.22*r.w),nr); b=vec4(yaw,p1,p2,0.0);
  if(ty>1.5&&i==13&&r.y<0.42){ sit=1.0; a=vec4(x*0.55,a.y+a.z*1.75,a.z*0.80,nr-0.02); b=vec4(0.25*(e.y-0.5),e.z<0.5?2.0:1.0,e.w<0.6?2.0:4.0,1.0); }
}

float gSit=0.0;
// A phone held up to film. g in hand lengths from the wrist, y up the hand. Returns what grips it from the front (thumb, fingertips); gFr = the phone itself, gSc = -1..1 across its screen
float gHold=-1.0,gLs=0.0,gFr=9.0,gFi=9.0; vec2 gSc=vec2(0.0); float gTilt=0.0,gWave=0.0,gOn=0.0;   // gTilt: the head tips to that side, gWave: raised arms lean that way, gOn: 1 = this one is jumping. gHold: which arm of the next body films (-1 none), gLs: 1 = held sideways
float grip(vec2 g){
  vec2 hb=gLs<0.5?vec2(0.215,0.440):vec2(0.440,0.215),e=g-(gLs<0.5?vec2(0.01,0.68):vec2(0.20,0.57)),b=abs(e)-hb+0.055;
  gFr=length(max(b,0.0))+min(max(b.x,b.y),0.0)-0.055; gSc=e/(hb-0.024);
  float f=gLs<0.5?cap(g,vec2(-0.20,0.14),vec2(-0.165,0.47),0.075,0.050):cap(g,vec2(-0.12,0.20),vec2(0.03,0.45),0.080,0.052);
  for(int n=0;n<4;n++){ float k=float(n); f=min(f,gLs<0.5?cap(g,vec2(0.255,0.33+0.100*k),vec2(0.190-0.012*k,0.350+0.100*k),0.046,0.040):cap(g,vec2(-0.17+0.100*k,0.810),vec2(-0.15+0.100*k,0.750+0.012*k),0.046,0.040)); }
  return f;
}
// what the phone sees: the glow of the stage, a beam or two, dark heads along the bottom
float film(vec2 s,float id){
  vec2 a=gLs<0.5?vec2(0.55,1.0):vec2(1.0,0.55),v=s*a; float g=exp(-dot(v-vec2(0.08,0.10),v-vec2(0.08,0.10))*3.2),w=v.x*0.7+(id-0.5)*0.5;
  float bm=exp(-(w-v.y*0.45)*(w-v.y*0.45)*90.0)+exp(-(w+v.y*0.60-0.1)*(w+v.y*0.60-0.1)*70.0),he=ss(-0.10,0.10,s.y+0.52-0.42*vn(vec2(v.x*7.0+id*30.0,id*9.0)));
  return (0.10+0.85*g+0.22*bm*ss(-0.4,0.5,s.y))*mix(0.10,1.0,he);
}
float gArm,gSkin,gHair,gTor,gIn;   // parts of the last body: arms, bare skin, hair, how far out on the torso (1 = its side), arm weight for the inner edge
// One dancer. u is in head lengths from the pit of the neck. r,r2: this person's random numbers. pu: arm pump, nod, lift 0..1
float body(vec2 u,float yaw,vec2 pose,vec4 r,vec4 r2,float pu,float nod,float lift,float sway,float fine){
  float s=sin(yaw),as=abs(s),cx=mix(0.22,1.0,abs(cos(yaw))),fem=step(0.5,r.x),w=mix(1.03+0.10*r.y,0.84+0.08*r.y,fem);
  float cloth=cap(u,vec2(0.0,-0.88),vec2(sway*0.3,-4.0),0.62*w*mix(0.70,1.0,cx),0.55*w),skin=cap(u,vec2(0.0,-0.10),vec2(0.05*s,0.42),0.27*w,0.215*w),arms=9.0; gIn=0.0; gTor=abs(u.x)/(0.66*w*mix(0.70,1.0,cx));
  float tank=step(0.80,r2.w)*fem;
  for(int m=0;m<2;m++){
    float sd=m==0?-1.0:1.0,po=m==0?pose.x:pose.y,ra=fract(r.z*7.3+float(m)*0.43),rb=fract(r.w*5.1+float(m)*0.37);
    float up=po<0.5?0.0:ss(0.0,0.16,lift-ra*0.62);
    vec4 a=po<1.5?vec4(0.50+0.35*ra,-0.05-0.50*rb,0.86,0.92):po<2.5?vec4(0.22+0.30*ra,0.02+0.25*rb,0.92,0.98):po<3.5?vec4(0.95+0.25*ra,0.12-0.40*rb,0.74,0.95):vec4(0.55+0.2*ra,0.40+0.25*rb,0.82,0.86);
    float wv=up*(abs(gHold-float(m))<0.5?0.25:1.0); a.x+=pu*0.20; a.y-=pu*(0.30+0.25*rb);
    bool film1=abs(gHold-float(m))<0.5; if(film1){ a=vec4(0.42+0.35*ra+pu*0.03,0.10*(rb-0.6),0.84,0.90); up=1.0; }                    // filming: the arm is held up and still
    a=mix(vec4(2.62+0.25*ra,-1.35-0.5*rb-pu*0.35,0.92,0.50+0.2*ra),a,up);
    float rs=ss(1.9,0.5,a.x);                                                  // the shoulder rides up with the arm
    vec2 S=vec2(sd*(0.73-0.08*rs)*w*cx,-0.27+0.15*rs),E,H,d1=vec2(sd*sin(a.x)*mix(0.35,1.0,cx)+0.65*s*as*sin(a.x)+gWave*0.5*wv,cos(a.x)),d2=vec2(sd*sin(a.y)*mix(0.45,1.0,cx)+0.30*s*as+sway*0.15+gWave*wv,cos(a.y));
    E=S+1.42*a.z*d1; d2=normalize(d2); H=E+1.24*a.w*d2;
    cloth=smin(cloth,cap(u,vec2(0.0,-0.02),S,0.23,0.265*w),0.32); cloth=smin(cloth,cap(u,S,vec2(sd*0.27*w*cx,-1.35),0.27*w,0.36*w),0.22);                  // trapezius out to the deltoid
    float ar=cap(u,S,E,0.245*w,0.178*w),fo=cap(u,E,mix(E,H,0.33),0.168*w,0.182*w); fo=smin(fo,cap(u,mix(E,H,0.33),H,0.180*w,0.102*w),0.04);
    ar=smin(ar,fo,0.10);
    // hand
    float wr=(rb-0.5)*0.7+pu*0.25; if(film1) wr=(rb-0.5)*0.22+sway*0.06; vec2 k=u-H,x=vec2(d2.x*cos(wr)-d2.y*sin(wr),d2.x*sin(wr)+d2.y*cos(wr)); k=vec2(k.x*x.y-k.y*x.x,dot(k,x))*vec2(sd,1.0);
    if(dot(k-vec2(0.0,0.35),k-vec2(0.0,0.35))<0.6){
      float ty=po>3.5?2.0:floor(rb*2.99),wd=0.62+0.38*ra,h;                    // 0 open, 1 loose, 2 pointing; the palm turns edge-on
      if(film1){ gFi=0.70*grip(k/0.70); gFr*=0.70; h=min(smin(cap(k,vec2(0.0,0.03),vec2(0.0,0.24),0.100,0.135),gFi,0.03),gFr); }
      else {
      h=cap(k,vec2(0.0,0.04),vec2(0.0,0.25),0.100,0.165*wd); h=smin(h,cap(k,vec2(-0.07*wd,0.27),vec2(0.08*wd,0.28),0.12,0.11),0.06);
      for(int n=0;n<4;n++){
        float f=float(n)-1.5,L=(n==0?0.30:n==3?0.23:0.345)*(ty<0.5?1.0:ty<1.5?0.72-0.12*float(n)*ra:(n==0?1.0:0.22)),sp=(ty<0.5?0.12:0.05)*f+(ty<1.5?0.0:-0.05);
        vec2 b0=vec2(f*0.088*wd,0.33-0.012*f*f),b1=b0+L*vec2(sin(sp),cos(sp));
        h=smin(h,cap(k,b0,b1,0.055,0.045),0.045);
      }
      h=smin(h,cap(k,vec2(-0.09*wd,0.12),vec2(ty<0.5?-0.29:-0.19,ty<0.5?0.34:0.36),0.070,0.052),0.08); }
      ar=smin(ar,h,0.08);
    }
    if(tank<0.5){ vec2 v=E-S; float l=max(length(v),0.01); cloth=smin(cloth,-smin(-cap(u,S,E,0.285*w,0.285*w),l*mix(0.62,0.48,up)-dot(u-S,v)/l,0.10),0.07); }   // T-shirt sleeve, cut straight and wider than the arm
    gIn=max(gIn,(0.15+0.85*up)*ss(0.10,-0.05,ar)*ss(0.35,0.95,length(u-S)));
    arms=min(arms,ar);
  }
  if(gSit>0.5) cloth=smin(max(cloth,-2.55-u.y),ell(u-vec2(0.0,-2.45),vec2(0.80*w,0.52)),0.25);   // sits on somebody's shoulders: hips, no legs from behind
  cloth+=0.07*(vn(u*vec2(4.5,3.2)+r.y*40.0)-0.5);                              // loose shirt, not skin
  if(u.y<-1.75||u.y>2.3||abs(u.x)>1.7){ gArm=arms; gHair=9.0; float D0=smin(smin(cloth,skin,0.10),arms,0.04); gSkin=min(max(skin,1.1*u.x*u.x-u.y-0.05),arms-cloth); return D0; }   // no head out here
  // head: v.x points the way the face looks
  float ti=(r2.x-0.5)*0.30-gTilt; vec2 v=u-vec2(0.09*s+0.10*s*nod,0.80-0.09*nod); ti+=-0.30*nod*s; v=vec2(v.x*cos(ti)+v.y*sin(ti),-v.x*sin(ti)+v.y*cos(ti)); v.x*=s<0.0?-1.0:1.0;
  float skull=ell(v-vec2(-0.06*as,0.11),vec2(mix(0.320,0.395,as),0.375)),hd=smin(skull,cap(v,vec2(0.09*as,-0.04),vec2(0.17*as,-0.335),0.275-0.04*as,0.160-0.03*as),0.12);
  if(as>0.45){ hd=smin(hd,cap(v,vec2(0.21*as,0.13),vec2(0.215*as,-0.28),0.115,0.095),0.10); hd=smin(hd,cap(v,vec2(0.285*as,0.05),vec2(0.375*as,-0.090),0.042,0.050),0.07);                               // nose, lips, chin
    hd=smin(hd,length(v-vec2(0.310*as,-0.215))-0.052,0.04); hd=smin(hd,length(v-vec2(0.275*as,-0.375))-0.085,0.07); }
  else hd=smin(hd,ell(vec2(abs(v.x)-0.334-0.10*v.y,v.y-0.035),vec2(0.040,0.080)),0.035);
  float n=vn(v*8.0+r.x*90.0)-0.5+0.5*(vn(v*21.0+r.y*50.0)-0.5)*fine,ty=floor(r2.y*2.999)+3.0*fem;
  float hair=smin(ell(v-vec2(-0.075*as,0.16-0.02*fem),vec2(mix(0.328,0.415,as)+0.050*fem*(1.0-as),0.365+0.02*fem)),cap(v,vec2(-0.09*as,0.05),vec2(-0.13*as,-0.24),mix(0.26,0.30,as),0.19),0.15)+n*0.055;
  hair=max(hair,(v.x-0.27*as-0.60*(1.0-as)-0.10)*0.9); hair=max(hair,min(v.x-mix(0.60,0.05,ss(0.40,0.95,as)),0.29-v.y)*0.9+0.02);           // hairline: the face stays skin
  if(ty<0.5||(ty>0.5&&ty<1.5)){ if(ty>0.5) hair=smin(hair,ell(v-vec2(-0.06*as,0.22),vec2(0.44,0.40))+n*0.13,0.08); }                 // short, or curls
  else if(ty<2.5){                                                              // baseball cap, brim forwards or back
    float br=r2.z<0.6?1.0:-1.0; hair=min(max(hair,v.y-0.2),ell(v-vec2(-0.045*as,0.19),vec2(mix(0.350,0.410,as),0.315)));
    hair=smin(hair,as>0.35?cap(v,vec2(0.24*br*as,0.20),vec2(0.60*br*as,0.13),0.055,0.030):cap(v,vec2(-0.27,0.17),vec2(0.27,0.17),0.06,0.06),0.05); }
  else if(ty<3.5) hair=smin(hair,length((v-vec2(-0.26*as+0.05*(r2.z-0.5),0.565))*vec2(0.92,1.10))-0.135+n*0.035,0.035);  // bun
  else if(ty<4.5){ vec2 g=v+vec2(0.10*as+sway*0.25*(v.y-0.3)+0.02*sin(v.y*9.0),0.0); hair=smin(hair,cap(g,vec2(-0.03*as,0.06),vec2(-0.10*as,-0.78-0.15*r2.z),0.375,0.31)+n*0.09,0.08); }
  else hair=smin(hair,cap(v,vec2(-0.36*as,0.30),vec2(-0.60*as+sway*0.6,-0.42+pu*0.35),0.13,0.05)+n*0.05,0.08);   // ponytail, late on the jump
  skin=smin(skin,hd,0.10); gArm=arms; gHair=hair;
  float D=smin(cloth,skin,0.10); D=smin(D,arms,0.04); D=smin(D,hair,0.04);
  gSkin=min(max(skin,1.1*u.x*u.x-u.y-0.05),arms-cloth);                       // a round collar closes the shirt at the neck
  return D;
}
vec2 gDn=vec2(0.0,-1.0);   // straight down, in the hand's own frame
// A forearm and hand near the lens. u in hand lengths from the wrist, y along the hand; fd: where the elbow lies; po: 0 open, 1 loose, 2 pointing, 3 fist
float palm(vec2 u,vec2 fd,vec4 r,float po,float wd){
  vec2 E=fd*1.45; float D=cap(u,vec2(0.0,-0.02),E*0.45,0.150,0.215); D=smin(D,cap(u,E*0.45,E,0.215,0.225),0.10); D=smin(D,cap(u,E,E+7.0*normalize(gDn+vec2((r.x-0.5)*0.35,0.0)),0.225,0.42),0.12);
  if(dot(u-vec2(0.0,0.45),u-vec2(0.0,0.45))>1.9) return D;                      // far from the hand: arm only
  if(po>3.5){ gFi=grip(u); return min(smin(D,smin(cap(u,vec2(0.0,0.05),vec2(0.0,0.34),0.145,0.185),gFi,0.04),0.07),gFr); }
  float h=cap(u,vec2(0.0,0.05),vec2(0.0,0.34),0.145,0.205*wd); h=smin(h,cap(u,vec2(-0.13*wd,0.42),vec2(0.13*wd,0.40),0.085,0.080),0.10);
  for(int n=0;n<4;n++){
    float f=float(n)-1.5,q=fract(r.y*5.3+float(n)*0.37),cu=po<0.5?0.10+0.22*q:po<1.5?0.24+0.30*q:po<2.5?(n==0?0.04:0.92):0.95;
    float L=(n==0?0.43:n==1?0.48:n==2?0.45:0.35),sp=(po<0.5?0.17:0.07)*f+(r.z-0.5)*0.25,s2=sp+(r.w-0.4)*0.9*cu;
    vec2 a=vec2(f*0.108*wd,0.47-0.016*f*f),b=a+L*0.52*(1.0-0.62*cu)*vec2(sin(sp),cos(sp)),c=b+L*0.50*(1.0-0.85*cu)*vec2(sin(s2),cos(s2));
    float g=smin(cap(u,a,b,0.054,0.049),cap(u,b,c,0.049,0.038),0.02); h=smin(h,g,0.035);
  }
  float to=po<0.5?1.0:po<1.5?0.6:0.15; vec2 t0=vec2(-0.15*wd,0.12),t1=t0+0.23*vec2(-sin(0.35+0.55*to),cos(0.35+0.55*to)),t2=t1+0.17*vec2(-sin(0.10+0.45*to),cos(0.10+0.45*to));
  h=smin(h,smin(cap(u,t0,t1,0.085,0.060),cap(u,t1,t2,0.058,0.045),0.03),0.07);
  return smin(D,h,0.07);
}
// How one person moves to the music. b: the crowd's clock in beats, s: who it is. Most people only give in the knees, on every beat or every second one.
// Now and then someone jumps for some eight beats: feet land on the beat, knees give, then a flight no longer than a real jump takes. Nobody is quite in time. A hard, fast song (uDrive): most people jump.
// A slow song: people stand and listen. The weight rests on one foot, goes over, rests on the other: eight beats there and back, four in a very slow song.
// Everyone has a place of their own in that, and some hardly move. -1 left, 1 right.
float listen(float b,float s){
  b-=0.6*fract(s*7.31); float f=floor(fract(s*5.73)*8.0)*0.125,x=mix(sin(6.28318*(b/8.0+f)),sin(6.28318*(b/4.0+f)),ss(0.74,0.88,uSpan)); return x*(1.5-0.5*x*x);
}
float dance(float b,float s){
  b-=0.03+0.11*fract(s*7.31)+0.035*sin(uTime*(0.2+0.3*fract(s*3.17))+s*50.0);
  float p=fract(b),k=0.5+0.5*cos(6.28318*b*(fract(s*5.73)<0.4?0.5:1.0)),knee=-0.34*k*k;
  float air=min(0.76,0.42/uSpan),g=1.0-air,jump=p<g?-0.42*sin(3.1416*p/g):(0.60+0.55*h21(vec2(floor(b),s*91.0)))*4.0*(p-g)*(1.0-p)/(air*air);
  float q=b/8.0+s*13.0,i=floor(q),share=(0.10+0.36*uEnergy+0.45*uDrop+0.24*uDrive)*(1.0-uSlow)-0.07*uSlow,on=mix(ss(0.06,-0.06,h21(vec2(i-1.0,s*37.0))-share),ss(0.06,-0.06,h21(vec2(i,s*37.0))-share),ss(0.0,0.18,q-i)); gOn=on;
  return mix(knee,jump,on)*(fract(s*11.37)<0.18?mix(0.25,0.45,uDrive):1.0);
}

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
// Smoke throws light forwards: a beam that leans towards us burns, one that leans away is faint. mu: -1 away .. 0 across .. 1 at us; 1.0 for a beam across.
float towards(float mu){return pow(1.3025/(1.3025-1.1*mu),1.5);}
void main(){
  float asp=uRes.x/max(uRes.y,1.0),t=uTime,cp=uClothPhase;
  vec2 q=(vUv-0.5)*vec2(asp,1.0);
  float cr=cos(uRoll),sr=sin(uRoll);
  q=mat2(cr,sr,-sr,cr)*q/max(uZoom,0.5); q.y+=0.5;
  vec2 sh=vec2(uShakeX,uShakeY);
  // white light on black; only uRed and uBlue put colour in it, and a flash burns part of that away again
  vec3 white=vec3(1.0,0.985,0.965); float ck=1.0-0.35*uFlash*uFlash;
  vec3 cool=mix(mix(white,vec3(0.92,0.27,0.22),clamp(uRed,0.0,1.0)*ck),vec3(0.27,0.42,0.84),clamp(uBlue,0.0,1.0)*ck);
  float live=1.0-uCalm;
  float Lw=uLeft,Rw=uRight,lf=(uCrowdLift*0.8+0.18+0.25*uDrop+0.12*uDrive)*(1.0-0.65*uSlow),am=(0.14+0.28*uEnergy+0.32*uDrop)*live*(1.0-0.65*uSlow);   // in a slow song: a small nod, the weight from foot to foot, few hands
  vec2 cs=h12(floor(uCutSeed)*1.37+3.0),cs2=h12(floor(uCutSeed)*2.11+59.0);
  int shot=int(mod(floor(uCutSeed),5.0)),cnt=uType<0.5?N:uType<1.5?12:21; if(uType>0.5) shot=5; float wide=uType>1.5?1.0:0.0,hands=uType>0.5&&uType<1.5?1.0:0.0,fogA=clamp(uFog,0.0,1.0);
  float flip=cs.x<0.5?-1.0:1.0,upv=shot==2?1.0:0.0;

  // ---- fog and the light in it
  vec2 p=q+sh*0.6; p.y+=upv*0.18;
  const mat2 R1=mat2(0.80,0.60,-0.60,0.80),R2=mat2(0.45,-0.89,0.89,0.45);   // turned lattices: no square clouds
  float f0=vn(R1*p*vec2(1.6,2.2)+vec2(t*0.06,-t*0.03)+cs*20.0);
  vec2 wp=p+vec2(f0-0.5,0.5-f0)*0.35;
  float f1=vn(R2*wp*vec2(4.0,4.8)+vec2(-t*0.10,t*0.05)+3.7),f2=vn(R1*wp*vec2(9.0,10.0)+vec2(t*0.16,t*0.07)+9.1);
  float cloud=ss(0.33,0.67,flowSmoke(p*vec2(1.2,1.4)+cs*20.0,t)); cloud=0.04+1.62*cloud*cloud*(0.80+0.40*f2);   // clumps beside dark holes, drawn out along the swirls
  float bx=(cs2.x-0.5)*0.9*(shot==3?1.6:1.0),kb=uBack*1.15+uStage*0.75+uWash*0.42+uKick*0.05*live;
  bx*=1.0-0.88*hands; if(hands>0.5) kb=kb*0.85+0.10*uBeams*(0.4+uEnergy)+0.012;
  vec2 lb=vec2(bx,0.56-0.05*hands),ll=vec2(-1.04,0.66),lr=vec2(1.04,0.64);
  vec2 d=p-lb; float rb=dot(d,d),an=vn(vec2(atan(d.x,d.y)*5.0+cs.y*40.0,t*0.15));
  float back=kb*(0.62*exp(-rb*5.0)+0.30*exp(-abs(p.y-0.47)*4.0)+0.030/(rb+0.03)+0.22*an*an*ss(0.0,0.05,rb)/(1.0+rb*5.0));
  float side=0.0; vec2 dl=p-ll,dr=p-lr; float rl=dot(dl,dl),rr=dot(dr,dr);
  float al=vn(vec2(atan(dl.y,dl.x)*8.0,t*0.12+3.0)),ar=vn(vec2(atan(dr.y,-dr.x)*8.0+7.0,t*0.12));
  side+=uLeft*(0.19/(rl+0.12)+0.95*al*al/(1.0+rl*1.8))+uRight*(0.19/(rr+0.12)+0.95*ar*ar/(1.0+rr*1.8));
  float tw=uTop+uWash*0.20+uKick*0.05*live,shaft=0.0;
  for(int i=0;i<5;i++){
    float fi=float(i); vec2 o=vec2(-0.9+fi*0.45+0.2*cs.y,1.25); float an2=0.35*sin(t*(0.11+0.03*fi)+fi*1.9+cs.x*6.0)-0.25*o.x;
    vec2 dir=vec2(sin(an2),-cos(an2)),e=p-o; float a=dot(e,dir),pe=dot(e,vec2(-dir.y,dir.x))/(0.03+abs(a)*0.13);
    shaft+=(tw*0.75+uBeams*(0.05+0.15*uDrop)*(0.5+0.5*sin(t*0.5+fi*2.6)))*exp(-pe*pe*2.0)/(0.7+a);
  }
  // from inside the crowd: beams come in from the left, the right and the roof and cross in the smoke over the heads
  float beam=0.0,rest=hands*uBeams*(0.10+0.34*uEnergy);
  if(hands>0.5) for(int i=0;i<9;i++){
    float fi=float(i),j=mod(fi,3.0)-1.0,g3=floor(fi/3.0); vec2 r=h12(fi*3.0+floor(uCutSeed)*7.0),o=g3<0.5?vec2(-1.12,0.70+0.17*j):g3<1.5?vec2(1.12,0.68+0.17*j):vec2(0.52*j+0.12*(r.x-0.5),1.22);
    vec2 aim=vec2(bx,0.50)+(g3<1.5?vec2(0.0,0.07+0.20*j*(r.y-0.2)):vec2(0.30*j*(r.y-0.7),0.0))+0.09*vec2(sin(t*(0.17+0.05*r.x)+fi*2.1),0.6*cos(t*(0.13+0.06*r.y)+fi)),v=normalize(aim-o),e=p-o; float a=max(dot(e,v),0.0),pe=dot(e,vec2(-v.y,v.x))/(0.016+a*(0.045+0.035*r.x));
    float on=(g3<0.5?uLeft:g3<1.5?uRight:uTop)*(0.55+0.65*r.y)+rest*(0.35+0.65*ss(-0.3,0.9,sin(t*(0.31+0.11*r.y)+fi*1.9)));
    beam+=on*towards(0.62*sin(t*(0.13+0.06*r.x)+fi*2.7))*(exp(-pe*pe*1.6)+0.16*exp(-pe*pe*0.22))/(0.42+a*0.85);
  }
  // and from low behind the stage: unequal fans, narrow and bright at the foot, opening upwards, smoke crawling inside them
  float fan=0.0,fo0=uStage*0.85+uBack*0.95+rest*0.22+0.03*uKick*live;
  if(hands>0.5) for(int i=0;i<4;i++){
    float fi=float(i); vec2 r=h12(fi*5.0+floor(uCutSeed)*3.0+70.0),e=p-vec2(bx+(fi-1.5)*0.125+0.03*(r.x-0.5),0.415); float y=max(e.y,0.0),R=length(e),an2=atan(e.x,max(e.y,0.001)),ac=(fi-1.5)*0.36+0.22*(r.y-0.5)+0.07*sin(t*(0.16+0.07*r.x)+fi*2.3);
    float w=0.070+0.085*r.x,z=(an2-ac)/w; if(z*z<6.0&&e.y>-0.01){ float bl2=vn(vec2(an2*17.0+fi*9.0+0.25*sin(t*0.2+fi),R*1.3-t*0.10)),sm=vn(vec2(an2*6.0+fi*5.0,R*4.5-t*0.32));
    fan+=(0.45+0.75*r.y)*towards(0.62*sin(t*(0.12+0.05*r.y)+fi*2.2))*exp(-z*z)*(0.12+1.45*bl2*bl2)*(0.45+0.90*sm)/(0.16+R*1.25)*ss(-0.01,0.03,e.y); }
  }
  fan*=fo0;
  float top=tw*0.55*ss(0.25,1.1,p.y);
  // when the smoke has built up, tall soft curtains of light drift through it and every lamp draws a body in the air
  float cur=0.0;
  if(fogA>0.01){
    float w1=vn(vec2(p.x*1.6+t*0.050,p.y*0.7-t*0.03)+cs*9.0),x1=p.x*2.3+2.4*w1+t*0.035,c1=vn(vec2(x1*2.6,p.y*0.55+t*0.06)),c2=vn(vec2(x1*7.0+3.0,p.y*0.9-t*0.05));
    cur=ss(0.42,0.86,c1)*(0.45+0.75*c2)*ss(0.36,0.62,p.y)*(1.0-0.45*ss(0.75,1.15,p.y));
    cur*=fogA*(0.10*live+0.02+0.55*uBack+0.45*uStage+0.8*tw+0.45*(uLeft+uRight)+0.35*uBeams+0.05*uKick*live);
  }
  // single lamps, each lighting its own patch: a hot point, a little haze, a short soft shaft. rT, wL, wR: what the people under each row get from above, left and right (x far, y half way, z near)
  float on[15]=float[15](uRoof0,uRoof1,uRoof2,uRoof3,uRoof4,uRoof5,uRoof6,uRoof7,uRoof8,uWall0,uWall1,uWall2,uWall3,uWall4,uWall5),lmp=0.0,bulb=0.0,clo=0.0; vec3 rT=vec3(0.0),wL=rT,wR=rT;   // clo: what the roof lamps give the cloth
  for(int i=0;i<15;i++){
    if(on[i]<0.004) continue;
    int k=i%3; bool roof=i<9; if(roof) k=i/3; float fk=float(k),j=roof?float(i%3)-1.0:i<12?-1.0:1.0,s=0.45+0.275*fk;
    vec2 o=roof?vec2(j*(0.27+0.22*fk)+0.10*(cs.x-0.5),0.74+0.095*fk):vec2(j*(0.54+0.145*fk),0.60+0.055*fk),v=normalize(roof?vec2(-0.16*j+0.10*(cs2.y-0.5),-1.0):vec2(-j,-0.24)),e=p-o;
    float a=dot(e,v),pe=dot(e,vec2(-v.y,v.x))/(0.016*s+max(a,0.0)*0.30),r2=dot(e,e),x=e.x/(0.16+0.20*s);
    lmp+=on[i]*(0.0050*s*s/(r2+0.0045*s*s)+1.15*exp(-pe*pe*1.3-max(a,0.0)*3.6/s)*ss(-0.01,0.05,a)*(0.55+0.9*f1));
    if(roof) clo=lmp; else e.y=abs(e.y)-0.013*s;                                            // two bulbs on the wall
    bulb+=on[i]*exp(-dot(e,e)/(0.000085*s*s));
    float g=on[i]*exp(-x*x); g*=(0.45+0.20*fk)*(roof?1.0:0.40); if(roof) rT[k]+=g; else if(j<0.0) wL[k]+=g; else wR[k]+=g;
  }
  lmp*=(0.30+0.24*cloud)/(0.10+0.68*cloud);                                    // smoke breaks it up, but a lamp in a dark hole still shows
  float hz=0.35+uHaze*0.75+0.55*fogA+0.15*hands,lit=back*(1.0-0.62*hands)+side*(0.75-0.57*hands)+beam*(0.27+0.10*fogA)*(0.45+0.60*cloud)+fan*(0.50+0.16*fogA)*(0.50+0.55*cloud)+(shaft*(0.55+0.55*fogA)+top)*(1.0-0.45*hands)+cur+lmp; lit*=1.0-0.30*fogA; lit=lit/(1.0+(0.22+0.16*fogA)*lit);                     // light held by the fog at this pixel
  vec3 fogC=mix(cool,white,0.75*ss(0.5,1.8,lit*(0.5+cloud)))*lit*hz*(0.10+0.68*cloud);
  vec3 c=vec3(0.0030,0.0034,0.0038)+fogC+cool*cloud*(0.010+0.030*uHaze*live+0.022*fogA*(0.4+0.6*live))*ss(0.0,0.4,p.y);
  // a few lamps far behind, out of focus
  for(int i=0;i<5;i++){
    vec4 r=h24(vec2(uCutSeed+float(i)*7.0,float(i)*3.0+2.0)); vec2 e=p-vec2(mix(-0.85,0.85,r.x),mix(0.56,0.86,r.y)); float R=0.012+0.020*r.z;
    c+=mix(cool,white,0.5)*ss(R*1.15,R*0.80,length(e))*(0.05+0.35*r.w*r.w*(uBeams+kb)+0.4*uStage*r.w);
  }
  // thin streaks, same burst as the wide shot
  float streak=0.0;
  if(uStreak>0.01) for(int i=0;i<4;i++){
    vec4 r=h24(vec2(uStreakSeed+float(i)*7.0,float(i)*3.0+1.0)); vec2 o=vec2(mix(-0.95,0.95,r.y),1.08),v=normalize(vec2(mix(-0.8,0.8,r.z),mix(0.1,0.6,r.w))-o),e=p-o;
    float a=dot(e,v),pe=dot(e,vec2(-v.y,v.x))/(0.004+max(a,0.0)*(0.006+0.016*r.w*r.w)); streak+=uStreak*(exp(-pe*pe)+0.18*exp(-pe*pe*0.12))/(0.45+max(a,0.0)*1.1)*(0.35+0.75*cloud);
  }

  // ---- the far end, for the shot from inside the crowd: two towers and the lip of a stage, almost gone in the smoke, and nobody on it
  if(hands>0.5){
    vec2 g=q+sh*0.8; g.x-=bx; float tx=abs(abs(g.x)-0.265),d8=ss(0.022,0.010,tx)*ss(0.625,0.600,g.y+0.012*ss(0.004,0.010,tx)); d8=max(d8,ss(0.030,0.018,abs(g.x)-0.60)*ss(0.462,0.452,g.y));
    c*=1.0-d8*(0.42-0.22*fogA);
  }
  // ---- the hall itself, seen over people's shoulders: thousands of heads running back to a far line of lamps
  if(wide>0.5&&q.y<0.50&&q.y>0.32){
    vec2 g=q+sh*0.8; float z=0.030/max(0.488-g.y,0.004),k=0.0; float dn=ss(0.489,0.440,g.y);
    if(dn>0.0){
      for(int i=0;i<2;i++){ float fi=float(i),rw=log(max(z,0.05))*9.0+fi*0.5,id=floor(rw),zr=exp((id+0.5-fi*0.5)/9.0); vec2 c0=vec2(g.x/(zr+0.02)*-0.0+g.x*(9.0+26.0*zr)+id*3.7+fi*8.0,fract(rw)-0.5),ci=vec2(floor(c0.x),id+fi*50.0); vec4 r=h24(ci+3.0);
        vec2 e=vec2(fract(c0.x)-0.5-(r.x-0.5)*0.4,c0.y-(r.y-0.5)*0.3-0.10*dance(uBeatPhase,r.z)*am); k+=ss(0.40,0.12,length(e*vec2(1.0,0.9)))*(0.15+r.w*r.w)*ss(0.6,0.1,abs(e.y)); }
      float hd=0.030*lit+0.16*(tw+rT.x+rT.y)+0.05*(uLeft+uRight)+0.07*kb+0.003; k*=ss(3.2,0.3,z);
      c=mix(c,vec3(0.0016)+cool*hd*(0.10+0.9*k)*(0.6+0.8*f1)+fogC*mix(0.55,0.28,ss(0.05,0.8,1.0/(z+0.6)-0.4))*(0.8+0.5*fogA),dn*0.92);
    }
    for(int i=0;i<9;i++){ vec4 r=h24(vec2(float(i)*3.0+uCutSeed,17.0)); vec2 e=q+sh*0.8-vec2((float(i)-4.0+(r.x-0.5)*0.5)*0.23,0.497+0.006*r.y); c+=mix(cool,white,0.5)*ss(0.0060,0.0030,length(e*vec2(0.8,1.0)))*(0.10+0.35*r.z*r.z)*(0.5+uEnergy); }
  }
  // ---- hung cloth along the top edge, well out of focus
  { vec2 g=q+sh*0.9; g.x+=0.02*sin(cp*0.4); float wv=(0.020*sin(g.x*6.0-cp*1.1)+0.010*sin(g.x*13.0+cp*1.6))*0.60;
    if(wide>0.5){                                                              // over the hall: big soft sails gathered at a few points, glowing where the lamps hang behind them
      float lg=clo*0.34+tw*0.95+kb*0.34+side*0.30+0.10*lit+0.05*fogA*live+0.012;
      for(int i=0;i<4;i++){
        float fi=float(i),wd=0.62+0.30*fract(cs.y*3.0+fi*0.38),sx=g.x*(1.0-0.16*fi)/wd+cs2.y*3.0+fi*0.47,s=fract(sx)-0.5,id=floor(sx)+fi*9.0; vec2 h=mix(h12(id+floor(uCutSeed)*5.0),h12(id+1.0+floor(uCutSeed)*5.0),ss(-0.5,0.5,s));
        float yt=0.80+0.085*fi+0.05*(h.x-0.5),ed=yt-(0.075+0.03*h.y)*(1.0-4.0*s*s)+0.010*sin(g.x*3.1-cp*0.55+fi)+0.006*sin(g.x*7.0+cp*0.8);
        float a=ss(-0.012,0.012,g.y-ed); if(a<0.003) continue;
        float v=(g.y-ed)/0.20,xs=0.5-abs(s),dy=0.25+max(g.y-yt+0.16,0.0)*3.0,fan=(xs+0.02)/dy,fo=vn(vec2(fan*8.0+s*2.0+fi*20.0+0.25*sin(cp*0.3+fi),v*0.8+s*5.0+3.0+cp*0.07)),f3=vn(vec2(sx*2.2,v*1.6+cp*0.06)+fi*7.0);
        float hot=exp(-(s*wd*s*wd*14.0+(v-0.55)*(v-0.55)*2.6)),li=lg*(0.20+0.85*hot*(0.6+0.5*h.y))*(0.55+0.60*fo)*(0.70+0.50*f3)+lg*0.55*exp(-v*v*60.0)*0.35;
        c=mix(c,cool*li+fogC*(0.25+0.30*fogA),a*0.80);
      }
      for(int i=0;i<3;i++){ float fi=float(i); vec2 o=vec2((fi-1.0)*0.55+(cs.x-0.5)*0.4,0.98),d=vec2(0.030*(fi-1.0),-0.030),e=g-o; float m=clamp(floor(dot(e,d)/dot(d,d)+0.5),0.0,5.0); e-=d*m; c+=white*ss(0.0085,0.0030,length(e))*(0.02+0.9*tw+0.35*kb)*(0.5+0.5*h21(vec2(m,fi))); }
    }
    else for(int i=0;i<2;i++){
      float fi=float(i),sx=g.x*(i==0?0.95:0.70)+cs2.y*3.0+fi*0.45,s=fract(sx),cat=4.0*s*(1.0-s),ed=(i==0?0.985:1.05)-cat*(i==0?0.13:0.12)-upv*(0.17-0.05*fi)+wv+cs.y*0.03;
      float a=ss(-0.030,0.030,g.y-ed); if(a<0.003) continue;
      float v=(g.y-ed)/0.25,fo=vn(vec2(s*16.0+v*(s-0.5)*22.0+fi*5.0,v*1.2+cp*0.1)),f3=vn(vec2(s*2.0+fi,v*7.0+cp*0.1)),df=0.25+0.55*fo*fo+0.45*f3*f3;
      vec3 k=cool*((lit*0.42+clo*0.25+kb*0.10+side*0.12)*df+tw*(0.20+0.65*fo*fo)*ss(-0.2,1.2,v)+0.006);
      c=mix(c,k,a*0.93);
    } }
  c+=fogC*0.25+cool*streak*0.42*hz+white*bulb*2.6;

  // ---- the people we stand among, nearest first so that whatever they hide is never worked out
  vec3 sum=vec3(0.0); float T=1.0,blur=0.0;
  Lw+=0.55*rest; Rw+=0.55*rest; tw+=0.35*rest;
  float amb=0.35*(uBack+uStage)+0.5*(Lw+Rw)+0.5*tw+uWash*0.25;
  // about one raised hand in seven films, in most cuts; the screens follow the light in the hall and are dim when it is dark
  float pg=h21(vec2(floor(uCutSeed)*1.9+2.0,5.0)),pr=pg<0.28?0.0:hands>0.5?0.18:0.16,pl=0.085+0.62*(kb*0.6+0.35*(Lw+Rw)+0.5*tw); pl/=1.0+0.9*pl;
  // hands and forearms right in front of the lens: large, soft, never quite still
  if(hands>0.5) for(int i=0;i<9;i++){
    vec4 r=h24(vec2(floor(uCutSeed)*2.3+float(i)*9.0,float(i)*7.0+21.0)),r2=h24(vec2(floor(uCutSeed)*0.7+float(i)*31.0,float(i)*3.0+8.0));
    float fi=float(i),big=i<3?1.0:0.0,far3=i>5?1.0:0.0,s=mix(mix(0.115+0.030*r.x,0.078+0.020*r.x,far3),0.215+0.075*r.x,big),h=dance(uBeatPhase,r2.z),pu=dance(uBeatPhase-0.12,r2.z)*(1.0-0.8*uSlow),lv=ss(0.0,0.35,lf*1.1+0.52-0.38*uSlow-r2.w*0.70-(1.0-big)*0.10),fm=step(h21(vec2(fi*7.0+3.0,floor(uCutSeed)*2.7+1.0)),pr); gFr=gFi=9.0; gLs=step(0.55,fract(r.x*9.7)); if(fm>0.5){h*=0.35;pu*=0.20;lv=1.0;}
    float x=i<1?-0.66+(r.y-0.5)*0.36:i<2?0.66+(r.y-0.5)*0.36:i<3?(cs.y<0.5?-1.0:1.0)*(0.34+0.12*r.y):(i<6?(fi-4.0)*0.50:(fi-7.0)*0.36)+(r.y-0.5)*0.34,ho=t*(0.7+0.5*r.w)+r.z*30.0;
    vec2 W=vec2(x+0.018*sin(ho),mix(mix(0.40,0.42,far3),i<2?0.47:0.27,big)+mix(0.15,0.20,big)*(r.z-0.5)+(h*0.055+pu*0.035)*(0.35+am*2.2)*(0.5+r.w)-(1.0-lv)*0.62)*vec2(1.0,1.0);
    float th=(r2.x-0.5)*0.75-0.30*x+0.10*sin(ho*0.8+1.0)+0.12*uSlow*listen(uBeatPhase,r2.z)+0.14*pu*live*(r.w-0.3),wr=(r2.y-0.5)*1.1+0.22*pu*live,sd=r.w<0.5?-1.0:1.0; if(fm>0.5){ th=0.16*(r2.x-0.5)-0.10*x+0.025*sin(ho*0.8); wr=0.22*(r2.y-0.5)+0.02*sin(ho); } vec2 g=q+sh*(3.4-0.7*(1.0-big)-0.7*far3)-W;
    vec2 dh=vec2(sin(th+wr),cos(th+wr)),u=vec2(g.x*dh.y-g.y*dh.x,dot(g,dh))/s; vec2 fd=-vec2(sin(-wr),cos(-wr)); u.x*=sd; fd.x*=sd; gDn=vec2(dh.x*sd,-dh.y);
    float po=r2.w<0.34?0.0:r2.w<0.72?1.0:r2.w<0.88?2.0:3.0,D=9.0; if(fm>0.5) po=4.0;
    if(T>0.01&&abs(g.x)<2.3*s&&g.y<1.5*s&&(far3<0.5||q.y>0.12)) D=palm(u,fd,r2,po,0.55+0.45*r.x);
    vec2 nn=vec2(dFdx(D),dFdy(D))*s*uRes.y; nn/=max(length(nn),1.0);
    float bl=(0.0024+0.0025*(1.0-far3)+0.008*big+0.010*abs(pu)*am)/s,cv=ss(bl,-bl,D)*mix(ss(-0.04,0.13,q.y),ss(0.12,0.29,q.y),far3); if(big>0.5) cv=ss(bl,-bl,D);   // the smaller arms sink into the dark between the bodies
    if(cv>0.002){
      float e=ss(-0.115-bl*0.5,0.02,D),form=ss(-0.20,0.0,D),fo=vn(u*vec2(4.0,2.2)+r.xy*20.0),dp=ss(0.62,0.05,q.y),band=r2.x>0.68?ss(0.03,0.0,abs(dot(u,normalize(fd))-0.22)-0.05):0.0;
      float kr=kb*(0.30+0.70*exp(-rb*1.6)),gl=max(-nn.x,0.0),gr=max(nn.x,0.0),gt=max(nn.y,0.0),fl=(Lw+wL.y+wL.z)/(0.5+rl*0.7),fr=(Rw+wR.y+wR.z)/(0.5+rr*0.7),tw2=tw+rT.y+rT.z;
      float li=e*e*(kr*mix(0.50,0.24,1.0-big)*(1.0+0.6*nn.y)*(0.45+0.75*fo)+0.9*(fl*gl+fr*gr)+0.9*tw2*gt)*mix(0.42,0.26,far3)+0.30*form*(fl*gl+fr*gr+tw2*gt*0.6)+amb*(0.050+0.050*fo)*(1.0-0.55*dp);
      vec3 k=vec3(0.0014)+cool*li*(0.55+0.6*fo)*(1.0-0.55*dp)*(1.0-0.75*band)+fogC*(0.018+0.035*fogA+0.055*far3+0.02*(1.0-big))*(1.5-big);
      if(fm>0.5){ float ph=ss(bl,-bl,gFr)*(1.0-ss(bl,-bl,gFi)),sb=0.03+bl*0.6,sc=ss(1.0+sb,1.0-sb,max(abs(gSc.x),abs(gSc.y))); vec3 pic=vec3(0.0010)+white*0.020*amb*ss(-0.05,0.0,gFr)+cool*pl*film(gSc,r.y)*sc+fogC*(0.018+0.035*fogA+0.055*far3)*(1.5-big);
        k+=cool*pl*0.16*exp(-max(gFr,0.0)*9.0)*(1.0-ph)*form; k=mix(k,pic,ph); }
      sum+=T*cv*k; blur+=T*cv*mix(mix(0.38,0.10,far3),0.95,big); T*=1.0-cv;
    }
  }
  for(int i=cnt-1;i>=0;i--){
    vec4 a,b; gSit=0.0; gHold=-1.0; gFr=gFi=9.0; if(uType<0.5){a=A[shot*N+i];b=B[shot*N+i];} else if(T>0.01) who(i,uType,a,b,gSit); else a=b=vec4(0.0);
    float D=9.0,near=a.w,bl=0.0,mv=0.0,soft=0.0; vec4 r=vec4(0.0),r2=r; vec2 u=vec2(0.0);
    if(a.z>0.001&&T>0.01&&!(uType>0.5&&a.w<0.30&&q.y<0.105)){
      r=h24(vec2(floor(uCutSeed)+float(i)*13.0,float(i)*5.0+11.0)); r2=h24(vec2(floor(uCutSeed)*1.7+float(i)*3.0,float(i)*29.0+5.0));
      float sz=a.z*(0.92+0.16*r.y),en=(0.35+0.95*r.z)*(near>0.8?0.75:1.0); if(gSit>0.5){r.x=r.x<0.4?0.30:0.75;en*=0.45;}
      vec2 po=flip>0.0?b.yz:b.zy; if(near<0.7&&abs(b.x)<0.72&&h21(vec2(float(i)*11.0+1.0,floor(uCutSeed)*3.3+4.0))<pr){ gHold=r2.w<0.5?0.0:1.0; gLs=step(0.55,fract(r2.x*9.7)); if(gHold<0.5) po=vec2(1.0,0.0); else po=vec2(0.0,1.0); en*=0.45; }
      float h=dance(uBeatPhase,r2.z),pu=dance(uBeatPhase-0.10,r2.z)*(0.35+0.65*live*ss(0.05,0.5,am+uCrowd*0.2)),jp=gOn*(1.0-uSlow),calmer=(0.25+0.75*r.z)*(0.40+0.60*ss(-0.6,0.3,sin(t*(0.13+0.10*r.x)+r.y*40.0)));
      float sw=mix(0.45*sin(1.5708*(uBeatPhase-0.2*r.w)+6.28318*r.x*7.0)*(1.0-0.7*gOn)*(0.35+0.65*live),listen(uBeatPhase,r2.z)*calmer,uSlow),late=listen(uBeatPhase-0.45,r2.z)*calmer*uSlow; pu*=1.0-0.8*uSlow; h*=(1.0+0.8*jp)*(1.0+0.20*uDrive*jp);
      gTilt=0.06*sw*(1.0-uSlow)+0.27*late; gWave=0.13*late;                      // the head and the arms follow the body a little later, to the same side
      vec2 o=vec2(a.x*flip+((r.w-0.5)*0.09)*min(1.0,sz*7.0),a.y+(r2.x-0.5)*min(0.04,sz*0.22)+h*am*en*sz*0.95);
      vec2 g=q+sh*(1.5+1.9*near); g.x*=1.0+upv*0.30*(g.y-0.3);
      u=(g-o)/sz; u.x-=0.05*(r.x-0.5)*(u.y+2.0)+0.040*sw*(u.y+5.0);                          // the whole body leans, from the feet
      u.y+=0.07*sw*u.x*(near>0.8?0.5:1.0);                                       // the shoulder on that side goes down
      bl=(0.0021+0.0035*ss(0.30,0.05,near)*(uType<0.5?1.0:0.25)+0.0130*ss(0.60,1.0,near))/sz; soft=0.22*ss(0.32,0.05,near)+0.62*ss(0.60,1.0,near); if(uType>0.5) soft=0.10*ss(0.20,0.0,near)+0.72*ss(0.38,0.70,near);   // focus sits on the dancers in the middle
      if(abs(u.x)<(u.y<-1.95?1.35:2.8)&&u.y>(gSit>0.5?-3.2:-9.0)&&u.y<(po.x+po.y<0.5?1.75:3.9)) D=body(u,b.x*flip+(r.x-0.5)*0.35+0.10*sw*uSlow,po,r,r2,pu*(0.5+0.5*en),ss(0.5,-0.4,h)*(0.4+0.6*live)*(1.0-uSlow*(r2.w<0.5?0.85:0.45)),upv>0.5?1.0:lf+0.15*(1.0-uSlow)+0.45*jp,sw*0.5,near<0.8?1.0:0.4);
      mv=1.0;
    }
    vec2 nn=vec2(dFdx(D),dFdy(D))*a.z*uRes.y; nn/=max(length(nn),1.0);
    float cv=ss(bl,-bl,D)*mv; if(uType>0.5&&near<0.30) cv*=ss(0.105,0.165,q.y); if(cv>0.002){                                      // no 'continue': dFdx needs every pixel to come round the loop
    float hairy=ss(0.09,-0.09,gHair),sk=ss(0.05,-0.05,gSkin)*(1.0-hairy),alb=mix(r2.y<0.35?0.50:0.12,0.34,sk); alb=mix(alb,0.06,hairy);
    float e=ss(-0.055-0.05*hairy-bl*0.8,0.02,D),form=ss(mix(-0.42,-0.17,max(ss(0.12,-0.02,gArm),ss(0.05,0.35,u.y))),0.0,D),fold=vn(u*vec2(3.0,2.0)+vec2(u.y,-u.x)*1.2+r.x*30.0);
    float kr=kb*(0.35+0.65*exp(-rb*2.0)),gl=max(-nn.x*0.95+nn.y*0.25,0.0),gr=max(nn.x*0.95+nn.y*0.25,0.0),gt=max(nn.y,0.0);
    vec3 rw=vec3(ss(0.40,0.12,near),0.0,ss(0.35,0.70,near)); rw.y=1.0-rw.x-rw.z; float fl=(Lw+dot(wL,rw))/(0.5+rl*0.7),fr=(Rw+dot(wR,rw))/(0.5+rr*0.7),tw2=tw+dot(rT,rw);   // a lamp lights the people at its own distance
    float rim=e*e*(kr*(0.55+0.45*nn.y)+1.15*(fl*gl+fr*gr)+tw2*gt*1.1)*(0.38+0.62*sk+0.62*hairy)*(0.25+0.75*ss(-2.2,-0.4,u.y))*(0.55+0.75*fold);
    rim*=uType<0.5?1.0:(0.50+0.50*ss(0.15,0.45,near))*mix(0.22,1.0,ss(0.06,0.34,q.y)); rim+=(uType<0.5?1.0:0.35)*gIn*ss(-0.12,0.0,gArm)*(kr*0.25+tw2*0.2+0.35*(fl+fr))*ss(-0.06,-0.16,D);        // an arm reads in front of its own body
    float dif=form*form*(fl*gl+fr*gr+tw2*gt*0.8)*1.1*(1.0-0.75*near*near)*(0.3+0.7*ss(-2.4,-0.5,u.y))+amb*0.12*(0.4+fold);
    // cloth: folds hanging from the shoulders, a collar and sleeve hems that catch the light and shade the skin below them
    float wov=(1.0-sk)*(1.0-hairy),fd=vn(vec2(u.x*5.5+u.y*1.3*clamp(u.x*2.5,-1.0,1.0),u.y*1.5-sqrt(u.x*u.x+0.06)*1.6)+r.y*30.0),hem=ss(0.0,-0.10,D)*(1.0-hairy);
    float shade=mix(1.0,0.50+1.05*ss(0.15,0.85,fd),wov)*(1.0-0.50*hem*exp(-(gSkin+0.030)*(gSkin+0.030)*900.0)); dif*=shade*mix(1.0,0.10+0.90*ss(0.72,1.12,gTor),(1.0-sk)*ss(-0.10,-0.45,u.y)); rim*=mix(1.0,shade,0.5);
    dif+=0.06*amb*hem*exp(-(gSkin-0.022)*(gSkin-0.022)*3500.0);
    vec3 k=vec3(0.0014,0.0015,0.0017)+cool*(alb*dif*(0.55+0.7*fold)*(1.0-0.45*ss(0.1,0.4,u.y)*ss(0.0,0.15,gArm))+rim*0.62*(1.0-0.78*near*near));
    float veil=mix(0.14+0.16*fogA,0.006+0.012*fogA,ss(0.05,0.58,near)); if(uType>0.5) veil=mix(mix(0.30,0.52,fogA),0.010+0.02*fogA,ss(0.0,0.62,near))*mix(0.15,1.0,ss(0.08,0.40,q.y));   // nobody sees light between packed bodies low down
    if(gHold>-0.5){ float ph=ss(bl,-bl,gFr)*(1.0-ss(bl,-bl,gFi)),sb=0.03+bl,sc=ss(1.0+sb,1.0-sb,max(abs(gSc.x),abs(gSc.y)));
      k+=cool*pl*0.16*exp(-max(gFr,0.0)*9.0)*(1.0-ph)*form; k=mix(k,vec3(0.0010)+white*0.020*amb*ss(-0.04,0.0,gFr)+cool*pl*film(gSc,r.y)*sc,ph); }
    float bk=vn(R1*q*vec2(2.6,3.4)+vec2(t*(0.05+0.05*near)+near*13.0,near*31.0-t*0.02))*0.7+f1*0.3; bk=0.30+1.55*ss(0.30,0.72,bk); if(uType<0.5) bk=mix(1.0,bk,0.45); veil*=bk;   // every depth has its own bank of it
    k+=fogC*veil+cool*cloud*(1.0-near)*0.008;
    if(near<0.8) sum+=T*fogC*(0.010+0.016*fogA+0.012*hands)*cloud*bk;
    sum+=T*cv*k; blur+=T*cv*soft; T*=1.0-cv; }
  }
  // ---- the crowd dissolving into the light: two rows of small heads, shoulders, arms
  if(T>0.01) for(int L=0;L<2;L++){
    float fl=float(L),R=(L==0?0.036:0.054)*(1.0-0.42*hands-0.66*wide),base=(L==0?0.425:0.385)-upv*0.22+(L==0?0.022:0.030)*wide-0.005*hands,cw=R*3.5; vec2 g=q+sh*(1.0+0.5*fl);
    float D=9.0,scr=0.0;
    if(g.y<base-R*6.0) D=-9.0; else if(g.y<base+R*7.5){
      g.y-=R*(1.5+2.2*wide+0.8*hands)*(vn(vec2(g.x*(3.0+9.0*wide)+fl*5.0,fl+cs.x*30.0))-0.5); float x=g.x/cw+fl*17.3+cs2.x*90.0,id0=floor(x); D=(g.y-base)/R+2.1+0.3*sin(x*2.1);
      for(int j=-1;j<=1;j++){
        float id=id0+float(j); vec4 r=h24(vec2(id,fl*31.0+7.0)),r2=h24(vec2(id+50.0,fl*17.0+3.0));
        float h=dance(uBeatPhase,r.x)*am*(0.3+r.y),sw=mix(sin(t*(0.9+0.8*r2.x)+r.x*20.0),listen(uBeatPhase,r.x),uSlow);
        vec2 u=(g-vec2((id-fl*17.3-cs2.x*90.0+0.5+(r.x-0.5)*0.6)*cw,base+R*((r.w-0.5)*1.6+h*2.0)))/R/(0.85+0.35*r2.y); u.x-=sw*0.22;
        float dd=ell(u,vec2(0.74,0.96)); dd=smin(dd,length(u-vec2((r2.x-0.5)*0.9,0.30-0.75*r2.w))-0.60-0.22*r2.w,0.4);
        dd=smin(dd,cap(u,vec2(0.0,-1.9),vec2(0.0,-0.8),0.62,0.50),0.5); dd=smin(dd,cap(u,vec2(-1.30,-2.30),vec2(1.30,-2.30),0.66,0.66),1.1); dd+=0.22*(vn(u*2.3+r.xy*30.0)-0.5); dd=min(dd,cap(u,vec2(0.0,-3.4),vec2(0.0,-8.0),1.6,1.5));
        for(int m=0;m<2;m++){
          float sd=m==0?-1.0:1.0,ra=m==0?r.z:r2.z,up=ss(0.0,0.3,lf*0.52-0.10-ra); if(up<0.01) continue;
          float va=fract(ra*7.3+r2.w),a=0.15+0.85*va-h*0.3,b=a*(0.3-1.1*r2.w)-0.1+h*0.7;
          vec2 S=vec2(sd*1.4,-2.2-3.0*(1.0-up)),E=S+2.5*vec2(sd*sin(a),cos(a)),w=vec2(sd*sin(b),cos(b)),H=E+2.3*w;
          dd=smin(dd,smin(cap(u,S,E,0.44,0.31),cap(u,E,H,0.30,0.17),0.15),0.2); dd=smin(dd,cap(u,H+w*0.2,H+w*1.15,0.27,0.16+0.12*va),0.15);
          if(uType>0.5&&fract(ra*31.7+r2.x*5.0)<pr*0.7){ vec2 pq=abs(u-H-vec2(0.0,0.95))-(va<0.5?vec2(0.24,0.46):vec2(0.46,0.24)); float pd=max(pq.x,pq.y); dd=min(dd,pd); scr=max(scr,ss(-0.02,-0.16,pd)*up); }   // a tiny screen
        }
        D=min(D,dd);
      }
    }
    float bl=0.13+0.02*fl,cv=ss(bl,-bl,D),rim=cv*ss(-0.55,0.05,D);
    c=mix(c,vec3(0.0016)+cool*(0.012*lit+rim*(kb*0.10+side*0.10+(tw+4.0*rT.x)*0.05)*(1.0-0.75*hands-0.35*wide))*(0.5+cloud)+fogC*(uType<0.5?1.0:mix(0.14,1.0,ss(0.08,0.42,q.y)))*(L==0?0.50+0.22*fogA:0.30+0.25*fogA),cv);
    c+=cool*pl*0.55*scr*cv+fogC*0.10*cloud;
  }

  c=sum+c*T;
  // smoke between us and them, and the lamp flaring in the lens
  c+=mix(fogC,cool*lit*hz*0.40,0.7)*0.022+cool*hands*beam*(0.020+0.030*fogA)*(0.4+cloud)+cool*(0.014*side+0.016*back)*(0.65+0.6*f0)+cool*streak*0.012;
  float wi=ss(0.35,0.95,sin(t*0.19+cs.x*6.3))*ss(0.50,0.82,vn(R1*q*vec2(1.3,2.1)+vec2(-t*0.13,t*0.03)+cs2*7.0)*0.75+f0*0.25)*(0.6+0.4*f1);
  c=c*(1.0-0.22*wi)+cool*wi*(0.030*amb+0.055*lit);
  oCol=vec4(max(c,0.0),clamp(blur+T*0.34,0.0,1.0));
}
