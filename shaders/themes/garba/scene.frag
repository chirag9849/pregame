// name: Garba from above
// views: 4
// sim: 15 1
// points: 6210
// mode: points
in vec2 vUv; out vec4 oCol;
// ---- the dance: the same text stands in scene.frag and points.vert ----
const int NR = 9; const float PI2 = 6.2831853, R0 = 5.2;
float gA[NR]; float gRad, gIn, gTw, gBell, gStep, gClap, gBig, gFreeze, gSpin, gTurn, gBlur, gLit, gOpen, gB, gGo, gKick, gSnRing, gSnAge, gSn, gPet, gPetN, gRot, gPair, gMeet, gFlame, gForce, gBeat; vec4 gK1, gK2;
float ringR(float i) { return R0 + 2.85 * i; }
float ringN(float i) { return floor(PI2 * ringR(i) / 2.55); }
float ringDir(float i) { return mod(i, 2.0) < 0.5 ? 1.0 : -1.0; }
float gShut = 0.0;   // seconds back inside this frame, for the blur of a turning skirt
float flower(float a) { return 1.0 + gPet * cos(gPetN * (a - gRot)); }         // the rings bend into petals, all of them together so that nobody meets
float ringAt(vec2 p) { return (length(p) / flower(atan(p.y, p.x)) - gRad - R0) / 2.85; }
void dance() {   // where everybody is in the eight counts: three steps along the ring, in and clap, out, a full twirl, clap
  vec4 a = texelFetch(uSim, ivec2(0, 0), 0), b = texelFetch(uSim, ivec2(1, 0), 0), fo = texelFetch(uSim, ivec2(11, 0), 0), mi = texelFetch(uSim, ivec2(12, 0), 0), sn = texelFetch(uSim, ivec2(3, 0), 0); for (int i = 0; i < NR; i++) gA[i] = texelFetch(uSim, ivec2(2 + i, 0), 0).x;
  gSpin = a.z; gBlur = a.w; gGo = a.y; gLit = b.x; gOpen = b.y; gBig = b.z; gB = max(uBeatPhase - gShut * max(uBpm, 60.0) / 60.0, 0.0); gBeat = 60.0 / (uBpm < 1.0 ? 120.0 : uBpm);
  gK1 = texelFetch(uSim, ivec2(2, 0), 0); gK2 = texelFetch(uSim, ivec2(13, 0), 0); gForce = (1.0 - uQuiet) * mix(1.0, 0.55, uSlow) * (1.0 - gBlur); gKick = pow(max(gK1.w, 0.0), 0.6) * gForce;
  gSnRing = sn.z; gSnAge = sn.y; gSn = sn.w * gForce; gFlame = max(smoothstep(0.35, 0.9, uSlow), smoothstep(0.0, 1.0, texelFetch(uSim, ivec2(14, 0), 0).x)) * (1.0 - gBig);
  float n = mod(gB, 8.0), f = fract(gB), alive = 1.0 - uQuiet, soft = mix(1.0, 0.6, uSlow) * (1.0 - gBlur), opn = smoothstep(0.0, 1.0, fo.z); gPair = smoothstep(0.0, 1.0, fo.w) * (1.0 - gBlur);
  gPetN = max(mi.z, 5.0); gRot = mi.w; gPet = 0.72 / gPetN * smoothstep(0.0, 1.0, fo.x) * (0.82 + 0.18 * cos(gB * PI2 / 8.0)) * alive * (1.0 - 0.8 * gBlur); gTurn = mi.y;
  gIn = smoothstep(2.0, 3.0, n) * (1.0 - smoothstep(4.0, 5.0, n)) * alive * soft * (1.0 - gPair) * (1.0 - opn);
  gTw = smoothstep(4.9, 7.1, n); gBell = smoothstep(4.7, 5.6, n) * (1.0 - smoothstep(6.6, 7.9, n)) * alive;
  gStep = exp(-3.5 * f) * alive * soft;
  float c = min(f, 1.0 - f), at = mod(floor(gB + 0.5), 8.0), hit = (at == 3.0 || at == 7.0) && gBig < 0.4 ? 1.0 : 0.0, m = mod(gB + 1.0, 4.0); m = min(m, 4.0 - m);
  gClap = exp(-c * c * 60.0) * hit * alive; gMeet = gPair * (1.0 - smoothstep(0.1, 1.3, m));   // partners of two rings step up to each other and hit sticks on 4 and 8
  gFreeze = 1.0 - smoothstep(0.35, 0.6, uDropAge); float jump = 1.6 * gBig * (1.0 - exp(-7.0 * uDropAge) * cos(9.0 * uDropAge));
  gRad = -1.35 * gIn + 0.9 * gOpen + opn * (1.0 - gBlur) * alive * (0.9 - 2.1 * cos(gB * PI2 / 16.0)) - 1.7 * smoothstep(0.5, 1.0, b.w) * (1.0 - gBig) + jump;   // on the drop the whole ground, drawn tight by the build, springs open
}
float hump(float x) { return smoothstep(0.0, 0.14, x) * (1.0 - smoothstep(0.14, 0.56, x)); }
float late(vec4 k, float i, float ph) {   // how late the kick reaches this dancer, 0..1: out from the lamp, in from the edge, or along three arms of a spiral
  float span = clamp(gLit + 0.5, 3.0, 8.0), at = k.z > 1.5 ? span * fract(ph * 3.0 / PI2 + i * 0.13) : mod(k.z, 2.0) < 0.5 ? i : max(span - i, 0.0); if (uView > 2.5) at = abs(i - 2.0);
  return min(at / span, 1.0);
}
float since(vec4 k, float i, float ph) { return (k.y - gShut) / gBeat - late(k, i, ph) * 0.28; }   // the wave is over well before the next beat, so that beat finds the ground dark
struct Dancer { vec2 c; float yaw, fl, h1, h2, man, wv, tws, lt; };
Dancer dancer(float i, float id) {
  Dancer d; float N = ringN(i), da = PI2 / N; id = mod(id, N); d.h1 = hash(vec2(id + 3.0, i * 7.0 + 1.0)); d.h2 = hash(vec2(id * 1.7 + 11.0, i + 31.0)); d.man = step(0.86, d.h2) * step(0.5, i);
  float ph = gA[int(i)] + id * da + (d.h1 - 0.5) * 0.10 / ringR(i) * 2.55, dir = ringDir(i), r = ringR(i) + gRad + (d.h2 - 0.5) * 0.2 + dir * 0.40 * gMeet; r *= flower(ph); d.c = r * vec2(cos(ph), sin(ph));
  float x1 = since(gK1, i, ph), x2 = since(gK2, i, ph), s2 = mod(gK2.z, 2.0) < 0.5 ? 1.0 : -1.0; d.wv = max(hump(x1), hump(x2)) * gForce; d.lt = d.wv * (1.0 - 0.6 * late(gK1, i, ph));
  float piv = s2 * (2.0 * smoothstep(0.0, 0.34, x2) - 1.0 - 2.0 * smoothstep(0.0, 0.34, x1)); x1 = max(x1, 0.0); x2 = max(x2, 0.0);
  d.tws = s2 * (exp(-5.0 * x1) * sin(9.0 * x1) - exp(-5.0 * x2) * sin(9.0 * x2)) * gForce;   // on every kick the hips swing to the other side; the cloth follows late and swings past
  float lag = (d.h1 - 0.5) * 0.10, tw = clamp(gTw + lag * gBell, 0.0, 1.0), out4 = mix(dir * PI * 0.5, dir > 0.0 ? 0.0 : -PI, gPair);
  d.yaw = ph + out4 + dir * (PI * 0.5 * gIn + PI2 * mix(tw, 0.0, max(uSlow, gPair)) + gSpin + gTurn) + (d.h2 - 0.5) * 0.4 + piv * 0.85 * gForce * mix(1.0, 0.5, gPair) + sin(gB * PI * 0.5 + d.h1 * 2.0) * 0.12 * (1.0 - uQuiet);
  float fl = 0.30 + 0.04 * gStep + 0.24 * gBell * (1.0 - gPair) + lag; fl = mix(fl, 0.46, gBig); fl = max(fl, gFreeze * 1.08); fl = max(fl, 0.35 + 0.65 * gOpen); fl = max(fl, min(1.0, 0.3 + gGo * 0.12));
  if (uView > 2.5) fl = max(fl, mix(0.62, 0.50, gBig)); if (uView < 0.5) fl = max(fl, 0.38); fl = mix(fl, max(fl, 1.04), d.wv); fl = min(fl, (0.465 * min(da * r, 2.85 * (1.0 - gPet) - 0.8 * gMeet) - 0.42) / 0.72);   // a skirt never opens into its neighbour
  d.fl = mix(fl, 0.24, uQuiet * step(uView, 2.5)); return d;
}
void camera(out vec3 ro, out vec3 f, out vec3 r, out vec3 u, out float z) {
  float s1 = hash(uViewSeed), s2 = hash(uViewSeed + 7.3), s3 = hash(uViewSeed + 17.1), sg = s2 < 0.5 ? -1.0 : 1.0, sl = uTime * 0.02, pull = smoothstep(0.0, 1.0, gBig), tight = texelFetch(uSim, ivec2(1, 0), 0).w * (1.0 - gBig); vec3 ta, up; z = 1.75;
  if (uView < 0.5) {                                                // straight down, the whole ground
    float h = mix(15.5, 25.0, pull) - 5.0 * tight - min(uViewAge, 30.0) * 0.09; vec2 o = (vec2(s1, s3) - 0.5) * vec2(5.0, 2.0); if (s2 > 0.6) { float q = s1 * PI2 + sl; o = vec2(cos(q), sin(q)) * mix(9.0, 6.0, pull) * smoothstep(1.3, 3.0, gLit); h *= mix(0.78, 0.9, pull); } ro = vec3(o.x, h, o.y); ta = vec3(o.x, 0.0, o.y); float a = sg * (sl + min(uViewAge, 60.0) * 0.035) + s1 * 6.0; up = vec3(cos(a), 0.0, sin(a));
  } else if (uView < 1.5) {                                         // a drone, tilted, drifting round
    float a = s1 * PI2 + sg * uTime * 0.045, d = mix(18.5, 23.5, pull) - 4.0 * tight, h = mix(11.0, 14.0, pull) + 3.0 * s3 - 3.0 * tight; ro = vec3(cos(a) * d, h, sin(a) * d); ta = vec3(cos(a), 0.0, sin(a)) * mix(4.2, 5.0, pull) + vec3(-sin(a), 0.0, cos(a)) * (s3 - 0.5) * 5.0; up = vec3(0, 1, 0);
  } else if (uView < 2.5) {                                         // a crane arm just over the heads, the lamp behind the dancers
    float a = s1 * PI2 + sg * uTime * 0.03, R = ringR(1.5) + 2.4 * s3; ro = vec3(cos(a) * R, 2.75 + 0.35 * s3 + 0.9 * pull - 0.25 * tight, sin(a) * R); ta = vec3(-sin(a), 0.0, cos(a)) * sg * (3.6 - 2.0 * tight) + vec3(0, -0.35, 0); up = vec3(0, 1, 0); z = 1.95;
  } else {                                                          // one skirt, straight above
    Dancer d = dancer(2.0, floor(s1 * 20.0)); if (d.man > 0.5) d = dancer(2.0, floor(s1 * 20.0) + 1.0); if (d.man > 0.5) d = dancer(2.0, floor(s1 * 20.0) + 2.0); float a = sg * sl * 2.0 + s3 * 6.0; float crane = smoothstep(1.4, 6.5, uDropAge) * gBig; ro = vec3(d.c.x, mix(mix(4.10, 3.35, pull) - 0.5 * tight, 17.0, crane * crane), d.c.y); ta = vec3(d.c.x, 0.0, d.c.y); up = vec3(cos(a), 0.0, sin(a)); z = mix(3.4, 1.9, crane);   // after a drop it rises from the one skirt until the whole ground is there
  }
  f = normalize(ta - ro); r = normalize(cross(f, up)); u = cross(r, f);
}
const float LAMP = 2.35; float gCl = 0.0; float gPx; int gPart; Dancer gD; vec3 gQ; vec2 gCell = vec2(-1.0); vec3 gHand, gEl, gTip;
float cap(vec3 p, vec3 a, vec3 b, float r) { vec3 q = p - a, d = b - a; return length(q - d * sat(dot(q, d) / dot(d, d))) - r; }
vec3 cloth(float k) { k = mod(k, 7.0); return k < 1.0 ? vec3(0.95, 0.025, 0.36) : k < 2.0 ? vec3(1.0, 0.36, 0.012) : k < 3.0 ? vec3(0.0, 0.55, 0.60) : k < 4.0 ? vec3(0.42, 0.04, 0.80) : k < 5.0 ? vec3(1.0, 0.11, 0.05) : k < 6.0 ? vec3(0.04, 0.50, 0.14) : vec3(0.05, 0.14, 0.90); }
vec3 flameAt(Dancer d) { return vec3(d.c.x + 0.46 * cos(d.yaw), 1.46, d.c.y + 0.46 * sin(d.yaw)); }
float glowAt(float ringF) { float w = 0.5 + 0.5 * cos(ringF * 1.15 - gB * PI2 / 8.0); return gBig * (0.12 + 1.1 * w * w * w); }   // after the drop light is under the skirts and runs outwards, a wave every two bars
vec3 glowCol(float ringF) { float w = 0.5 + 0.5 * cos(ringF * 0.75 - gB * PI2 / 16.0); return mix(vec3(1.0, 0.03, 0.34), vec3(1.0, 0.42, 0.03), w); }
float shift() { return floor(texelFetch(uSim, ivec2(12, 0), 0).x + 0.5); }
vec2 ringCloth(float i) { float k = mod(i + shift(), 5.0); return k < 1.0 ? vec2(0, 1) : k < 2.0 ? vec2(2, 6) : k < 3.0 ? vec2(1, 0) : k < 4.0 ? vec2(3, 0) : vec2(4, 1); }   // main and border colour
void who(vec2 p, out float i, out float id) { i = clamp(floor(ringAt(p) + 0.5), 0.0, float(NR - 1)); id = floor((atan(p.y, p.x) - gA[int(i)]) / (PI2 / ringN(i)) + 0.5); }
void pose(float ring, float wv) {   // the dancers of the snare ring hit their sticks
  float hitN = abs(ring - gSnRing) < 0.5 ? smoothstep(0.0, 0.035, gSnAge) * exp(-max(gSnAge - 0.09, 0.0) * 9.0) * step(0.01, gSn) : 0.0; gCl = max(max(gClap, hitN), gFlame);
     // arms: out and swinging, together on a clap, high on the drop
  float sw = sin(gB * PI), up = max(max(gFreeze, 0.4 * wv), 0.25 * gBig + 0.4 * gBell); vec3 open = mix(vec3(0.62, 1.22, 0.16 + 0.16 * sw), vec3(0.60, 1.78, 0.10), up), shut = vec3(0.10, mix(1.30, 1.72, gBig), 0.46);
  gHand = mix(open, shut, gCl * (1.0 - gFreeze)); gEl = mix(vec3(0.2, 1.36, 0.0), gHand, 0.5) + vec3(0.09, -0.12, -0.06); gTip = gHand + mix(vec3(0.20, 0.32, 0.16), vec3(-0.18, 0.36, 0.10), gCl) * (1.0 - gFlame);
}
float skirt(vec3 q, Dancer d, out float t) {
  float rr = length(q.xz), th = atan(q.x, q.z), R = mix(mix(0.42, 1.14, d.fl), mix(0.34, 0.62, d.fl), d.man), top = mix(1.04, 1.12, d.man), hem = mix(mix(0.10, 0.66, pow(d.fl, 0.8)), 0.72, d.man);
  float sw = th + rr * (1.1 * gBell + 0.8 * gBig + 0.15 + 1.3 * d.tws), wob = cos(sw * 5.0 + gB * 1.57 + d.h1 * 6.0) * 0.055 * rr * d.fl; t = sat((rr - 0.12) / (R - 0.12));
  float y = mix(top, hem, pow(t, mix(0.80, 0.62, d.fl))) + wob + 0.036 * (0.3 + t) * cos(sw * 16.0) * min(1.0, rr * 4.0), e = max(rr - R - 0.025 * cos(sw * 16.0), 0.0), sl = (top - hem) / (R - 0.12);
  return max(length(vec2(e, max(abs(q.y - y) - 0.012, 0.0) / sqrt(1.0 + sl * sl))) - 0.006, -0.01) * 0.85;
}
float body(vec3 q, Dancer d) {
  float t, s = skirt(q, d, t); gPart = 1; q.y -= 0.035 * abs(sin(gB * PI)) * (1.0 - uQuiet); q.x -= 0.09 * sin(gB * PI + d.h1) * (1.0 - uQuiet) * max(q.y - 0.95, 0.0); q.z -= (0.35 * gIn + 0.05) * max(q.y - 1.0, 0.0); vec3 m = vec3(abs(q.x), q.yz); m.y -= sign(q.x) * sin(gB * PI * 0.5 + 0.6) * 0.30 * (1.0 - gCl) * smoothstep(0.17, 0.62, m.x) * (1.0 - gFreeze); float b;
  b = cap(vec3(q.x * 0.78, q.yz), vec3(0, 1.02, 0), vec3(0, 1.36, 0), 0.125); if (b < s) { s = b; gPart = 2; }
  b = min(length(q - vec3(0, 1.62, 0.02)) - 0.10, cap(q, vec3(0, 1.4, 0), vec3(0, 1.6, 0), 0.045)); if (b < s) { s = b; gPart = 3; }
  b = d.man > 0.5 ? length((q - vec3(0, 1.69, -0.01)) * vec3(1, 1.35, 1)) - 0.15 : min(length(q - vec3(0, 1.655, -0.038)) - 0.106, length(q - vec3(0, 1.62, -0.14)) - 0.075); if (b < s) { s = b; gPart = 4; }
  b = min(cap(m, vec3(0.17, 1.36, 0), gEl, 0.042), cap(m, gEl, gHand, 0.034)); if (b < s) { s = b; gPart = 5; }
  b = cap(m, gHand - (gTip - gHand) * 0.2, gTip, 0.016); if (b < s) { s = b; gPart = 6; }
  float st = sin(gB * PI) * 0.16 * (1.0 - uQuiet); b = cap(vec3(m.x, q.yz), vec3(0.09, 0.85, 0), vec3(0.11, 0.06, q.x > 0.0 ? st : -st), 0.055); if (b < s) { s = b; gPart = 7; }
  return s;
}
vec3 local(vec3 p, Dancer d) { vec2 v = p.xz - d.c, w = vec2(cos(d.yaw), sin(d.yaw)); return vec3(v.x * w.y - v.y * w.x, p.y, dot(v, w)); }
vec3 cap3(vec3 c, float k, float more) { float m = max(c.r, max(c.g, c.b)); return m > k ? c * (k + more * (1.0 - exp((k - m) / (1.6 * more)))) / m : c; }   // keeps the colour when the light is strong
float map(vec3 p) {
  float r = length(p.xz); if (r < 2.4 + gRad * 0.5) { float l = min(cap(p, vec3(0, 0, 0), vec3(0, 1.0, 0), 0.07), length(vec2(max(r - 0.30, 0.0), p.y - 1.04)) - 0.035); l = min(l, length(vec2(max(r - 0.36, 0.0), p.y)) - 0.10); gPart = 8; return min(l, 0.4 + max(0.0, 1.0 - r)); }
  float i, id; who(p.xz, i, id); if (vec2(i, id) != gCell) { gCell = vec2(i, id); gD = dancer(i, id); pose(i, gD.wv); }
  float b = length(p.xz - gD.c) - 1.22; if (b > 0.12) { gPart = 0; return b; }
  gQ = local(p, gD); return min(body(gQ, gD), 0.45);
}
int zero() { return min(int(uTime), 0); }   // a loop the driver cannot unroll: the look starts in seconds, not minutes
vec3 normal(vec3 p, float e) { vec3 n = vec3(0.0); for (int i = zero(); i < 4; i++) { vec3 k = 2.0 * vec3(float(((i + 3) >> 1) & 1), float((i >> 1) & 1), float(i & 1)) - 1.0; n += k * map(p + k * e); } return normalize(n); }
float shade(vec3 p, float own) {   // light from the lamp in the middle that gets past the dancers further in: long figures on the ground
  float r = length(p.xz), i0, id; who(p.xz, i0, id); float s = 1.0, a = atan(p.z, p.x); pose(i0, 0.0);
  for (int kk = zero(); kk < 4; kk++) { float k = float(kk), i = i0 - k - own; if (i < 0.0) break; float da = PI2 / ringN(i); id = floor((a - gA[int(i)]) / da + 0.5); Dancer d = dancer(i, id); float R = length(d.c); if (R > r - 0.1) continue; float far = smoothstep(8.4, 5.0, r - R);
    float h = mix(LAMP, p.y, R / r); if (h > 1.8 || h < 0.0) continue; vec2 n = vec2(-p.z, p.x) / r; float x = abs(dot(d.c, n)), hem = mix(0.10, 0.66, d.fl), W = mix(0.42, 1.14, d.fl);
    float dl = W * (LAMP - hem) / R, un = (hem - h) / dl; float w = h < hem ? max(0.13, W * sqrt(max(0.0, 1.0 - un * un))) : h < 1.04 ? mix(W, 0.15, pow((h - hem) / (1.04 - hem), 0.6)) : h < 1.42 ? 0.18 : h < 1.52 ? 0.06 : 0.12; w = max(w, gHand.x * smoothstep(0.09, 0.0, abs(h - gHand.y)));
    float soft = 0.03 + 0.05 * (r - R) / 2.85; s *= 1.0 - 0.93 * far * smoothstep(soft, -soft, x - w) * smoothstep(1.8, 1.68, h); }
  return s;
}
float folds(vec3 q, Dancer d) {   // light and dark sides of the pleats, finer near the waist
  float rr = length(q.xz), th = atan(q.x, q.z), sw = th + rr * (1.1 * gBell + 0.8 * gBig + 0.15 + 1.3 * d.tws), near = smoothstep(0.02, 0.004, gPx); return 0.72 + 0.26 * cos(sw * 16.0 + 0.9) + near * (0.16 * cos(sw * 48.0 + 2.0 * sin(rr * 9.0)) * smoothstep(0.75, 0.2, rr) + 0.22 * (noise(vec2(th * 90.0, rr * 14.0)) - 0.5) + 0.12 * (noise(vec2(th * 40.0, rr * 260.0)) - 0.5));
}
float stitch(float th, float t, float at, float n, float w, float px) { float a = abs(fract(th / PI2 * n) - 0.5); return smoothstep(w + px, w - px, abs(t - at)) * smoothstep(0.38, 0.30, a); }
float band(float t, float a, float b, float px) { return smoothstep(a - px, a + px, t) * smoothstep(b + px, b - px, t); }
vec3 skirtCol(vec3 q, Dancer d, float ring, out float glint, out float gold) {
  float rr = length(q.xz), th = atan(q.x, q.z), R = mix(mix(0.42, 1.14, d.fl), mix(0.34, 0.62, d.fl), d.man), t = rr / R, px = gPx / R; vec2 rc = ringCloth(ring); if (d.h1 > 0.92) rc = ringCloth(floor(d.h1 * 97.0)); vec3 c1 = cloth(rc.x), c2 = cloth(rc.y);
  if (d.man > 0.5) { c1 = vec3(0.80, 0.74, 0.66); c2 = cloth(rc.x); }
  float u = th / PI2 * 16.0, pn = abs(fract(u) - 0.5) * 2.0, alt = step(0.5, fract(u * 0.5)), wip = smoothstep(0.5, 0.05, gPx * 16.0); vec3 c = mix(c1, mix(c1 * 0.42, c2 * 0.7, 0.25 * d.h2), alt * 0.8);
  float petal = t - 0.30 - 0.24 * sqrt(max(0.0, 1.0 - pn * pn)); c = mix(c, c2, smoothstep(px, -px, petal) * step(0.16, t)); gold = smoothstep(0.012 + px, 0.004, abs(petal));
  float zig = 0.66 + 0.07 * abs(fract(th / PI2 * 32.0) - 0.5) * 2.0; c = mix(c, c2 * 0.9, smoothstep(zig - px, zig + px, t)); c = mix(c, c1 * 0.35, band(t, 0.80, 0.905, px)); gold = max(gold, max(band(t, 0.785, 0.80, px), band(t, 0.905, 0.925, px))); gold = max(gold, band(t, 0.955, 1.1, px)); gold = max(gold, 0.8 * smoothstep(0.02 + px, 0.0, abs(t - zig)));
  if (gPx < 0.012) { float k = floor(t * 22.0), g = th / PI2 * 32.0 + 0.5 * mod(k, 2.0); vec2 b = vec2((fract(g) - 0.5) * PI2 / 32.0 * rr, (fract(t * 22.0) - 0.5) / 22.0 * R) / R; float bt = smoothstep(0.0075 + px, 0.0075 - px, length(b)) * band(t, 0.20, 0.40, px); gold = max(gold, 0.8 * bt);
    gold = max(gold, stitch(th, t, 0.52, 96.0, 0.005, px)); gold = max(gold, stitch(th, t, 0.765, 128.0, 0.005, px)); gold = max(gold, stitch(th, t, 0.938, 160.0, 0.006, px)); c = mix(c, c1 * 0.18, 0.8 * max(smoothstep(0.008 + px, 0.003, abs(t - 0.776)), smoothstep(0.012 + px, 0.004, abs(petal - 0.022))));
    float fl = length(vec2((fract(th / PI2 * 32.0) - 0.5) * PI2 / 32.0 * t, t - 0.745)) - 0.012 * (1.0 + 0.4 * cos(5.0 * atan(t - 0.745, (fract(th / PI2 * 32.0) - 0.5) * 0.19 * t))); c = mix(c, c1 * 1.1, smoothstep(px, -px, fl)); }
  glint = 0.0; for (int k = zero(); k < 3; k++) { float n = k == 0 ? 16.0 : k == 1 ? 32.0 : 16.0, at = k == 0 ? 0.45 : k == 1 ? 0.853 : 0.60, of = k == 2 ? 0.0 : 0.5, sz = k == 0 ? 0.040 : k == 1 ? 0.034 : 0.026; float g = th / PI2 * n + of, cell = floor(g); vec2 m = vec2((fract(g) - 0.5) * PI2 / n * rr, rr - at * R) / R; float dm = length(m);
    float h = hash(vec2(cell + 7.0, float(k) * 13.0 + floor(d.h1 * 50.0))), tw = pow(0.5 + 0.5 * cos(d.yaw * 3.0 + h * PI2 + gB * 0.8), 10.0); gold = max(gold, smoothstep(px, -px, abs(dm - sz * 1.35) - sz * 0.22)); glint = max(glint, smoothstep(sz + px, sz - px, dm) * (0.10 + 2.0 * tw)); c = mix(c, vec3(0.5, 0.52, 0.6) * 0.25, smoothstep(sz + px, sz - px, dm)); }
  { float far = smoothstep(0.008, 0.024, gPx); gold *= 1.0 - 0.5 * far; glint *= 1.0 - 0.45 * far; }   // from high up the gold and the mirrors would wash the colour out
  return c;
}
vec3 disc(vec2 p, out float a) {   // the rings at full speed: only their colours are left, drawn round in long arcs
  float r = length(p), rr = r - gRad, i, id; who(p, i, id); float th = atan(p.y, p.x) - gA[int(i)], x = (rr - ringR(i)), ax = abs(x); vec2 rc = ringCloth(i); vec3 c1 = cloth(rc.x), c2 = cloth(rc.y);
  float wide = mix(1.15, 1.55, gBlur), body = smoothstep(wide, wide - 0.25, ax); vec3 c = mix(c1, c1 * 0.4, smoothstep(0.35, 0.05, ax)); c = mix(c, c2, band(ax, 0.62, 0.86, 0.04)); c = mix(c, vec3(1.0, 0.6, 0.2), 0.8 * band(ax, 0.93, 0.99, 0.02));
  float N = ringN(i), sec = floor(rr * 14.0), f = noise(vec2(rr * 34.0, 3.0 + 2.0 * sin(th))), arc = hash(vec2(sec, i)), tail = fract(-ringDir(i) * th / PI2 * floor(1.0 + 3.0 * arc) + arc * 7.0); c *= (0.12 + 1.5 * f * f) * mix(1.0, 0.25, smoothstep(1.05, 1.42, ax));
  c += vec3(1.0, 0.86, 0.62) * step(0.72, arc) * pow(tail, 5.0) * 2.2 * smoothstep(0.5, 0.1, abs(fract(rr * 14.0) - 0.5)); a = body; return c * (0.75 + 0.4 * noise(vec2(th * N / PI2, i)));
}
vec3 lantern(vec2 p) {   // in a pause a few lanterns between the rings keep the ground readable
  float k = max(uQuiet, 0.35 * uSlow), s = 0.0; if (k < 0.01) return vec3(0.0); float a = atan(p.y, p.x), r = length(p); for (int j = 0; j < 2; j++) { float n = j == 0 ? 5.0 : 9.0, R = j == 0 ? 8.5 : 14.2, id = floor(a / PI2 * n + 0.5 - 0.3 * float(j)) + 0.3 * float(j), A = id / n * PI2; vec2 q = p - R * vec2(cos(A), sin(A)); s += (0.8 + 0.2 * noise(vec2(uTime * 1.3, id + 20.0 * float(j)))) / (1.0 + 0.55 * dot(q, q)); } return vec3(1.0, 0.50, 0.17) * s * k * 1.5;
}
float pop() { return 1.0 - smoothstep(0.06, 0.50, gK1.y / gBeat); }   // up with the kick at once, down over half a beat
vec4 render(vec2 jit) {
  vec3 ro, f, r, u; float z; camera(ro, f, r, u, z); vec2 uv = (gl_FragCoord.xy + jit - 0.5 * uRes) / uRes.y * 2.0; vec3 rd = normalize(f * z + r * uv.x + u * uv.y);
  float flick = 0.88 + 0.12 * noise(vec2(uTime * 5.0, 1.0)), dark = 1.0 - 0.45 * uQuiet;
  float kLamp = (0.50 + 1.7 * uStage + 0.35 * uHold) * flick * dark, kTop = (0.10 + 0.95 * uTop + 0.10 * uFlash + 0.55 * uHoldLead + 0.25 * gBig) * dark, kL = 0.05 + 1.1 * uLeft, kR = 0.05 + 1.1 * uRight, kBack = 0.05 + 0.9 * uBack;
  { float roll = 0.85 * smoothstep(0.25, 0.6, texelFetch(uSim, ivec2(1, 0), 0).w) * (1.0 - gBig); kLamp = mix(kLamp, 1.0, roll); kTop = mix(kTop, 0.40, roll); kL = mix(kL, 0.35, roll); kR = mix(kR, 0.35, roll); kBack = mix(kBack, 0.3, roll); }   // the drum roll of a build turns the rings, it does not flicker the ground
  { vec4 hl = texelFetch(uSim, ivec2(5, 0), 0); float s = 0.9 * gBig; kLamp = mix(kLamp, (0.35 + 0.55 * hl.y) * flick, s); kTop = mix(kTop, 0.10 + 0.30 * hl.z, s); kL = mix(kL, 0.05 + 0.75 * hl.w, s); kR = mix(kR, 0.05 + 0.75 * hl.w, s); kBack = mix(kBack, 0.25, s); }   // after a drop the energy is in the skirts, the lamps hold still
  kLamp *= 1.0 - 0.72 * gFlame; kTop *= 1.0 - 0.82 * gFlame; kL *= 1.0 - 0.85 * gFlame; kR *= 1.0 - 0.85 * gFlame; kBack *= 1.0 - 0.7 * gFlame;   // by the light of the small flames
  float wave = uStreakSeed - floor(uStreakSeed / 9.0) * 9.0;
  float t = max((2.12 - ro.y) / min(rd.y, -1e-3), 0.0), tg = -ro.y / min(rd.y, -1e-3); if (ro.y < 2.12) t = 0.02; bool hit = false; gCell = vec2(-1.0); float h = 1.0;
  if (gBlur < 0.98) for (int k = zero(); k < 64; k++) { vec3 p = ro + rd * t; h = map(p); if (h < 0.0012 * t) { hit = true; break; } t += h; if (t > tg) break; }
  t = hit ? t : tg; vec3 p = ro + rd * t; gPx = 2.0 * t / (z * uRes.y); float rad = length(p.xz), ringF = ringAt(p.xz), ring = clamp(floor(ringF + 0.5), 0.0, 8.0);
  float lit = smoothstep(gLit + 0.7, gLit - 0.7, ringF), stre = 0.9 * uStreak * exp(-2.0 * (ringF - wave) * (ringF - wave)); vec3 L = normalize(vec3(0, LAMP, 0) - p), warm = vec3(1.0, 0.62, 0.27); float fall = 1.0 / (1.0 + 0.012 * rad * rad); vec3 col = vec3(0.0); float al = 0.0;
  if (hit) {
    int part = gPart; vec3 q = gQ; Dancer d = gD; vec3 n = normal(p, max(0.004, gPx * 0.6)); float glint = 0.0, gold = 0.0; vec3 c; vec2 rc = ringCloth(ring); if (d.h1 > 0.92) rc = ringCloth(floor(d.h1 * 97.0));
    if (part == 1) { c = skirtCol(q, d, ring, glint, gold); if (uView > 2.5 && gBlur > 0.03) for (int k = 1 + zero(); k < 4; k++) { float g1, g2, w = gBlur * 0.20 * float(k); vec3 q2 = vec3(rot(w) * q.xz, 0.0).xzy; c += skirtCol(q2, d, ring, g1, g2); glint += g1; gold += g2; if (k == 3) { c /= 4.0; glint /= 3.0; gold /= 4.0; } } if (dot(n, rd) > 0.0) n = -n; if (n.y < 0.0) c *= 0.4; } else if (part == 2) { c = d.man > 0.5 ? vec3(0.8, 0.74, 0.66) : cloth(rc.y); if (abs(q.x * 0.8 + (q.y - 1.2) * 0.8) < 0.07) { c = cloth(rc.x + 1.0); gold = 0.3; } }
    else if (part == 3 || part == 5) { c = vec3(0.36, 0.17, 0.085) * (0.8 + 0.5 * d.h2); if (part == 5 && length(vec3(abs(q.x), q.y, q.z) - gHand) < 0.12) gold = 0.7; if (part == 5 && abs(q.x) < 0.37 && q.y < 1.5 + gHand.y * 0.1) c = d.man > 0.5 ? vec3(0.8, 0.74, 0.66) : cloth(rc.y); } else if (part == 4) { c = d.man > 0.5 ? cloth(rc.x) * (0.7 + 0.3 * sin(q.y * 90.0 + q.x * 30.0)) : vec3(0.030, 0.020, 0.022); if (d.man < 0.5) { float g = abs(length((q - vec3(0, 1.62, -0.14)).xz) - 0.058); if (g < 0.028) c = mix(vec3(1.0, 0.22, 0.01), vec3(1.0, 0.55, 0.05), step(0.5, fract(atan(q.x, q.z + 0.14) * 2.5))); else { c *= 0.6 + 1.6 * noise(vec2(q.x * 160.0, q.z * 12.0)); float w = abs(length((q - vec3(0, 1.62, -0.02)).xz) - 0.088); if (w < 0.013 && q.z < 0.03) c = mix(vec3(0.9, 0.85, 0.75), vec3(1.0, 0.40, 0.03), step(0.5, fract(atan(q.x, q.z + 0.02) * 3.5))); } } }
    else if (part == 6) c = mod(floor(length(q - gTip) * 14.0), 2.0) < 0.5 ? vec3(1.0, 0.5, 0.05) : vec3(0.9, 0.05, 0.3); else if (part == 7) c = vec3(0.5, 0.35, 0.25); else { c = vec3(0.65, 0.36, 0.09); lit = 1.0; }
    c = mix(c, mix(vec3(0.95, 0.44, 0.08), vec3(0.95, 0.30, 0.03), gBig), gold * mix(0.75, 0.6, gBig)); float sh = part == 8 ? 1.0 : shade(p, 1.0), nl = dot(n, L), ao = part == 1 ? (0.55 + 0.45 * smoothstep(0.1, 0.5, length(q.xz))) * folds(q, d) : 1.0;
    float back = part == 1 ? 0.35 : 0.0; vec3 e = warm * kLamp * 2.3 * fall * sh * (sat(nl) + back * sat(-nl) + 0.06);
    e += vec3(1.0, 0.86, 0.68) * kTop * (0.35 + 0.65 * sat(n.y)) * 1.15; e += vec3(1.0, 0.16, 0.48) * kL * sat(dot(n, normalize(vec3(-1.0, 0.55, 0.2)))) + vec3(0.12, 0.70, 1.0) * kR * sat(dot(n, normalize(vec3(1.0, 0.55, -0.2)))) + vec3(1.0, 0.50, 0.12) * kBack * sat(dot(n, normalize(vec3(p.x, 6.0, p.z) * vec3(1, 0.4, 1))));
    if (gFlame > 0.01) { vec3 v = flameAt(d) - p; float d2 = dot(v, v); e += vec3(1.0, 0.52, 0.18) * gFlame * 1.7 * (0.35 + 0.65 * sat(dot(n, v) / sqrt(d2 + 1e-3))) * exp(-2.0 * d2); }
    e += stre * vec3(1.0, 0.8, 0.5) * 1.6; float now = (1.0 - smoothstep(0.10, 0.45, (texelFetch(uSim, ivec2(2, 0), 0).y - gShut) * max(uBpm, 120.0) / 60.0)) * (1.0 - uSlow); e *= 1.0 + gKick * (1.25 * d.lt - (uView > 2.5 ? 0.35 : 0.45) * (1.0 - now));   /* the dim between kicks starts after the hit, so every skirt steps up on the beat */ e += lantern(p.xz) * (0.4 + 0.6 * sat(n.y)); vec3 moon = vec3(0.10, 0.16, 0.42) * (0.10 + 0.25 * sat(n.y)) * dark; e = cap3(e * mix(0.10, 1.0, lit) + moon, 0.5, mix(0.62, 0.52, gBig)) * (1.0 - 0.45 * gBig); vec3 H = normalize(L - rd); float sp = pow(sat(dot(n, H)), 24.0);
    col = c * e * ao; col += warm * gold * sp * kLamp * 2.0 * lit; col += vec3(1.0, 0.93, 0.80) * glint * (0.12 + 0.9 * kTop + 0.8 * kLamp * fall) * (0.12 + 0.88 * lit) * 0.75; if (part == 8) col += warm * 2.0 * smoothstep(0.35, 0.05, rad) * step(1.0, p.y);
    float fl = mix(uFlash, 0.8, 1.0 - smoothstep(0.6, 1.3, uDropAge));   // the first second of a drop is one long light, not a strobe
    al = (uView > 2.5 ? 0.10 : 0.16) * smoothstep(0.15, 0.7, d.wv);   // a fast skirt is soft
    if (part == 1 && gBig > 0.01) col = col * (1.0 - 0.6 * min(glowAt(ringF), 1.0)) + cap3(mix(c, glowCol(ringF) * (0.22 + 1.3 * lum(c)), 0.78) * folds(q, d) * glowAt(ringF) * (d.man > 0.5 ? 0.4 : 1.25) * (0.60 + 0.75 * fl) * (1.0 + 0.7 * d.lt) * (1.0 - 0.6 * gKick * (1.0 - now)), 0.7, 0.45);
    if (part == 1) col *= 1.0 + (uView > 2.5 ? 0.70 : 0.35 + 0.25 * gBig) * fl * (1.0 - uSlow);   // the skirt lamps hit with the lamps; more where one skirt is the whole picture
  } else if (rad < 60.0) {
    float sh = shade(p, 0.0), gr = fbm(p.xz * 1.3), fine = noise(p.xz * 22.0); vec3 c = mix(vec3(0.052, 0.034, 0.060), vec3(0.085, 0.052, 0.075), gr) * (0.50 + 0.30 * fine);
    float worn = 0.5 + 0.5 * cos((ringF) * PI2); c *= 0.8 + 0.35 * worn; float th = atan(p.z, p.x);
    if (rad < 2.7) { float w = 0.03 + gPx, k = abs(sin(th * 6.0)), pl = abs(rad - 1.15 - 0.55 * k), p2 = abs(rad - 0.75 - 0.30 * abs(cos(th * 6.0))), l = max(smoothstep(w, w * 0.4, pl), smoothstep(w, w * 0.4, p2)); l = max(l, smoothstep(w, w * 0.4, abs(rad - 1.95))); float m = smoothstep(0.17, 0.10, abs(rad - 2.25)); c = mix(c, vec3(0.40, 0.012, 0.12), 0.8 * smoothstep(0.02, -0.02, rad - 1.15 - 0.55 * k)); c = mix(c, vec3(0.5, 0.40, 0.33), l); c = mix(c, mix(vec3(1.0, 0.30, 0.01), vec3(1.0, 0.55, 0.02), noise(p.xz * 14.0)) * (0.25 + 0.35 * noise(p.xz * 30.0)), m); }
    else if (rad < 6.0) { float w = 0.03 + gPx, s1 = smoothstep(w, -w, rad - 3.05 - 0.65 * abs(sin(th * 6.0))), s2 = smoothstep(w, -w, rad - 4.4 - 0.9 * abs(cos(th * 6.0))); c = mix(c, mix(vec3(0.13, 0.036, 0.008), vec3(0.12, 0.008, 0.055), s1) * (0.55 + 0.6 * fine), 0.8 * s2); }   // wide petals of coloured powder, seen when the rings open
    float occ = 1.0, ii, id; who(p.xz, ii, id); Dancer d = dancer(ii, id); occ = mix(0.35, 1.0, smoothstep(0.3, mix(0.7, 1.5, d.fl), length(p.xz - d.c)));
    vec3 e = warm * kLamp * 3.2 * fall * sh * (0.25 + 0.75 * sat(L.y * 2.5)) + vec3(1.0, 0.8, 0.6) * kTop * 0.40 * occ + vec3(1.0, 0.16, 0.48) * kL * 0.25 * occ + vec3(0.12, 0.7, 1.0) * kR * 0.25 * occ + vec3(1.0, 0.5, 0.12) * kBack * 0.25 * occ; e *= mix(0.12, 1.0, max(lit, 0.0)); e += lantern(p.xz) * 1.3 * occ; if (gFlame > 0.01) { vec3 v = flameAt(d) - p; e += vec3(1.0, 0.50, 0.17) * gFlame * 2.6 * occ * exp(-0.9 * dot(v, v)) * smoothstep(8.8, 8.2, ringF); } e += stre * vec3(1.0, 0.7, 0.4) * 0.5 + vec3(0.10, 0.17, 0.60) * 0.45 * occ * dark;
    col = c * cap3(e, 0.4, 0.7) * smoothstep(40.0, 24.0, rad); if (gBig > 0.01 && ringF > -0.6) col += mix(cloth(ringCloth(ring).x), glowCol(ringF), 0.78) * 0.16 * glowAt(ringF) * 1.6 * smoothstep(1.42, 0.5, length(p.xz - d.c)) * smoothstep(8.8, 8.2, ringF); if (uView > 2.5 && ro.y < 6.0) al = 0.35;
  }
  if (gBlur > 0.01) { float td = (0.75 - ro.y) / min(rd.y, -1e-3); vec2 pd = (ro + rd * td).xz; float a, rr = length(pd); vec3 dc = disc(pd, a); float dl = smoothstep(gLit + 1.0, gLit - 0.6, (rr - gRad - R0) / 2.85); dc *= (warm * 0.7 * kLamp / (1.0 + 0.012 * rr * rr) + 0.22 + 0.25 * kTop + 0.25 * gBlur) * mix(0.05, 1.0, dl); a *= step(2.6, rr); col = mix(col, dc, a * smoothstep(0.0, 0.85, gBlur) * (uView > 2.5 ? 0.0 : 0.96)); }
  col *= 1.0 + gBlur * (1.0 - uSlow) * (0.95 * pow(max(gK1.w, 0.0), 0.6) * pop() - 0.12);   // the spinning rings still answer the drum
  float b = dot(vec3(0, 1.2, 0) - ro, rd); vec3 near = ro + rd * max(b, 0.0) - vec3(0, 1.2, 0); float d2 = dot(near, near); if (b < t + 0.4) col += vec3(1.0, 0.55, 0.18) * kLamp * (0.022 / (d2 + 0.02) + 0.10 / (d2 + 1.2));
  return vec4(max(col, 0.0), al);
}
void main() {
  vec4 c = vec4(0.0); vec2 j = hash2(vec2(91.0 * uSeed, 13.0 * uSeed + 3.0)); float grain = fract(52.9829189 * fract(dot(gl_FragCoord.xy, vec2(0.06711056, 0.00583715))) + uSeed); int n = 2; for (int i = zero(); i < n; i++) { float k = (float(i) + j.x) / float(n); gShut = (float(i) + grain) / float(n) * min(uDt, 0.03); dance(); pose(0.0, 0.0); c += render(vec2(k, fract(float(i) * 0.62 + j.y)) - 0.5); }
  float keep = uViewAge < 0.06 || uDropAge < 0.06 ? 0.0 : mix(uView > 2.5 ? 0.15 : mix(0.32, 0.12, gBig), 0.80 - 0.60 * pop() * (1.0 - uSlow), gBlur); c /= float(n); oCol = vec4(mix(c.rgb, min(texture(uPrev, vUv).rgb, vec3(8.0)), keep), c.a);
}
