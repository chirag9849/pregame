// far.frag: the same hall through one real camera, standing in other places (uAngle 1..6, and 8..12 with pictures of their own; there is no 7; a minus sign is the same place on the other side of the hall). World in metres: x to the right when you face the stage, y up,
// z towards the stage, whose front edge is z=0. People, cloth, beams and the light in the fog are all worked out from the same ray, so they share one vanishing point.
in vec2 vUv; out vec4 oCol;
uniform vec2 uRes;
uniform float uTime,uFlash,uFlashPos,uBeams,uKick,uEnergy,uDrop,uShakeX,uShakeY,uRoll,uZoom,uClothPhase,uCrowdLift,uBeatPhase,uSlow,uHaze,uCalm,
  uStage,uTop,uLeft,uRight,uBack,uStreak,uStreakSeed,uWash,uRed,uBlue,uFog,uCutSeed,uAngle,uDropAge,uDrive,
  uRoof0,uRoof1,uRoof2,uRoof3,uRoof4,uRoof5,uRoof6,uRoof7,uRoof8,uWall0,uWall1,uWall2,uWall3,uWall4,uWall5;   // single lamps: above the cloth (rows from the stage towards us: left, middle, right), on the left wall, on the right wall

vec2 h12(float p){vec3 a=fract(vec3(p)*vec3(0.1031,0.1030,0.0973));a+=dot(a,a.yzx+33.33);return fract((a.xx+a.yz)*a.zy);}
float h21(vec2 p){vec3 a=fract(p.xyx*0.1031);a+=dot(a,a.yzx+33.33);return fract((a.x+a.y)*a.z);}
vec4 h24(vec2 p){vec4 a=fract(p.xyxy*vec4(0.1031,0.1030,0.0973,0.1099));a+=dot(a,a.wzxy+33.33);return fract((a.xxyz+a.yzzw)*a.zywx);}
float vn(vec2 p){vec2 i=floor(p),f=p-i;f=f*f*(3.0-2.0*f);
  return mix(mix(h21(i),h21(i+vec2(1.0,0.0)),f.x),mix(h21(i+vec2(0.0,1.0)),h21(i+vec2(1.0,1.0)),f.x),f.y);}
float ss(float a,float b,float x){x=clamp((x-a)/(b-a),0.0,1.0);return x*x*(3.0-2.0*x);} // edges may run either way
float smin(float a,float b,float k){float h=max(k-abs(a-b),0.0)/k;return min(a,b)-h*h*k*0.25;}
float cap(vec2 p,vec2 a,vec2 b,float ra,float rb){vec2 u=p-a,v=b-a;float h=clamp(dot(u,v)/dot(v,v),0.0,1.0);return length(u-v*h)-mix(ra,rb,h);}
float ell(vec2 p,vec2 r){float k=length(p/r);return k<0.001?-min(r.x,r.y):k*(k-1.0)/max(length(p/(r*r)),0.0001);}
float box(vec2 p,vec2 h){p=abs(p)-h;return max(p.x,p.y);}
// smoke, as in scene.frag
float smk(vec2 p,float s,float e){
  vec2 w=vec2(vn(p*1.1+vec2(s,e)),vn(p*1.1+vec2(s+31.7,-e)))-0.5; p+=w*0.62;
  vec2 a=mat2(0.80,0.60,-0.60,0.80)*p,b=mat2(0.28,0.96,-0.96,0.28)*p;
  return ss(0.24,0.78,vn(p*1.9+vec2(-e,s))*0.50+vn(a*4.1+w*0.9+vec2(s,e*1.7))*0.31+vn(b*8.9+w*1.3+vec2(e*2.3,s))*0.19);}

// ---- people. arm, person and limb come from stage.frag, body from crowd.frag
// A raised hand's life: arm slot id of row n. Every 13 to 30 s there is a chance that it goes up, stays 4 to 13 s and sinks again; it is always down where one cycle ends and the next begins.
// x how far up, 0..1; y,z this cycle's own random numbers
vec3 arm(float id,float n,float want){
  vec2 q=h12(id*1.37+n*71.0+5.0); float T=13.0+17.0*q.x,s=uTime/T+q.y*9.0,j=floor(s); vec4 z=h24(vec2(id*2.0+j*13.0+7.0,n*11.0+j+2.0));
  float gate=ss(z.x-0.03,z.x+0.05,want); if(gate<=0.0) return vec3(0.0);
  float hold=min(4.0+9.0*z.y,T-3.5),e=(s-j)*T-(T-3.4-hold)*z.z;                         // rises for about a second and a half, falls a little slower
  return vec3(gate*ss(0.0,1.3+0.5*z.w,e)*ss(hold+3.3,hold+1.3,e),z.w,fract(z.y*17.0+z.z));
}
// Someone seen from far behind against the light: head, neck, sloping shoulders, nothing below. u is in head lengths from the pit of the neck
float person(vec2 u,vec4 r,vec4 r2){
  float w=mix(0.66,1.0,r.x)*(0.90+0.16*r2.x),s=r.y-0.5;                                   // turned more or less sideways; which way the head hangs
  vec2 b=vec2(u.x/(1.0+0.30*clamp(-0.35-u.y,0.0,0.7)),max(u.y,-0.54)); float d=smin(cap(b,vec2(-0.56*w,-0.54+0.14*s),vec2(0.56*w,-0.54-0.14*s),0.35,0.35),cap(b,vec2(0.0,-0.30),vec2(0.14*s,0.34),0.38*w,0.225),0.50);   // the back goes straight down into the row in front
  if(u.y<-0.1||abs(u.x)>0.9) return d;
  vec2 v=u-vec2(0.24*s,0.56-0.12*r2.y); v=vec2(v.x+v.y*s*0.5,v.y);
  float hd=ell(v,vec2(0.310+0.055*r2.z,0.400));
  float ty=r2.w*6.0;
  if(ty<1.0) hd=smin(hd,ell(v-vec2(0.10*s,0.07),vec2(0.42,0.40)),0.10);                                    // a lot of hair
  else if(ty<2.2) hd=smin(hd,cap(v,vec2(0.0,0.04),vec2(-0.20*s,-0.62),0.345,0.29),0.10);                   // long hair
  else if(ty<2.7) hd=smin(hd,length(v-vec2(0.25*s,0.44))-0.14,0.10);                                      // tied up
  else if(ty<3.4) hd=smin(hd,cap(v,vec2(0.0,0.17),vec2(0.60*s,0.13),0.29,0.09),0.06);                      // cap
  return smin(d,hd,0.10);
}
// One raised arm, long and nearly straight: the elbow comes up from behind the shoulder, the forearm follows. a: arm() above
float limb(vec2 u,float sd,float w,vec3 a,float sway,float det,out vec2 H){
  float le=0.07+0.48*a.y,be=0.10+0.62*(a.z-0.25)*a.z; vec2 A=vec2(sd*0.55*w,-0.34);
  vec2 E=A+vec2(sd*(sin(le)*1.05+0.35*a.x*(1.0-a.x))+sway*0.5,mix(-1.75,1.02*cos(le),a.x)),k=vec2(sd*sin(le-be)+sway,1.0); k/=length(k); H=E+0.92*k;
  float d=smin(cap(u,A,E,0.235,0.185),cap(u,E,H,0.185,0.108),0.12); vec2 v=u-H; v=vec2(v.x*k.y-v.y*k.x,dot(v,k));
  float h=ell(v-vec2(0.03*sd,0.24),vec2(0.195-0.04*a.z,0.28));
  if(det>0.5&&a.z>0.35&&dot(v,v)<0.8){h=smin(h,cap(v,vec2(-0.05,0.25),vec2(-0.10,0.50),0.060,0.042),0.06);h=smin(h,cap(v,vec2(0.05,0.25),vec2(0.07,0.54),0.060,0.042),0.06);h=smin(h,cap(v,vec2(0.06*sd,0.10),vec2(0.22*sd,0.30),0.060,0.045),0.06);}   // an open hand, only where it is near enough to tell
  return smin(d,h,0.06);
}
float gHang=0.0;   // 1: both arms hang, 2: the right one lies round a neighbour's shoulders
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
    a.x+=pu*0.20; a.y-=pu*(0.30+0.25*rb);
    a=mix(vec4(2.62+0.25*ra,-1.35-0.5*rb-pu*0.35,0.92,0.50+0.2*ra),a,up);
    if(gHang>0.5) a=(gHang>1.5&&m==1)?vec4(1.86,1.66,0.74,0.62):vec4(2.93-0.08*ra,3.02+0.22*rb,0.95,0.92);
    float rs=ss(1.9,0.5,a.x);                                                  // the shoulder rides up with the arm
    vec2 S=vec2(sd*(0.73-0.08*rs)*w*cx,-0.27+0.15*rs),E,H,d1=vec2(sd*sin(a.x)*mix(0.35,1.0,cx)+0.65*s*as*sin(a.x),cos(a.x)),d2=vec2(sd*sin(a.y)*mix(0.45,1.0,cx)+0.30*s*as+sway*0.15,cos(a.y));
    E=S+1.42*a.z*d1; d2=normalize(d2); H=E+1.24*a.w*d2;
    cloth=smin(cloth,cap(u,vec2(0.0,-0.02),S,0.23,0.265*w),0.32); cloth=smin(cloth,cap(u,S,vec2(sd*0.27*w*cx,-1.35),0.27*w,0.36*w),0.22);                  // trapezius out to the deltoid
    float ar=cap(u,S,E,0.245*w,0.178*w),fo=cap(u,E,mix(E,H,0.33),0.168*w,0.182*w); fo=smin(fo,cap(u,mix(E,H,0.33),H,0.180*w,0.102*w),0.04);
    ar=smin(ar,fo,0.10);
    // hand
    float wr=(rb-0.5)*0.7+pu*0.25; vec2 k=u-H,x=vec2(d2.x*cos(wr)-d2.y*sin(wr),d2.x*sin(wr)+d2.y*cos(wr)); k=vec2(k.x*x.y-k.y*x.x,dot(k,x))*vec2(sd,1.0);
    if(dot(k-vec2(0.0,0.35),k-vec2(0.0,0.35))<0.6){
      float ty=gHang>0.5?1.0:po>3.5?2.0:floor(rb*2.99),wd=0.62+0.38*ra,h;                    // 0 open, 1 loose, 2 pointing; the palm turns edge-on
      {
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
  cloth+=0.07*(vn(u*vec2(4.5,3.2)+r.y*40.0)-0.5);                              // loose shirt, not skin
  if(u.y<-1.75||u.y>2.3||abs(u.x)>1.7){ gArm=arms; gHair=9.0; float D0=smin(smin(cloth,skin,0.10),arms,0.04); gSkin=min(max(skin,1.1*u.x*u.x-u.y-0.05),arms-cloth); return D0; }   // no head out here
  // head: v.x points the way the face looks
  float ti=(r2.x-0.5)*0.30-sway*0.25; vec2 v=u-vec2(0.09*s+0.10*s*nod,0.80-0.09*nod); ti+=-0.30*nod*s; v=vec2(v.x*cos(ti)+v.y*sin(ti),-v.x*sin(ti)+v.y*cos(ti)); v.x*=s<0.0?-1.0:1.0;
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

// ---- the DJ, seen from behind. Lengths in head lengths from the pit of the neck, z towards the crowd. Body, shoulders, head and hands each follow the one before a little later, and no two beats are alike
float dip(float b){b=fract(b);return 1.0-ss(0.0,0.60,b)+ss(0.60,1.0,b);}              // 1 on the beat: quickly down into the knees, slower up again
float hold(float x,float k){float i=floor(x);return mix(h12(i*1.7+k).x,h12(i*1.7+1.7+k).x,ss(0.15,0.75,x-i));}   // stays at one value for a while, then moves on to the next
float foot(float b){float x=b/3.0+0.7*vn(vec2(b*0.17,3.0)),i=floor(x);return (mod(i,2.0)*2.0-1.0)*mix(0.4+0.6*h12(i+9.0).x,-0.4-0.6*h12(i+10.0).x,ss(0.05,0.95,x-i));}   // which foot carries the weight, -1..1; changes every 2 to 5 beats
vec3 seen(vec3 p){float s=11.26/(11.26+p.z);return vec3(p.x*s,(p.y-2.94)*s+2.94,s);}      // where the camera sees a point, and how large
vec2 does(int m,float z){return m==1?vec2(step(z,0.30),step(0.42,z)*step(z,0.56)):vec2(step(0.30,z)*step(z,0.42),step(0.56,z)*step(z,0.66));}   // what a hand does in one spell: up to the crowd, at the headphones, or neither: on the desk
float dj(vec2 u,out vec2 mid){
  float t=uTime,B=uBeatPhase,on=ss(0.0,3.0,B)*ss(4096.0,4093.0,B);                       // the beat count starts again at 4096
  float a=(1.0-uCalm)*(0.35+0.65*uEnergy)*(1.0-0.45*uSlow)*on,k=a*(0.80+0.50*(vn(vec2(B*0.23,7.0))-0.5)+0.22*cos(3.14159265*B)*ss(0.35,0.65,vn(vec2(B*0.07,1.0)))),aw=on*(0.5+0.5*a);
  float b0=dip(B)*k,b1=dip(B-0.07)*k,b2=dip(B-0.12)*k,w0=foot(B)*aw,w1=foot(B-0.35)*aw,w2=foot(B-0.75)*aw,lean=0.35+0.35*vn(vec2(t*0.19,2.0));
  // spells of 4 to 8 seconds; at least one hand stays at the desk
  float s=t/5.6+0.45*vn(vec2(t*0.09,5.0)),j=floor(s),e=(s-j)*5.6; vec4 z0=h24(vec2(j-1.0,31.0)),z1=h24(vec2(j,31.0)); vec2 go=vec2(ss(0.0,1.4,e-0.7*z1.y),ss(0.0,1.4,e-0.7*z1.z)),q0=mix(does(0,z0.x),does(0,z1.x),go.x),q1=mix(does(1,z0.x),does(1,z1.x),go.y); float loud=1.0-ss(0.35,0.90,uSlow); q0.x*=loud; q1.x*=loud;
  float cy=0.16*w1+0.20*(q0.x-q1.x),ti=-0.09*w1+0.05*(q1.x-q0.x); vec3 c=vec3(0.24*w1,-0.21*b0-0.05*abs(w0)-0.10*lean,lean),hip=vec3(0.36*w0,-3.6-0.20*b0,0.0);
  float look=1.5*(hold(t*0.43+0.4*vn(vec2(t*0.3,8.0)),50.0)-0.5); look*=look*look*2.2; float hy=clamp(0.10+look+0.5*cy,-0.8,0.8),sy=sin(hy),as=abs(sy),ph=q1.y-q0.y;            // short looks to either side
  float down=0.35+0.45*hold(t*0.31,80.0)*(1.0-max(q0.x,q1.x)),ht=0.10*w2-0.06*w1+0.16*ph+0.05*(vn(vec2(t*0.5,4.0))-0.5); vec3 hc=c+vec3(0.12*w2-0.05*w1+0.10*ph,0.93-0.10*b2-0.08*down,0.15+0.25*down+0.10*b2); vec3 hs=seen(hc),cs=seen(c); mid=cs.xy;
  float W=1.03,cloth=cap(u,cs.xy+vec2(0.0,-0.88),hip.xy,0.62*W,0.55*W),skin=cap(u,cs.xy+vec2(0.0,-0.10),hs.xy-vec2(0.02*sy,0.42),0.28,0.225),arms=9.0;
  for(int m=0;m<2;m++){
    float sd=m==0?-1.0:1.0,fm=float(m); vec2 q=m==0?q0:q1; float desk=1.0-q.x-q.y,busy=ss(0.40,0.65,vn(vec2(t*0.37,20.0+fm*9.0)));
    vec3 S=c+vec3(sd*0.74*cos(cy),-0.27+sd*0.74*ti+0.20*q.x+0.10*q.y-0.06*b1,-sd*0.74*sin(cy));
    // where the wrist is. On the desk it stays where the desk is while the body moves
    float n1=vn(vec2(t*1.1,3.0+fm*7.0))-0.5,n2=vn(vec2(t*2.9,5.0+fm*7.0))-0.5; vec3 K=m==0?vec3(-2.15+0.45*hold(t*0.21,60.0)+0.35*busy*n2,-1.17,1.85+0.35*busy*n1):vec3(1.00+1.10*hold(t*0.37,70.0)+0.10*n1,-1.17+0.10*n1,1.80+0.35*hold(t*0.37,75.0));
    K.y+=0.10*(1.0-busy)-0.05*b1;
    vec3 U=S+vec3(sd*(0.30+0.25*n1)+0.12*w2,2.02-0.50*b1+0.15*n1,0.55+0.25*b1),P=hc+vec3(sd*0.62,-0.45,0.45),H=K*desk+U*q.x+P*q.y;
    vec3 v=H-S; float l=clamp(length(v),0.40,2.46),g=(1.35*1.35-1.17*1.17+l*l)/(2.0*l); v=normalize(v); H=S+l*v; vec3 po=mix(vec3(sd*mix(0.70,1.0,q.x),-0.85,-0.25),vec3(sd*0.8,-1.0,1.0),q.y); po=normalize(po-v*dot(po,v)); vec3 El=S+v*g+po*sqrt(max(1.35*1.35-g*g,0.0));
    vec3 sS=seen(S),sE=seen(El),sH=seen(H),f=normalize(H-El),hd=normalize(mix(f,vec3(-0.25*sd+0.5*n2*busy,-0.12,1.0),desk)+q.y*vec3(-0.55*sd,0.3,0.0)); vec2 d2=seen(H+0.6*hd).xy-sH.xy; float fs=clamp(length(d2)/0.6,0.5,1.0); d2/=max(length(d2),0.001);
    cloth=smin(cloth,cap(u,cs.xy+vec2(0.0,-0.02),sS.xy,0.23,0.27*W),0.32); cloth=smin(cloth,cap(u,sS.xy,cs.xy+vec2(sd*0.27,-1.35),0.27*W,0.36*W),0.22);
    float ar=cap(u,sS.xy,sE.xy,0.250*sS.z,0.183*sE.z); vec2 M=mix(sE.xy,sH.xy,0.33); ar=smin(ar,smin(cap(u,sE.xy,M,0.173*sE.z,0.187*sE.z),cap(u,M,sH.xy,0.185*sE.z,0.105*sH.z),0.04),0.10);
    vec2 h=(u-sH.xy)/sH.z; h=vec2((h.x*d2.y-h.y*d2.x)*sd,dot(h,d2)/fs);
    if(dot(h-vec2(0.0,0.35),h-vec2(0.0,0.35))<0.7){
      float op=0.62*desk+0.75*q.y+q.x*mix(0.30,1.0,hold(t*0.23,90.0)),x=smin(cap(h,vec2(0.0,0.02),vec2(0.0,0.25),0.105,0.150),cap(h,vec2(-0.06,0.27),vec2(0.07,0.28),0.12,0.11),0.06);
      for(int n=0;n<4;n++){float o=float(n)-1.5,L=(n==0?0.30:n==3?0.24:0.345)*op,sp=0.13*o*op; vec2 b=vec2(o*0.082,0.33-0.012*o*o); x=smin(x,cap(h,b,b+L*vec2(sin(sp),cos(sp)),0.055,0.045),0.045);}
      ar=smin(ar,smin(x,cap(h,vec2(-0.08,0.12),vec2(-0.17-0.10*op,0.35),0.070,0.052),0.08)*sH.z,0.08);
    }
    { vec2 w=sE.xy-sS.xy; float L=max(length(w),0.01); cloth=smin(cloth,-smin(-cap(u,sS.xy,sE.xy,0.295,0.285),L*0.55-dot(u-sS.xy,w)/L,0.10),0.07); }      // T-shirt sleeve
    arms=min(arms,ar);
  }
  // the head from behind, and the headphones on it
  vec2 h=(u-hs.xy)/hs.z; h=vec2(h.x*cos(ht)-h.y*sin(ht),h.x*sin(ht)+h.y*cos(ht)); float hd=smin(ell(h-vec2(-0.05*sy,0.0),vec2(mix(0.335,0.385,as),0.385)),cap(h,vec2(0.08*sy,-0.14),vec2(0.15*sy,-0.38),0.285,0.205),0.12);
  vec2 g=vec2((h.x+0.02*sy)/mix(1.0,0.90,as),h.y); float hp=max(abs(length(g*vec2(1.0,0.97))-0.400)-0.026,-g.y),cu=cos(hy); hp=min(hp,ell(vec2(abs(h.x)-0.390*cu,h.y+0.02),vec2(0.080+0.05*as,0.150)));
  skin=smin(skin,smin(hd,hp,0.03),0.10); return smin(smin(cloth,skin,0.10),arms,0.04);
}

// ---- light in fog
vec3 C,N;   // the camera, and this pixel's direction (unit length)
// Light scattered towards us by even haze between the camera and distance T, from a lamp at P of size s. The exact integral, so whatever stands in front of a lamp hides it properly
float glowOf(vec3 P,float s,float T){vec3 v=P-C;float b=dot(v,N),h=sqrt(max(dot(v,v)-b*b,0.0)+s*s);return (atan((T-b)/h)+atan(b/h))/h;}
// A beam from O along B, r0 wide at the lamp and opening by k: how much of it this pixel looks through before distance T
float beam(vec3 O,vec3 B,float r0,float k,float T,float seed,float fl){
  vec3 w=C-O; float b=dot(N,B),d=dot(N,w),e=dot(B,w),q=max(1.0-b*b,0.0004),s=clamp((b*e-d)/q,0.0,T),a=max(e+s*b,0.0); vec3 g=w+s*N-a*B; float r=r0+k*a,m=dot(g,g)/(r*r);
  if(m>6.0) return 0.0;
  float sd=dot(cross(N,B),g)/r; return exp(-m*1.4)*ss(0.0,fl,a)*ss(T+0.1+fl*0.4,T*0.88-1.0-fl*0.5,(b*e-d)/q)/(r*sqrt(q)+0.10)*exp(-a*0.030)*mix(0.45+0.95*vn(vec2(sd*1.6+seed*9.0,a*0.33-uTime*0.35+seed*5.0)),0.92,ss(0.85,0.985,b*b));
}
const float DEG=0.0174533;
// ---- the single lamps. Only those that burn are kept: lamp i of the list stands at LM[i].xyz and is LM[i].w bright; LK is its number, 0-8 roof, 9-14 walls
int nL=0,LK[15]; vec4 LM[15];
float close(int i,int A){return min(1.0,length(LM[i].xyz-C)/(A==6?13.0:22.0));}      // a lamp close to us reaches less far, or its patch would fill the picture
void lamps(){
  float v[15]=float[15](uRoof0,uRoof1,uRoof2,uRoof3,uRoof4,uRoof5,uRoof6,uRoof7,uRoof8,uWall0,uWall1,uWall2,uWall3,uWall4,uWall5); for(int i=0;i<15;i++) if(v[i]>0.004){LM[nL]=vec4(0.0,0.0,0.0,v[i]);LK[nL++]=i;}
}
// Haze round a bare lamp at P, most of it on the side B that it shines to, gone after a few times s
float lampAir(vec3 P,vec3 B,float s,float T){vec3 v=P-C,g=N*dot(v,N)-v; float h=dot(g,g)/(s*s); return h>60.0?0.0:glowOf(P,s*0.16,T)*(0.10+ss(-0.15,1.0,dot(g,B)/(sqrt(h)*s+0.12*s)))/(1.0+h*h*0.12+h)*ss(60.0,20.0,h);}
// ---- the DJ from the side (angle 2): in metres from between his feet, facing right, towards the crowd
vec2 joint(vec2 a,vec2 b,float l,float sd){vec2 v=b-a;return a+v*0.5+sd*vec2(v.y,-v.x)*sqrt(max(l*l/max(dot(v,v),0.0001)-0.25,0.0));}   // elbow or knee between two equal bones
float djSide(vec2 u){
  float t=uTime,w=6.28318*uBeatPhase,k=(1.0-0.65*uCalm)*(1.0-0.4*uSlow),dip=0.5+0.5*cos(w-0.35*(1.0-cos(w)));                                   // lowest on the beat, down faster than up
  float sh=0.6*sin(w*0.25+1.3*sin(t*0.37))+0.4*sin(w*0.375+2.0+1.1*sin(t*0.23)),bob=0.048*k*dip;                                                 // the weight moves over from foot to foot every few beats
  vec2 hip=vec2(-0.03+0.040*sh*k,0.972-bob),ch=vec2(0.03+0.060*sh*k+0.020*dip*k,1.40-bob*1.15),hc=ch+vec2(0.050+0.022*dip*k,0.262-0.016*dip*k);
  float e=smin(cap(u,hip,ch-vec2(0.01,0.13),0.142,0.168),cap(u,ch+vec2(-0.065,-0.040),ch+vec2(0.055,-0.030),0.108,0.098),0.10); e=smin(e,cap(u,ch,hc-vec2(0.025,0.07),0.070,0.058),0.05);
  float a=0.06+0.26*dip*k+0.10*sin(t*0.31),ca=cos(a),sa=sin(a); vec2 v=u-hc; v=vec2(v.x*ca-v.y*sa,v.x*sa+v.y*ca)/1.10;                                 // the head: v.x is where he looks
  float h=smin(ell(v-vec2(-0.008,0.022),vec2(0.100,0.112)),cap(v,vec2(0.015,-0.040),vec2(0.052,-0.098),0.062,0.040),0.03); h=smin(h,cap(v,vec2(0.082,0.005),vec2(0.108,-0.022),0.014,0.012),0.02);
  h=min(h,cap(v,vec2(0.05,0.066),vec2(0.158,0.050),0.018,0.009)); h=min(h,cap(v,vec2(-0.035,0.115),vec2(0.005,0.122),0.022,0.022)); e=smin(e,h,0.02);     // a cap, and the band of the headphones over it
  for(int m=0;m<2;m++){ float f=float(m); vec2 F=vec2(mix(-0.15,0.11,f),0.075),H=hip+vec2(mix(-0.025,0.035,f),0.0),K=joint(H,F,0.452,-1.0);
    float g=smin(cap(u,H,K,0.112,0.084),cap(u,K,F,0.084,0.066),0.04); g=smin(g,cap(u,F+vec2(-0.03,-0.035),F+vec2(0.13,-0.045),0.038,0.028),0.03); e=smin(e,g,0.03); }
  // hands on the players; now and then the far arm goes up to the crowd and stays there for a few bars
  vec3 rz=arm(7.0,91.0,0.75*(0.35+0.65*(1.0-uCalm)));
  for(int m=0;m<2;m++){ float f=float(m); vec2 S=ch+vec2(mix(-0.01,0.05,f),-0.035),H=vec2(0.44+0.05*f+0.16*(vn(vec2(t*0.75,3.0+7.0*f))-0.5)+0.010*sin(w*2.0+f)*ss(0.45,0.70,vn(vec2(t*0.4,20.0+f))),1.105+0.05*ss(0.62,0.80,vn(vec2(t*0.9,40.0+f)))),q=H-S;
    if(m==1){ float an=mix(atan(q.y,q.x),1.22+0.12*rz.y-0.16*dip*k,rz.x),l=mix(length(q),0.590-0.035*dip*k,rz.x); H=S+l*vec2(cos(an),sin(an)); }
    vec2 E=joint(S,H,0.300,1.0),o=(H-E)/max(length(H-E),0.01); float g=smin(cap(u,S,E,0.074,0.056),cap(u,E,H,0.052,0.036),0.03); g=smin(g,cap(u,H+0.02*o,H+0.10*o,0.044,0.030),0.02); e=smin(e,g,0.025); }
  return e;
}
float djDesk(vec2 u){
  float e=min(box(u-vec2(0.64,0.48),vec2(0.34,0.50)),box(u-vec2(0.64,0.990),vec2(0.40,0.022))); e=min(e,box(u-vec2(0.46,1.035),vec2(0.135,0.030))); e=min(e,box(u-vec2(0.76,1.040),vec2(0.115,0.036)));   // desk, players, mixer
  return min(e,cap(u,vec2(0.90,1.02),vec2(0.985,1.25),0.011,0.009));                                                                                 // a laptop, open towards him
}
float toW(float d){return 1.0/(1.0+d*0.06);}      // depth is mixed on this scale: near things keep their edge in front of far ones
float toD(float w){return (1.0/max(w,0.0001)-1.0)/0.06;}

// ---- the long sheets of angles 2 to 5. Each hangs from very few points: 5 of them, most outside the picture. a..e: x, height of the upper edge, height of the hem (all as seen: metres per metre of distance), how much the upper edge bows up between this point and the next.
// Where the two edges meet or cross, the sheet is twisted into a knot and its creases run together there. I: distance, how much farther per unit to the right, how sharp the hanging points are, how much light the cloth lets through
void longSheet(int m,out vec4 I,out vec4 a,out vec4 b,out vec4 c,out vec4 d,out vec4 e){
  // the side, far to near
  if(m==0) {I=vec4(27.0,-5.0,0.9,0.95);a=vec4(-1.40,0.30,0.18,-0.02);b=vec4(-0.38,0.505,0.360,-0.05);c=vec4(0.34,0.345,0.285,0.03);d=vec4(0.95,0.46,0.365,0.0);e=vec4(1.60,0.50,0.40,0.0);}
  else if(m==1) {I=vec4(18.0,3.0,0.0,0.70);a=vec4(-1.40,0.62,0.52,0.0);b=vec4(-0.62,0.535,0.41,0.0);c=vec4(0.12,0.465,0.320,0.0);d=vec4(0.62,0.335,0.345,0.0);e=vec4(1.40,0.52,0.25,0.0);}
  else if(m==2) {I=vec4(9.5,1.0,0.0,0.08);a=vec4(-1.40,0.95,0.66,0.0);b=vec4(-0.70,0.95,0.56,0.0);c=vec4(0.05,0.95,0.52,0.0);d=vec4(0.75,0.95,0.425,0.0);e=vec4(1.50,0.95,0.44,0.0);}
  // behind the DJ, far to near
  else if(m==3) {I=vec4(24.0,0.0,0.0,0.95);a=vec4(-1.30,0.42,0.12,0.0);b=vec4(-0.55,0.36,0.185,0.0);c=vec4(-0.02,0.30,0.215,0.0);d=vec4(0.52,0.36,0.190,0.0);e=vec4(1.30,0.42,0.13,0.0);}
  else if(m==4) {I=vec4(15.0,2.0,0.0,0.70);a=vec4(-1.30,0.34,0.25,0.0);b=vec4(-0.60,0.31,0.215,0.0);c=vec4(0.10,0.27,0.235,0.0);d=vec4(0.62,0.245,0.285,0.0);e=vec4(1.30,0.40,0.18,0.0);}
  else if(m==5) {I=vec4(7.2,0.0,0.0,0.16);a=vec4(-1.40,0.80,0.47,0.0);b=vec4(-0.62,0.80,0.325,0.0);c=vec4(0.02,0.80,0.272,0.0);d=vec4(0.66,0.80,0.335,0.0);e=vec4(1.40,0.80,0.49,0.0);}
  // looking up, far to near
  else if(m==6) {I=vec4(20.0,2.0,0.0,1.00);a=vec4(-1.60,0.58,0.34,0.0);b=vec4(-0.80,0.50,0.47,0.0);c=vec4(-0.20,0.87,0.385,0.0);d=vec4(0.60,0.59,0.50,0.0);e=vec4(1.60,0.84,0.40,0.0);}
  else if(m==7) {I=vec4(14.5,-2.0,0.8,0.38);a=vec4(-1.60,0.64,0.28,0.0);b=vec4(-0.74,0.62,0.47,-0.03);c=vec4(0.04,0.49,0.340,0.0);d=vec4(0.72,0.50,0.53,0.0);e=vec4(1.60,0.70,0.36,0.0);}
  else if(m==8) {I=vec4(8.0,0.0,0.0,0.07);a=vec4(-1.70,1.50,0.66,0.0);b=vec4(-0.72,1.50,0.93,0.0);c=vec4(0.04,1.50,1.03,0.0);d=vec4(0.80,1.50,0.91,0.0);e=vec4(1.70,1.50,0.70,0.0);}
  // very far, far to near
  else if(m==9) {I=vec4(74.0,0.0,0.0,1.00);a=vec4(-1.00,0.25,0.115,0.0);b=vec4(-0.33,0.205,0.128,0.0);c=vec4(0.03,0.240,0.160,0.0);d=vec4(0.32,0.195,0.126,0.0);e=vec4(1.00,0.27,0.125,0.0);}
  else if(m==10) {I=vec4(48.0,3.0,0.0,0.22);a=vec4(-1.00,0.36,0.29,0.0);b=vec4(-0.50,0.29,0.195,0.0);c=vec4(-0.04,0.222,0.172,0.0);d=vec4(0.40,0.27,0.262,0.0);e=vec4(1.00,0.35,0.20,0.0);}
  else {I=vec4(27.0,0.0,0.0,0.10);a=vec4(-1.10,0.80,0.25,0.0);b=vec4(-0.58,0.80,0.385,0.0);c=vec4(0.02,0.80,0.455,0.0);d=vec4(0.60,0.80,0.375,0.0);e=vec4(1.10,0.80,0.26,0.0);}
}
// vn with its slope: value, d/dx, d/dy
vec3 vnd(vec2 p){vec2 i=floor(p),f=p-i,u=f*f*(3.0-2.0*f),g=6.0*f*(1.0-f);float a=h21(i),b=h21(i+vec2(1.0,0.0)),c=h21(i+vec2(0.0,1.0)),k=a-b-c+h21(i+vec2(1.0,1.0));
  return vec3(a+(b-a)*u.x+(c-a)*u.y+k*u.x*u.y,g*vec2(b-a+k*u.y,c-a+k*u.x));}
// Light of one lamp at O on cloth at P with normal n (towards us): x straight on it, y through it from the other side. The lamp itself burns through where it stands right behind
vec2 onCloth(vec3 O,vec3 P,vec3 n,float reach){
  vec3 l=O-P; float q=dot(l,l); l*=inversesqrt(q); float a=dot(n,l),f=1.0/(1.0+q/(reach*reach)),b=max(dot(l,N),0.0); b*=b; b*=b; a=a>0.0?a*a:-a*a; f*=f;
  return f*vec2(max(a,0.0),max(-a,0.0)+0.8*b*b*step(a,0.0));
}

// ---- places that need their own picture. Colours are light before the film curve; front.a is how much of the hall behind still shows
float ctrOf(){return uBack+0.75*uStage+uWash*1.12+uKick*0.10*(1.0-uCalm)+0.02;}
float rot1(float a,float k){return exp(-a*a*k);}

// 9. Outside the loading door at the far end: black wall, wet floor, and the whole show in a small bright hole
vec4 door(vec2 q,vec3 base,float age,out vec2 hq){
  float t=uTime,fo=0.92,zm=1.0+0.10*min(age,30.0)/30.0,cp0=cos(5.0*DEG),sp0=sin(5.0*DEG); q/=zm; hq=q+vec2(0.0,0.015); vec2 e=hq; float hd=fo*cp0-e.y*sp0; vec2 l=vec2(e.x,fo*sp0+e.y*cp0)/hd;     // the same ray as the hall
  float ctr=ctrOf(),px=1.2/(uRes.y*fo); const float D=8.5,HW=2.35,HH=4.3,CY=1.35;
  vec2 u=vec2(l.x*D,CY+l.y*D),w=vec2(l.x*(D+0.55),CY+l.y*(D+0.55));
  float lip=0.02*sin(u.x*2.0)+0.012*sin(u.x*17.0),d0=max(abs(u.x)-HW,u.y-HH+lip),d1=max(abs(w.x)-HW,w.y-HH-0.05),so=0.012;
  float in0=ss(so,-so,d0)*ss(-0.004,0.004,u.y),in1=in0*ss(so,-so,d1); 
  // black things in the opening: a post on either side, a strip of rubber along the shutter
  float po=min(max(abs(abs(u.x)-1.98)-0.055,u.y-0.95),length((vec2(abs(u.x)-1.98,u.y-0.95))*vec2(1.0,1.6))-0.055); in1*=ss(-so,so,po);
  float c=0.0; float hall=ctr*0.9+uTop*0.35+0.35*(uLeft+uRight)+uBeams*0.10; for(int i=0;i<nL;i++) hall+=0.07*LM[i].w;
  c+=in0*(1.0-in1)*hall*0.10*ss(0.0,2.0,u.y)*ss(-so,so,po);                                                                     // the thickness of the wall beside the door
  vec2 k=vec2(max(abs(u.x)-HW,0.0),max(max(u.y-HH,-u.y),0.0)); float far1=length(k);
  float s1=smk(vec2(u.x*0.30,u.y*0.34-t*0.07)+vec2(0.0,3.0),7.0,t*0.04),s2=smk(vec2(u.x*0.24,u.y*0.60-t*0.02),2.0,t*0.055);
  if(l.y>-CY/D){                                                                                                                // the wall
    float rib=0.5+0.5*sin(u.x*21.0),br=vn(vec2(u.x*0.9,u.y*0.7))*0.6+vn(u*3.1)*0.4;
    c+=(1.0-in0)*hall*(0.030*exp(-far1*1.7)+0.0035*exp(-far1*0.35))*(0.45+0.55*rib)*(0.3+br);
    c+=(1.0-in0)*hall*0.075*rot1(far1-0.05,900.0)*ss(0.0,0.6,u.y)*(0.5+0.5*br);                                                  // the worn steel frame
  } else {                                                                                                                      // the floor in front of it
    float dk=CY/-l.y; vec2 P=vec2(l.x*dk,D-dk); float gr=vn(P*vec2(1.6,1.1)+3.0)*0.5+vn(P*vec2(4.3,3.1))*0.3+vn(P*vec2(13.0,9.0))*0.2,wet=ss(0.42,0.66,vn(P*vec2(0.55,0.8)+9.0)*0.7+gr*0.3);
    float ax=abs(l.x)*D,mir=ss(HW+0.10+0.35*P.y,HW-0.15-0.25*P.y,ax+(gr-0.5)*0.5*P.y),pool=ss(HW+0.4+0.55*P.y,HW-0.4,abs(P.x))*exp(-P.y*0.20);
    c+=hall*(mir*mix(0.020,0.20,wet)*exp(-l.x*l.x*22.0)*exp(-P.y*0.16)*(0.35+0.9*gr)+pool*0.035*(0.3+gr)+0.004*exp(-P.y*0.2)*gr);
    float ps=ss(0.10+0.05*P.y,0.02,abs(abs(P.x)*D/dk-1.98*1.0)); c*=1.0-0.75*ps*exp(-P.y*0.5);                                     // the posts in it
  }
  // smoke that rolls out: low over the floor and up under the shutter
  float wx=max(abs(u.x)-HW*0.55,0.0),out1=exp(-wx*wx*0.85)*exp(-max(u.y-HH,0.0)*0.62)*ss(HH-1.6,HH+0.35,u.y)*(0.12+0.88*s1)*s1,low=exp(-max(u.y,0.0)*1.5-max(-u.y,0.0)*0.8)*exp(-max(abs(u.x)-HW*0.7,0.0)*0.55)*s2*s2;
  float halo=1.0/(1.0+dot(l,l)*70.0);
  float fog=hall*(out1*0.115+low*0.15+0.030*halo*(0.4+s1))*(1.0+0.8*uFlash*uFlash);
  c+=fog; return vec4(base*(c+0.0008),in1*(1.0-0.35*clamp(out1+low,0.0,1.0)));
}

// 8: straight down from the roof. The DJ stands on a low island, the crowd packs round it and fades into black. On a drop nearly everybody puts both hands up. No rings or waves through the crowd: he found them ugly (25 Dec 2026)
const float RH=15.0;
vec4 fromRoof(vec2 q,vec3 base,float age){
  float t=uTime,F=clamp(uFog,0.0,1.0),ctr=ctrOf(),live=1.0-uCalm,hard=clamp(uFlash*0.9+uStreak*0.5,0.0,1.0),an=0.25+t*0.0045,ca=cos(an),sa=sin(an); vec2 qr=mat2(ca,sa,-sa,ca)*q;
  C=vec3(0.0,RH,0.0); vec3 R=vec3(qr.x,-1.0,qr.y); float L=length(R); N=R/L; vec2 G=qr*RH; float r=length(G),px=RH/uRes.y;     // world: heads at y=0
  // the lamps in the roof: four pools that wander over the heads
  vec2 M[4]; float tp=uTop*0.80+uBeams*0.34+uWash*0.25+uStreak*0.25+0.012,spot=0.0; for(int i=0;i<4;i++){float m=float(i),a=m*1.571+0.6*sin(t*0.09+m)+t*0.05,d=6.5+3.4*sin(t*(0.10+0.02*m)+m*2.4); M[i]=vec2(cos(a)*1.25,sin(a))*d*0.85; vec2 g=G-M[i]; spot+=exp(-dot(g,g)/5.0);}
  float da=uDropAge;
  float mid=ctr*2.3/(1.0+r*r*0.040)*exp(-r*0.040),side=uLeft*exp(-(G.x+12.0)*(G.x+12.0)*0.014)+uRight*exp(-(G.x-12.0)*(G.x-12.0)*0.014),ov=spot*tp*1.1+uTop*0.12+0.010;
  float lr=0.0; for(int i=0;i<nL;i++){ int k=LK[i]; float e=float(k%3)-1.0; vec2 o=k<9?vec2(e*7.2+0.8*float(k/3)-0.8,3.9-3.9*float(k/3)):vec2(k<12?-13.5:13.5,-e*3.8),g=q*RH-o; float w=LM[i].w,b=0.55+0.9*vn(G*0.55+float(k)*7.0);   // single lamps: a pool each on another part of the crowd, those on the walls come in low from the side
    if(k<9){ov+=w*0.95*b*exp(-dot(g,g)/7.0);lr+=w*0.45*exp(-dot(o,o)*0.06);} else side+=w*1.5*b*exp(-g.x*g.x*0.018-g.y*g.y*0.09); o=mat2(ca,sa,-sa,ca)*o; LM[i].xyz=vec3(o.x,k<9?RH-5.0:2.2,o.y); }
  float c=0.0004;
  // the island: a black riser, a table with two players and a mixer, and the one who plays, in a light shirt under a small lamp
  float isl=box(G,vec2(1.75,1.35))-0.10;
  if(isl<1.2){
    vec2 T0=G-vec2(0.0,-0.30); float gr=0.6+0.5*vn(G*7.0)+0.35*vn(G*23.0),lamp=0.075+0.55*ctr+0.30*uTop+lr,pool=exp(-dot(T0-vec2(0.0,0.20),T0-vec2(0.0,0.20))*0.75),beat=0.5+0.5*cos(6.28318*uBeatPhase);
    c+=ctr*0.010*gr*exp(-max(isl,0.0)*2.5); c=mix(c,lamp*(0.012+0.055*pool)*gr*(1.0-0.55*ss(0.018,0.008,abs(fract(G.x*0.8+0.5)-0.5)/0.8)),ss(px,-px,isl)); c+=lamp*0.09*exp(-abs(isl)*60.0);
    float ca1=abs(G.y-0.95-0.16*sin(G.x*2.1)-0.07*sin(G.x*5.0))-0.013,cs=min(box(G-vec2(1.30,0.95),vec2(0.36,0.25)),box(vec2(abs(G.x)-1.52,G.y+0.35),vec2(0.17,0.25))); c*=1.0-0.7*ss(px,-px,ca1)*ss(0.0,-0.1,isl);
    c=mix(c,lamp*0.020*gr,ss(px,-px,cs)); c+=lamp*0.10*exp(-abs(cs)*70.0);                                             // a case, two monitors
    float tb=box(T0,vec2(1.12,0.33)); c*=1.0-0.6*ss(0.18,0.0,tb)*step(0.0,tb); c=mix(c,lamp*0.030,ss(px,-px,tb)); c+=lamp*0.16*exp(-abs(tb)*70.0);
    vec2 p=vec2(abs(T0.x)-0.60,T0.y),j=p-vec2(0.0,0.05); float pl=box(p,vec2(0.21,0.24))-0.01,mx=box(T0,vec2(0.165,0.24))-0.01,jr=length(j);
    c=mix(c,lamp*0.13,ss(px,-px,min(pl,mx))); c=mix(c,lamp*(0.035+0.16*pow(abs(cos(0.5*atan(j.y,j.x)+t*0.9)),40.0)),ss(px,-px,jr-0.135)); c+=lamp*0.45*ss(0.012,0.002,abs(jr-0.135)); c=mix(c,lamp*0.30,ss(px,-px,jr-0.045));
    c+=(0.10+0.10*ctr)*ss(px,-px,box(p+vec2(0.0,0.165),vec2(0.085,0.035)));                                            // the screens on the players
    vec2 kn=T0-vec2(0.0,0.02); vec2 kc=(fract(kn/vec2(0.082,0.072))-0.5)*vec2(0.082,0.072); c=mix(c,lamp*0.035,ss(px,-px,length(kc)-0.017)*step(mx,-0.03)); // knobs
    for(int i=0;i<7;i++){vec2 z=h12(float(i)+3.0); c+=(0.20+0.40*z.x)*(0.55+0.45*sin(t*(0.7+z.y)+z.x*30.0))*ss(0.020,0.006,length(T0-vec2((float(i)-3.0)*0.27+0.08*z.y,-0.16+0.36*z.x)));}
    vec2 w=T0-vec2(0.05*sin(t*0.8),0.62+0.03*sin(t*0.5)-0.03*beat*live); float hl=0.5+0.5*sin(t*0.33),ha1=0.5+0.5*sin(t*0.51+2.0);
    vec2 HL=vec2(-0.52+0.30*hl*hl,-0.52+0.05*sin(t*1.3)),HR=vec2(0.10+0.44*ha1*ha1,-0.50+0.05*cos(t*1.1)),EL=vec2(-0.40,-0.16),ER=vec2(0.40,-0.16);
    float bd=smin(cap(w,vec2(-0.19,0.0),vec2(0.19,0.0),0.095,0.095),ell(w-vec2(0.0,0.03),vec2(0.19,0.155)),0.06),sl=min(cap(w,vec2(-0.23,-0.01),EL,0.078,0.062),cap(w,vec2(0.23,-0.01),ER,0.078,0.062)); bd=smin(bd,sl,0.05);
    float am=min(cap(w,EL,HL,0.050,0.038),cap(w,ER,HR,0.050,0.038)); am=min(am,min(length(w-HL),length(w-HR))-0.050);
    c*=1.0-0.75*ss(0.13,-0.02,min(bd,am)); c=mix(c,lamp*0.34*(0.45+0.55*ss(0.0,-0.05,am)),ss(px,-px,am)); c=mix(c,lamp*(0.42+0.34*ss(0.12,-0.12,w.y))*(0.35+0.65*ss(0.0,-0.065,bd))*(0.45+0.55*ss(0.0,0.05,ell(w-vec2(0.0,-0.07),vec2(0.10,0.13))))*(0.75+0.5*vn(w*vec2(13.0,7.0))),ss(px,-px,bd));
    vec2 hh=w-vec2(0.02*sin(t*0.7),-0.09-0.02*beat*live); float he=ell(hh,vec2(0.092,0.118)); c*=1.0-0.6*ss(0.05,0.0,he)*step(0.0,he); c=mix(c,lamp*(0.030+0.09*vn(hh*vec2(60.0,22.0))*ss(-0.09,-0.01,he)+0.30*ss(-0.065,-0.095,hh.y)),ss(px,-px,he));
    float hp=min(max(abs(hh.y-0.005)-0.014,abs(hh.x)-0.10),box(vec2(abs(hh.x)-0.105,hh.y),vec2(0.020,0.040))-0.008); c=mix(c,lamp*0.42,ss(px,-px,hp));                 // headphones
  }
  // the people. Seen from above: dark hair on shoulders that are lighter than it, faces and chests only further out, where the view is no longer straight down
  const vec2 PH=vec2(1.85,1.45);                                                // half the island
  float ed=box(G,PH);
  if(ed>-0.6){
    ov+=0.007*ss(4.0,11.0,r);                                                    // a little more on the people far out, so the crowd is seen to the picture's edges
    // two lots of people: a front row all round the four edges of the island, and behind it a packed floor, one to a cell of staggered rows
    const float S=0.48; const int NR=36; vec2 A=PH+0.31; float LP=4.0*(A.x+A.y),sp=LP/float(NR),bh=-99.0,best=0.0,al=0.0,sgn=G.x>0.0?1.0:-1.0;
    vec2 Gs=G,nb=clamp(G,-A,A);
    float row0=floor(Gs.y/S),s0=abs(G.x)-A.x>abs(G.y)-A.y?(G.x>0.0?2.0*A.x+A.y+nb.y:4.0*A.x+3.0*A.y-nb.y):(G.y<0.0?A.x+nb.x:3.0*A.x+2.0*A.y-nb.x),slot0=floor(s0/sp);
    for(int n=0;n<12;n++){
      vec2 id,P,out0=vec2(0.0); vec4 h; bool front=n>=9;
      if(!front){
        float jy=row0+float(n/3)-1.0,off=0.5*mod(jy,2.0); id=vec2(floor(Gs.x/S-off)+float(n-n/3*3)-1.0,jy); h=h24(id+71.0);
        P=(id+vec2(0.5+off,0.5)+(h.xy-0.5)*0.80)*S;
        float e=box(P,PH); if(e<0.28) continue;
        if(e<0.52){ vec2 k=abs(P)-PH; if(k.x>k.y) P.x+=sign(P.x)*(0.52-e); else P.y+=sign(P.y)*(0.52-e); }         // nobody stands on the island
        if(h.z>0.985-0.004*length(P)) continue;
      } else {
        if(ed>0.9) break;
        float i=mod(slot0+float(n-10),float(NR)); id=vec2(i,57.0); h=h24(id+71.0);
        float s=(i+0.5+(h.x-0.5)*0.34)*sp; 
        if(s<2.0*A.x){ P=vec2(s-A.x,-A.y); out0=vec2(0.0,-1.0); }
        else if(s<2.0*(A.x+A.y)){ P=vec2(A.x,s-2.0*A.x-A.y); out0=vec2(1.0,0.0); }
        else if(s<4.0*A.x+2.0*A.y){ P=vec2(3.0*A.x+2.0*A.y-s,A.y); out0=vec2(0.0,1.0); }
        else { P=vec2(-A.x,4.0*A.x+3.0*A.y-s); out0=vec2(-1.0,0.0); }
        P+=out0*(h.y-0.4)*0.09;
      }
      vec4 h2=h24(id.yx+19.0); float rp=length(P),near=ss(1.5,0.1,box(P,PH));                                     // near: how close to the island
      float hop=0.5-0.5*cos(6.28318*(uBeatPhase+0.22*h2.x)),dance=live*(1.0-0.7*uSlow)*clamp(0.15+0.85*uEnergy,0.0,1.0)*step(0.35-0.20*uDrive,h.w),ju=dance*hop*0.15*(1.0+0.5*uDrive),joy=da<4.5?ss(0.0,0.30,da-0.35*h2.z)*ss(4.0,3.2,da+0.6*h2.w):0.0;   // joy: hands up after a drop, each in their own time
      float sz=1.03+0.24*h2.w,far1=0.56+0.42*rp/RH; vec2 v0=G-P*(1.0+ju/RH); if(dot(v0,v0)>far1*far1*sz*sz) continue;
      vec2 o0=P/rp,face0=front?normalize(o0+out0*1.4):o0;                                                          // the front row squares up to the edge
      float fa=atan(face0.y,face0.x)+(h2.z-0.5)*(front?0.8:h.y>0.88?3.4:1.3)+0.12*sin(t*(0.3+0.4*h2.w)+h2.x*40.0); vec2 er=vec2(cos(fa),sin(fa)),et=vec2(-er.y,er.x);      // er: away from the stage; they face the other way
      P+=et*0.040*sin(t*(0.35+0.5*h2.x)+h.w*40.0); float tn=rp/RH,ct=1.0/sqrt(1.0+tn*tn),st=tn*ct; vec2 v=(G-P*(1.0+ju/RH))/(sz*(1.0+ju*0.12)),l=vec2(dot(v,et),dot(v,er));
      vec2 up=vec2(dot(o0,et),dot(o0,er))*tn;                                                                                  // where one metre of height goes in the picture
      float w=0.155+0.030*h2.w,lean=0.03*sin(t*0.4+h.w*30.0); vec2 b=l+up*0.27;
      float bodyD=smin(cap(b,vec2(-w,0.02+lean),vec2(w,0.02-lean),0.074,0.074),ell(b-vec2(0.0,-0.005),vec2(w*0.98,0.125)),0.06); bodyD=smin(bodyD,cap(b,vec2(0.0),-up*0.42,0.145,0.115),0.05);
      // arms: down and a little forward, or up. A raised hand is a metre nearer to us than the shoulder, so it moves outwards and grows
      float want=((0.05+0.42*uCrowdLift)*(1.0-0.55*uSlow)+near*(0.07+0.12*uCrowdLift)*(1.0-0.5*uSlow))*(1.0+0.5*uDrive),ha=max(ss(h2.y-0.05,h2.y+0.05,want*(0.75+0.5*sin(t*(0.2+0.2*h.x)+h.w*30.0))),joy*step(0.10,h2.y)),dS=9.0,dA=9.0,hz=0.0,pump=ha*(0.72+0.28*mix(1.0,hop,dance));
      float lunge=near*0.13*step(0.70,h.z);                                                  // a few by the island stretch right over its edge
      bool film=h2.x>0.965-0.03*uSlow; if(film){ha=1.0;pump=0.80;}
      if(al>0.99&&bh>ju*2.0+h.w*0.5+(pump>0.35?3.0:2.0)) continue;                                                // wholly under somebody already
      for(int k=0;k<2;k++){ float sd=k==0?-1.0:1.0,u=(k==0?step(0.5,h.x):step(h.x,0.72))*pump; if(film) u=0.72; vec2 S0=vec2(sd*(w+0.045),0.0)-up*0.27+vec2(0.0,0.02+sd*lean);
        vec2 E=mix(vec2(sd*(w+0.10),-0.10-0.06*h.y)-up*0.50,vec2(sd*(w+0.09),-0.11)-up*0.02,u),H=mix(vec2(sd*(0.05+0.16*h2.z),-0.27)-up*0.52,vec2(sd*(film?0.05:0.10+0.14*h2.z)+0.03*sin(t*1.7+h.w*20.0),(film?-0.33:-0.17-0.07*h.x)-lunge)+up*0.42,u);
        dS=min(dS,cap(l,S0,E,0.062,0.050)); float e=smin(cap(l,E,H,0.040,0.026),length(l-H)-0.038*(1.0+0.15*u),0.03); if(h2.w>0.40) e=smin(e,cap(l,mix(S0,E,0.30),E,0.048,0.041),0.02); if(e<dA){dA=e;hz=u;} }
      float hr=0.092+0.010*h2.x,hy=h.x<0.5?1.0:0.0; vec2 hv=l+vec2(0.10*lean,0.035+0.03*hop*dance+0.04*near); float head=ell(hv,vec2(hr*0.86,hr*1.12)); if(h2.w<0.34) head=smin(head,ell(hv-vec2(0.02*(h.w-0.5),0.055),vec2(hr*(0.75+0.35*h.w),hr*1.05)),0.03);   // long or tied hair
      float D=min(min(bodyD,head),min(dS,dA)); if(D>px) continue;
      bool aUp=hz>0.35; float cA=ss(px*0.8,-px*0.8,dA),cH=ss(px*0.8,-px*0.8,head),cB=ss(px*0.8,-px*0.8,min(bodyD,dS)),cov=max(max(cA,cH),cB),z=ju*2.0+h.w*0.5+(aUp&&cA>0.5?3.0:cH>0.5?2.0:min(bodyD,dS)<0.0?1.0:0.2); if(cov<=0.0||z*cov<bh) continue;   // a lowered hand is hidden by the next one's back
      vec2 Ls=vec2(dot(-o0,et),dot(-o0,er)),sl=vec2(-sgn*et.x,-sgn*er.x); float skin=0.15+0.25*fract(h.w*7.3),cloth=h2.z<0.52?0.050+0.10*h2.z:h2.z<0.80?0.13+0.13*fract(h2.z*9.0):0.26+0.30*fract(h2.z*9.0);
      // shirts: light from above, stronger from the stage on the side turned to it, folds, the shadow of the head
      float dome=ss(0.02,-0.075,min(bodyD,dS)),nx=dot(b,Ls)/0.20; float l0=cloth*(0.65+0.7*vn(b*vec2(9.0,14.0)+h.w*90.0))*(mid*(0.20+0.95*ss(-0.7,0.9,nx))+ov*(0.30+0.70*dome)+side*(0.15+0.7*ss(-0.6,1.0,dot(b,sl)/0.20)))*(0.35+0.65*ss(0.0,0.055,head+0.012));
      l0*=0.50+0.50*ss(0.0,-0.045,min(bodyD,dS));                                 // the edge of each one in shade, so that packed people stay apart
      if(h2.w>0.95) l0*=0.55+0.9*step(0.5,fract(b.y*13.0)); l0*=0.45+0.55*ss(0.0,0.02,abs(bodyD-0.004)+0.5*step(dS,bodyD));
      if(cH>0.0){ vec2 d=hv/vec2(hr*0.86,hr*1.12); float nw=sqrt(max(1.0-dot(d,d),0.0)); vec3 n=vec3(d.x,d.y*ct-nw*st,d.y*st+nw*ct); float face=ss(0.45,0.75,-n.y+0.10*(h2.x-0.5)),hair=h.y<0.88?0.016+0.024*h.y:0.10; hair*=0.55+0.9*vn(vec2(atan(d.y,d.x)*3.5,length(d)*2.0)+h.w*50.0);
        if(fract(h.z*31.0)<0.09){hair=0.05+0.40*fract(h.z*77.0);face*=step(1.02,length(d));}                               // a cap
        float lit=mid*(0.25+1.15*max(dot(n.xy,Ls),0.0))+ov*(0.25+0.75*n.z)+side*(0.2+0.8*max(dot(n.xy,sl),0.0)); l0=mix(l0,mix(hair*lit*1.25+0.011*(ov+mid)*pow(max(n.z*0.8+0.45*dot(n.xy,Ls),0.0),14.0),skin*lit*0.85,face),cH); }
      if(cA>0.0){ float f=0.45+0.55*ss(0.0,-0.030,dA); l0=mix(l0,skin*f*(mid*(0.30+0.40*hz)+ov*(0.40+0.50*hz)+side*0.45),cA*(aUp?1.0:1.0-cH)); }
      best=mix(best,l0,cov); al=max(al,cov); bh=z*cov;
      if(film){ vec2 s=l-(vec2(0.0,-0.355-lunge)+up*0.45); float e=box(s,vec2(0.075,0.022+0.05*st))-0.004; best=mix(best,0.02,ss(px*1.5,-px,e-0.008)); best=mix(best,(0.16+0.22*h.y)*(1.0-0.5*uFlash),ss(px,-px,e)); }                               // somebody films
    }
    // in the chinks between them, more heads and shoulders, lower down and in their shadow
    if(al<0.99&&ed>0.15){
      const float T2=0.40; vec2 g0=floor(G/T2-0.5);
      for(int n=0;n<4;n++){
        vec2 id=g0+vec2(float(n-n/2*2),float(n/2)); vec4 z=h24(id+211.0); vec2 P=(id+0.5+(z.xy-0.5)*0.6)*T2; if(box(P,PH)<0.15) continue;
        vec2 o0=normalize(P),er=normalize(o0+(z.zw-0.5)*1.2),w=G-P,l=vec2(dot(w,vec2(-er.y,er.x)),dot(w,er));
        float bd=cap(l,vec2(-0.135,0.0),vec2(0.135,0.0),0.088,0.088),hd=length(l+vec2(0.02*(z.z-0.5),0.02))-0.090,cv=ss(px,-px,min(bd,hd)); if(cv<=0.0) continue;
        float cl=z.w<0.6?0.045+0.08*z.w:0.10+0.30*fract(z.w*9.0),li=mid*(0.35+0.55*ss(-0.7,0.9,dot(l,vec2(dot(-o0,vec2(-er.y,er.x)),dot(-o0,er)))/0.2))+ov*0.60+side*0.40;
        float tone=mix(cl*(0.35+0.65*ss(0.0,0.05,hd))*ss(0.02,-0.06,bd),0.020+0.022*z.x,ss(px,-px,hd))*li*0.55;
        c=mix(c,tone,cv);
      }
    }
    c=mix(c*(1.0-0.5*al),best,al);
  }
  // the air under us
  float T=(RH+1.0)*L,rho=(0.30+0.55*uHaze)*(0.55+0.75*F),s1=smk(qr*vec2(1.7,1.7)+vec2(t*0.010,-t*0.013),4.0,t*0.022),s2=smk(qr*0.95+vec2(-t*0.02,t*0.012),13.0,t*0.028),cl=0.18+1.15*s1*s1;
  float air=ctr*0.13*glowOf(vec3(0.0,1.3,0.0),3.2,T)+0.5*(uLeft*glowOf(vec3(-17.0,2.0,0.0),2.5,T)+uRight*glowOf(vec3(17.0,2.0,0.0),2.5,T)),bm=0.0;
  float kw=mix(0.115,0.075,hard),pw=(uStage*0.22+uBack*0.18+uBeams*0.08+uWash*0.09+uKick*0.03*live)*0.7;
  for(int i=0;i<5;i++){float m=float(i); vec4 z=h24(vec2(m*3.0+floor(uStreakSeed)*step(0.5,hard),17.0)); float a=m*1.2566+1.0*(z.x-0.5)+0.16*sin(t*(0.10+0.05*z.y)+z.z*6.3),el=0.10+0.22*z.w; vec3 d=vec3(cos(a),0.0,sin(a)*0.80); float br=0.5+0.5*sin(t*(0.17+0.07*z.y)+z.x*6.3); bm+=pw*mix(br*br,1.0,hard)*beam(d*2.4+vec3(0.0,0.2,0.0),normalize(d+vec3(0.0,el,0.0)),0.10,kw,T,m,1.0);}
  for(int i=0;i<4;i++){float m=float(i),sg=i<2?-1.0:1.0; vec3 O=vec3((mod(m,2.0)*2.0-1.0)*5.0,RH-3.0,sg*4.4); O.xz=mat2(ca,sa,-sa,ca)*O.xz; vec3 B=normalize(vec3(M[i].x,0.0,M[i].y)-O); bm+=tp*0.24*beam(O,B,0.12,mix(0.105,0.060,hard),T,30.0+m,2.0);}
  for(int i=0;i<nL;i++){ vec3 P=LM[i].xyz; if(LK[i]<9) bm+=LM[i].w*0.12*beam(vec3(P.x*0.80,P.y+2.0,P.z*0.80),normalize(vec3(P.x*0.20,-RH+3.0,P.z*0.20)),0.12,0.15,T,60.0+float(LK[i]),7.0); else air+=LM[i].w*0.9*lampAir(P,vec3(-sign(P.x),0.0,0.0),3.5,T); }
  float lit=air*rho*1.05*(0.25+0.95*cl)+bm*rho*(0.40+0.80*cl); lit*=1.0-0.55*uFlash*uFlash;
  c=c*exp(-0.26*(0.5+F)*(0.4+1.2*s2))+lit*0.75;
  // two trusses close under the lens, out of focus, with the lamps in them
  float co=0.0; for(int i=0;i<2;i++){ float sg=i==0?-1.0:1.0; vec2 p=vec2(q.x,q.y-sg*0.445-sg*0.018*q.x); float x=p.x*7.0,zz=abs(fract(x)-0.5)*2.0,b=min(abs(abs(p.y)-0.040)-0.0060,abs(p.y-(zz-0.5)*0.074)*0.80-0.0032); vec2 cn=vec2(abs(p.x-0.02)-0.245,p.y); b=min(b,length(cn*vec2(1.0,1.15))-0.030);
    float cv=ss(0.0030,-0.0030,b); c=mix(c,0.0010+(ctr*0.012+uTop*0.03)*ss(-0.004,0.001,b),cv); c+=tp*0.30*rot1(length(cn),9000.0); co=max(co,ss(0.075,0.045,abs(p.y))*0.42); }
  return vec4(base*max(c,0.0),max(co,0.012));
}

// 10. Outside in the night: the long brick hall, its tall windows, wet ground. The show is only light behind old glass
float gHalo=0.0;
vec3 wallAt(vec3 O,vec3 R,vec3 base,float blur){
  const float a=0.50; vec3 Tn=vec3(cos(a),0.0,sin(a)),Nn=vec3(sin(a),0.0,-cos(a)); vec3 P0=vec3(2.6,0.0,27.0); float t=uTime,den=dot(R,Nn),k=dot(P0-O,Nn)/(abs(den)<0.001?0.001:den); gHalo=0.0;
  float ctr=ctrOf(),sky=0.0020+0.0060*exp(-max(R.y,0.0)*5.0)*(0.6+0.8*smk(R.xy/max(R.z,0.1)*1.5+vec2(t*0.004,0.0),21.0,t*0.006));
  vec3 X=O+R*k; float s=dot(X-P0,Tn),Y=X.y; if(k<0.0) return base*sky;
  const float SP=5.3,HWd=1.36,Y0=2.5,Y1=8.7; const float ROOF=11.4; float id=floor(s/SP),cx=(fract(s/SP)-0.5)*SP,so=0.012+blur+k/(uRes.y*1.05);
  float n=0.0;
  float top=ROOF+0.35*step(abs(cx),0.0),roof=ss(-so,so,min(top-Y,5.0*SP-s));
  // light of window m: every window belongs to one group of lamps, so they do not all go together
  float one[9]=float[9](0.0,0.0,0.0,0.0,0.0,0.0,0.0,0.0,0.0); for(int i=0;i<nL;i++) one[LK[i]<9?LK[i]*4%9:(LK[i]*4+2)%9]+=LM[i].w*(LK[i]<9?0.85:0.65);      // a single lamp lights one window
  float glow=0.0,own=0.0; for(int j=-2;j<=2;j++){ float m=id+float(j),g=mod(m+40.0,5.0),x=s-(m+0.5)*SP,e=m+0.5>4.8?0.0:1.0; float l=e*(0.30*ctr+(g<1.0?uLeft*0.95:g<2.0?uBack*1.0:g<3.0?uTop*0.95:g<4.0?uStage*1.0:uRight*0.95)+0.25*uTop+0.35*uWash+0.10*uBeams*(0.5+0.5*sin(t*0.21+m*2.0))+(m>-5.0&&m<5.0?one[int(m)+4]:0.0)); if(j==0) own=l;
    vec2 d=vec2(max(abs(x)-HWd,0.0),max(max(Y-Y1,Y0-Y),0.0)); float r=length(d*vec2(1.0,Y<Y0?0.55:1.0)); glow+=l*(0.60*exp(-r*1.5)+0.40*exp(-r*0.42)); }
  gHalo=glow;
  // brick: courses, patches, piers between the windows
  float co=fract(Y/0.30),pt=vn(vec2(s*0.5,Y*0.45))*0.6+vn(vec2(s*2.3,Y*2.0))*0.4,br=vn(vec2(floor(Y/0.15)*7.3+s*3.0,floor(Y/0.15)*3.1)); float pier=ss(SP*0.5-0.42,SP*0.5-0.38,abs(cx));
  n=(0.0050+0.052*glow)*(0.35+0.55*pt+0.35*br*exp(-blur*20.0))*(1.0-0.35*pier); n+=0.030*own*rot1(abs(cx)-(SP*0.5-0.40),900.0)*ss(Y0-1.0,Y0+1.0,Y)*ss(Y1+2.0,Y1,Y);
  n*=0.55+0.45*ss(ROOF,Y1,Y); n+=0.012*glow*rot1(Y-Y0+0.10,500.0)*ss(HWd+0.25,HWd+0.15,abs(cx)); n+=0.0035*rot1(Y-ROOF+0.15,30.0);
  // the opening, with a flat arch, set back in the wall
  float rv=0.16; float ar=Y1-0.42*cx*cx/(HWd*HWd),w0=max(abs(cx)-HWd,max(Y-ar,Y0-Y)),cx2=cx-rv,w1=max(abs(cx2)-HWd,max(Y-ar+0.05,Y0+0.10-Y)),in0=ss(so,-so,w0),in1=in0*ss(so,-so,w1); if(id+0.5>4.8) in0=in1=0.0;
  n=mix(n,own*0.13*(0.4+0.6*pt),in0);                                                                                           // the deep side of the opening
  if(in1>0.0){
    vec2 g=vec2(cx2/HWd*2.5+0.5,(Y-Y0)/0.70); vec2 pi=floor(g),pf=abs(fract(g)-0.5); float bw=ss(0.5-0.045-so*0.9,0.5-0.030+so*0.4,pf.x)+ss(0.5-0.036-so,0.5-0.026+so*0.4,pf.y),bars=clamp(bw,0.0,1.0)*exp(-blur*7.0);
    vec4 z=h24(pi+id*13.0+3.0); vec3 In=X+R/max(abs(den),0.2)*5.0; vec2 pI=vec2(dot(In-P0,Tn),In.y);
    float sm=smk(pI*vec2(0.16,0.20)+vec2(t*0.03,-t*0.045),6.0,t*0.05),dr=vn(vec2(pI.x*0.35+pI.y*0.22+uClothPhase*0.08,pI.y*0.16-pI.x*0.05)),cl=ss(0.60,0.44,abs(dr-0.5)*4.0-0.1);   // smoke, and the shadow of a long sheet across it
    float lo=0.35+0.65*ss(Y0-0.5,Y0+3.6,Y),bmx=0.0; for(int j=0;j<2;j++){float f=float(j),aa=0.5*sin(t*0.13+f*2.0+id*0.3); bmx+=rot1((pI.x+aa*(pI.y-2.0)*1.3)*0.16-floor((pI.x+aa*(pI.y-2.0)*1.3)*0.16)-0.5,60.0);}
    float v=own*lo*(0.36+1.10*sm*sm)*(1.0-0.55*cl)+own*0.30*bmx*lo; v*=0.80+0.20*z.x; v*=z.y>0.965?0.25:1.0; v=mix(v,own*0.40,0.25)+0.002;                     // old panes, some of them painted over
    n=mix(n,mix(v,own*0.012+0.0006,bars),in1);
  }
  float pipe=ss(so,-so,abs(s-2.0*SP-0.05)-0.07)*step(Y,ROOF); n=mix(n,0.0012+0.02*glow*ss(0.0,0.07,s-2.0*SP-0.05),pipe);
  n=mix(sky,n,roof);
  // a trailer parked in front of it
  float k2=k-4.2/abs(den); X=O+R*k2; s=dot(X-P0,Tn)-7.6; Y=X.y; if(k2>0.0&&abs(s)<6.5&&Y<5.0){ float e=min(box(vec2(s,Y-2.62),vec2(4.9,1.42)),box(vec2(s,Y-1.12),vec2(4.7,0.09))); e=min(e,length(vec2(abs(s-3.0)-0.62,Y-0.5))-0.5); e=min(e,box(vec2(s+2.9,Y-0.55),vec2(0.07,0.55)));
    gHalo*=1.0-0.75*ss(so,-so,e); n=mix(n,0.0009+0.030*glow*ss(-0.07,0.0,Y-4.04)+0.0025*glow*step(0.9,fract(s*1.25))*step(1.2,Y),ss(so,-so,e)); }
  return base*n;
}
vec4 outside(vec2 q,vec3 base){
  float t=uTime,F=clamp(uFog,0.0,1.0),fo=1.05,pit=3.5*DEG; vec3 O=vec3(0.0,1.75,0.0),R=vec3(q.x,q.y*cos(pit)+fo*sin(pit),fo*cos(pit)-q.y*sin(pit)); R=normalize(R); vec3 c; float ctr=ctrOf(),hl;
  float hz=-O.y/33.0;
  if(R.y>=0.0||O.y/-R.y>60.0||true){ c=wallAt(O,R,base,0.0); hl=gHalo; }
  float a=0.50,den=dot(R,vec3(sin(a),0.0,-cos(a))),kw=dot(vec3(2.6,0.0,27.0)-O,vec3(sin(a),0.0,-cos(a)))/den,kf=R.y<0.0?O.y/-R.y:1e5;
  if(kf<kw||(kw<0.0&&R.y<0.0)){
    vec3 P=O+R*kf; float g1=vn(P.xz*vec2(0.55,0.32)+3.0),g2=vn(P.xz*vec2(2.7,1.6)),g3=vn(P.xz*vec2(17.0,11.0)),pud=ss(0.50,0.60,g1*0.80+g2*0.20);
    vec3 acc=vec3(0.0); float hs=0.0,j0=h21(gl_FragCoord.xy); 
    vec2 wv=(vnd(P.xz*vec2(3.0,1.5)+vec2(t*0.35,t*0.2)).yz+vnd(P.xz*vec2(7.0,3.0)-vec2(t*0.3,t*0.5)).yz*0.5)*0.0045;
    for(int i=0;i<6;i++){ float f=(float(i)+j0)/6.0-0.35; float ro=mix(0.34,0.012,pud); vec3 r=vec3(R.x+wv.x+(g3-0.5)*0.02*(1.0-pud),-R.y+wv.y*2.0+max(f,-0.1)*ro*(0.5+g3),R.z); r.y=max(r.y,0.003); acc+=wallAt(P,normalize(r),base,mix(0.35,0.03,pud)); hs+=gHalo; }
    acc/=6.0; hs/=6.0; float fr=0.10+0.90*pow(1.0-clamp(-R.y,0.0,1.0),6.0);
    c=acc*mix(0.16+0.30*g3,0.90,pud)*fr+base*(0.0006+0.0045*hs*exp(-abs(P.z-20.0)*0.03)*(0.3+0.9*g3)*(1.0-pud)); hl=hs*0.4;
  }
  // damp air in front of the windows, steam from the roof
  float s1=smk(q*vec2(1.6,2.0)+vec2(-t*0.02,-t*0.008),8.0,t*0.02);
  c+=base*hl*(0.014+0.060*s1*s1)*(0.6+0.8*F)*(1.0+1.2*uFlash*uFlash);
  return vec4(max(c,vec3(0.0)),0.0);
}

// The shadow of an open hand and its forearm. u in hand lengths from the wrist, op: how far the fingers are spread
float hand(vec2 u,float op,float t,float id){
  float d=smin(cap(u,vec2(-0.10,-2.6),vec2(0.0,-0.10),0.24,0.135),smin(cap(u,vec2(-0.02,0.06),vec2(-0.075,0.36),0.135,0.125),cap(u,vec2(0.03,0.10),vec2(0.095,0.33),0.125,0.120),0.05),0.16);
  for(int i=0;i<4;i++){ float m=float(i),x=(m-1.5)*0.118,a=(m-1.5)*(0.02+0.125*op)+0.05+0.055*sin(t*(0.5+0.13*m)+id*3.0+m),l=(m==0.0?0.36:m==1.0?0.45:m==2.0?0.42:0.31)*(0.90+0.10*op),b=0.10+0.10*sin(t*0.43+m*0.8+id); vec2 A=vec2(x,0.43-0.05*step(2.5,m)),B=A+0.55*l*vec2(sin(a),cos(a)); d=smin(d,min(cap(u,A,B,0.066,0.058),cap(u,B,B+0.45*l*vec2(sin(a+b*(m-1.5)*0.6),cos(a+b)),0.058,0.045)),0.045); }
  vec2 T=vec2(-0.29-0.07*op,0.27); return smin(d,min(cap(u,vec2(-0.07,0.04),T,0.110,0.070),cap(u,T,T+vec2(-0.02-0.06*op,0.19),0.068,0.050)),0.09);
}
// 11: a side wall. One lamp has been left on the floor behind the crowd, and it throws them on the bricks many times their size: hands, heads, all of it swaying. The people themselves are only the dark edge at the bottom
vec4 shadows(vec2 q,vec3 base){
  float t=uTime,ctr=ctrOf(),live=1.0-uCalm,fo=1.05,yaw=0.42,ca=cos(yaw),sa=sin(yaw); C=vec3(0.0,2.1,0.0); vec3 R=vec3(q.x/fo,q.y/fo+0.235,1.0); float L=length(R); N=R/L;
  // the wall: a plane 15 m away, turned, so that it runs off to the right. s along it, Y up
  vec3 Nn=vec3(sa,0.0,-ca),Tn=vec3(ca,0.0,sa),P0=vec3(0.0,0.0,15.0); float den=dot(R,Nn),k=dot(P0-C,Nn)/den; vec3 X=C+R*k; float s=dot(X-P0,Tn),Y=X.y,px=k*L/(uRes.y*fo),D=11.0;
  vec2 lp=vec2(-1.2+0.10*sin(t*0.21),0.45); float I=0.034+uLeft*0.40+uRight*0.34+ctr*0.36+uBeams*0.10+uTop*0.12;
  // whoever stands between the lamp and the wall: the nearer the lamp, the larger and the softer
  float sh=1.0,am0=live*(1.0-0.55*uSlow)*clamp(0.25+0.9*uEnergy,0.0,1.0)*(1.0+0.4*uDrive);
  for(int i=0;i<3;i++){ float m=float(i),z=0.62+0.20*m,u0=z/D; vec2 q2=h12(floor((t*0.055+m*0.37)/1.0)+m*17.0); vec3 a=vec3(ss(0.0,0.13,fract(t*0.055+m*0.37))*ss(0.80,0.66,fract(t*0.055+m*0.37)),q2); if(a.x<0.002) continue; float X0=(m==0.0?-4.6:m==1.0?1.0:6.2)+1.6*(q2.y-0.5),hp=0.5-0.5*cos(6.28318*(uBeatPhase+0.10*m)); vec2 p=vec2((s-X0-0.9*sin(t*(0.23+0.05*m)+m*2.0))*u0,(Y-3.4-0.8*q2.x+7.5*(1.0-a.x)-0.75*am0*hp-0.35*sin(t*0.31+m))*u0)/(0.185*(0.80+0.10*m)); if(i==1) p.x=-p.x;
    float r=0.10*sin(t*(0.37+0.06*m)+m*1.7)+0.44*(a.y-0.5)+0.07*am0*(hp-0.5); p=mat2(cos(r),sin(r),-sin(r),cos(r))*(p+vec2(0.0,1.2))-vec2(0.0,1.2); if(abs(p.x)<1.3&&p.y<1.3){ float d=hand(p,0.15+0.75*a.z,t,m),bl=0.058+0.020*m+0.05*ss(0.0,-2.0,p.y); sh*=1.0-0.93*ss(bl,-bl,d); } }
  for(int m=1;m<4;m++){
    float n=float(m),z=m==0?2.0:m==1?2.9:m==2?4.3:6.6,u0=z/D; const float H=0.255; vec2 p=vec2(lp.x+(s-lp.x)*u0+0.05*sin(t*0.33+n*2.0),lp.y+(Y-lp.y)*u0); float cw=m==0?0.95:m==1?0.70:0.56,x=p.x/cw+n*7.31+3.0,i0=floor(x),d=9.0; if(p.y>2.7) continue;
    for(int e=-1;e<=1;e++){ float id=i0+float(e); vec4 r=h24(vec2(id+3.0,n*7.0+1.0)),r2=h24(vec2(id+61.0,n*5.0+4.0)); if(r2.y>(m==0?0.60:0.90)) continue;
      float am=live*(1.0-0.55*uSlow)*clamp(0.25+0.9*uEnergy,0.0,1.0),hop=0.5-0.5*cos(6.28318*(uBeatPhase+0.18*r.w)),bob=am*hop*(0.25+0.45*r2.x)*(1.0+0.5*uDrive),sway=(0.10+0.12*uSlow)*sin(t*(0.55+0.25*r2.x)+r.w*40.0)+0.05*sin(t*(0.21+0.2*r.y)+r2.z*40.0);
      float sz=0.88+0.24*r2.z,nk=(m==0?0.98:m==1?1.12:1.30)+0.20*(r.x-0.5); vec2 u=(p-vec2((id+0.5+(r.y-0.5)*0.55-n*7.31-3.0)*cw,nk+bob*H))/(H*sz); u.x-=sway*(1.0+0.35*u.y); if(abs(u.x)>2.6||u.y>4.2) continue;
      if(u.y<1.6) d=min(d,person(u,r,r2)); vec3 aa=arm(id,n+40.0,((m==0?0.80:m==1?0.55:0.35)+0.70*uCrowdLift*(0.4+0.6*live))*(1.0+0.45*uDrive)); vec2 Hn; float w=mix(0.66,1.0,r.x),sd=r2.x<0.5?-1.0:1.0;
      if(aa.x>0.002){ aa.x*=1.0-0.16*am*(1.0-hop); d=smin(d,limb(u,sd,w,aa,sway*0.7+0.10*sin(t*(0.7+0.8*r.w)+id),1.0,Hn),0.08); if(aa.z>0.55) d=smin(d,limb(u,-sd,w,vec3(aa.x,fract(aa.y*3.7),fract(aa.z*7.0)),sway*0.7+0.10*sin(t*(0.6+0.8*r.x)+id+2.0),1.0,Hn),0.08); }
    }
    float bl=(0.026*(D-z)/D+px*u0)/H*1.35; sh*=1.0-ss(bl,-bl,d)*0.93;
  }
  // old painted brick, a downpipe, pilasters, a cable tray, damp from below
  vec2 br=vec2(s/0.24+0.5*mod(floor(Y/0.082),2.0),Y/0.082),bf=fract(br); float jt=max(ss(0.46,0.50,abs(bf.x-0.5)),ss(0.38,0.48,abs(bf.y-0.5)))*ss(0.030,0.008,px),old=smk(vec2(s,Y)*0.22,21.0,1.0);
  float alb=0.30*(0.80+0.34*h21(floor(br))*ss(0.05,0.010,px)+0.10*vn(vec2(s,Y)*9.0))*(0.62+0.55*old)*(1.0-0.30*jt)*(0.55+0.45*ss(0.2,2.2,Y+0.7*vn(vec2(s*0.8,3.0)))),ps=mod(s+2.3,5.6)-2.8,pil=ss(px,-px,abs(ps)-0.36);
  alb*=1.0-0.75*ss(0.0,-0.10,ps+0.36+0.10*step(0.0,ps+0.36))*ss(-0.62,-0.36,ps)*0.55; alb*=1.0+0.18*pil; alb*=1.0-0.45*ss(0.05,0.0,abs(ps-0.36));
  float pipe=abs(ps-1.35)-0.055; alb=mix(alb,0.15+0.13*ss(0.05,-0.05,ps-1.35),ss(px,-px,pipe)*step(0.0,sin(floor((s+2.3)/5.6)*2.4+1.0))); alb*=1.0-0.0*ss(0.0,0.10,pipe)*ss(0.22,0.05,pipe)*step(1.35,ps); alb*=1.0-0.6*ss(px,-px,abs(Y-6.7+0.03*sin(s*1.1))-0.05)*(1.0-pil);
  vec2 g=vec2(s,Y)-lp; float rr=dot(g*vec2(0.72,1.0),g*vec2(0.72,1.0)),E=I*1.9/pow(1.0+rr/70.0,1.7)*(0.85+0.30*vn(g*0.35+3.0));
  float amb=0.0012+0.020*ctr+0.035*uTop*ss(1.0,9.0,Y)+0.02*(uLeft+uRight),n=alb*(E*sh+amb);
  float hot=0.0; for(int i=0;i<nL;i++){ int k=LK[i]; float e=float(k%3)-1.0,w=LM[i].w; if(k>11){n+=alb*w*0.10*exp(-(s-3.0-9.0*e)*(s-3.0-9.0*e)*0.030)*sh;continue;}      // the lamps across the hall: a soft wash
    vec2 o=k<9?vec2(1.5+7.0*e+1.8*float(k/3),12.2):vec2(2.5+6.5*e,6.0),p=vec2(s,Y)-o; float h=max(k<9?-p.y:abs(p.y),0.0),wd=(k<9?1.3:0.95)+0.40*h; n+=alb*w*(k<9?0.42:0.24)*exp(-p.x*p.x/(wd*wd))/(0.7+0.16*h*h)*(k<9?ss(1.5,-3.0,p.y):1.0)*(0.5+0.5*sh);      // light grazing down the bricks
    if(k>8) hot+=w*exp(-dot(p,p)*160.0); }
  n+=hot*0.9;
  // haze: a glow over the lamp and drifting smoke that carries a little of the light
  float s1=smk(q*vec2(1.1,1.5)+vec2(t*0.012,-t*0.008),5.0,t*0.022),rho=(0.35+0.6*uHaze)*(0.55+0.75*clamp(uFog,0.0,1.0)); vec2 lq=vec2((-0.42+q.x)*0.8,q.y+0.52); 
  n=n*(1.0-0.20*rho*s1)+I*rho*(0.008+0.040*s1*s1)*(0.35+0.65*sh)*exp(-rr*0.012);
  // the crowd itself, two rows with their backs to us, small under their shadows
  float co=0.0; for(int m=2;m>=0;m--){ float d=m==2?10.0:m==1?8.0:6.4,sc=0.255,x=q.x/fo*d,y=C.y+(q.y/fo+0.235)*d,cw=0.47,X1=x/cw+float(m)*5.3,i0=floor(X1),e=9.0; if(y>2.6) continue;
    for(int j=-1;j<=1;j++){ float id=i0+float(j); vec4 r=h24(vec2(id+13.0,float(m)+3.0)),r2=h24(vec2(id+7.0,float(m)+9.0)); float am=live*(1.0-0.55*uSlow)*clamp(0.25+0.9*uEnergy,0.0,1.0),bob=am*(0.5-0.5*cos(6.28318*(uBeatPhase+0.18*r.w)))*0.35*(1.0+0.5*uDrive);
      vec2 u=(vec2(x-(id+0.5+(r.y-0.5)*0.6-float(m)*5.3)*cw,y-1.45-0.26*(r.x-0.5)-bob*sc))/(sc*(0.9+0.2*r2.z)); u.x-=0.09*sin(t*(0.4+0.5*r2.x)+r.w*40.0)*(1.0+0.3*u.y); e=min(e,person(u,r,r2)); vec3 aa=arm(id,float(m)+60.0,(0.06+0.35*uCrowdLift*live)*(1.0+0.5*uDrive)); vec2 Hn; if(aa.x>0.002) e=smin(e,limb(u,r2.x<0.5?-1.0:1.0,mix(0.66,1.0,r.x),aa,0.08*sin(t*0.8+id),1.0,Hn),0.08); }
    float bl=max(d/(uRes.y*fo*sc)*1.2,m==2?0.05:m==1?0.07:0.12),cv=ss(bl,-bl,e); n=mix(n,0.0012+I*0.010*ss(-0.30,0.05,e)*ss(1.2,1.9,y)+I*rho*0.0022*float(m),cv); }
  return vec4(base*max(n,0.0),co);
}

// 12: rain on the window. The lens is focused on the wet glass; the whole show behind it is only soft discs of light, and every drop holds it again, small and upside down
float behind(vec2 p){
  float t=uTime,ctr=ctrOf(),y=p.y+0.02*sin(p.x*3.0+1.0),n=0.0012; vec2 g=(p-vec2(0.10,-0.12))*vec2(1.0,1.45);
  n+=ctr*(0.17*exp(-dot(g,g)*11.0)+0.050*exp(-dot(g,g)*2.4)); float a=atan(g.x,g.y+0.16),fan=0.5+0.5*sin(a*7.0+0.5*sin(t*0.11)+1.0); n+=(uStage*0.5+uBack*0.5+uBeams*0.3)*0.075*fan*fan*exp(-length(g)*2.6)*ss(-0.12,0.10,p.y);
  float s1=smk(p*vec2(0.55,0.8)+vec2(t*0.006,0.0),9.0,t*0.014); n*=0.55+0.9*s1;
  for(int i=0;i<2;i++){ float m=float(i),yc=0.20+0.10*m+0.09*cos(p.x*(2.6+m)+m*2.0+0.15*sin(uClothPhase*0.4+m)),e=(p.y-yc)/(0.045+0.012*m); n+=exp(-e*e)*(0.055*ctr+0.06*uTop)*(0.45+0.55*sin(p.x*3.1+m*2.6+t*0.05)*sin(p.x*3.1+m*2.6+t*0.05)); }       // the long cloths
  n+=uLeft*0.13*exp(-dot(p+vec2(0.95,0.0),p+vec2(0.95,0.0))*4.0)+uRight*0.13*exp(-dot(p-vec2(0.95,0.0),p-vec2(0.95,0.0))*4.0);
  for(int i=0;i<13;i++){ float m=float(i); vec2 z=h12(m+4.0),o; float lv,rd=0.030+0.010*z.y;                                                                                       // lamps
    if(i<7){o=vec2(0.10+(m-3.0)*0.105+0.02*(z.x-0.5),-0.105+0.028*sin(m*2.1));lv=(uStage*0.45+uBack*0.55+uBeams*0.35+uWash*0.5)*(0.45+0.55*sin(t*(0.15+0.1*z.x)+z.y*6.3)*sin(t*(0.15+0.1*z.x)+z.y*6.3));}
    else if(i<11){o=vec2(-0.62+(m-7.0)*0.44+0.05*z.x,0.375+0.03*z.y);lv=uTop*0.6+uBeams*0.12;} else {o=vec2(i==11?-0.70:0.80,0.06);lv=(i==11?uLeft:uRight)*0.8;}
    rd*=0.75+0.75*z.x*z.x; o.x+=0.07*(z.y-0.5); float d=length((p-o)*vec2(1.0,1.05))/rd; n+=lv*(0.16+0.36*z.y*z.y)*ss(1.16,0.80,d)*(0.72+0.28*d*d)*(0.8+0.4*vn(p*60.0+m*7.0)); }
  n*=0.045+0.955*ss(-0.275,-0.185,y+0.014*sin(p.x*31.0)+0.010*sin(p.x*53.0+2.0)); n+=ctr*0.012*ss(-0.20,-0.33,y);                                                       // the heads of the crowd, only a dark edge
  return n*1.35;
}
// one grid of drops that sit still: xy the place inside the drop, z how much of it covers this point
vec3 sit(vec2 p,float k,float sd,float lo,float hi,float dens){
  vec2 u=p*k,id=floor(u); vec3 o=vec3(0.0); for(int j=0;j<=1;j++) for(int i=0;i<=1;i++){ vec2 c=id+vec2(float(i),float(j))-step(fract(u),vec2(0.5)); vec4 h=h24(c+sd),h2=h24(c.yx+sd+37.0); if(h.z>dens) continue;
    float T=30.0+40.0*h2.x,f=fract(uTime/T+h2.y),r=mix(lo,hi,h.w*h.w*h.w)*ss(0.0,0.25,f)*ss(1.0,0.985,f); if(r<0.03) continue;
    vec2 d=(u-c-0.5-(h.xy-0.5)*(1.0-1.6*r))/r; d+=0.22*(vec2(vn(d*1.3+h.xy*70.0),vn(d*1.3+h.yx*70.0+9.0))-0.5); d.y*=d.y>0.0?0.86:1.06; float e=length(d),m=ss(1.0,1.0-0.0022*k/r,e); if(m>o.z) o=vec3(d,m); }
  return o;
}
vec4 rainGlass(vec2 q,vec3 base){
  float t=uTime,wipe=0.0; q+=vec2(0.0,0.0); vec3 d=sit(q,62.0,3.0,0.08,0.36,0.62*ss(0.20,0.75,vn(q*3.1+8.0)+0.2)),e=sit(q+0.31,23.0,17.0,0.10,0.40,0.42); if(e.z>0.0) d=e.z>d.z?e:d; e=sit(q+0.73,10.0,29.0,0.12,0.36,0.30); if(e.z>0.0) d=e.z>d.z?e:d;
  // drops that have grown too heavy: they wait, slip a little, wait again, and wipe a clear path behind them
  for(int l=0;l<2;l++){ float k=l==0?7.0:11.0,u=q.x*k+float(l)*3.7; for(int i=-1;i<=1;i++){ float id=floor(u)+float(i); vec4 h=h24(vec2(id+5.0,float(l)*7.0+2.0)); float T=26.0+30.0*h.x,f=t/T+h.y,cy=floor(f); f-=cy; vec4 z=h24(vec2(id+cy*3.0,11.0+float(l))); if(z.x>0.62) continue;
      float sl=f*5.0,yy=0.62-1.35*(floor(sl)+ss(0.35,1.0,fract(sl))*(0.7+0.3*z.y))/5.0,wx=0.16*sin(q.y*9.0+z.z*40.0)+0.07*sin(q.y*23.0+z.w*30.0),X=(u-id-0.5-(z.w-0.5)*0.4-wx)/k,rd=(l==0?0.0125:0.0085)*(0.8+0.4*z.y); vec2 v=vec2(X,q.y-yy)/rd; v.y*=v.y>0.0?0.62:1.0;
      float m=ss(1.0,0.90,length(v)),wd=rd*(0.85-0.75*ss(0.0,0.55,q.y-yy))*(0.75+0.5*vn(vec2(q.y*60.0,id*7.0+cy))),tr=ss(wd,wd*0.45,abs(X))*step(yy,q.y)*ss(0.55,0.05,q.y-yy); if(m>0.0) d=vec3(v,m); else if(tr>wipe){ wipe=tr; d.z*=1.0-0.85*tr; float by=q.y/(rd*2.3),bi=floor(by); vec2 b=h12(bi+id*31.0+cy); vec2 w=vec2(X-(b.x-0.5)*rd*0.6,(fract(by)-0.5)*rd*2.3)/(rd*0.42*b.y+0.0004); if(b.y>0.35){float bm=ss(1.0,0.8,length(w)); if(bm>0.0) d=vec3(w,bm);} } } }
  float bg=behind(q),lv=ctrOf()*0.030+0.022*uTop+0.012*(uLeft+uRight),mist=0.55+0.45*smk(q*0.9+4.0,3.0,t*0.004); float n=mix(mix(bg*0.55+lv*0.55*mist,bg*1.02,wipe*0.8),bg,0.0);
  n*=0.94+0.10*vn(q*420.0)*(1.0-wipe);                                                                                        // breath on the pane
  if(d.z>0.0){ float r=length(d.xy); vec2 p=-d.xy*vec2(0.62,0.44)*(0.55+0.45*r*r)+vec2(0.08,0.0); float w=behind(p)*1.25*(1.0-0.85*ss(0.62,1.0,r))*(e.z>=d.z&&e.z>0.0?1.0:0.42)+0.10*lv; w+=0.55*lv*ss(0.30,0.0,length(d.xy-vec2(-0.30,0.45)))*4.0; n=mix(n,w,d.z); }
  // the steel bars of the window, wet as well
  vec2 bq=vec2(q.x+0.47,q.y-0.215),b2=vec2(q.x-0.62,q.y+0.40); float bar=min(min(abs(bq.x),abs(b2.x))-0.0135,min(abs(bq.y),abs(b2.y))-0.0110),gl=ss(-0.0045,-0.001,bar)*ss(0.0015,-0.001,bar);
  float side=0.5+0.5*vn(q*vec2(26.0,30.0)); n=mix(n,0.0014+0.05*bg*gl*side+lv*0.05*vn(q*90.0),ss(0.0012,-0.0012,bar)); n*=1.0-0.45*ss(0.016,0.0,bar)*step(0.0,bar);
  return vec4(base*max(n,0.0),0.0);
}

void main(){
  float asp=uRes.x/max(uRes.y,1.0),t=uTime,cr=cos(uRoll),sr=sin(uRoll),live=1.0-uCalm,F=clamp(uFog,0.0,1.0),cp=uClothPhase; int A=int(abs(uAngle)+0.5),V=A;
  vec2 q=(vUv-0.5)*vec2(asp,1.0); q=mat2(cr,sr,-sr,cr)*q/max(uZoom,0.5)+vec2(uShakeX,uShakeY); if(uAngle<0.0) q.x=-q.x;
  vec3 base=mix(mix(vec3(1.0,0.985,0.965),vec3(0.92,0.27,0.22),uRed),vec3(0.27,0.42,0.84),uBlue);
  float age=uTime-uCutSeed; if(age<0.0||age>90.0) age=90.0;                                 // seconds since the cut to this place: the director writes the moment of the cut into uCutSeed
  lamps();
  if(A==8){oCol=fromRoof(q,base,age);return;}
  if(A==10){oCol=outside(q,base);return;}
  if(A==11){oCol=shadows(q,base);return;}
  if(A==12){oCol=rainGlass(q,base);return;}
  // 9 looks into the same hall from its far end, through the loading door. Whatever is hidden there need not be worked out
  vec4 front=vec4(0.0,0.0,0.0,1.0); vec2 hq=q; if(A==9){front=door(q,base,age,hq);A=5;}
  if(front.a<0.004){oCol=vec4(front.rgb,0.03);return;} q=hq;
  // ---- where the camera stands. yaw: 0 looks at the stage, 90 across the hall with the stage on the left, 180 from the stage into the hall. roof: height the cloth hangs from
  float yb=0.9,cwd=0.60,yaw=0.0,pit=0.0,fo=1.15,roof=12.0,z0=-4.0,dz=-8.5,G=0.07,near=3.0,far=62.0,wid=21.0;
  if(A==1){C=vec3(-15.0,8.8,-50.0);yaw=16.7;pit=-15.0;G=0.030;cwd=0.54;near=7.0;roof=15.0;wid=44.0;}
  else if(A==2){C=vec3(-14.5,2.9,-7.6);yaw=76.0;pit=5.0;near=3.2;far=42.0;}
  else if(A==3){C=vec3(0.0,3.75,6.6);yaw=180.0;pit=-1.5;near=8.2;far=56.0;z0=-43.0;dz=8.0;wid=30.0;yb=0.80;G=0.042;}
  else if(A==4){C=vec3(0.0,1.62,-27.0);pit=22.5;fo=1.02;near=3.4;far=26.0;z0=-2.0;dz=-5.0;}
  else if(A==5){C=vec3(0.0,1.35,-86.0);pit=5.0;fo=1.30;near=34.0;far=84.0;wid=36.0;yb=-0.05;roof=15.0;z0=-6.0;dz=-15.0;if(V!=5){fo=V==9?0.92:1.12;}}
  else {C=vec3(-8.2,2.35,-26.0);yaw=5.0;pit=6.5;near=3.6;far=25.0;}
  vec3 fh=vec3(sin(yaw*DEG),0.0,cos(yaw*DEG)),rt=vec3(fh.z,0.0,-fh.x); float cp0=cos(pit*DEG),sp0=sin(pit*DEG),hd=fo*cp0-q.y*sp0,lx=q.x/hd,ly=(fo*sp0+q.y*cp0)/hd;
  vec3 R=fh+rt*lx+vec3(0.0,ly,0.0); float L=length(R); N=R/L;          // C + d*R is the point at depth d in front of us

  // ---- the single lamps, by row from the stage towards us: depth, height and distance to the side as this camera sees them (metres per metre of depth). Roof, then walls
  vec3 H=vec3(0.0); float Hw=0.0,rch=A==5?11.0:A==1?8.0:5.5,cr1=A==1?0.03:A==6?0.12:0.0; if(nL>0){
    vec3 g[6]=A==1?vec3[6](vec3(46.0,0.135,0.36),vec3(37.0,0.165,0.40),vec3(21.0,0.36,0.40),vec3(46.0,-0.020,0.46),vec3(33.0,-0.065,0.58),vec3(21.0,-0.15,0.72)):
      A==3?vec3[6](vec3(10.5,0.330,0.50),vec3(19.0,0.300,0.46),vec3(28.0,0.335,0.42),vec3(12.0,0.200,0.95),vec3(20.0,0.115,0.62),vec3(31.0,0.070,0.42)):
      A==4?vec3[6](vec3(23.5,0.500,0.58),vec3(17.3,0.560,0.60),vec3(11.0,0.830,0.52),vec3(24.0,0.180,0.56),vec3(17.0,0.230,0.76),vec3(10.5,0.330,1.15)):
      A==5?vec3[6](vec3(79.0,0.190,0.13),vec3(58.0,0.235,0.17),vec3(36.0,0.300,0.21),vec3(78.0,0.070,0.18),vec3(58.0,0.085,0.24),vec3(40.0,0.110,0.33)):
      vec3[6](vec3(21.5,0.470,0.36),vec3(14.6,0.545,0.40),vec3(8.0,0.780,0.46),vec3(23.0,0.150,0.50),vec3(15.0,0.190,0.64),vec3(9.0,0.300,0.95));
    for(int i=0;i<nL;i++){ int k=LK[i],w=k<9?k/3:3+(k-9)%3; float e=k<9?float(k%3)-1.0:k<12?-1.0:1.0; if(A==3) e=-e; vec2 o=vec2(cr1+e*g[w].z,g[w].y+0.012*e*float(w%2*2-1)); float d=g[w].x; LM[i].xyz=C+d*(fh+rt*o.x+vec3(0.0,o.y,0.0));
      vec2 p=vec2(lx,ly)-o; float gap=0.95/d,n0=k<9?clamp(floor(p.x/gap+0.5),k%2==0?-1.0:0.0,1.0):sign(p.x)*0.25; vec2 z=h12(float(k)*3.7+n0+5.0)-0.5; p-=(vec2(n0,0.0)+(k<9?z*vec2(0.45,0.30):vec2(0.0)))*gap; float rb=max(0.055/d,1.1/(uRes.y*fo)); float b=LM[i].w*(1.0+z.y)*exp(-dot(p,p)/(rb*rb)); if(k<9) H[A==3?2-w:w]+=b; else Hw+=b; }      // the bare bulbs: three together in the roof, two on the wall
  }
  // ---- lamps
  float ctr=uBack+0.75*uStage+uWash*1.12+uKick*0.10*live+0.02,hit=uStage*0.85+uBack*0.45,hard=clamp(uFlash*0.9+uStreak*0.5,0.0,1.0);
  float ls=A==3?-1.0:1.0; vec3 L0=A==3?vec3(0.0,5.0,-53.0):vec3(0.0,2.6,6.5);     // behind the stage; from the stage we look into the lamps at the back of the hall
  float spr=A==3?10.0:4.6;
  if(A==2) ctr+=mix(0.12*(1.0-0.75*uCalm),0.42,hard);                                             // a light that stays on between the flashes, so nobody disappears, and answers every one of them
  // ---- smoke on two depths, rising slowly, clumps beside nearly clear air
  vec2 a1=vec2(lx+yaw*0.03,ly); float fA=smk(a1*vec2(2.0,2.6)+vec2(t*0.012,-t*0.020),3.0,t*0.021),fB=smk(a1*vec2(1.3,1.6)+vec2(-t*0.020,-t*0.014),11.0,t*0.026);
  float cl=0.16+1.25*fA*fA,cn=0.10+1.15*fB*fB;

  vec3 c=base*0.0012; float hid=0.0,djc=0.0,W=toW(A==5?130.0:80.0),coc=0.0,Y,X;

  // ---- the stage, unless we stand on it
  if(A!=3){
    float d=(-C.z)/max(R.z,0.001); X=C.x+d*R.x; Y=C.y+d*R.y; float px=1.2*d/(uRes.y*fo),D=9.0;
    if(R.z>0.02&&abs(X)<14.0&&Y<13.0&&Y>-3.0){
      float ax=abs(X); D=max(ax-9.5,Y-1.25);                                                       // the front of the stage
      if(A!=2){ float up=clamp((Y-4.2)/6.0,0.0,1.0),bx=ax-11.6+0.55*(1.0-up)*(1.0-up); D=min(D,max(max(abs(bx)-0.42,abs(Y-7.2)-3.0),-(abs(fract(Y*1.6)-0.5)-0.05)/1.6*step(abs(bx),0.38)));    // a curved column of loudspeakers
      D=min(D,box(vec2(ax-12.5,Y-5.2),vec2(0.05,5.4))); D=min(D,box(vec2(ax-11.9,Y-10.5),vec2(1.0,0.06))); }
    }
    float cov=ss(px,-px,D); c=mix(c,base*0.0008,cov); W=mix(W,toW(d),cov);
    if(ly<-0.0001){ float dk=(C.y-1.25)/-ly; vec3 P=C+dk*R; cov=ss(-1.0,-0.4,min(9.5-abs(P.x),min(P.z,9.0-P.z))); c=mix(c,base*ctr*0.012,cov); W=mix(W,toW(dk),cov); }                       // its floor
    if(A==2&&R.z>0.02) c+=base*ctr*0.10*ss(0.05,0.0,abs(C.y-1.23+(-C.z)/R.z*R.y))*ss(9.5,9.4,abs(C.x-C.z/R.z*R.x));                                                                    // its front edge catches the light
    if(A==2){ float dk=(-9.5-C.x)/R.x; vec3 P=C+dk*R; cov=ss(-0.03,0.03,min(1.25-P.y,min(P.z,9.0-P.z))); c=mix(c,base*0.0008,cov); W=mix(W,toW(dk),cov); }                                   // its end, seen from the side
    if(A==2){ // the DJ from the side, near the front of the stage, the desk between him and the crowd
      vec3 P=vec3(0.0,0.0,1.9)-C; float pd=dot(P,fh); vec2 u=vec2(lx*pd-dot(P,rt),C.y+ly*pd-1.25)/1.22; px=1.2*pd/(uRes.y*fo*1.22);
      if(u.x>-0.6&&u.x<1.3&&u.y<2.2&&u.y>-0.1){
        float b=djSide(u),e=djDesk(u); vec2 g=vec2(djSide(u+vec2(0.01,0.0))-b,djSide(u+vec2(0.0,0.01))-b)*100.0;
        float back=ss(-0.045,-0.004,b)*ss(0.0,0.9,dot(g,vec2(-0.80,0.60))),scr=ss(-0.10,-0.01,b)*ss(0.2,1.0,g.x)*exp(-dot(u-vec2(0.75,1.3),u-vec2(0.75,1.3))*3.0),edge=ss(-0.030,-0.004,e)*ss(0.96,1.0,u.y)*step(e,b);
        djc=ss(px,-px,min(b,e)); vec3 k=base*(0.0008+(ctr*0.30+0.10*uTop)*back*(1.0-0.75*uFlash)*step(b,e+0.02)+0.10*ctr*edge)+vec3(1.0,0.97,0.92)*0.020*scr*step(b,e);
        c=mix(c,k,djc); W=mix(W,toW(pd),djc);
        for(int i=0;i<3;i++){ vec2 o=u-vec2(0.40+0.20*float(i),1.078); c+=vec3(1.0,0.97,0.92)*0.10*(1.0-0.7*uFlash)*(0.6+0.4*sin(t*(0.7+0.3*float(i))+float(i)*2.0))*ss(0.018,0.006,length(o)); }   // lights on the players
      }
    }
    vec3 P=vec3(0.0,0.0,2.3)-C; float pd=dot(P,fh),pl=dot(P,rt); vec2 u=vec2(lx*pd-pl,C.y+ly*pd-1.25); px=1.2*pd/(uRes.y*fo); D=9.0;              // the desk and one small figure behind it
    if(A!=2&&abs(u.x)<3.0&&u.y<2.6&&u.y>-0.2){
      float turn=abs(fh.x); D=box(u-vec2(-turn*0.42,0.50),vec2(mix(1.7,0.42,turn),0.52)); vec2 v=(u-vec2(turn*0.38,1.42+0.02*sin(t*1.3)))/0.27;
      D=min(D,person(v,vec4(1.0-turn,0.4-0.3*turn,0.5,0.5),vec4(0.5,0.5,0.5,0.99))*0.27);
    }
    cov=ss(px,-px,D); c=mix(c,base*0.0008,cov); W=mix(W,toW(pd),cov);
  }

  // ---- hanging cloth: the sheets of scene.frag on planes across the hall, each at its own real distance
  float W2=W; if(A==1||A==6){
    c+=base*(H.x+H.y+H.z)*2.0;
    for(int i=0;i<5;i++){
      float fi=float(i),zc=z0+dz*fi,d=(zc-C.z)/(abs(R.z)<0.001?0.001:R.z); if(d<1.5||d>110.0) continue;
      X=C.x+d*R.x; Y=C.y+d*R.y; if(Y<roof-6.5||Y>roof+3.0||abs(X)>75.0) continue;
      float S=i==0?8.4:i==1?11.0:i==2?9.6:i==3?13.0:12.0,x=X+0.16*sin(cp*0.31+fi*2.1+X*0.25),u=x/S+(i==1||i==3?0.5:0.0)+0.055*sin(x*3.1/S+fi*1.7),id=floor(u),s=u-id,cat=4.0*s*(1.0-s); cat=mix(cat,cat*cat*(1.4-0.4*cat),0.45+0.35*sin(fi*2.4));
      vec2 h0=h12(id+fi*17.0+40.0),h1=h12(id+fi*17.0+41.0); float z=0.45;
      float w1=x/S*4.2-cp*1.45+fi*1.9,w2=x/S*7.7+cp*0.95+fi*3.1,wv=0.60*sin(w1)+0.40*sin(w2);
      float line=mix(h0.x,h1.x,s)*0.55+roof-0.9+wv*0.16,deep=2.9*(0.70+0.55*h0.y)*cat+wv*0.32*cat,up=line+1.0-0.35*cat,lo=line-deep-0.25,th=max(up-lo,0.1),v=(up-Y)/th;
      if(v<0.0||v>1.2) continue;
      float so=0.012+1.0*d/(uRes.y*fo),al=ss(lo-so,lo+so,Y)*ss(0.0,0.16,v); if(al<0.003) continue;
      float bend=vn(vec2(u*2.3+cp*0.10,v*1.4+fi*7.0)),v2=v+0.34*(bend-0.5)*cat,n1=vn(vec2(v2*4.3-cp*0.22,u*1.3+fi*11.0)),n2=vn(vec2(v2*9.2+u*1.1+cp*0.12,u*2.1+fi*5.0+2.0));
      float ga=exp(-cat*4.5),fd=0.62*n1+0.38*n2+(0.06+0.36*ga)*(vn(vec2(v2*16.0+u*0.7,u*3.7-cp*0.10+fi*3.0))-0.5),cc=ss(0.55,1.0,1.0-abs(2.0*fd-1.0));
      float sl=(n1-vn(vec2((v2+0.05)*4.3-cp*0.22,u*1.3+fi*11.0)))*3.0,he=exp(-(1.0-v)*th*(1.0-v)*th*60.0),dens=clamp(0.46+0.32*fd+0.28*cc+0.16*ga+0.24*he-0.16*bend,0.0,1.0),tr=1.0-dens;
      float dif=clamp(0.42+sl*1.1+0.35*(fd-0.5)+0.12*wv,0.0,1.3); dif*=dif;
      vec3 P=vec3(X,Y,zc),g=P-L0; float ir=ctr*70.0/(45.0+dot(g,g)*0.55)+uLeft*26.0/(20.0+(P.x+wid)*(P.x+wid))+uRight*26.0/(20.0+(P.x-wid)*(P.x-wid));
      // lamps that wander over the cloth from below, and the roof lamps above it
      vec2 m1=vec2(9.0*sin(t*0.17),-13.0+11.0*sin(t*0.11+1.0)),m2=vec2(-10.0*sin(t*0.13+0.6),-20.0+13.0*sin(t*0.09+3.0));
      float sp=(exp(-dot(P.xz-m1,P.xz-m1)/34.0)+exp(-dot(P.xz-m2,P.xz-m2)/46.0))*(0.05+uBeams*0.75+ctr*0.55),tp=uTop*(0.45+0.8*exp(-pow(abs(fract(X/9.0+0.5*fi)-0.5)*3.2,2.0)));
      vec3 k=base*((ir*(0.05+0.62*dif)+sp*(0.10+1.15*dif))*(0.35+0.9*tr)+tp*(0.30*tr+0.9*tr*tr)+0.0025*(0.4+dif));
      for(int j=0;j<nL;j++){ vec3 l=LM[j].xyz-P; float h=rch*close(j,A),f=1.0/(1.0+dot(l,l)/(h*h)); f*=f; k+=base*LM[j].w*f*(LK[j]<9?2.4*(0.30*tr+0.9*tr*tr):1.6*(0.06+0.75*dif)*(0.35+0.9*tr)); }      // a single lamp only reaches the folds next to it
      float a=al*(0.93*dens+0.07);
      c=mix(c,c*0.25,a)+k*al; float wa=al*(0.55+0.45*dens); W=mix(W,toW(d),wa); W2=mix(W2,toW(d),wa*0.45);
    }
  } else {
    // A few long lengths of cloth. Every lamp group stands at its own place, so each lights other parts of the same sheet: through it from behind, along it from the side, on it from below
    float rad=1.0/(uRes.y*fo); vec3 up=vec3(0.0,1.0,0.0);
    // Two small lamps stand at the tip of a sheet, all that is left in the dark: x, height as seen, distance
    vec3 t1=A==2?vec3(-0.36,0.50,26.0):A==3?vec3(-0.62,0.250,14.0):A==4?vec3(0.74,0.55,20.5):vec3(-0.42,0.155,74.0),t2=A==2?vec3(0.26,0.385,18.8):A==3?vec3(0.60,0.225,24.0):A==4?vec3(-0.76,0.58,15.5):vec3(0.52,0.245,49.0);
    float Tc=1.0,Tw=1.0,T2w=1.0,aw=0.0,aw2=0.0; vec3 ac=vec3(0.0);
    if(ly>(A==4?0.24:A==5?0.09:0.12)) for(int i=2;i>=0;i--){                       // near to far, until nothing more shines through
      if(i<2) ac+=Tc*base*H[i+1]*2.0;                                                // bulbs that hang between this sheet and the one before
      int m=(A-2)*3+i; vec4 I,p0,p,r,r0,k4; longSheet(m,I,p0,p,r,r0,k4);
      if(lx<p.x){r0=r;r=p;p=p0;} else if(lx>r0.x){p0=r;p=r0;r=k4;r0=k4;} else if(lx>r.x){p0=p;p=r;r=r0;r0=k4;}
      float fi=float(m),wd=r.x-p.x,s=(lx-p.x)/wd,s1=1.0-s,d=I.x+I.y*lx;
      vec2 mp=(r.yz-p0.yz)/(r.x-p0.x)*wd,mr=(r0.yz-p.yz)/(r0.x-p.x)*wd,e=p.yz*(1.0+2.0*s)*s1*s1+r.yz*(3.0-2.0*s)*s*s+mp*s*s1*s1-mr*s*s*s1;     // smooth through the points
      e.x=mix(e.x,mix(p.y,r.y,s)+p.w*4.0*s*s1,I.z);                                                                                                  // or drawn up sharply to them
      float xm=lx*d,wv=0.60*sin(xm*0.21-cp*1.30+fi*1.9)+0.40*sin(xm*0.37+cp*0.90+fi*3.1),wa=0.30/d; e+=vec2(0.35*wv,wv+0.5*sin(xm*0.13+cp*0.70+fi))*wa;
      if(i==1&&A<5){vec2 w=vec2(lx-(s<0.5?p.x:r.x),ly-(s<0.5?p.z:r.z)-(wv+0.5*sin(xm*0.13+cp*0.70+fi))*wa)*d; float px=rad*d,g=ss(px,-px,min(max(abs(w.x)-0.008,abs(w.y+0.4)-0.7),box(w+vec2(0.0,1.2),vec2(0.055,0.12)))); aw+=Tw*g*toW(d*0.40); Tc*=1.0-g; Tw*=1.0-g;}   // a small weight on a thread
      float hi=max(e.x,e.y),lo=min(e.x,e.y),pad=max(0.35/d-hi+lo,0.0)*0.5,so=rad*4.0+(i==2?0.0045:0.0006); hi+=pad; lo-=pad; if(ly<lo-so||ly>hi+so) continue;          // twisted shut it is still as thick as a rope
      float al=ss(lo-so,lo+so,ly)*ss(hi+so,hi-so,ly)*ss(0.04,0.09,Tc),th=(hi-lo)*d,v=clamp((e.x-ly)/(abs(e.x-e.y)<0.0005?0.0005:e.x-e.y),0.0,1.0),ym=ly*d,x1=xm+1.2*wv; v=mix(0.5,v,ss(0.35,0.8,th));
      // its shape: one big belly between the edges, a few slow swellings, long creases that follow the edges and fan out from where it hangs
      float knot=exp(-th*0.55),b0; vec3 nb=vnd(vec2(x1*0.13+fi*7.0,v*1.3+cp*0.05)); b0=nb.x; float bx=nb.y*0.12,by=nb.z*0.12;
      float vv=v+0.22*(b0-0.5); vec3 nf=vnd(vec2(vv*4.8+fi*5.0,x1*0.10-cp*0.05)); float f0=nf.x,fs=nf.y*0.40,g0=vn(vec2(vv*8.0+x1*0.05,x1*0.16+fi*3.0));
      float w0=vn(vec2(xm*0.55+ym*1.1,(ym-0.5*xm)*0.16+fi));                                                                                         // short wrinkles across, where the cloth is pulled
      vec2 k1=vec2(lx-p.x,p.y-ly)*d,k2=vec2(lx-r.x,r.y-ly)*d; float l1=length(k1),l2=length(k2),w1=ss(0.0,1.2,(p.y-max(p0.y,r.y))*d)*exp(-l1*0.11),w2=ss(0.0,1.2,(r.y-max(p.y,r0.y))*d)*exp(-l2*0.11),fw=I.z*max(w1,w2)*ss(1.0,4.0,th); vec2 kk=w1>w2?k1:k2; float lk=length(kk),an=atan(kk.x,abs(kk.y+0.5)+0.25)+0.03*lk*kk.x/(abs(kk.x)+1.0); vec3 nh=fw>0.01?vnd(vec2(an*5.0+fi,lk*0.08)):vec3(0.5,0.0,0.0); float h0=nh.x,hs=nh.y*0.35;
      float sy=0.95*(1.0-2.0*v)*sign(e.x-e.y)*ss(0.0,3.0,th)+by*5.0+fs*(2.0+1.2*knot)+(g0-0.5)*0.25*(0.3+knot)+(w0-0.5)*0.9*(0.25+knot),sx=(w0-0.5)*0.8+bx*5.0+hs*3.0*fw+0.35*cos(xm*0.21+fi);
      vec3 P=C+d*R,n=normalize(-fh-rt*sx+up*sy);
      float cr=ss(0.42,0.0,abs(f0-0.5)*(2.6-1.6*knot))*0.45+ss(0.45,0.95,g0)*(0.12+0.5*knot)+fw*ss(0.35,0.9,h0)*0.5;                                      // how much cloth lies double in the creases
      float sp=max(6.5,d*0.22),su=xm/sp+0.05*min(th*0.2,1.0)*sin(v*3.0+fi)+fi*0.37,sm=step(0.45,h12(floor(su)+fi*9.0).x)*ss(max(rad*d,0.025)*1.6,0.0,abs(fract(su)-0.5)*sp),hw=(ly-lo)*d,hem=exp(-hw*hw*22.0);                    // a seam now and then; the hem
      float thin=I.w*(1.0-0.75*clamp(cr,0.0,1.0))*(1.0-0.55*sm);
      // the lamps. What stands between them and the cloth breaks the light into patches: one part burns out, the next stays dark
      vec2 pp=P.xy*vec2(0.10,0.15)+vec2(2.2*bx,1.5*by+0.15*fs)+vec2(fi*3.0,cp*0.05); float s2=uFlashPos*uFlash,m1=ss(0.38,0.68,vn(pp+vec2(3.0*uFlashPos,0.0))),m2=ss(0.38,0.68,vn(pp*1.3+vec2(9.0,4.0)));
      vec2 q1=onCloth(L0+vec3(s2*spr*1.5,0.0,0.0),P,n,A==5?40.0:26.0)*(uBack*1.1+0.35*uWash+uKick*0.06*live+0.01),q2=onCloth(A==3?vec3(4.0*uFlashPos,1.6,0.8):vec3(-s2*7.0,2.2,1.0),P,n,A==5?34.0:A==3?6.5:19.0)*((A==3?1.6:1.1)*uStage+0.35*uWash);
      vec2 q3=(onCloth(vec3(-9.0,roof+5.0,-10.0),P,n,13.0)+onCloth(vec3(11.0,roof+5.0,-17.0),P,n,13.0))*uTop*1.3,q4=onCloth(vec3(-wid-2.0,5.0,-12.0),P,n,24.0)*uLeft*2.0+onCloth(vec3(wid+2.0,5.0,-12.0),P,n,24.0)*uRight*2.0;
      vec2 q5=(onCloth(vec3(10.0*sin(t*0.17),2.0,-12.0+9.0*sin(t*0.11+1.0)),P,n,11.0)+onCloth(vec3(-11.0*sin(t*0.13+0.6),2.0,-20.0+11.0*sin(t*0.09+3.0)),P,n,11.0))*(uBeams*0.8+uWash*0.2)*(1.0-0.6*uCalm);
      vec2 q6=vec2(0.0); for(int j=0;j<nL;j++) q6+=onCloth(LM[j].xyz,P,n,close(j,A)*(LK[j]<9?rch:rch*1.6))*LM[j].w;
      vec2 g1=vec2(lx,ly)-t1.xy,g2=vec2(lx,ly)-t2.xy; float sw=ss(-0.5,0.5,sin(t*0.11));
      float tip=exp(-dot(g1,g1)*110.0-abs(d-t1.z)*0.5)*sw+exp(-dot(g2,g2)*110.0-abs(d-t2.z)*0.5)*(1.0-sw);
      vec3 k=base*((q1.x+q2.x+q3.x+q4.x+q5.x)*(0.60-0.30*cr)*(0.35+0.65*I.w)+thin*(q1.y*(0.05+1.5*m1)+q2.y*(0.05+1.5*m2)+q3.y*(0.10+m2)+q4.y+q5.y*0.5)+q6.x*0.9*(0.60-0.30*cr)+q6.y*1.7*mix(A==3?0.18:0.36,1.0,I.w)*(0.45+0.8*clamp(0.45-0.9*sy+0.5*sx,0.08,1.3))*(1.0-0.80*clamp(cr,0.0,1.0))*(1.0-0.55*sm)*(0.25+0.75*m2)+(q1.y+q2.y)*hem*0.25+tip*0.22*(1.0-uFlash)*(1.0-0.8*cr)*clamp(0.45-0.9*sy+0.5*sx,0.08,1.4)+0.0006);
      float cv=al*sqrt(al); ac+=Tc*al*k; Tc*=1.0-al*(0.98-0.30*thin); aw+=Tw*cv*toW(d*0.40); Tw*=1.0-cv; aw2+=T2w*al*0.60*toW(d); T2w*=1.0-al*0.60;     // hardly any fog between us and the cloth, so it keeps its blacks
      if(Tc<0.04) break;
    }
    c=(c+base*H.x*2.0)*Tc+ac; W=W*Tw+aw; W2=W2*T2w+aw2;
  }

  c+=base*Hw*2.0;
  // ---- the crowd: rows of people on planes at real distances, nearest first, until the pixel is covered
  {
    const float K0=8.0; float d1=0.0,d2=0.0,Tc=1.0,aW=0.0,aC=0.0; vec3 acc=vec3(0.0);
    if(ly<-0.0001){d1=(C.y-2.45)/-ly;d2=(C.y-yb)/-ly;} else if(C.y<2.45){d2=ly>0.0001?(2.45-C.y)/ly:400.0;}
    d1=max(d1,near); d2=min(d2,far);
    if(d2>d1-0.001||(ly<0.0&&d2>near-1.0)){
      float k0=ceil(log(1.0+d1/K0)/G);
      for(int j=0;j<16;j++){
        float n=k0+float(j),d=K0*(exp(n*G)-1.0); if(d>far||Tc<0.02) break;
        float s=lx*d,y=C.y+ly*d; vec3 P=C+fh*d+rt*s; if(y>2.45) {if(ly>0.0) break; continue;}
        float gap=K0*G*(1.0+d/K0),lim=min(min(wid-abs(P.x),-1.7-P.z),P.z+66.0); if(A==1) lim=min(lim,P.z+48.0); if(A==3) lim=min(lim,-2.2-P.z); if(lim<-0.5) continue;
        const float H=0.255; float cw=cwd,x=s/cw+n*17.31+mod(floor(uCutSeed),97.0)*3.0,id0=floor(x),hill=0.10*vn(vec2(s*0.5+n*3.0,n*1.7))-0.05,D=(y-(A==3?(j>13?1.40:0.95):1.12)-hill)/H*0.6,crown=0.0,armh=0.0,pnt=0.0; vec4 Z=vec4(0.0); vec2 U=vec2(0.0,-3.0);
        if(A==2) D=max(D,(-0.21*d-s)/H);                                                        // the crowd ends here: nobody stands beside or behind the DJ
        for(int m=-1;m<=1;m++){
          float id=id0+float(m); vec4 r=h24(vec2(id+3.0,n*7.0+1.0)),r2=h24(vec2(id+61.0,n*5.0+4.0)); if(r2.y*r.w>0.80) continue;
          float am=ss(0.30,0.95,r.z)*(0.10+0.16*r2.x)*clamp(0.25+0.9*uEnergy,0.0,1.0)*live*(1.0-0.4*uSlow)*mix(ss(-0.45,0.45,sin(t*(0.23+0.15*r.w)+r2.z*50.0)+0.6*sin(t*(0.41+0.2*r.y)+r.w*60.0)),1.0,0.2*uDrive)*(1.0+0.35*uDrive);
          float bob=am*(0.5-0.5*cos(6.28318*(uBeatPhase+(A==3?0.08*r.w+0.03*r2.z-0.05:0.35*r.w+0.10*r2.z))))+(A==3?0.0:0.09*uKick*r2.x),sway=0.075*sin(t*(0.35+0.55*r2.x)+r.w*40.0)+0.045*sin(t*(0.21+0.2*r.y)+r2.z*40.0);
          float sz=0.86+0.26*r2.z,off=(r.y*0.6+r2.w*0.4-0.5)*0.80,neck=1.43+hill+0.20*(fract(r.x*7.3)-0.5)+max(-ly,0.0)*gap*0.62*(fract(r.y*5.7)-0.5);
          vec2 u=(vec2(s-(x>0.0?1.0:1.0)*((id+0.5+off-n*17.31-mod(floor(uCutSeed),97.0)*3.0)*cw),y-neck-bob*H))/(H*sz); u.x-=sway*(1.0+0.25*u.y); if(abs(u.x)>2.0||u.y>3.2) continue;
          vec4 rr=r; if(A==2){rr.x=0.10+0.25*r.x;rr.y=0.25*r.y;u.y+=0.09*uKick*r2.x/sz;if((id+0.5+off-n*17.31-mod(floor(uCutSeed),97.0)*3.0)*cw<-0.21*d-0.6) continue;}                                 // from the side people are narrow and lean towards the stage
          if(u.y<1.5){float e=person(u,rr,r2); if(A==2&&u.y>0.1) e=smin(e,cap(u-vec2(0.24*(rr.y-0.5),0.56),vec2(-0.20,-0.02),vec2(-0.36,-0.10),0.09,0.05),0.08); if(e<D){D=e;crown=ss(0.55,1.10,u.y);Z=vec4(r.x,r2.w,r.z,r2.z);U=u;}}
          float sd=r2.x<0.5?-1.0:1.0; vec2 Hn=vec2(0.0); vec3 aa=arm(id,n,(A==3?0.30+0.62*uEnergy:(A==1?0.12+0.9*uCrowdLift:0.05+0.40*uCrowdLift)*(0.35+0.65*live))*(1.0+0.5*uDrive)); 
          if(A==2) aa=arm(id,n,(0.20+0.06*uEnergy)*(0.35+0.65*live)*(1.0+0.5*uDrive));                                                                       // a steady number of arms: uCrowdLift would move most of them within a frame
          if(aa.x>0.002&&u.y>-0.6){ float fr=1.0-aa.y; aa.y*=aa.y; float w=mix(0.66,1.0,rr.x),e=limb(u,sd,w,aa,0.08*sin(t*(0.7+0.8*r.w)+id)-(A==2?0.22:0.0),A==4?0.0:step(d,14.0),Hn); if(e<D) armh=1.0; D=smin(e,D,0.08);
            if(aa.z>0.62){e=limb(u,-sd,w,vec3(aa.x*aa.x*(0.70+0.3*r2.z),fr*fr,fract(aa.z*7.0)),0.08*sin(t*(0.6+0.8*r.x)+id+2.0)-(A==2?0.22:0.0),A==4?0.0:step(d,14.0),Hn); if(e<D) armh=1.0; D=smin(e,D,0.08);}}
          if(fract(r.z*91.7)<0.010&&d>9.0){vec2 e=u-vec2(0.5*sd,0.9+0.05*sin(t*0.9+id)); pnt=max(pnt,ss(0.30+d*0.004,0.08,length(e))*(0.35+0.65*sin(t*0.21+r.w*60.0)*sin(t*0.21+r.w*60.0)));}   // somebody films
        }
        float px=d/(uRes.y*fo*H),bl=max(px*1.2,0.05),cov=ss(bl,-bl,D)*ss(-0.4,0.1,lim); if(cov<0.003&&pnt<=0.0) continue;
        // black shapes; a little lamplight on hair and shoulders, more from above than from anywhere else
        vec3 g=P-L0; float ir=ctr*70.0/(60.0+dot(g,g)*0.45),rim=ss(-0.17,0.02,D)*(0.20+0.80*crown+0.15*armh),hair=0.4+0.6*vn(U*vec2(5.0,2.4)+Z.xy*30.0);
        float gr=ss(-1.5,1.0,U.y+0.4*(Z.x-0.5)*U.x),top=(gr*gr*(0.35+0.65*hair)*(0.55+0.45*ss(0.0,-0.25,D))+0.22*armh)*(0.30+0.85*Z.x*Z.x),pool=0.0;
        vec2 m1=vec2(9.0*sin(t*0.13),-17.0+12.0*sin(t*0.10+1.0)),m2=vec2(-11.0*sin(t*0.11+0.6),-27.0+13.0*sin(t*0.08+3.0));
        pool=(exp(-dot(P.xz-m1,P.xz-m1)/60.0)+exp(-dot(P.xz-m2,P.xz-m2)/80.0))*(uBeams*0.55+ctr*0.30+uTop*0.50)+uTop*0.22+(uLeft*ss(6.0,-wid,P.x)+uRight*ss(-6.0,wid,P.x))*0.5;
        for(int i=0;i<nL;i++){vec2 l=P.xz-LM[i].xz; pool+=LM[i].w*(A==1?0.65:A==3?0.9:1.8)*exp(-dot(l,l)/(A==1?55.0:30.0));}
        vec3 b=vec3(0.0010)+base*(ir*rim*(0.015+0.16*Z.z*Z.z)+(A==1?1.5:A==3?0.75:0.30*ss(4.0,14.0,d)+0.05)*pool*top*(0.07+0.14*Z.w))*(1.0-0.5*uFlash*uFlash);
        if(A==2) b+=base*ir*rim*0.32*(1.0-0.75*armh)*ss(3.0,9.0,d)*ss(0.45,-0.35,U.x)*(1.0-0.7*uFlash);                                                                    // the stage lights the side they turn to it
        acc+=Tc*cov*b+Tc*pnt*vec3(1.0,0.97,0.92)*0.30*(1.0-0.6*uFlash); aW+=Tc*cov*toW(d); aC+=Tc*cov*0.55*ss(7.5,2.5,d); Tc*=1.0-cov; hid=1.0-Tc;
      }
      c=c*Tc+acc; W=W*Tc+aW; W2=W2*Tc+aW; coc=coc*Tc+aC;
    }
  }

  // ---- what stands close to the camera
  #define PUT(DD,FC,FD,SO) {float cov=clamp(0.5-0.5*(DD),0.0,1.0); c=mix(c,FC,cov); W=mix(W,toW(FD),cov); W2=mix(W2,toW(FD),cov); coc=mix(coc,SO,cov);}
  float D=9.0; vec3 fc=vec3(0.0010);
  if(A==1){ // the rail of the balcony
    float fd=1.5; vec2 u=vec2(lx*fd,ly*fd+0.97); D=u.y-0.026;
    fc+=base*(ctr*0.035+uTop*0.06)*ss(-0.012,0.026,u.y); PUT(D/0.004,fc,fd,0.45)
  } else if(A==3){
    // the DJ and the desk are read by their outlines: light of the stage lamps on the edges that face up, and between the flashes a little smoke glowing behind them. In a flash the exposure is many times higher, so the rim is held low; on its way out the film curve crushes the blacks, so there it gets a little more
    float dim=max(1.0-1.25*uFlash,0.0),rl=mix((0.034+ctr*0.085+uTop*0.050+(nL>0?LM[0].w*0.035:0.0))*(1.0+uDrop),0.150,uFlash)+0.12*uFlash*(1.0-uFlash); const float HD=0.262;
    {vec2 g=vec2(lx*2.95,C.y+ly*2.95-2.98)/HD+vec2(0.0,0.5); c+=base*(0.0045+ctr*0.016+uTop*0.008)*dim*dim*(1.0+uDrop)*(0.45+0.55*cn)*exp(-g.x*g.x/8.0-g.y*g.y/1.5);}
    float dk=(C.y-1.40)/max(-ly,0.0001); vec3 P=C+dk*R; if(ly<0.0) PUT(-P.z/0.03,fc+base*ctr*0.008*vn(P.xz*3.0),dk,0.0)      // the floor of the stage
    float d=3.8; vec2 u=vec2(lx*d,C.y+ly*d-1.40); float e=box(u-vec2(0.0,0.50),vec2(1.70,0.50)); e=min(e,box(vec2(abs(u.x)-0.62,u.y-1.03),vec2(0.20,0.045))); e=min(e,box(vec2(abs(u.x)-1.12,u.y-1.03),vec2(0.20,0.045))); e=min(e,box(u-vec2(0.0,1.05),vec2(0.24,0.055)));    // desk, players, mixer
    e=min(e,cap(vec2(u.x-1.52,u.y),vec2(0.0,0.9),vec2(-0.03,1.30),0.012,0.012)); e=min(e,cap(vec2(u.x-1.52,u.y),vec2(-0.03,1.30),vec2(-0.20,1.38),0.012,0.012)); e=min(e,cap(vec2(u.x-1.52,u.y),vec2(-0.19,1.38),vec2(-0.27,1.33),0.030,0.055));    // a small lamp on a neck
    e=min(e,max(box(vec2(abs(u.x)-2.45-0.10*(u.y-0.6),u.y-0.66),vec2(0.30,0.66)),(abs(u.x)-2.45)*0.35+u.y-1.27));                    // a monitor on either side, its top cut at an angle
    PUT(e/0.005,fc+base*rl*0.70*ss(-0.016,-0.003,e)*step(0.7*fwidth(e),dFdy(e)),d,0.10)
    {vec2 g=vec2(lx*3.7,C.y+ly*3.7-1.40-1.085); for(int i=0;i<5;i++){ vec2 r=h12(float(i)+5.0); vec2 o=g-vec2((float(i)-2.0)*0.46+0.2*(r.x-0.5),0.0); c+=vec3(1.0,0.97,0.92)*0.10*(1.0-0.6*uFlash)*(0.6+0.4*sin(t*(0.6+r.y)+r.x*40.0))*ss(0.022,0.008,length(o)); }}   // lights on the players
    d=2.95; u=vec2(lx*d,C.y+ly*d-2.98)/HD;
    if(abs(u.x)<3.6&&u.y<3.8){ vec2 mid; e=dj(u,mid);
      vec2 g=vec2(dFdx(e),dFdy(e)); float up=g.y/max(length(g),0.000001),rm=ss(-0.13,0.0,e)*clamp(0.40+0.65*up,0.10,1.0)*(0.75+0.5*vn((u-mid)*2.2+3.0))*mix(0.35,1.0,ss(-2.2,-0.6,u.y));   // the rim: most on head, shoulders and the tops of the arms
      float sg=ss(0.5,1.4,abs(u.x-mid.x))*ss(0.3,-0.8,u.y)*(0.006+0.022*ss(-0.20,0.0,e)*clamp(0.5-up,0.0,1.0))*dim*dim;                       // the screens on the desk, on hands and forearms from below
      PUT(e/0.016,fc+base*(rm*rl+sg),d,0.07) }
  } else if(A==5){ // three people who have walked away from the crowd
    float pxl=1.0/(uRes.y*fo);
    // the floor: smooth concrete, the light of the stage drawn out towards us in it
    if(ly<0.0){ float dk=C.y/-ly; vec3 P=C+dk*R; float g=vn(vec2(P.x*2.1+0.3*P.z,P.z*0.55))*0.45+vn(vec2(P.x*5.3-P.z*0.7,P.z*1.3+P.x))*0.33+vn(vec2(P.x*13.0+P.z,P.z*3.1-P.x*2.0))*0.22,k=ss(36.0,33.0,dk);
      vec3 f=base*(ctr*(exp(-lx*lx*(26.0+18.0*g))*(0.10+0.07*g)+0.05*exp(-lx*lx*4.0)*g)*exp(ly*3.4))*ss(34.0,V==5?24.0:7.0,dk); c=mix(c,f,k); W=mix(W,toW(dk),k); W2=mix(W2,toW(dk),k); }
    if(V==5) for(int i=0;i<3;i++){
      vec4 p=i==0?vec4(-1.16,6.4,1.02,0.20):i==1?vec4(-0.60,6.2,0.93,-0.30):vec4(1.10,7.2,0.98,-0.55); vec4 r=i==0?vec4(0.2,0.0,0.4,0.3):i==1?vec4(0.8,0.2,0.5,0.6):vec4(0.3,0.0,0.7,0.2),r2=i==0?vec4(0.75,0.12,0.9,0.4):i==1?vec4(0.20,0.55,0.4,0.3):vec4(0.5,0.45,0.3,0.5);
      float d=p.y,h=p.z,sw=0.05*sin(t*(0.43+0.09*float(i))+float(i)*2.0)+0.03*sin(t*0.9+float(i)); vec2 u=vec2(lx*d-p.x,C.y+ly*d)/h; if(abs(u.x)>0.95||u.y>2.3||u.y<-1.5) continue;
      float below=step(u.y,0.0); u.y=abs(u.y);                                    // and their own reflection
      vec2 v=(u-vec2(0.0,1.44+0.004*sin(t*1.1+float(i))))/0.250; v.x-=sw*(v.y+5.0)*0.12; float e=9.0; gHang=i==0?2.0:1.0;
      if(u.y>0.55){ e=body(v,p.w,vec2(0.0),r,r2,0.0,0.25*(0.5-0.5*cos(6.28318*uBeatPhase))*live,0.0,sw,0.5); e=min(max(e,-2.35-v.y),gArm)*0.250; }
      float sh=i==1?-1.0:1.0,lean=0.022*sh; vec2 b=vec2(u.x-sw*0.03*u.y-lean*ss(0.0,0.9,u.y),u.y); float lg=9.0;                                    // the weight rests on one leg, the other knee is loose
      for(int m=0;m<2;m++){ float sd=m==0?-1.0:1.0,lo=sd*sh<0.0?1.0:0.0; vec2 F=vec2(sd*(0.075+0.055*lo),0.055),Kn=vec2(sd*(0.072+0.050*lo),0.48),Hp=vec2(sd*0.075,0.86); float g=smin(cap(b,F,Kn,0.047,0.061),cap(b,Kn,Hp,0.063,0.092),0.05); g=smin(g,cap(b,vec2(F.x,0.032),vec2(F.x+sd*(0.03+0.05*lo),0.026),0.040,0.030),0.03); lg=min(lg,g); }
      lg=smin(lg,cap(b,vec2(-0.045,0.93),vec2(0.045,0.93),0.115,0.115),0.06); e=smin(e,lg,0.04);
      if(below>0.5) {float cov=ss(0.02+0.05*u.y,-0.01-0.03*u.y,e)*0.75*exp(-u.y*1.1); c*=1.0-cov;}
      else PUT(e*h/(pxl*d*1.3),fc+base*ctr*0.05*ss(-0.020,0.0,e)*ss(0.6,1.6,u.y),d,0.03)
    }
  } else if(A==6){ // a loudspeaker tower on the floor, seven metres away: scaffolding front and back, the cabinets hung inside it
    for(int k=1;k>=0;k--){
      float d=k==0?6.6:8.6; vec2 u=vec2(lx*d+4.35,C.y+ly*d); float e=abs(abs(u.x)-1.45)-0.045; // two uprights
      if(abs(u.x)<1.5){ e=min(e,abs(fract(u.y/2.1+0.10)-0.5)*2.1-0.035); float w=fract(u.y/2.1+0.60)*2.1-1.05,dg=mod(floor(u.y/2.1+0.60),2.0)<0.5?1.0:-1.0; e=min(e,abs(w-dg*u.x*0.70)*0.82-0.028); }
      PUT(max(e,u.y-11.6)/0.006,fc+base*ctr*0.05*ss(-0.03,0.0,e)*ss(0.5,2.5,u.y),d,0.14)
      if(k==1){ d=7.4; u=vec2(lx*d+4.35,C.y+ly*d); float seam=abs(fract(u.y/0.86)-0.5)*0.86,cb=max(max(abs(u.x)-1.12+0.02*ss(0.405,0.425,seam),1.2-u.y),u.y-10.3);
        PUT(cb/0.006,fc+base*(ctr+0.7*uTop+(nL>0?LM[0].w*0.45:0.0))*(0.030*ss(0.395,0.43,seam)+0.040*ss(0.80,1.12,u.x)*ss(0.43,0.38,seam)*(0.4+0.6*vn(vec2(u.y*0.6,1.0)))),d,0.16) }
    }
  }

  // ---- the air: everything that glows between us and what we see
  float Zd=toD(W),T=Zd*L,T2=toD(W2)*L,rho=(0.30+0.55*uHaze)*(0.55+0.75*F),mx=ss(5.0,30.0,Zd),cs=mix(mix(cn,cl,mx),A==3?0.36:0.55,0.65*hid),air=0.0,bm=0.0;
  float big=A==5?2.0:A==1?1.25:1.0;
  for(int i=0;i<2;i++){ float sd=i==0?-1.0:1.0,fp=1.0+0.35*sd*uFlashPos*uFlash; air+=ctr*0.52*fp*glowOf(L0+vec3(sd*spr,-0.7,0.0),0.8,T); air+=(i==0?uLeft:uRight)*1.1*glowOf(vec3(sd*(wid+2.0),6.5,A==3?-24.0:-12.0),2.5,T); }
  air+=ctr*0.55*glowOf(L0+vec3(0.0,0.8,0.0),2.6,T)+uTop*0.30*glowOf(vec3(0.0,roof+1.5,-14.0),5.0,T);
  for(int i=0;i<nL;i++){ bool w=LK[i]>8; air+=LM[i].w*(w?(A==1?0.36:0.62)*(0.35+0.85*cn):0.55)/big*lampAir(LM[i].xyz,w?normalize((LK[i]<12==(A!=3)?rt:-rt)-vec3(0.0,0.35,0.0)):vec3(0.0,-1.0,0.0),rch*close(i,A)*(w?0.75:0.5),T2); }      // haze round each single lamp
  if(A==2) air+=(0.10+0.55*ctr)*(1.0-0.75*uCalm)*(1.0-0.8*uFlash)*glowOf(vec3(-0.5,2.3,5.0),1.6,T);        // a soft light right behind the DJ
  // beams in mirrored pairs from behind the stage: wide and smoky in a quiet song, thin and hard on a flash
  float kw=mix(0.085,0.022,hard),pw=(uStage*0.75+uBack*0.70+uBeams*0.34+uWash*0.45+uKick*0.05*live+0.012)*mix(0.62,0.55,hard);
  for(int i=0;i<10;i++){
    float m=float(i/2),sd=i%2==0?-1.0:1.0; vec4 z=h24(vec2(m*3.0+floor(uStreakSeed)*step(0.5,hard),7.0));
    float az=sd*(0.12+0.21*m+0.10*(z.x-0.5)+0.07*sin(t*(0.10+0.05*z.y)+z.z*6.3)),el=0.10+0.42*fract(m*0.618+0.2)+0.05*sin(t*(0.12+0.05*z.x)+z.w*6.3); vec3 O=vec3(sd*(1.2+1.75*m),1.8,5.5);
    if(A==3){O=vec3(sd*(2.0+3.2*m),4.6,-51.0);el=0.13+0.22*fract(m*0.618+0.2)+0.03*sin(t*0.12+z.w*6.3);az=sd*(0.05+0.16*m*(m>2.5?-0.6:1.0)+0.05*sin(t*0.11+z.z*6.3));}
    else if(m>2.5) az=-az*0.72;                                          // the outer lamps cross over the middle
    vec3 B=vec3(sin(az)*cos(el),sin(el),-ls*cos(az)*cos(el)); float br=0.55+0.45*sin(t*(0.17+0.07*z.y)+z.x*6.3); bm+=pw*mix(br*br,1.0,hard)*beam(O,B,0.10,kw,T,m+0.5*sd,1.2);
  }
  // and from the roof, straight down through the cloth
  float rp=uTop*0.85+uBeams*0.16+uStreak*0.2; if(rp>0.01) for(int i=0;i<4;i++){ float sd=i%2==0?-1.0:1.0,m=float(i/2),a=sd*(0.10+0.12*sin(t*0.13+m*2.0)); vec3 O=vec3(sd*(5.0+7.5*m)*(A==5?1.6:1.0),roof+5.0,-9.0-7.0*m),B=normalize(vec3(-a,-1.0,0.12*sin(t*0.1+m))); if(A==3) O.z-=14.0; bm+=rp*0.75*beam(O,B,0.35,mix(0.125,0.070,hard),T2,20.0+m+0.5*sd,13.0); }
  float lit=air*rho*1.15*big*(0.22+0.95*cs)+bm*rho*(0.40+0.75*cs)*big;
  if(A==6||A==3) lit*=mix(A==6?0.09:0.22,1.0,ss(A==6?8.6:5.0,15.0,Zd));
  if(A==2) lit=(lit+hid*(ctr*0.065+uTop*0.03)*(0.35+0.9*cs)*ss(5.0,18.0,Zd))*(1.0-0.88*djc)/(1.0+1.3*uFlash*uFlash);      // haze between the rows; a flash stays behind the people and does not wash them out
  if(A==1&&ly<0.0){ // two wide lamps wander over the crowd, seen in the haze just above the heads
    vec2 g=(C+R*((C.y-1.8)/-ly)).xz,m1=vec2(9.0*sin(t*0.13),-17.0+12.0*sin(t*0.10+1.0)),m2=vec2(-11.0*sin(t*0.11+0.6),-27.0+13.0*sin(t*0.08+3.0));
    lit+=hid*ss(3.0,8.0,Zd)*(1.0-0.88*uFlash)*(exp(-dot(g-m1,g-m1)/75.0)+exp(-dot(g-m2,g-m2)/95.0))*(uBeams*0.10+ctr*0.10+uTop*0.07)*(0.45+0.9*mix(cn,cl,0.5));
    for(int i=0;i<nL;i++){vec2 l=g-LM[i].xz; lit+=hid*LM[i].w*0.075*exp(-dot(l,l)/60.0)*(0.25+1.1*mix(cn,cl,0.5));} }
  if(A==3) lit+=hid*(ctr*0.20+uTop*0.06)*(0.35+0.9*cs)*ss(6.0,22.0,Zd)*exp(-lx*lx*2.4)*(1.0-0.6*uFlash);       // the haze over the heads, so the DJ stands out in front of it
  lit*=1.0+(A==3?0.8:A==1||A==5?2.2:0.6)*uFlash*uFlash;
  c=c*exp(-Zd*0.010*(0.4+F))+base*lit;
  if(A==3){ // small lamps along the balcony at the far end, a little out of focus
    float d=52.0; vec2 u=vec2(lx*d,C.y+ly*d-6.6-0.0008*lx*lx*d*d); float id=floor(u.x/2.6),ai=abs(id+0.5); vec2 r=h12(ai+31.0); vec2 e=u-vec2((id+0.5+sign(id+0.5)*(r.x-0.5)*0.4)*2.6,0.5*(r.y-0.5)); float on=ss(toW(36.0),toW(50.0),W);
    c+=vec3(1.0,0.97,0.92)*on*ss(0.24,0.12,length(e))*(0.05+0.09*r.y)*(0.85+0.15*sin(t*0.7+id));
  }
  if(V!=A){c=c*front.a+front.rgb;coc=(1.0-front.a)*0.03;}
  oCol=vec4(max(c,0.0),clamp(coc,0.0,1.0));
}
