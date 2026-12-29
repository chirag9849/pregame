// The memory of the drive. rows 0, 1: the lamp groups, one column per frame ago (stage left right top / back streak flash kick). row 2: the state. rows 3, 4: soft lamps for the windscreen (place, size / colour).
in vec2 vUv; out vec4 oCol;
// ---- the same block stands in scene, points and sim: the road, the camera, the traffic ----
// The road is a circle round the bay (radius R). A place is X (metres, plus = towards the sea), height, and du = lamps ahead of us; lamps stand on whole numbers of TR + du, one per beat.
vec4 S(int x, int y) { return texelFetch(uSim, ivec2(x, y), 0); }
const vec3 SOD = vec3(1.0, 0.40, 0.085), TEAL = vec3(0.02, 0.50, 0.58), MAG = vec3(1.0, 0.045, 0.36), WARM = vec3(1.0, 0.70, 0.40), RED = vec3(1.0, 0.030, 0.012);
float R, SP, TR, T0, VC, BR, DIN, DOUT, SH, HOLD, SLW, QT, LIT, FAST; int V;
void world() {
  V = int(uView + 0.5); vec4 a = S(0, 2), b = S(1, 2), c = S(2, 2), e = S(5, 2);
  T0 = a.x; SP = a.z; R = b.x; BR = b.y; DIN = b.z; DOUT = b.w; SH = c.x; HOLD = c.y; LIT = c.z; QT = e.x; SLW = e.y; TR = T0; VC = 1.0; FAST = S(15, 2).x;
  if (V == 2) { VC = 0.125; TR = T0 * VC; SP = 24.0; R = mix(450.0, 800.0, BR); DIN = DOUT = 999.0; }
}
vec3 W(float X, float y, float du) { float th = du * SP / R, r = R - X; return vec3(R - r * cos(th), y, r * sin(th)); }
vec3 inv(vec3 p) { vec2 q = vec2(p.x - R, p.z); return vec3(R - length(q), p.y, atan(p.z, R - p.x) * R / SP); }
float bang();
void camera(out vec3 ro, out mat3 M, out float zoom) {
  float t = uTime, sd = fract(uViewSeed * 0.137), still = max(SLW, QT); vec3 f;
  if (V == 2) { float a = 0.05 * t + sd * 6.3; ro = W(66.0 + 24.0 * sin(a), 62.0 + 16.0 * sin(a * 0.7 + 1.0) - 22.0 * uBuild, -1.5); f = normalize(W(30.0 + 12.0 * sin(a * 0.6), 6.0, 7.0) - ro); zoom = 0.60 - 0.08 * uBuild; }
  else if (V == 3) { float p = 0.05 + 0.012 * sin(t * 0.21); ro = vec3(-1.12 + 0.05 * sin(t * 0.17), 0.46 + 0.05 * sin(t * 0.13), -0.75); f = normalize(vec3(-0.13 + 0.03 * sin(t * 0.11), p, 1.0)); zoom = 0.62; }
  else { float y = 0.085 + 0.03 * sin(t * 0.09 + sd * 6.0) + 0.36 * still * (V == 0 ? 1.0 : 0.4); ro = vec3(-2.6, V == 0 ? 1.45 : 1.30, 0.0); f = normalize(vec3(y, V == 0 ? 0.085 : 0.05, 1.0)); zoom = V == 0 ? 0.60 - 0.05 * uBuild + 0.05 * S(15, 2).x : 0.44; }
  float b = bang(); if (V == 2) zoom *= 1.0 - 0.030 * b; else { f = normalize(f - vec3(0, 0.016 * b, 0)); ro.y -= 0.04 * b; }   // the springs take the kick
  vec3 r = normalize(cross(vec3(0, 1, 0), f)); M = mat3(r, cross(f, r), f);
}
float past(int row, int ch, float ago) { return texelFetch(uSim, ivec2(int(clamp(ago * 60.0, 0.0, 126.0)), row), 0)[ch]; }   // a lamp group, that many seconds ago
// The score of the beat: every hit of the lights goes to ONE place, the next hit to another (0 street lamps, 1 a group of houses, 2 neon / left cables, 3 the far shore and the boats, 4 lines up the towers / all cables). d = seconds later, so light can travel.
float act(int k, float d) { vec4 a = S(8 + k, 2); float t = a.x - max(d, 0.0); return t < 0.0 ? 0.0 : a.y * exp(-t * mix(5.2, 1.1, SLW)); }
// The hit itself, for the wet road and the springs of the car: up in one frame, gone before the next beat. bangCol = the light of the place that was hit.
float bang() { vec4 n = S(16, 2); return n.z * exp(-n.y * mix(8.0, 3.6, SLW)) * mix(1.0, min(1.0, (n.y + 0.017) / 0.05), SLW) * mix(1.0, 0.55, SLW); }
vec3 bangCol() { int k = int(S(16, 2).w + 0.5); return k == 0 ? SOD * 1.2 : k == 1 ? WARM * 0.8 : k == 2 ? MAG * 1.0 : k == 3 ? TEAL * 1.5 : vec3(0.42, 0.50, 1.25); }
float bangAt(float x) { int k = int(S(16, 2).w + 0.5); return k == 0 || k == 4 ? 1.0 : 0.35 + 0.95 * smoothstep(-0.5, 0.5, k == 3 ? x : -x); }   // x = -1 left .. 1 right: houses and neon light the left, the far shore the right
float snare(float d) { vec4 a = S(13, 2); float t = a.x - max(d, 0.0); return t < 0.0 ? 0.0 : a.y * exp(-t * 5.0); }
float few(float u, float side) { return V == 2 || mod(u + 2.0 * side, 4.0) < 0.5 ? 1.0 : 1.0 - SLW; }   // slow songs: only every fourth lamp is lit
float ringOn(float u) { vec4 a = S(7, 2); float k = a.w - u; return k > -0.05 ? 0.42 + 2.1 * exp(-max(k, 0.0) * 1.3) * exp(-a.z * 4.0) : 0.05; }   // tunnel rings up to the front are lit, the newest the brightest
// Traffic. x = X, y = du, z = own side 0 / oncoming 1, w = seed. 0..35 ours, 36..67 oncoming (one passes on every second beat), 68..99 oncoming far lane, 100 the taxi in front.
vec4 car(int i) {
  float n = float(i), h = hash(n + 0.5);
  if (i == 100) return vec4(-2.6, V == 2 ? 5.0 : 1.35 + 0.30 * sin(uTime * 0.13) + 0.5 * SLW, 0.0, 0.3);
  if (i < 36) return vec4(V == 2 && h > 0.5 ? -2.7 : -6.2, mod((n + 0.7 * h) * 128.0 / 36.0 + (0.75 - VC) * T0, 128.0) - 14.0, 0.0, h);
  if (i < 68) return vec4(2.7, mod(4.0 * (n - 36.0) + 2.0 - (1.0 + VC) * T0 + 14.0, 128.0) - 14.0, 1.0, h);
  return vec4(6.2, mod(4.0 * (n - 68.0) + 3.4 * h - (1.0 + VC) * T0, 128.0) - 14.0, 1.0, h);
}
bool shore(float du) { float th = du * SP / R; return th > -0.80 && th < 2.45; }   // beyond this the bay opens to the sea
bool inTunnel(float du) { return DIN < 90.0 && du > DIN && du < DOUT; }
// ---- end of the block ----
void lamp(int i, out vec3 P, out vec3 c, out float r) {
  P = vec3(0, -99, 0); c = vec3(0); r = 0.5; bool tun = DIN < 90.0; float fl = floor(TR);
  if (i < 20) { int k = i / 2; float du = fl + float(k) - TR, s = (i & 1) == 0 ? -4.0 : 5.0; if (du * SP < 1.0) return; P = W(s, 8.5, du); c = SOD * (0.75 + 0.3 * past(0, 0, 0.0) + 2.0 * act(0, 0.004 * du)) * few(fl + float(k), float(i & 1)) * (1.0 - 0.5 * QT) * (inTunnel(du) ? 0.0 : 1.0); }
  else if (i < 44) { int k = i - 20, side = k & 1; k /= 2; vec4 a = car(k < 1 ? 100 : k < 5 ? k * 7 : 35 + k - 4); if (k > 4) { for (int j = 0; j < 32; j++) { vec4 q = car(36 + j); if (q.y > float(k - 5) * 4.0 && q.y <= float(k - 5) * 4.0 + 4.0) a = q; } }
    if (a.y * SP < 2.0 || a.y > 34.0) return; P = W(a.x + (side == 0 ? -0.65 : 0.65), 0.75, a.y); c = a.z < 0.5 ? RED * 0.9 : WARM * (0.55 + 2.4 * snare(0.0)); c *= 1.0 - QT; c *= mix(0.22, 1.0, smoothstep(12.0, 2.0, a.y)); r = 0.35; }
  else if (i < 56) { float k = float(i - 44), du = floor(TR + 0.5) + floor(k / 2.0) + 0.5 * mod(k, 2.0) - TR; if (du * SP < 1.0) return; float h = hash(mod(floor(TR + 0.5) + k, 1024.0) + 3.0); P = W(-11.0, 4.0 + 5.0 * h, du); c = (h < 0.4 ? MAG : h < 0.75 ? TEAL * 1.4 : vec3(0.5, 0.1, 1.0)) * (0.22 + 2.2 * act(2, 0.02 * du)) * (tun ? 0.0 : 1.0) * (1.0 - 0.9 * BR); r = 0.9; }
  else if (i < 96) { int q = i - 56; if (tun) { float m = uBuild > 0.6 ? 2.0 : 1.0; float du = (floor(TR * m) + 1.0 + float(q / 5)) / m - TR, a = 0.45 + 0.56 * float(q % 5); if (!inTunnel(du) || du * SP < 1.0) return; P = W(8.2 * cos(a), 0.6 + 8.2 * sin(a), du); float ru = TR + du, c3 = mod(floor(ru * m + 0.5), 3.0); c = (c3 < 0.5 ? vec3(0.42, 0.05, 1.0) * 1.3 : c3 < 1.5 ? vec3(1.0, 0.01, 0.30) * 1.3 : vec3(0.0, 0.62, 0.66) * 1.2) * 1.5 * (0.22 + ringOn(ru)) * mix(1.0, 0.30, smoothstep(0.8, 3.5, du)); }
    else if (q > 15) { if (uDropAge > 5.0 || uGentle > 0.6) return; float n = float(q), b = float(q % 3), a = uDropAge - 0.05 - 0.45 * b; if (a < 0.0) return; vec3 h = hash3(n + 0.4), e = hash3(b + 5.0); float w = h.x * 6.283; vec2 d = vec2(cos(w), sin(w)) * (0.45 + 0.75 * h.y) * (1.0 - exp(-2.4 * a)) * 120.0; P = vec3(-150.0 + 170.0 * b + d.x, 120.0 + 40.0 * e.y + d.y - 7.0 * a * a, 330.0); c = (b < 0.5 ? WARM : b < 1.5 ? MAG * 1.3 : TEAL * 1.6) * 1.5 * exp(-a * 0.9); r = 0.5; }
    else { float k = float(q), sg = q < 8 ? -1.0 : 1.0, w = 1.0 + 1.25 * mod(k, 8.0), du = (floor(TR / 8.0) + 1.0) * 8.0 - TR; P = W(12.0 * sg, 6.0 + 7.0 * w, du - 0.10 * (10.0 - w)); if (du * SP < 9.0) return; c = mix(TEAL * 1.3, MAG, hash(w)) * BR * (0.05 + 0.9 * act(4, w * 0.02) + (q < 8 ? 0.9 * act(2, w * 0.02) : 0.0)); r = 0.3; } }
}
void main() {
  ivec2 g = ivec2(gl_FragCoord.xy); float dt = clamp(uDt, 0.0, 0.05);
  if (g.y < 2) { if (g.x > 0) { oCol = texelFetch(uSim, g - ivec2(1, 0), 0); return; }
    vec4 n = g.y == 0 ? vec4(uStage, uLeft, uRight, uTop) : vec4(uBack, uStreak, uFlash, uKick); oCol = max(n, texelFetch(uSim, g, 0) * exp(-dt / mix(0.14, 0.6, uSlow))); return; }
  world();
  if (g.y > 2) {
    vec3 ro, P, c; mat3 M; float z, r; oCol = vec4(9, 9, 0, 0); if (g.x > 95 || V != 1) return; camera(ro, M, z); lamp(g.x, P, c, r); vec3 v = (P - ro) * M; if (v.z < 0.8 || c.r + c.g + c.b < 0.001) return;
    float f = 1.0 / (z * v.z), rad = 0.050 + r * f * 0.8 + 0.028 * hash(float(g.x)) + 0.5 * f; rad = min(rad * (1.0 + 0.45 * SLW) * (1.0 - 0.65 * HOLD), 0.42 - 0.27 * HOLD);
    if (g.y == 3) oCol = vec4(v.xy * f, rad, v.z); else oCol = vec4(c * 0.85 * pow(0.105 / rad, 1.5), 0); return;
  }
  vec4 o = texelFetch(uSim, g, 0); float drm = uDrums, slow = uSlow, quiet = uQuiet; bool fresh = S(0, 2).z < 1.0;
  float db = mod(uBeatPhase - S(0, 2).y + 4096.0, 4096.0); if (db > 0.5) db = 0.0; float rate = S(0, 2).w, dT = db * rate;
  float up = S(1, 2).z > 90.0 ? 0.0 : 1.0; bool drop = uDropAge < 0.12, party = drm > 0.5 && slow < 0.5 && quiet < 0.5;
  if (g.x == 0) {
    float to = mix(mix(0.5, 1.0, max(drm, step(0.05, uBuild))), 0.30, slow) * (1.0 - quiet); o.w += (to - o.w) * (1.0 - exp(-dt / (to < o.w ? 1.6 : 0.7)));
    float half_ = db / max(dt, 0.001) < 0.72 * uBpm / 60.0 ? 1.0 : 0.0, e = half_ > 0.5 ? fract(uBeatPhase - o.x + 0.5) - 0.5 : mod(uBeat + uPhase - o.x + 1.0, 2.0) - 1.0;
    if (party && uBpm > 1.0) dT += clamp(e * (1.0 - exp(-dt * 2.5)), -0.4 * db, 0.8 * db);
    o.x = mod(o.x + dT, 1024.0); o.y = uBeatPhase;
    float sp = mix(12.0 + 9.0 * uEnergy * drm + 11.0 * max(uDrop, S(15, 2).x) + 5.0 * uBuild, 14.0, slow); if (fresh) { o.z = sp; o.w = to; } o.z += (sp - o.z) * (1.0 - exp(-dt / 1.3)); if (drop && uGentle < 0.6) o.z = max(o.z, 26.0);
  } else if (g.x == 1) {
    if (o.x < 1.0) o = vec4(450, 0, 999, 999);
    if (drop && uGentle < 0.6 && slow < 0.5) { o.y = 1.0; o.x = 800.0; o.z = 999.0; o.w = 999.0; }
    if (S(15, 2).x < 0.3 && uDropAge > 1.5 && (uDrop < 0.22 || drm < 0.5)) o.y = max(0.0, o.y * exp(-dt / 1.0) - 0.03 * dt);
    if (o.z < 90.0) { o.z = max(o.z - dT, -50.0); o.w = min(o.w, 900.0) - (o.w < 90.0 ? dT : 0.0); if (uBuild < 0.04 && o.w > 90.0) o.w = 3.0; if (o.w < 0.0) o.zw = vec2(999.0); }
    else if (uBuild > 0.10 && slow < 0.5 && uDropAge > 4.0) { o.z = 3.5 + (1.0 - fract(S(0, 2).x)); o.w = 900.0; }
    float rr = o.z < 0.0 ? 2500.0 : mix(450.0, 800.0, o.y); o.x += (rr - o.x) * (1.0 - exp(-dt / 1.2));
  } else if (g.x == 2) {
    float sh = 0.02 + 0.03 * uEnergy + 0.13 * max(uDrop, S(15, 2).x) + 0.05 * uBuild + 0.7 * uHold; o.x += (sh - o.x) * (1.0 - exp(-dt / 0.25)); o.y += (uHold - o.y) * (1.0 - exp(-dt / 0.6));
    float li = 0.17 + 0.12 * uEnergy + 0.36 * uDrop + 0.12 * quiet; li *= 1.0 - 0.6 * uBuild * step(uDropAge, 900.0); o.z += (li - o.z) * (1.0 - exp(-dt / (uDropAge < 2.0 ? 0.5 : 2.0)));
    o.w = mod(o.w + dt * mix(1.0, 0.55, slow) * (1.0 - quiet), 5400.0);
  } else if (g.x == 3) { o = max(vec4(uStage, uLeft, uRight, uTop), o * exp(-dt / mix(0.15, 0.6, slow))); }
  else if (g.x == 4) { o = max(vec4(uBack, uStreak, uFlash, 0.0), o * exp(-dt / mix(0.15, 0.6, slow))); }
  else if (g.x == 5) { o.x += (quiet - o.x) * (1.0 - exp(-dt / 1.5)); o.y += (slow - o.y) * (1.0 - exp(-dt / 2.0)); }
  else if (g.x == 6) { o.x = drop ? 1.0 : o.x * exp(-dt / 0.9); if (S(1, 2).z < 0.5) o.y = 1.0; else if (uDropAge > 1.0) o.y = 0.0; }
  else if (g.x >= 7 && g.x <= 17) {
    vec4 h = S(7, 2), n = S(16, 2), n2 = S(17, 2); bool rise = uFlash > 0.15 && (h.y <= 0.15 || uFlash > h.y + 0.2), hr = rise && h.z > 0.10, tick = uBpm > 1.0 ? abs(uBeat - n2.x) > 0.5 && max(uFlash, uKick) > 0.12 : rise, hit = tick && n.y > 0.30 && quiet < 0.5; float cnt = n.x + 1.0;
    int A[8] = int[8](0, 1, 3, 2, 0, 4, 3, 1), B[8] = int[8](0, 4, 3, 1, 0, 2, 3, 4), ci = int(mod(cnt, 8.0)), kind = mod(floor(cnt / 8.0), 2.0) < 0.5 ? A[ci] : B[ci];   // never the same side twice running
    if (g.x == 7) { o.y = uFlash; o.z = min(o.z + dt, 99.0); if (hr) { o.z = 0.0; float r = o.w - S(0, 2).x; r = r < 0.0 || r > 3.8 ? 0.7 : r + 0.75; o.w = S(0, 2).x + r; } }
    else if (g.x == 16) { o.y = min(o.y + dt, 99.0); if (hit) { o = vec4(mod(cnt, 1024.0), 0.0, 0.45 + 0.55 * max(uFlash, uKick), float(kind)); } }
    else if (g.x == 17) { o.x = uBeat; }
    else if (g.x <= 12) { if (fresh) o = vec4(99, 0, 0, 0); o.x = min(o.x + dt, 99.0); if (hit && g.x - 8 == kind || drop) { o.x = 0.0; o.y = 0.35 + 0.75 * max(uFlash, 0.8 * step(0.12, uKick)); o.z = mod(cnt, 97.0); } }
    else if (g.x == 13) { if (fresh) o = vec4(99, 0, 0, 0); o.x = min(o.x + dt, 99.0); if (uSnareAge < 0.10 && uFlash > 0.10 && o.x > 0.35) { o.x = 0.0; o.y = 0.4 + 0.7 * uFlash; o.z = mod(o.z + 1.0, 97.0); } }
    else if (g.x == 14) { if (fresh) o = vec4(9, 8, 1, 1.7); o.x = min(o.x + dt, 60.0); bool go = quiet < 0.5 && (slow > 0.5 ? o.x > 9.0 : S(13, 2).x < 0.05 && o.x > 3.2 || o.x > 14.0); if (go) o = vec4(0.0, o.x, mod(o.z + 1.0, 512.0), slow > 0.5 ? 3.2 : 0.95); }
    else if (g.x == 15) { float to = drm > 0.5 && slow < 0.5 && uGentle < 0.6 && uDropAge * max(uBpm, 60.0) / 60.0 < 32.0 ? 1.0 : 0.0; o.x += (to - o.x) * (1.0 - exp(-dt / (to > o.x ? 0.25 : 1.6))); }
  }
  oCol = o;
}
