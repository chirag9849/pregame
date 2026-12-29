// Every light of the road as a streak the length of the open shutter, its halo in the wet air and its long mirror picture in the asphalt or the water; and the fireworks over the bay.
flat out vec4 vA; flat out vec4 vC; out vec2 vE;                   // kind, width, length, depth / colour, seed / place in pixels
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
vec3 gO; mat3 gM; float gZ;
vec3 proj(vec3 P) { vec3 v = (P - gO) * gM; return vec3(v.xy / (max(v.z, 0.01) * gZ) * 0.5 * uRes.y, v.z); }
void emit(vec2 p) { gl_Position = vec4(p / (0.5 * uRes), 0.0, 1.0); }
void main() {
  gl_Position = vec4(3, 3, 3, 1); vA = vec4(0); vC = vec4(0); vE = vec2(0); world(); if (V == 1) return; camera(gO, gM, gZ);
  int q = gl_VertexID / 6, c = gl_VertexID % 6; vec2 k = c == 0 ? vec2(-1, -1) : c == 1 || c == 3 ? vec2(1, -1) : c == 2 || c == 4 ? vec2(-1, 1) : vec2(1, 1); float FP = 0.5 * uRes.y / gZ;
  if (q >= 4420) {                                                 // fireworks
    q -= 4420; int b = q / 220, s = (q % 220) / 2; bool mir = (q & 1) == 1; if (b > 2 || uDrop < 0.25 || uDropAge > 40.0 || uGentle > 0.6) return; float bps = max(uBpm, 60.0) / 60.0, ph = uBeatPhase + float(b) * 2.6;
    float a = uDropAge < 5.0 ? uDropAge - 0.10 - 0.42 * float(b) : mod(ph, 8.0) / bps, sd = (uDropAge < 5.0 ? 0.0 : floor(ph / 8.0)) * 7.0 + float(b) * 3.0 + uViewSeed; if (a < 0.0 || a > 3.2) return;
    vec3 h = hash3(sd + 0.3), n = hash3(float(s) * 1.7 + sd); float z = n.x * 2.0 - 1.0, w = n.y * 6.283; vec3 d = vec3(sqrt(1.0 - z * z) * vec2(cos(w), sin(w)), z) * (0.82 + 0.22 * n.z);
    float az = V == 2 ? 0.1 + 0.7 * (h.x - 0.3) : -0.25 + 0.85 * (float(b) + h.x) / 3.0; vec3 C = V == 2 ? gO + gM[2] * 480.0 + gM[0] * (h.x - 0.35) * 500.0 : gO + vec3(sin(az), 0, cos(az)) * 420.0; C.y = V == 2 ? 95.0 + 40.0 * h.y : 105.0 + 70.0 * h.y;
    float RR = 62.0 + 26.0 * h.z, a1 = max(a - 0.16, 0.0); vec3 A = C + d * RR * (1.0 - exp(-2.6 * a)) - vec3(0, 6.0 * a * a, 0), B = C + d * RR * (1.0 - exp(-2.6 * a1)) - vec3(0, 6.0 * a1 * a1, 0);
    if (mir) { A.y = -20.0 - A.y; B.y = -20.0 - B.y; } vec3 pa = proj(A), pb = proj(B); if (pa.z < 1.0) return; vec2 e = pa.xy - pb.xy; float L = max(length(e), 0.5), wd = mir ? 2.6 : 1.5; e /= L; vec2 pp = 0.5 * (pa.xy + pb.xy) + e * k.x * (0.5 * L + 3.0 * wd) + vec2(-e.y, e.x) * k.y * 3.0 * wd;
    vE = vec2(k.x * (0.5 * L + 3.0 * wd), k.y * 3.0 * wd); vA = vec4(mir ? 4.0 : 0.0, wd, L, pa.z); vec3 col = h.x < 0.4 ? vec3(1.0, 0.58, 0.18) : h.x < 0.7 ? MAG : TEAL * 1.6;
    vC = vec4(mix(col, vec3(1.0, 0.8, 0.55), exp(-a * 5.0)) * (mir ? 0.5 : 5.0) * exp(-a * 1.15) * (0.4 + 0.6 * step(0.35, fract(n.z * 7.0 + a * 5.0 * step(1.0, a)))), n.x); emit(pp); return;
  }
  int li = q / 10, part = q % 10; float X, Y, du, rel, r, I; vec3 col; float sh = SH, bend = hash(float(li) * 1.3);
  if (li < 240) {
    float i = float(li % 120) - 14.0; du = floor(TR) + i - TR; X = li < 120 ? -4.2 : 5.0; Y = 8.5; rel = VC; r = 0.24; if (!shore(du) || inTunnel(du)) return; float n = mod(floor(TR) + i, 128.0);
    I = (9.0 + 1.5 * past(0, li < 120 ? 0 : 3, 0.0) + 64.0 * act(0, 0.004 * max(du, 0.0))) * (1.0 - 0.65 * QT) * few(floor(TR) + i, li < 120 ? 0.0 : 1.0); if (I < 0.2) return; sh = mix(sh, 1.08, HOLD); col = mix(SOD, WARM, 0.12 * hash(n)); if (V == 2) { sh = mix(0.02, 1.08, HOLD); r = 0.50; I = 11.0 + 44.0 * act(0, 0.002 * max(du, 0.0)) + 18.0 * HOLD; I *= 1.0 - 0.4 * QT; }
  } else {
    int j = li - 240; vec4 a = car(j / 2); X = a.x + ((j & 1) == 0 ? -0.62 : 0.62); Y = a.z < 0.5 ? 0.82 : 0.68; du = a.y; rel = a.z < 0.5 ? VC - 0.75 : VC + 1.0; if (j / 2 == 100) rel = 0.0; if (!shore(du) || inTunnel(du) && V == 2) return;
    r = a.z < 0.5 ? 0.13 : 0.15; col = a.z < 0.5 ? RED : mix(WARM, vec3(0.8, 0.92, 1.0), step(0.75, a.w)); I = a.z < 0.5 ? 10.0 + 4.0 * S(3, 2).x : 10.0 + 8.0 * past(0, 2, 0.0) + 48.0 * snare(max(du, 0.0) * 0.012); I *= 1.0 - QT; if (I < 0.2) return; sh = SH * 0.8;
    if (V == 2) { sh = 0.55 + 1.6 * uEnergy + 3.0 * HOLD + 1.5 * uDrop; r = 0.55; I *= 0.55; }
  }
  if (part < 8) {
    float s0 = float(part) / 8.0, s1 = s0 + 0.125; vec3 A = W(X, Y, du + rel * sh * s0), B = W(X, Y, du + rel * sh * s1);
    float bd = HOLD * (V == 2 ? (li < 240 ? 0.0 : 3.5) : li < 240 ? 0.0 : 0.8); A += bd * vec3(sin(s0 * 2.3 + bend * 6.0 + uTime * 0.5) - sin(bend * 6.0 + uTime * 0.5), s0 * 1.4 * sin(s0 * 2.0 + bend * 9.0 + uTime * 0.4), 0) * s0; B += bd * vec3(sin(s1 * 2.3 + bend * 6.0 + uTime * 0.5) - sin(bend * 6.0 + uTime * 0.5), s1 * 1.4 * sin(s1 * 2.0 + bend * 9.0 + uTime * 0.4), 0) * s1;
    vec3 pa = proj(A), pb = proj(B); if (min(pa.z, pb.z) < 0.7) return; float rp = r * FP / pa.z, w = max(rp, 1.15); vec2 e = pb.xy - pa.xy; float L = length(e); e = L < 0.02 ? vec2(1, 0) : e / L; L = max(L, 0.02);
    vec2 h = vec2(0.5 * L + 2.4 * w, 2.4 * w) * k; emit(0.5 * (pa.xy + pb.xy) + e * h.x + vec2(-e.y, e.x) * h.y); vE = h; vA = vec4(0.0, w, L, pa.z);
    float cons = pow(min(rp / w, 1.0), 1.25), LT = L * 8.0; vC = vec4(col * I * cons * (1.0 - (li < 240 ? 0.75 * (1.0 - HOLD) : 0.75) * s0) * pow(1.0 + LT / w, 0.62) / 8.0, bend);
  } else if (part == 8) {
    vec3 p = proj(W(X, Y, du)); if (p.z < 0.7) return; float rp = clamp(r * FP / p.z * 16.0, 7.0, 300.0); vE = k * rp; emit(p.xy + vE); vA = vec4(1.0, rp, 0.0, p.z); vC = vec4(col * I * 0.013 * min(1.0, 40.0 / p.z + 0.25), bend);
  } else {
    vec3 P = W(X, -Y - 0.2, du), F = W(X, 0.0, du), p = proj(P), f = proj(F); if (p.z < 1.0) return; float hy = abs(p.y - f.y), rp = max((r * 1.5 + 0.10) * FP / p.z, 1.3), len = hy * 2.1 + 5.0;
    if (V == 2) { len = hy * 1.4 + 3.0; } vE = vec2(k.x * rp * 2.4, (k.y * 0.5 + 0.5) * len); emit(vec2(p.x + vE.x, f.y - vE.y)); vA = vec4(2.0, rp, hy + 1.0, p.z); vC = vec4(col * I * 0.13 * pow(min(r * FP / p.z / 0.9, 1.0), 0.8), bend);
  }
}
