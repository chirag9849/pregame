// strings of bulbs from the mast to the edge, sparks where the sticks meet, marigold petals after a drop
out vec3 vC;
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
void main() {
  dance(); vec3 ro, f, r, u; float z; camera(ro, f, r, u, z); int v = gl_VertexID; vec3 P = vec3(0); float size = 0.0, br = 0.0; vec3 c = vec3(1.0, 0.52, 0.17); float dark = 1.0 - 0.45 * uQuiet;
  if (v < 1200) {
    float s = float(v / 50), k = (float(v % 50) + 0.5) / 50.0, a = s / 24.0 * PI2; if (mod(s, 2.0) > 0.5) k = 0.35 + 0.65 * k; float R = 0.4 + 29.0 * k; P = vec3(cos(a) * R, mix(8.5, 5.0, k) - 5.0 * k * (1.0 - k) + 0.15 * sin(uTime * 0.7 + s), sin(a) * R);
    float run = fract(k * 2.0 - uBeatPhase * 0.25 + 0.5 * mod(s, 2.0)); br = (0.35 + 0.55 * mix(uTop, 0.3, gBig) + 0.7 * uStreak * pow(run, 6.0) + 0.5 * uHoldAir + 0.2 * gBig) * dark; br *= smoothstep(gLit + 1.6, gLit - 0.6, (R - R0) / 2.85) * 0.9 + 0.1; size = uView < 0.5 ? 0.036 : 0.05; br *= mod(float(v), 3.0) < 0.5 ? 1.0 : 0.0; size = uView > 0.5 && uView < 2.5 ? 0.085 : 0.05; if (uView > 0.5) br *= smoothstep(8.0, 17.0, length(P - ro));
  } else if (v < 1200 + 3600) {
    int j = v - 1200; float n = float(j / 10), e = float(j % 10), i = 0.0; for (int q = 0; q < NR; q++) { float N = ringN(i); if (n < N) break; n -= N; i++; }
    Dancer d = dancer(min(i, 8.0), n); vec3 h = hash3(float(j) + floor(uBeat) * 17.0); float ag = min(uBeatAge, uDropAge), on = step(uDropAge, 0.5) * step(0.5, hash(vec2(n, i))), sn = max(step(abs(i - gSnRing), 0.5), gPair * step(abs(floor(i * 0.5) - floor(gSnRing * 0.5)), 0.5) * 0.7) * step(0.03, gSnAge) * step(gSnAge, 0.8); ag = sn > 0.02 ? gSnAge - 0.03 : ag; on = max(on * uFlash, sn * gSn * 2.6 * (1.0 - gFlame) * smoothstep(0.25, 0.0, gBlur));
    vec2 w = vec2(cos(d.yaw), sin(d.yaw)); vec3 dir = normalize(h - vec3(0.5, 0.25, 0.5)); P = vec3(d.c.x, 1.75, d.c.y) + vec3(w.x, 0.0, w.y) * 0.42 + dir * (0.03 + 1.3 * (1.0 - exp(-6.0 * ag)) * (0.3 + 0.7 * hash(float(j) + 0.5))) - vec3(0, 2.0, 0) * ag * ag;
    br = on * exp(-6.0 * ag) * 9.0 * smoothstep(gLit + 0.5, gLit - 0.5, i); size = (0.022 + 0.05 * step(e, 0.5) * exp(-14.0 * ag)) * (uView < 1.5 ? 1.0 + 1.2 * sn : 1.0); c = mix(vec3(1.0, 0.72, 0.32), vec3(1.0, 0.30, 0.05), sat(ag * 4.0)); if (e < 0.5 && gFlame > 0.02) { float fk = 0.8 + 0.2 * noise(vec2(uTime * 6.0, float(j))); P = vec3(d.c.x + 0.46 * w.x, 1.50, d.c.y + 0.46 * w.y); br = gFlame * fk * (2.6 + 1.6 * uFlash) * mix(0.35, 1.0, smoothstep(gLit + 1.0, gLit - 1.0, i)); size = uView < 1.5 ? 0.075 : 0.05; c = vec3(1.0, 0.50, 0.14); }   // a small flame in every pair of hands
    if (i > 8.5) br = 0.0;
  } else if (v >= 6000) {   // embers of a pause, and the lanterns they rise from
    int j = v - 6000, l = j % 14; float o = l < 5 ? 0.0 : 1.0, m = l < 5 ? 5.0 : 9.0, A = (float(l) - 5.0 * o + 0.3 * o) / m * PI2; vec2 q = (l < 5 ? 8.5 : 14.2) * vec2(cos(A), sin(A)); float k = max(uQuiet, 0.35 * uSlow); c = vec3(1.0, 0.42, 0.10);
    if (j < 14) { P = vec3(q.x, 0.22, q.y); size = 0.13; br = 1.3 * k; } else { vec3 h = hash3(float(j)); float life = fract(uTime * (0.05 + 0.04 * h.x) + h.y); P = vec3(q.x, 0.3 + 5.0 * life, q.y) + vec3(sin(uTime * 0.4 + h.z * 20.0), 0.0, cos(uTime * 0.33 + h.x * 20.0)) * (0.2 + 1.8 * life); size = 0.035; br = 1.1 * k * sin(PI * life) * (0.6 + 0.4 * sin(uTime * 1.1 + h.z * 9.0)); c = vec3(1.0, 0.30, 0.05); }
  } else {
    float j = float(v - 4800); vec3 h = hash3(j + 5.0); float ag = uDropAge - 0.15 - h.z * 5.0, R = 27.0 * sqrt(h.x), a = h.y * PI2 + 0.2 * ag; if (uView > 1.5) R = 4.0 + 10.0 * h.x;
    if (fract(h.y * 7.0) > 0.45) ag = -1.0;
    P = vec3(cos(a) * R + 0.5 * sin(ag * 2.0 + j), 6.0 + 3.0 * h.z - 0.95 * ag, sin(a) * R + 0.5 * cos(ag * 1.7 + j)); br = ag > 0.0 && P.y > 0.05 ? (0.25 + 0.6 * uTop) * (0.4 + 0.6 * abs(sin(ag * 5.0 + j))) : 0.0; size = uView > 1.5 && uView < 2.5 ? 0.06 : 0.09; c = hash(j) < 0.7 ? vec3(1.0, 0.36, 0.02) : vec3(1.0, 0.05, 0.35);
  }
  vec3 q = P - ro; float w = dot(q, f); if (br < 0.004 || w < 0.5) { gl_Position = vec4(2, 2, 2, 1); gl_PointSize = 1.0; vC = vec3(0); return; }
  float px = size * z * uRes.y / w, S = clamp(px * 2.6, 3.0, 60.0); gl_Position = vec4(dot(q, r) * z * uRes.y / uRes.x / w, dot(q, u) * z / w, 0.0, 1.0); gl_PointSize = S; vC = c * br * min(1.0, px * px * 4.0 / (S * S)) * mix(0.75, 0.22, gBlur) * 3.0;
}
