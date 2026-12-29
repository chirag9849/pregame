// stage.frag: the long shot across the crowd. Low in the middle two lights burn behind the last rows; heads and shoulders in front of them, fog does the rest.
in vec2 vUv; out vec4 oCol;
uniform vec2 uRes;
uniform float uTime,uFlash,uFlashPos,uBeams,uBass,uMid,uHigh,uKick,uEnergy,uBuild,uDrop,uHue,uColorAmt,uShakeX,uShakeY,uRoll,uZoom,
  uClothPhase,uClothAmp,uCrowd,uCrowdLift,uBeatPhase,uSlow,uHaze,uCalm,
  uRoof0,uRoof1,uRoof2,uRoof3,uRoof4,uRoof5,uRoof6,uRoof7,uRoof8,uWall0,uWall1,uWall2,uWall3,uWall4,uWall5,   // single lamps above the cloth and on the side walls
  uStage,uTop,uLeft,uRight,uBack,uStreak,uStreakSeed,uWash,uRed,uBlue,uSharp,uBalloon,uBalloonSeed,uFog,uCutSeed;   // uFog: 0 thin haze .. 1 thick smoke after some twelve minutes; the separate lamps; uFlash is the brightest of them

vec2 h12(float p){vec3 a=fract(vec3(p)*vec3(0.1031,0.1030,0.0973));a+=dot(a,a.yzx+33.33);return fract((a.xx+a.yz)*a.zy);}
float h21(vec2 p){vec3 a=fract(p.xyx*0.1031);a+=dot(a,a.yzx+33.33);return fract((a.x+a.y)*a.z);}
vec4 h24(vec2 p){vec4 a=fract(p.xyxy*vec4(0.1031,0.1030,0.0973,0.1099));a+=dot(a,a.wzxy+33.33);return fract((a.xxyz+a.yzzw)*a.zywx);}
float vn(vec2 p){vec2 i=floor(p),f=p-i;f=f*f*(3.0-2.0*f);
  return mix(mix(h21(i),h21(i+vec2(1.0,0.0)),f.x),mix(h21(i+vec2(0.0,1.0)),h21(i+vec2(1.0,1.0)),f.x),f.y);}
float ss(float a,float b,float x){x=clamp((x-a)/(b-a),0.0,1.0);return x*x*(3.0-2.0*x);} // edges may run either way
float smin(float a,float b,float k){float h=max(k-abs(a-b),0.0)/k;return min(a,b)-h*h*k*0.25;}
// tapered capsule
float cap(vec2 p,vec2 a,vec2 b,float ra,float rb){vec2 u=p-a,v=b-a;float h=clamp(dot(u,v)/dot(v,v),0.0,1.0);return length(u-v*h)-mix(ra,rb,h);}

// Balloons, a rare guest: one or two cross the room, knocked up by the crowd, rising fast and floating down slowly. Dark against the fog, lit on whichever side a lamp fires.
vec3 balloons(vec3 c,vec2 g,vec3 col,float back,vec2 size,vec2 hands){   // size and height of the hands that knock it up, for a far and a near one
  if(uBalloon<=0.0) return c;
  for(int i=0;i<2;i++){
    float fi=float(i); vec4 z=h24(vec2(uBalloonSeed+fi*7.0,fi*3.0+9.0)); if(i==1&&z.y>0.4) break;                 // usually just one
    float n=3.0+2.0*z.x,ph=uBalloon*n+fi*0.45,k=floor(ph),f=ph-k; vec4 a=h24(vec2(k+uBalloonSeed,fi+20.0));
    float dep=fract(z.w*7.3+z.x*3.1),R=mix(size.x,size.y,dep)*(0.88+0.24*z.z),e=pow(max(f,0.0),0.62),dir=fract(uBalloonSeed*0.37)<0.5?-1.0:1.0;
    vec2 o=vec2(dir*mix(-1.05-fi*0.22,1.05+(1.0-fi)*0.1,uBalloon)+0.012*sin(uTime*1.7+fi),mix(hands.x,hands.y,dep)+R*17.0*(0.45+0.6*a.z)*4.0*e*(1.0-e));
    vec2 u=(g-o)/R; float d=length(u*vec2(1.0,0.96)); if(d>1.6) continue;
    float w=0.8*sin(uTime*0.6+fi*2.0)+(a.w-0.5)*2.0*f,s=sin(w),q=cos(w); vec2 v=mat2(q,s,-s,q)*u; float soft=mix(0.10,0.045,uSharp)*0.03/R*1.2;
    float kn=max(abs(v.x)-0.10*(v.y+1.18)*4.0*0.5-0.02,abs(v.y+1.05)-0.09),cov=max(ss(1.0+soft,1.0-soft,d),ss(0.05,-0.03,kn)); if(cov<0.003) continue;
    float nz=sqrt(max(1.0-d*d,0.0)); vec3 skin=z.w<0.45?vec3(1.0,0.98,0.95):z.w<0.72?vec3(0.62,0.52,0.50):vec3(0.62,0.70,0.78);
    float lit=uLeft*pow(max(-u.x*0.85+nz*0.25,0.0),1.5)+uRight*pow(max(u.x*0.85+nz*0.25,0.0),1.5)+uTop*0.8*pow(max(u.y*0.9+nz*0.2,0.0),1.4)+uStage*0.25*nz;
    float rim=pow(max(1.0-nz,0.0),3.0)*ss(1.05,0.9,d),spec=exp(-dot(u-vec2(-0.34,0.40),u-vec2(-0.34,0.40))*40.0);
    vec3 b3=c*0.10+col*skin*(lit*0.34+back*(0.035+0.30*rim*(0.5+0.5*max(-u.y,0.0)))+spec*(0.02+0.20*(uTop+uLeft+uStage*0.4)))+vec3(0.0008);
    c=mix(c,b3,cov*0.98);
  }
  return c;
}
const float STG=0.292;   // the stage edge, where the light burns
float box(vec2 p,vec2 h){p=abs(p)-h;return max(p.x,p.y);}
float ell(vec2 p,vec2 r){float k=length(p/r);return k<0.001?-min(r.x,r.y):k*(k-1.0)/max(length(p/(r*r)),0.0001);}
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
  vec2 b=vec2(u.x/(1.0+0.30*max(-0.35-u.y,0.0)),max(u.y,-0.54)); float d=smin(cap(b,vec2(-0.56*w,-0.54+0.14*s),vec2(0.56*w,-0.54-0.14*s),0.35,0.35),cap(b,vec2(0.0,-0.30),vec2(0.14*s,0.34),0.38*w,0.225),0.50);   // the back goes straight down into the row in front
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
const float ROW[11]=float[11](0.0165,0.0200,0.0250,0.0320,0.033,0.039,0.046,0.054,0.064,0.075,0.088);   // head length in each row, far to near: the first four make the horizon, the rest the deep crowd in front of it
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
  float asp=uRes.x/max(uRes.y,1.0),t=uTime,cr=cos(uRoll),sr=sin(uRoll),live=1.0-uCalm,F=clamp(uFog,0.0,1.0);
  vec2 q=(vUv-0.5)*vec2(asp,1.0); q=mat2(cr,sr,-sr,cr)*q/max(uZoom,0.5); q.y+=0.5;
  vec2 sh=vec2(uShakeX,uShakeY),p=q+sh*0.8;
  // plain white light; only uRed and uBlue put colour in the fog, and close to a lamp it stays pale
  vec3 base=mix(mix(vec3(0.74,0.735,0.725),vec3(0.79,0.335,0.295),clamp(uRed,0.0,1.0)),vec3(0.36,0.475,0.74),clamp(uBlue,0.0,1.0)),pale=mix(vec3(1.0,0.985,0.96),base,0.18);

  // ---- fog: slow and rising; coarse shapes push the fine ones around. As it thickens the shapes get bigger, darker in the folds and brighter on the crests
  vec2 fp=vec2(p.x,p.y-t*0.020);
  float f0=vn(fp*vec2(1.8,1.8)+vec2(t*0.03,0.0)); vec2 wp=fp+vec2(f0-0.5,0.4-f0)*(0.20+0.16*F);
  float f1=vn(wp*vec2(4.6,3.7)+vec2(-t*0.05,-t*0.03)+5.3); wp+=vec2(f1-0.5,f0-0.5)*(0.10+0.06*F);
  float f2=vn(wp*vec2(11.0,9.0)+vec2(t*0.09,-t*0.08)+2.7),f3=vn(wp*vec2(25.0,21.0)+vec2(-t*0.13,-t*0.16));
  float fog=f0*0.44+f1*0.34+f2*0.15+f3*0.07,tear=(f2-0.5)*0.20+(f3-0.5)*0.12;
  // never an even veil: dense clumps with torn edges next to almost empty air, on two depths that drift past each other
  float g0=vn(vec2(p.x*2.7-t*0.040+9.0,p.y*2.3-t*0.045)+(f1-0.5)*0.9),sm=flowSmoke(p*vec2(1.15,1.35)+4.0,t),far=ss(0.37,0.60,sm),nea=ss(0.46,0.78,g0*0.70+f1*0.30+tear*1.4);
  float cl=0.10+0.16*F+(0.95+0.15*F)*far*(0.45+1.1*far)+(0.45+0.45*F)*nea*(0.6+0.8*f3);

  // ---- god rays from below: five fans start low behind the people, narrow and burning at the base, wide and smoky at the top, with dark air between them.
  // Mirrored left and right in place, lean, width and strength, so the light stands exactly between the speaker towers; only the smoke in them is uneven
  float ctr=uBack+0.75*uStage+uWash*1.12+uKick*0.14*live+0.02,hot=0.0,air=0.0,irr=0.0,gods=0.0,pin=0.0;   // pin: the bare lamps at the feet of the fans, tiny and burning when the room is quiet
  for(int i=0;i<5;i++){
    float fi=float(i),sd=sign(fi-2.0),m=abs(fi-2.0); vec4 z=m>1.5?vec4(0.118*sd,0.72,0.101,0.81):m>0.5?vec4(0.061*sd,0.325,0.089,1.03):vec4(0.0,0.0,0.052,0.72);
    float a=sd*(z.y+0.045*sin(t*(0.13+0.03*m)+m*2.3)+0.02*sin(t*0.31+m*4.0)),w=ctr*(0.82+0.18*sin(t*(0.21+0.05*m)+m*1.7))+(i<2?uLeft:i>2?uRight:0.0)*0.7; w*=towards(0.62*sin(t*(0.11+0.04*m)+m*2.6+1.0));   // mirrored pairs lean together
    vec2 v=vec2(sin(a),cos(a)),d=p-vec2(z.x,STG-0.020); {float x=p.x-z.x-0.054*tan(a),r2=x*x+(p.y-STG-0.034)*(p.y-STG-0.034); pin+=(m>0.5&&m<1.5?0.35:1.0)*(exp(-r2*110000.0)*14.0+0.000016/(r2+0.000022));}
    float al=dot(d,v),pe=dot(d,vec2(v.y,-v.x))/(0.012+max(al,0.0)*z.z*(1.0+0.35*F))+(f1-0.5)*0.55*ss(0.05,0.6,al);
    float thin=0.55+0.75*vn(vec2(pe*2.6+fi*9.0,t*0.12+fi)); gods+=w*z.w*exp(-pe*pe*1.9)*thin*ss(-0.02,0.03,al)*(0.120/(0.045+max(al,0.0))+0.42)*exp(-max(al,0.0)*mix(1.35,0.70,F));
  }
  for(int i=0;i<2;i++){float sd=i==0?-1.0:1.0,w=ctr+(i==0?uLeft:uRight)*1.1+uTop*0.12; vec2 d=p-vec2(sd*0.150,STG-0.015); float r=length(d); air+=w*mix(0.08,0.20,F)*exp(-r*mix(3.4,2.4,F)); irr+=w/(0.12+r*r*4.0);}   // what the smoke scatters around them
  gods*=(0.75+0.55*F)*(0.75+0.45*uEnergy);
  {vec2 d=(p-vec2(0.0,STG+0.004))*vec2(0.50,1.0); hot=ctr*(3.4*exp(-dot(d,d)*(120.0-25.0*F))+0.40*exp(-dot(d,d)*26.0)); hot*=1.0-0.55*uFlash*uFlash; air+=hot*0.30;}
  air*=mix(0.42,1.0,ss(1.02,0.15,abs(p.x)*(1.15-0.25*F)+0.25*(f1-0.5)));                    // the sides of the room stay dark
  // light from the roof and the sides
  float extra=0.0,lamps=uWash*0.9+uBeams*0.22+uBack*0.55+uStage*0.45+uTop*0.8+0.45*(uLeft+uRight);
  for(int i=0;i<4;i++){float sd=i<2?-1.0:1.0,k=(i==0||i==3)?1.0:0.0; vec2 o=vec2(sd*(0.22+0.42*k),1.12); float a=-sd*(0.10+0.16*k)+0.22*sd*sin(t*0.17+k*2.1); vec2 v=vec2(sin(a),-cos(a)),d=p-o;   // mirrored pairs
    float al=dot(d,v),pe=dot(d,vec2(-v.y,v.x))/(0.025+al*(0.09+0.05*F)); extra+=(uTop*0.75+uBeams*(0.03+0.16*F)*(0.6+0.4*sin(t*0.5+k*2.0)))*exp(-pe*pe*2.0)*step(0.0,al)/(0.55+al)*(0.6+0.5*F);}
  {vec2 d=p-vec2(-1.0,0.55); extra+=uLeft*0.20/(0.10+dot(d,d)); d=p-vec2(1.0,0.55); extra+=uRight*0.20/(0.10+dot(d,d));}
  // single lamps, each lighting its own patch: a hot point, a little haze, a short soft shaft. rT, wL, wR: what the rows of people under each get from above, left and right (x far, y half way, z near)
  float on[15]=float[15](uRoof0,uRoof1,uRoof2,uRoof3,uRoof4,uRoof5,uRoof6,uRoof7,uRoof8,uWall0,uWall1,uWall2,uWall3,uWall4,uWall5),lmp=0.0,bulb=0.0; vec3 rT=vec3(0.0),wL=rT,wR=rT;
  for(int i=0;i<15;i++){
    if(on[i]<0.004) continue;
    int k=i%3; bool roof=i<9; if(roof) k=i/3; float fk=float(k),j=roof?float(i%3)-1.0:i<12?-1.0:1.0,s=0.40+0.25*fk;
    vec2 o=roof?vec2(j*(0.23+0.225*fk)+(k==1?-0.07:0.05),0.64+0.135*fk):vec2(j*(0.57+0.13*fk),0.41+0.070*fk),v=normalize(roof?vec2(-0.14*j,-1.0):vec2(-j,-0.20)),e=p-o;
    float a=dot(e,v),pe=dot(e,vec2(-v.y,v.x))/(0.012*s+max(a,0.0)*0.32)+(f1-0.5)*0.35*ss(0.05,0.30,a),r2=dot(e,e),x=e.x/(0.12+0.18*s);
    lmp+=on[i]*(1.9*pow(1.0+r2/(0.0050*s*s),-1.5)+1.9*exp(-pe*pe*1.3-max(a,0.0)*(roof?6.0:5.4)/s)*ss(-0.01,0.04,a));
    if(!roof) e.y=abs(e.y)-0.010*s;                                            // two bulbs on the wall
    bulb+=on[i]*exp(-dot(e,e)/(0.000050*s*s));
    float g=on[i]*exp(-x*x); if(roof) rT[k]+=g; else if(j<0.0) wL[k]+=g; else wR[k]+=g;
  }
  lmp*=0.50+0.28*cl;                                                           // smoke breaks it up, but a lamp in a dark hole still shows
  // ---- slow curtains of light hanging in the smoke, like an aurora: folded sheets, bright along the lower hem, drawn out upwards in fine rays
  float aur=0.0;
  if(F>0.02&&p.y>0.30) for(int i=0;i<3;i++){
    float fi=float(i),x=p.x+(0.10+0.05*fi)*sin(p.y*(2.1+0.7*fi)+t*(0.11+0.04*fi)+fi*2.4)+0.16*(f0-0.5);
    float hem=0.50+0.09*fi+0.10*sin(x*(3.1+fi)+t*0.13+fi*4.0)+0.05*sin(x*7.0-t*0.09+fi),h=p.y-hem;
    float fold=vn(vec2(x*(3.2+1.1*fi)+fi*17.0+t*0.035,t*0.045+fi*5.0)); fold=ss(0.30,0.95,fold);
    float ray=0.45+0.75*vn(vec2(x*(17.0+7.0*fi)+t*0.10,p.y*0.8+t*0.06+fi*9.0))+0.25*vn(vec2(x*46.0-t*0.16,p.y*1.2+fi));
    aur+=fold*ray*ss(-0.05,0.03,h)*exp(-max(h,0.0)*(3.4-0.7*fi))*(1.0-0.22*fi);
  }
  aur*=ss(0.02,0.55,F)*lamps*ss(1.05,0.35,abs(p.x));
  // ---- now and then a smoke machine at the stage edge lets go: a bright plume shoots up, curls over and thins out within 6 to 10 seconds
  float plume=0.0; {float T=23.0,k=floor(t/T); vec4 z=h24(vec2(k+11.0,5.0)); float life=6.0+4.0*z.x,e=(t-k*T-z.y*(T-10.5))/life;
    if(e>0.0&&e<1.0&&z.w>0.25){float H=0.52*(1.0-exp(-2.6*e))*(0.75+0.4*z.x),h=(p.y-STG+0.02)/max(H,0.01),x0=(z.z<0.5?-1.0:1.0)*(0.10+0.22*fract(z.z*9.0));
      float w=0.010+0.085*max(h,0.0)*(0.45+e)+0.05*e,x=(p.x-x0-0.05*sin(h*4.5-t*0.9+z.z*9.0)*max(h,0.0)-(f1-0.5)*0.16*max(h,0.0)-(f2-0.5)*0.05)/w;
      plume=exp(-x*x)*ss(-0.05,0.05,h)*ss(1.15,0.55,h+(f1-0.5)*0.6)*(0.45+1.1*f2)*ss(0.0,0.06,e)*ss(1.0,0.35,e);}}
  float L=plume*(min(irr,7.0)*0.30+gods*0.5+extra*0.7)+((air+extra)*cl+lmp+gods*(0.22+0.80*cl))*(0.36+0.40*uHaze+0.24*F)+aur*(0.08+0.50*cl);
  vec3 c=base*mix(base,pale,ss(0.15,1.7,L))*L*0.62+vec3(0.0020,0.0021,0.0026)*(0.5+fog);
  c+=pale*pin*min((uBeams+uWash)*7.0,1.0)*(0.25+0.75*uCalm)*(1.0-uFlash);   // gone when the music stops, drowned when the strobe fires
  c+=mix(base,pale,0.85)*hot*(0.20+0.30*f1);       // the white window the people stand in front of

  // ---- streaks from random places, in mirrored pairs so a burst never pulls the picture to one side
  float streak=0.0;
  for(int i=0;i<6;i++){float fi=float(i/2),sd=i%2==0?-1.0:1.0; vec4 r=h24(vec2(uStreakSeed+fi*7.0,fi*3.0+1.0)); float amp=uStreak*(0.5+0.8*r.z); if(amp<0.004) break;
    vec2 o=r.x<0.5?vec2(mix(-0.2,0.2,r.y),STG):vec2(mix(-0.95,0.95,r.y),1.06),g=r.x<0.5?vec2(mix(-1.0,1.0,r.z),1.0):vec2(mix(-0.6,0.6,r.z),0.35),v,d; o.x*=sd; g.x*=sd; v=normalize(g-o); d=p-o;
    float al=dot(d,v),pe=dot(d,vec2(-v.y,v.x))/(0.003+max(al,0.0)*(0.006+0.014*r.w)); streak+=amp*step(0.0,al)*exp(-pe*pe)/(0.45+al)*(0.4+0.6*cl);}
  c+=mix(base,vec3(1.0),0.55)*streak*0.75+pale*bulb*2.6;

  // ---- a loudspeaker tower on either side of the stage, mirrored, half lost in the fog
  if(q.y<0.62){
    vec2 g=q+sh*0.95; float ax=abs(g.x)-0.475,ay=g.y-0.30,bend=ax-0.022*ss(0.0,-0.16,g.y-0.47)*0.6;
    float D=max(max(abs(bend)-0.0135,abs(ay-0.075)-0.088),-(abs(fract(g.y*46.0)-0.5)-0.035)/46.0*step(0.0,0.012-abs(bend)));      // a curved column of loudspeakers
    D=min(D,box(vec2(ax-0.030,g.y-0.25),vec2(0.0016,0.24))); D=min(D,box(vec2(ax-0.014,g.y-0.486),vec2(0.030,0.0022)));                // the mast it hangs from
    c=mix(c,c*(0.20+0.22*F)+base*extra*0.02,ss(0.0016,-0.0012,D)*0.92);
  }

  // ---- people, far to near: eleven rows of heads and shoulders on one floor, small and hazy under the light; in front of them dark shapes drawn by the light on their upper edges
  float soft=0.0;
  if(q.y>=0.60)c=balloons(c,q+sh*1.4,base,min(irr,3.0)*0.16+0.25*extra,vec2(0.0261,0.0359),vec2(0.306,0.288));
  if(q.y<0.60){
    int first=0;   // rows wholly hidden behind a nearer one are not drawn at all
    for(int i=10;i>0;i--){float n=float(i),R=ROW[i],y0=0.369-R*(3.95+0.055*max(n-3.0,0.0)); vec2 g=q+sh*(1.0+0.24*min(n,6.0)); if((g.y-y0+0.016*g.x*g.x*ss(3.5,0.0,n))/R<(i>3?-2.3:-1.75)){first=i;break;}}
    float glow=(air*0.26+extra*0.30+hot*0.24)*(0.75+0.5*cl),dim=1.0-0.85*uFlash*uFlash,calmGo=clamp(0.25+0.9*uEnergy,0.0,1.0)*live*(1.0-0.4*uSlow);
    for(int i=first;i<11;i++){
      if(i==5)c=balloons(c,q+sh*1.4,base,min(irr,3.0)*0.16+0.25*extra,vec2(0.0261,0.0359),vec2(0.306,0.288));
      float n=float(i),k=max(n-3.0,0.0),R=ROW[i],y0=0.369-R*(3.95+0.055*k),fr=ss(3.5,0.0,n); vec2 g=q+sh*(1.0+0.24*min(n,6.0));    // y0: where the necks are; all rows recede to one horizon
      bool deep=i>3,lined=i>1;                                                        // deep: a row of the crowd in front; lined: its upper edges catch light
      if(i==4&&abs(g.y-0.285)<0.075) for(int i=0;i<11;i++){ // far off, people film: tiny soft points just above the heads, in loose clusters, each up for 5 to 20 s
        float fi=float(i),T=19.0+fract(fi*0.377)*14.0,s=t/T+fi*0.618,j=floor(s); vec4 z=h24(vec2(j+3.0,fi*3.0+50.0)); float tt=(s-j)*T,on=5.0+min(15.0,T-6.0)*z.w,up=ss(0.0,0.9,tt)*ss(on,on-0.8,tt); if(up<0.01||z.y<0.52) continue;
        float cx=i<4?-0.52:i<6?-0.17:i<9?0.31:0.70; vec2 o=vec2(cx+(z.x-0.5)*0.26+0.0016*sin(t*0.9+fi*2.0),0.262+0.030*z.z+0.0012*sin(t*1.3+fi)-0.040*(1.0-up)),d=g-o; if(abs(d.x)>0.02) continue;
        c*=1.0-0.50*up*ss(0.0016,-0.0010,cap(d,vec2(0.0,-0.004),vec2(0.022*(z.x-0.5),-0.030),0.0026,0.0052));
        float rr=0.0019+0.0010*z.w,pt=ss(rr*1.45,rr*0.55,length(d)); c=mix(c,vec3(1.0,0.99,0.975)*(0.12+0.08*z.y+0.10*min(ctr,1.0))*(1.0-0.45*uFlash),pt*up); soft=max(soft,0.22*pt*up);
      }
      y0+=R*(0.85*vn(vec2(g.x*0.22/R+n*7.0,n*3.0+1.0))-0.42)-0.016*g.x*g.x*fr;                                    // taller and shorter groups
      if(g.y>y0+R*3.1) continue;
      float cw=R*(1.36+0.02*k),shift=n*17.3+mod(floor(uCutSeed),97.0)*41.0,x=g.x/cw+shift,id0=floor(x),D=((g.y-y0)/R+(deep?1.30:0.60)-0.12*fr+0.20*sin(x*1.9+n))*0.35,crown=0.0,ph=0.0,scr=0.0; vec2 pv=vec2(0.0);
      // deep rows are open between the people, down to well under the shoulders. D2 is the same crowd looked at a little further towards the stage; where D is inside and D2 is not, the edge faces the light
      float D2=D-0.15,own=0.5,front=k/7.0; vec3 rw=vec3(ss(5.0,2.0,n),0.0,ss(5.0,9.0,n)); rw.y=1.0-rw.x-rw.z; float wl=dot(wL,rw),wr=dot(wR,rw),own1=dot(rT,rw)+wl+wr;   // a lamp lights the rows at its own distance
      vec2 toL=vec2(-0.035*clamp(g.x*1.6,-1.0,1.0)+0.08*(wr-wl),0.065)*(1.0-0.45*front);
      for(int m=-1;m<=1;m++){
        float id=id0+float(m); vec4 r=h24(vec2(id+3.0,n*7.0+1.0)),r2=h24(vec2(id+61.0,n*5.0+4.0)); if(r2.y*r.w>0.80) continue;
        // everybody keeps their own time: a third stand still, the others bob a little for a while, early or late, and stop again; all of them drift
        float am=ss(0.34,0.95,r.z)*(0.08+0.15*r2.x)*calmGo*ss(-0.35,0.45,sin(t*(0.23+0.15*r.w)+r2.z*50.0)+0.6*sin(t*(0.41+0.2*r.y)+r.w*60.0));
        float bob=am*(0.5-0.5*cos(6.28318*(uBeatPhase+0.55*r.w+0.15*r2.z))),sway=0.075*sin(t*(0.35+0.55*r2.x)+r.w*40.0)+0.045*sin(t*(0.21+0.2*r.y)+r2.z*40.0);
        float sz=0.82+0.32*r2.z; float off=(r.y*0.6+r2.w*0.4-0.5)*0.82; vec2 u=(g-vec2((id+0.5-shift+off)*cw,y0+R*((fract(r.x*7.3)-0.5)*(0.95+0.10*fr)+bob)))/(R*sz); u.x-=sway*(1.0+0.25*u.y);
        bool film=n>2.5&&n<7.5&&fract(r.z*13.7)<0.034-0.004*min(k,3.0); if(abs(u.x)>1.75||u.y>3.0||(D<-0.24&&!film)) continue;
        if(u.y<1.45){float d=person(u,r,r2); if(lined) D2=min(D2,abs(d)<0.22?person(u+toL,r,r2):d); if(d<D){D=d;crown=ss(0.55,1.10,u.y);own=r.z;}}
        // few hands: more of them when the music asks for it, never many at once
        float sd=r2.x<0.5?-1.0:1.0,w=mix(0.66,1.0,r.x); vec2 H=vec2(99.0);
        vec3 a=film?vec3(0.72,0.15+0.4*r.w,0.62):arm(id,n,(0.075+0.115*clamp(uCrowdLift,0.0,1.0))*(0.35+0.65*live));
        if(a.x>0.002&&u.y>-0.5){ float a2=1.0-a.y; a.y=a.y*a.y*(1.0-1.6*max(sd*off,0.0)); float wave=film?0.02*sin(t*1.1+id):0.08*sin(t*(0.7+0.8*r.w)+id),d=limb(u,sd,w,a,wave,step(3.5,n),H); D=smin(d,D,0.08); if(lined) D2=min(D2,abs(d)<0.22?limb(u+toL,sd,w,a,wave,step(3.5,n),H):d);
          if(!film&&a.z>0.70){vec2 H2; vec3 a3=vec3(a.x*a.x*(0.70+0.3*r2.z),a2*a2*(1.0-1.6*max(-sd*off,0.0)),fract(a.z*7.0)); wave=0.08*sin(t*(0.6+0.8*r.x)+id+2.0); d=limb(u,-sd,w,a3,wave,step(3.5,n),H2); D=smin(d,D,0.08); if(lined) D2=min(D2,abs(d)<0.22?limb(u+toL,-sd,w,a3,wave,step(3.5,n),H2):d);}}   // some have both up, the second a little behind the first
        if(film){float tl=(r2.z-0.5)*0.35,co=cos(tl),si=sin(tl); vec2 p2=u-H; p2=vec2(p2.x*co-p2.y*si,p2.x*si+p2.y*co)-vec2(0.0,0.40); if(r.x>0.62) p2=vec2(p2.y+0.10,p2.x);   // upright, or on its side
          float e=max(abs(p2.x)-0.175,abs(p2.y)-0.345),pc=ss(0.05,-0.03,e); if(pc>ph){ph=pc;scr=ss(0.03,-0.04,e+0.050);pv=vec2(p2.x/0.13,p2.y/0.30);}}
      }
      float px=1.0/(uRes.y*R*max(uZoom,0.5)),bl=max(px*1.2,mix(0.055,0.040,uSharp))+0.045*fr,cov=ss(bl,-bl,D);
      // the deep rows: how much the lamps behind them give this spot, and thin haze lying between a row and the ones beyond it
      float mid=0.0,lamp=0.0;
      if(lined){
        mid=exp(-g.x*g.x*5.0); lamp=min(ctr*(0.45+0.55*mid)+0.6*(uLeft*ss(0.5,-0.5,g.x)+uRight*ss(-0.5,0.5,g.x))+0.4*uTop+0.12*uBeams,1.6);
      }
      if(lined){
        float wisp=vn(vec2(g.x*3.6+n*7.3+t*0.035,g.y*11.0-t*0.02+n*3.1));
        c+=base*(0.0030+0.0110*lamp*(0.4+0.6*mid))*(0.6+0.8*F)*(0.2+1.6*ss(0.25,0.8,wisp))*(2.4-2.0*front)*(1.0-0.7*uFlash*uFlash)*ss(y0+R*1.3,y0-R*0.6,g.y);
        c+=mix(base,pale,0.3)*uFlash*uFlash*(0.020+0.075*mid)*(1.0-0.75*front)*(0.35+1.1*wisp)*ss(y0+R*2.6,y0+R*0.2,g.y);      // in a flash the haze glows, and the people stand dark against it
      }
      if(cov<0.002&&ph<0.002) continue;
      float rim=cov*ss(-0.16,0.03,D)*crown*(n<3.5?1.0:0.30),near=1.0/(1.0+k*1.5);
      // nearly black, lifted by whatever lit smoke hangs between them and us: a lot over the last rows, almost none over the first
      vec3 b=vec3(0.0010,0.0011,0.0013)+base*(irr*(0.0014+rim*0.0055)*near*(1.0+0.6*F)+extra*0.010*(1.0-0.15*k)+rim*extra*0.018*(1.0-0.15*k)+(air+gods*0.5)*F*0.014*near*(0.4+cl))*(1.0-0.72*uFlash*uFlash);
      b+=mix(base,pale,0.5)*glow*fr*(0.075+0.075*F)*dim;
      if(deep) b=vec3(0.0010,0.0011,0.0013)+base*(extra*0.004+irr*0.0005)*(1.0-0.1*k)*(1.0-0.72*uFlash*uFlash);   // nearly black bodies
      if(lined){
        // light from behind on heads, shoulders and arms: strong where an edge looks up to the lamps, gone down the sides, so it never reads as an outline drawn round them.
        // Uneven, and some people catch far more than others; strongest towards the middle and in a flash, never quite gone
        float up=clamp((D2-D)/length(toL),0.0,1.0),edge=cov*ss(0.0,0.80,up)*ss(-0.11,0.0,D)*(0.25+1.5*vn(g*vec2(34.0,26.0)+n*3.7)),
          light=(0.030+0.060*lamp*(0.5+0.5*mid)+0.18*own1+uFlash*uFlash*(0.055+0.115*mid))*mix(1.10,0.55,front)*(0.25+1.5*own*own+0.25*own)*(deep?1.0:0.8*ss(0.285,0.255,g.y));
        b+=mix(base,pale,0.5)*light*edge;
      }
      c=mix(c,b,cov*(1.0-0.07*fr*exp(-g.x*g.x*22.0)*ss(-0.9,0.0,(g.y-y0)/R)));
      if(ph>0.002){ // a phone held up to film, seen from behind: a small dim picture of the glow over a dark crowd, in a dark frame; a flash fills it
        float pic=0.10+0.90*exp(-dot(pv-vec2(0.0,-0.15),pv-vec2(0.0,-0.15))*1.6); pic*=0.12+0.88*ss(-0.62,-0.30,pv.y+0.10*sin(pv.x*9.0+n));
        c=mix(c,b*0.4,ph); c+=mix(base,vec3(0.98,0.985,1.0),0.6)*scr*pic*(0.030+0.07*min(ctr+0.4*extra,1.6))*(1.0-0.50*uFlash);
      }
      soft=mix(soft,deep?0.02+0.025*k:0.11*fr,cov);
    }
  }
  // smoke rolling over the stage edge and out across the first rows
  float roll=ss(0.52,0.27,q.y)*ss(0.05,0.27,q.y),wisp=vn(vec2(q.x*2.6+t*0.06+f1*0.5,q.y*7.0-t*0.03))*0.55+f1*0.25+f2*0.14+f3*0.06; c+=base*mix(base,pale,0.3)*air*roll*ss(0.38,0.85,wisp)*0.65*(0.10+0.22*F)*(0.4+uHaze)*(1.0-0.85*uFlash*uFlash);
  oCol=vec4(max(c,0.0),clamp(soft,0.0,0.6));
}
