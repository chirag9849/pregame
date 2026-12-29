// name: Night drive
// views: 4
// sim: 128 5
// points: 30480
// mode: triangles
// A wet sea-front road at night, driven at the speed of the music. One lamp passes overhead on every beat, because the lamps stand on the beats of the road itself.
// Buildings are traced box by box along the curve of the bay; wet ground traces them a second time. All lamps, tail lights and trails are drawn in points.*.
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
float PX;                                                          // metres one pixel covers at 1 m
float SEA;
float sbox(vec2 p, vec2 b) { vec2 q = abs(p) - b; return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0); }
float seg(vec2 p, vec2 a, vec2 b) { vec2 q = p - a, e = b - a; return length(q - e * sat(dot(q, e) / dot(e, e))); }
vec3 roofs(float h) { return h < 0.35 ? TEAL : h < 0.65 ? MAG : h < 0.85 ? SOD : vec3(0.35, 0.10, 1.0); }

// ---- sky: black above, the glow of the city on low cloud, searchlights when the drop is open
vec3 sky(vec3 rd) {
  float y = max(rd.y, 0.0), az = atan(rd.x, rd.z); vec3 c = SOD * 0.050 * exp(-y * 11.0) + vec3(0.003, 0.020, 0.028) * exp(-y * 4.0) + vec3(0.0004, 0.0010, 0.0018);
  vec2 q = rd.xz / (y + 0.10); float cl = fbm(q * 0.55 + vec2(uTime * 0.012, 3.0)); c += (SOD * 0.030 * exp(-y * 5.0) + TEAL * 0.012) * smoothstep(0.45, 0.85, cl) * (0.6 + 0.9 * S(3, 2).x) * exp(-y * 1.2);
  float on = smoothstep(0.1, 0.6, BR) * (1.0 - SLW); if (on > 0.02 && V != 2) for (int i = 0; i < 6; i++) { float n = float(i), a = 0.42 * sin(uTime * (0.16 + 0.05 * hash(n)) + n * 2.4) , a0 = -0.75 + 0.36 * n, d = az - a0 - y * tan(a), w = 0.010 + 0.045 * y;
    c += mix(vec3(0.55, 0.85, 1.0), i % 3 == 1 ? MAG : TEAL * 1.5, 0.45) * exp(-d * d / (w * w)) * exp(-y * 1.7) * on * (0.05 + 0.35 * past(1, 1, 0.05 * n) + 0.75 * act(3, 0.04 * n)); }
  float md = length(rd - normalize(vec3(0.56, 0.36, 0.80))); c += vec3(1.0, 0.86, 0.66) * (1.0 - 0.6 * BR) * (0.55 * smoothstep(0.021, 0.015, md) * (0.45 + 0.75 * noise(rd.xy * 110.0 + 3.0)) + 0.055 * exp(-md * 16.0) + 0.012 * exp(-md * 4.0)) * (1.0 - 0.6 * smoothstep(0.5, 0.8, cl));
  return c;
}

// ---- the city: boxes in three rows along the outside of the road, cell by cell
struct Hit { float t; vec2 f; float id; float top; float H; float wd; float row; };
float coff() { return 13.0 + 165.0 * BR; }
bool city(vec3 ro, vec3 rd, int N, inout Hit h) {
  vec2 o = vec2(ro.x - R, ro.z), d = rd.xz; float dd = max(dot(d, d), 1e-5), A = R + coff(), b = dot(o, d) / dd, c = (dot(o, o) - A * A) / dd, t = -b + sqrt(max(b * b - c, 0.0));
  for (int i = 0; i < N; i++) {
    t += 0.05; if (t > h.t) return false; vec3 p = ro + rd * t; if (p.y > 175.0 && rd.y > 0.0 || p.y < SEA - 1.0) return false;
    float X = R - length(vec2(p.x - R, p.z)), j = floor((-X - coff()) / 28.0); if (j > 2.5) return false; j = max(j, 0.0);
    float th = atan(p.z, R - p.x), u = floor(TR + th * R / SP), du = u + 0.5 - TR, tc = du * SP / R, cs = cos(tc), sn = sin(tc), rc = R + coff() + 28.0 * (j + 0.5);
    vec2 er = vec2(-cs, sn), et = vec2(sn, cs), lo = vec2(dot(o, er) - rc, dot(o, et)), ld = vec2(dot(d, er), dot(d, et)); ld += vec2(equal(ld, vec2(0))) * 1e-5;
    float hz = 0.5 * SP * rc / R; vec2 ex = (sign(ld) * vec2(14.0, hz) - lo) / ld; float te = min(ex.x, ex.y);
    float m = mod(u, V == 2 ? 128.0 : 1024.0) + j * 311.0, r = hash(m + 0.7), r2 = hash(m + 9.1);
    if (shore(du) && r2 > 0.10) {
      float H = j < 0.5 ? 13.0 + 20.0 * r * r + 34.0 * step(0.93, r) : j < 1.5 ? 20.0 + 62.0 * r * r * r : 28.0 + 135.0 * pow(r, 5.0); vec3 he = vec3(9.0 + 3.5 * r2, H, hz * (0.70 + 0.24 * r2)); vec3 L = vec3(lo.x, ro.y, lo.y), D = vec3(ld.x, rd.y, ld.y);
      if (abs(D.y) < 1e-5) D.y = 1e-5; vec3 k = abs(he / D), n = -L / D, t1 = n - k, t2 = n + k; float tn = max(t1.x, max(t1.y, t1.z)), tf = min(t2.x, min(t2.y, t2.z));
      if (tn < tf && tn > 0.0 && tn < h.t) { vec3 q = L + D * tn; h.t = tn; h.id = m; h.H = H; h.row = j; h.top = t1.y > max(t1.x, t1.z) ? 1.0 : 0.0; h.f = t1.x > t1.z ? vec2(q.z + 40.0, q.y) : vec2(q.x + 90.0, q.y); h.wd = t1.x > t1.z ? 1.0 : 0.0; if (h.top > 0.5) h.f = q.xz; return true; }
    }
    t = max(te, t) + 0.05;
  }
  return false;
}
vec3 facade(Hit h, float fp, float near_) {
  float a = min(h.t * 0.0035, 2.0), wv = past(0, 0, a) + 0.6 * past(0, 3, a), st = hash(h.id + 2.0), far = smoothstep(260.0, 480.0, h.t), g1 = act(1, h.t * 0.0005) * (1.0 - far) * step(V == 2 ? 0.25 : 0.0, hash(floor(h.id / 3.0) * 0.37 + S(9, 2).z * 1.7)), g3 = act(3, (h.t - 260.0) * 0.0003) * far, gw = g1 + g3, lit = LIT * (0.55 + 0.9 * hash(h.id + 5.0)) * (V == 2 ? 1.5 - 0.3 * BR : 1.0) + (V == 2 ? 0.55 : 0.90) * gw;
  float swell = exp(-pow((h.t - uDropAge * 260.0) / 70.0, 2.0)) * step(uDropAge, 6.0) * BR; lit += 0.6 * swell;                   // the wave of light that runs out over the city at the drop
  if (h.top > 0.5) return vec3(0.0010, 0.0016, 0.0022) + SOD * 0.002;
  vec2 cs = st < 0.5 ? vec2(3.0, 3.3) : st < 0.8 ? vec2(2.1, 3.3) : vec2(4.4, 3.3), g = h.f / cs, id = floor(g), f = fract(g) - 0.5; float blur = fp / 2.6;
  vec2 hw = st < 0.8 ? vec2(0.30, 0.27) : vec2(0.43, 0.22), e = smoothstep(hw + blur, hw - blur, abs(f)); float win = e.x * e.y, r = hash(id + h.id * 1.3), r2 = hash(id * 1.7 + h.id + 50.0);
  float on = smoothstep(r - 0.03, r + 0.03, lit), mean = 4.0 * hw.x * hw.y; vec3 wc = r2 < 0.70 ? mix(vec3(1.0, 0.50, 0.16), vec3(1.0, 0.72, 0.38), r2 / 0.7) : r2 < 0.86 ? vec3(0.45, 0.85, 0.95) : r2 < 0.94 ? TEAL * 1.6 : MAG;
  float cur = 0.35 + 0.65 * smoothstep(-0.2, 0.3, f.y + 0.3 * (r2 - 0.5)) * (0.6 + 0.4 * step(0.0, sin(f.x * 30.0 + r * 9.0)) * near_);
  float tw = 1.0 + QT * 0.7 * sin(uTime * (1.0 + 2.0 * r) + r2 * 40.0);
  vec3 sharp = wc * on * win * cur * (0.25 + 1.1 * r2 * r2 + 0.5 * r) * tw, avg = vec3(1.0, 0.55, 0.24) * min(lit, 1.0) * mean * 0.45; vec3 c = mix(sharp, avg, smoothstep(0.45, 1.1, blur));
  c *= (V == 2 ? 2.1 - 0.9 * BR : 0.85) + 0.15 * wv + (V == 2 ? 2.0 : 3.6) * gw + 1.2 * swell; c *= smoothstep(h.H, h.H - 1.6, h.f.y) * smoothstep(3.4, 4.2, h.f.y);
  float slab = smoothstep(0.10, 0.0, abs(f.y + 0.42) - 0.05) * step(st, 0.6) * h.wd; float low = exp(-h.f.y / 7.0) * (1.0 - 0.8 * BR); c += SOD * (0.026 + 0.040 * past(0, 0, a)) * low * (0.35 + 0.65 * slab + 0.3 * noise(h.f * 0.7)) + vec3(0.0010, 0.0032, 0.0040) * (0.6 + slab);
  if (h.f.y < 3.6 && h.row < 0.5) { float s = floor(h.f.x / 4.2), q = abs(fract(h.f.x / 4.2) - 0.5), o = step(0.45, hash(s + h.id)); c += mix(WARM, roofs(hash(s * 3.1 + h.id)), 0.55) * o * smoothstep(0.42, 0.36, q) * smoothstep(3.0, 2.7, h.f.y) * smoothstep(0.2, 1.2, h.f.y) * (0.05 + 0.20 * smoothstep(0.6, 2.8, h.f.y)) * (0.45 + 0.55 * noise(h.f * vec2(1.7, 1.1) + h.id)) * (0.2 + 0.8 * step(0.05, abs(fract(h.f.x / 1.4) - 0.5))) * (1.0 - 0.7 * BR); }      // small shops at the pavement
  if (hash(h.id + 31.0) < (h.H > 45.0 ? 0.75 : 0.16)) { float x = abs(fract(h.f.x / (2.0 * cs.x * 3.0)) - 0.5) * cs.x * 6.0; float w = max(0.16, fp); c += roofs(hash(h.id + 8.0)) * exp(-pow((x - 0.4) / w, 2.0)) * (0.16 / w) * (0.28 + 7.0 * act(4, h.f.y * 0.003) + 2.5 * swell) * step(3.6, h.f.y); }   // light lines up the towers
  float ed = h.H - h.f.y; if (hash(h.id + 77.0) < 0.35) { float w = max(0.25, fp); c += roofs(hash(h.id + 12.0)) * exp(-pow((ed - 0.5) / w, 2.0)) * (0.25 / w) * (0.3 + 7.0 * act(4, 0.12 + a * 0.1)); }
  return c;
}
vec3 haze(vec3 c, float t) { float k = 1.0 - exp(-t / 1500.0); return mix(c, SOD * 0.030 + TEAL * 0.014, k); }

// ---- neon without words
float neon(vec2 p, int k) {
  if (k == 0) return min(abs(length(p) - 0.92), abs(length(p) - 0.55));
  if (k == 1) { float d = 9.0; for (int i = 0; i < 3; i++) { vec2 q = vec2(abs(p.x), p.y + 0.65 - 0.65 * float(i)); d = min(d, seg(q, vec2(0.0, 0.0), vec2(0.62, 0.45))); } return d; }
  if (k == 2) { float a = mod(atan(p.x, p.y) + 0.6283, 1.2566) - 0.6283, l = length(p); vec2 q = l * vec2(abs(sin(a)), cos(a)); return seg(q, vec2(0.0, 0.98), vec2(0.225, 0.31)); }
  if (k == 3) { vec2 q = vec2(abs(p.x), p.y); float d = min(seg(q, vec2(0.0, 0.0), vec2(0.62, 0.72)), seg(q, vec2(0, 0.72), vec2(0.62, 0.72))); d = min(d, seg(q, vec2(0.0), vec2(0.0, -0.8))); d = min(d, seg(q, vec2(0.0, -0.8), vec2(0.36, -0.8))); return min(d, seg(p, vec2(0.1, 0.35), vec2(0.55, 1.05))); }
  if (k == 4) return min(seg(p, vec2(0.25, 1.0), vec2(-0.3, 0.05)), min(seg(p, vec2(-0.3, 0.05), vec2(0.3, 0.05)), seg(p, vec2(0.3, 0.05), vec2(-0.25, -1.0))));
  float d = abs(length(p - vec2(-1.1, -0.35)) - 1.12) + step(p.x, -0.05) * 9.0 + step(0.25, p.y) * 0.0; d = min(d, seg(p, vec2(0.0, -1.0), vec2(0.05, 0.2)));
  for (int i = 0; i < 5; i++) { float a = 0.25 + 0.66 * float(i); vec2 e = vec2(cos(a), sin(a)) * vec2(0.85, 0.75), m = 0.55 * e + vec2(0, 0.28); d = min(d, min(seg(p - vec2(0.05, 0.2), vec2(0), m), seg(p - vec2(0.05, 0.2), m, e))); } return d;
}
// Upright things that stand across the road at each lamp: posts and arms, neon on the house corners; every eighth lamp a tower of the bridge.
void planes(vec3 ro, vec3 rd, float tmax, int N, bool posts, inout vec3 col, inout float dep) {
  float i0 = floor(TR) + 1.0, nb = S(3, 2).y; vec3 add = vec3(0), c0 = col; float tr = 1.0;
  for (int i = 0; i < N; i++) {
    float u = i0 + float(i), du = u - TR; if (inTunnel(du)) break; float th = du * SP / R, cs = cos(th), sn = sin(th); vec3 P = vec3(R - R * cs, 0, R * sn), n = vec3(sn, 0, cs); float dn = dot(rd, n); if (dn < 0.02) continue;
    float t = dot(P - ro, n) / dn; if (t < 0.2 || t > tmax) continue; vec3 q = ro + rd * t - P; vec2 p = vec2(q.x * cs - q.z * sn, q.y); float fp = t * PX; if (p.y < 0.0) continue; float m = mod(u, 1024.0);
    if (posts) { bool lf = p.x < 0.3; float d = lf ? min(min(seg(p, vec2(-8.7, 0), vec2(-8.5, 7.6)) - 0.09, seg(p, vec2(-8.5, 7.6), vec2(-4.0, 8.65)) - 0.055), sbox(p - vec2(-4.2, 8.62), vec2(0.5, 0.06))) : min(min(seg(p, vec2(9.0, 0), vec2(8.9, 7.6)) - 0.09, seg(p, vec2(8.9, 7.6), vec2(4.9, 8.65)) - 0.055), sbox(p - vec2(5.0, 8.62), vec2(0.5, 0.06))); if (few(u, lf ? 0.0 : 1.0) < 0.5) d = 9.0;
      float k = smoothstep(fp, -fp * 0.3, d); add += tr * k * SOD * 0.05 * smoothstep(3.0, 8.5, p.y); tr *= 1.0 - k; if (k > 0.5) dep = min(dep, t); }
    float h = hash(m + 0.21), on = (1.0 - BR); if (on > 0.02 && h > 0.18) { float sc = 1.1 + 1.1 * hash(m + 4.0); vec2 c = vec2(-10.6 - 0.4 * sc, 3.6 + sc + 4.0 * hash(m + 7.0)); vec2 e = (p - c) / sc; if (max(abs(e.x), abs(e.y)) < 3.0) {
      float d = neon(e, int(hash(m + 2.0) * 5.999)) * sc, w = max(0.045, fp * 0.8), I = 0.14 + 0.15 * nb + 4.6 * act(2, du * 0.02) * step(0.20, hash(m + S(10, 2).z * 3.1)); vec3 nc = roofs(hash(m + 13.0) * 0.66); add += tr * on * (mix(nc, vec3(1), 0.22) * 5.0 * (0.045 / w) * exp(-d * d / (w * w)) + nc * (0.20 * exp(-d * 5.0) + 0.05 * exp(-d * 1.4)) * smoothstep(3.0, 1.5, max(abs(e.x), abs(e.y)))) * I * exp(-t / 160.0); } }
  }
  col = c0 * tr + add;
}
float ring(vec3 ro, vec3 rd, float rad) { vec2 o = vec2(ro.x - R, ro.z), d = rd.xz; float dd = max(dot(d, d), 1e-5), b = dot(o, d) / dd, c = (dot(o, o) - rad * rad) / dd, s = b * b - c; if (s < 0.0) return -1.0; s = sqrt(s); return -b - s > 0.05 ? -b - s : -b + s; }
void bridge(vec3 ro, vec3 rd, float tmax, inout vec3 col, inout float dep) {
  float bs = smoothstep(0.12, 0.5, BR); if (bs < 0.01) return; float pl = floor(TR / 8.0) * 8.0; vec3 tc = mix(TEAL * 1.5, vec3(0.7, 0.85, 1.0), 0.25), add = vec3(0); float tr = 1.0;
  for (int s = 0; s < 2; s++) {                                    // the fans of cables, light runs up them from the deck
    float X = s == 0 ? -12.6 : 13.0, t = ring(ro, rd, R - X); if (t < 0.0 || t > tmax) continue; vec3 p = inv(ro + rd * t); if (p.y < 1.0 || p.y > 74.0 || abs(p.z) > 60.0) continue;
    float u = TR + p.z, w = abs(u / 8.0 - floor(u / 8.0 + 0.5)) * 8.0 * SP, H = 74.0, k = (p.y - 1.0) / (H - 1.0), j = w / max(1.0 - k, 0.02) / 8.5, jm = floor(4.0 * SP / 8.5) , id = floor(j + 0.5); if (id < 1.0 || id > jm) continue;
    float gz = length(vec2(1.0, 0.0)), d = abs(j - id) * 8.5 * (1.0 - k) * (H / length(vec2(H, id * 8.5))), fp = t * PX * (s == 0 ? 1.0 : 1.0), wd = max(0.10, fp), dist = id * 8.5 / 4.0 / SP; 
    float run = 0.15 * past(0, 0, 0.0) + (s == 0 ? 1.5 * act(2, 0.22 * k + 0.08 * dist) : 0.0) + 1.4 * act(4, 0.22 * (1.0 - k) + 0.06 * dist) + (s == 1 ? 0.8 * act(3, 0.22 * k) : 0.0); vec3 cc = mix(tc, MAG, smoothstep(0.35, 1.0, k + 0.25 * sin(u * 0.4)));
    float fade = exp(-abs(p.z) * SP / 420.0); add += cc * bs * exp(-d * d / (wd * wd)) * pow(0.10 / wd, 0.7) * (0.07 + 0.10 * uDrop + 2.9 * run) * fade; }
  for (int i = -1; i < 4; i++) {                                   // towers: two legs and two beams
    float du = pl + 8.0 * float(i) - TR; if (V != 2 && i < 1) continue; float th = du * SP / R, cs = cos(th), sn = sin(th); vec3 P = vec3(R - R * cs, 0, R * sn), n = vec3(sn, 0, cs); float dn = dot(rd, n); if (abs(dn) < 0.01) continue; float t = dot(P - ro, n) / dn; if (t < 0.2 || t > tmax) continue;
    vec3 q = ro + rd * t - P; vec2 p = vec2(q.x * cs - q.z * sn, q.y); float fp = t * PX, a = abs(p.x - 0.2), d = min(sbox(vec2(a - 13.0 + 0.035 * p.y, p.y - 28.0), vec2(1.3, 52.0)), min(sbox(vec2(a, p.y - 24.0), vec2(12.0, 1.3)), sbox(vec2(a, p.y - 66.0), vec2(11.0, 1.8))));
    float k = smoothstep(fp, -fp, d) * bs; vec3 b = mix(SOD * 0.35, MAG * 0.35, smoothstep(5.0, 70.0, p.y)) * (0.10 + 0.55 * past(0, 0, min(p.y * 0.004, 1.0))) * (0.5 + 0.5 * smoothstep(-1.4, 0.0, d)) * exp(-max(p.y, 0.0) / 60.0) + tc * 0.9 * exp(-pow((d + 0.15) / max(0.10, fp), 2.0)) * (0.15 + 1.8 * act(4, (80.0 - p.y) * 0.002)); col = mix(col, b, k); add *= mix(1.0, 0.25, k); if (k > 0.5) dep = min(dep, t); }
  if (V != 2 && FAST > 0.02 && rd.y > 0.02) {                      // cables crossing above the road, whipping past while the drop runs
    float t = (15.0 - ro.y) / rd.y; vec3 p = inv(ro + rd * t); float u = TR + p.z; if (t < tmax && abs(p.x) < 13.0) for (int s = 0; s < 2; s++) { float d = abs(fract(2.0 * u + (s == 0 ? 0.045 : -0.045) * p.x + 0.5) - 0.5) * 0.5 * SP, wd = max(max(0.10, t * PX * 2.0), 0.10 * SH * SP);
      add += mix(tc, MAG, s == 0 ? 0.0 : 0.7) * bs * FAST * exp(-d * d / (wd * wd)) * pow(0.10 / wd, 0.6) * (0.9 + 2.6 * act(4, 0.0) + 1.6 * act(2, 0.0)) * exp(-t / 70.0) * smoothstep(13.0, 11.5, abs(p.x)); } }
  col += add;
}

// ---- tunnel: a tube along the road, rings of light on it; the rings double and double again while the build climbs
const float TRAD = 8.8;
float tubeHit(vec3 ro, vec3 rd) { float t = 25.0, h2 = dot(rd.xz, rd.xz); for (int i = 0; i < 5; i++) { float cx = t * t * h2 / (2.0 * R); vec2 o = vec2(ro.x - cx, ro.y - 0.6), d = rd.xy; float a = max(dot(d, d), 1e-5), b = dot(o, d) / a, c = (dot(o, o) - TRAD * TRAD) / a; t = clamp(-b + sqrt(max(b * b - c, 0.0)), 0.5, 900.0); } return t; }
vec3 tube(vec3 ro, vec3 rd, float t) {
  vec3 p = inv(ro + rd * t); float du = p.z, u = TR + du, an = atan(p.y - 0.6, p.x), fp = t * PX * 2.0 / max(length(rd.xy), 0.06) / SP, bl = 0.5 * fp + min(SH, 0.25) * 0.10, m1 = smoothstep(0.30, 0.42, uBuild), m2 = smoothstep(0.62, 0.72, uBuild), I = 0;
  float w = 0.016 + bl, g = 0.016 / w, sg = an * 2.2282; sg = smoothstep(0.46, 0.40, abs(fract(sg) - 0.5)); float d1 = abs(fract(u + 0.5) - 0.5), d2 = abs(fract(2.0 * u + 0.5) - 0.5) * 0.5, d4 = abs(fract(4.0 * u + 0.5) - 0.5) * 0.25;
  float wv = past(0, 0, min(abs(du) * 0.05, 2.0)); I = exp(-d1 * d1 / (w * w)) + m1 * exp(-d2 * d2 / (w * w)) + m2 * exp(-d4 * d4 / (w * w)); I *= g * sg * smoothstep(0.10, 0.2, an) * smoothstep(3.04, 2.94, an);
  vec3 c = mix(SOD, vec3(1.0, 0.26, 0.12), smoothstep(0.45, 1.0, uBuild)); float on = ringOn(floor(4.0 * u + 0.5) * 0.25), glow = (exp(-d1 * 9.0) + m1 * exp(-d2 * 12.0) + m2 * 0.6) * 0.055;
  float tile = 0.75 + 0.25 * noise(vec2(an * 14.0, u * 3.0)), joint = 1.0 - 0.5 * exp(-pow((abs(fract(an * 2.2) - 0.5) - 0.48) / 0.02, 2.0));
  float rk = abs(fract(u + 0.5) - 0.5); vec3 cc = mix(c, rk > 0.38 ? vec3(0.02, 0.60, 0.56) : MAG * 0.95, 0.95 * m1 * step(0.125, rk)); vec3 col = cc * I * 5.0 * on + c * (glow * tile * joint) * (0.10 + 0.8 * on + 0.10 * wv + 0.9 * bang()) + MAG * 0.9 * exp(-pow((p.y - 1.35) / max(0.06, t * PX), 2.0)) * min(1.0, 0.06 / (t * PX)) * (0.35 + S(3, 2).y + S(3, 2).z) + SOD * 0.004;
  return col * exp(-t / 210.0) + c * 0.10 * (1.0 - exp(-t / 260.0)) * (0.3 + uBuild);
}

float shutterLen() { return SH * SP * VC * 0.8; }
vec3 env(vec3 ro, vec3 rd, int N, float rough) {                  // what wet ground, bonnet and paint see
  rd.y = max(rd.y, 0.004); if (DIN < 0.0) { return tube(ro, rd, tubeHit(ro, rd)); }
  Hit h; h.t = 4000.0; if (city(ro, rd, N, h)) return haze(facade(h, h.t * PX * (1.0 + rough) + 0.3 * rough, 0.0), h.t); return sky(rd);
}
vec3 road(vec3 ro, vec3 rd, float t, out float wet) {
  vec3 P = ro + rd * t, q = inv(P); float X = q.x, u = TR + q.z, w = u * 20.0, fx = t * PX, fz = fx / max(-rd.y, 0.02) + shutterLen(), cs = max(-rd.y, 0.0), wm = mod(w, 20480.0);
  float n1 = noise(vec2(X * 0.42, wm * 0.050)), n2 = noise(vec2(X * 1.7 + 7.0, wm * 0.21)), n3 = noise(vec2(X * 9.0, wm * 1.6)), n4 = noise(vec2(X * 46.0, wm * 11.0)), n5 = noise(vec2(X * 34.0, wm * 0.30));
  float k3 = exp(-fz * 0.55) , k4 = exp(-fz * 6.0) * exp(-fx * 40.0), k5 = exp(-fx * 45.0) * (1.0 - exp(-fz * 6.0)); float pud = smoothstep(0.42, 0.68, n1 * 0.65 + n2 * 0.35), tex = 1.0 + 0.9 * k4 * (n4 - 0.5) + 0.7 * k3 * (n3 - 0.5) + 0.9 * k5 * (n5 - 0.5);
  float alb = 0.055 * mix(1.0, 0.35, pud) * tex; vec3 E = vec3(0.0), par = vec3(0);
  bool tun = inTunnel(q.z); if (!tun) for (int i = -1; i < 2; i++) { float k = floor(u + 0.5) + float(i), dz = (u - k) * SP, du = abs(k - TR); float a = 60.0 / (dz * dz + (X + 4.2) * (X + 4.2) + 60.0), b = 60.0 / (dz * dz + (X - 5.0) * (X - 5.0) + 60.0); E += SOD * (a * a * few(k, 0.0) + b * b * few(k, 1.0)) * (0.62 + 0.10 * past(0, 0, 0.0) + 3.6 * act(0, 0.004 * max(k - TR, 0.0)) + 0.8 * HOLD); }
  else { float m = 1.0 + smoothstep(0.3, 0.7, uBuild) * 2.0; E = mix(SOD, vec3(1.0, 0.30, 0.16), smoothstep(0.45, 1.0, uBuild)) * (0.35 + 0.5 * cos(6.2832 * u) * (1.0 - uBuild) + 1.1 * past(0, 0, min(abs(q.z) * 0.05, 2.0))) * m * 0.8; }
  if (!tun && V != 2) { float sp = exp(-pow((X + 10.0) / 7.5, 2.0)) * (1.0 - BR), z = max(q.z, 0.0); E += sp * (WARM * 3.2 * act(1, z * 0.012) + mix(MAG, TEAL * 1.6, smoothstep(0.3, 0.7, noise(vec2(u * 1.3, 4.0)))) * 4.2 * act(2, z * 0.02) + vec3(0.30, 0.45, 1.0) * 1.6 * act(4, z * 0.01)); }
  E += bangCol() * bangAt(X / 9.0) * 2.5 * bang() * exp(-max(q.z, 0.0) * 0.10); E *= 1.0 - 0.5 * QT; if (V != 2) { float z = q.z * SP, bx = (X + 2.6 + (V == 3 ? 0.4 : 0.0)); E += WARM * 1.3 * exp(-bx * bx / (1.5 + 0.02 * z * z)) * smoothstep(2.5, 9.0, z) * exp(-z / 17.0) * (1.0 - QT); }
  float lw = max(0.07, fx), dash = smoothstep(0.02 + SH * 0.6, 0.0, abs(fract(u * 2.0) - 0.5) - 0.20 + SH * 0.3), mk = exp(-pow((abs(X) - 4.35) / lw, 2.0)) * dash + 0.8 * exp(-pow((abs(abs(X) - 0.42)) / lw, 2.0)); mk *= 0.07 / lw * (0.65 + 0.35 * n3);
  float kb = exp(-pow((abs(X + 8.25)) / max(0.16, fx), 2.0)) + exp(-pow((X - 8.35) / max(0.16, fx), 2.0)) + exp(-pow(X / max(0.13, fx), 2.0)); float str = mix(step(0.5, fract(u * 9.0)), 0.5, sat(fz * 0.6)); kb *= min(1.0, 0.16 / max(0.16, fx) + 0.2); 
  if (V == 2 && X < -13.0) { float a = abs(fract((-X - 13.0) / 28.0) - 0.0), l = exp(-pow(fract(u + 0.5) - 0.5, 2.0) * 90.0); return SOD * 0.010 * l + vec3(0.0008, 0.0012, 0.0016); }
  vec3 c = E * (alb + 0.40 * mk + mix(vec3(0.02), vec3(0.75, 0.42, 0.02), str) * 0.30 * kb);
  if (X < -8.4 && V != 2) c = E * 0.05 * (0.7 + 0.6 * n3) ; if (X > 8.5) c = E * 0.045 * (0.6 + 0.4 * step(0.06, abs(fract(X * 0.7) - 0.5)));
  float rip = mix(0.050, 0.010, pud) * exp(-t * 0.012); vec3 n = normalize(vec3((n3 - 0.5) * rip * 2.0 + (n4 - 0.5) * 0.04 * k4, 1.0, (n2 - 0.5) * rip * 2.0)), r = reflect(rd, n); r.y = abs(r.y); r.y += (0.04 * (1.0 - pud)) * hash(gl_FragCoord.xy + 13.0 * uSeed);
  float F = 0.03 + 0.97 * pow(1.0 - cs, 5.0); wet = F * mix(0.45, 1.0, pud); vec3 e = env(P + vec3(0, 0.02, 0), normalize(r), V == 2 ? 3 : 6, 1.5 * (1.0 - pud)); if (V != 2 && !tun) { float dd = 0.0; planes(P + vec3(0, 0.02, 0), normalize(r), 300.0, 4, false, e, dd); }
  return c + e * wet * 1.25;
}
vec3 water(vec3 ro, vec3 rd, float t) {
  vec3 P = ro + rd * t; vec2 g = P.xz + vec2(0.0, V == 2 ? T0 * SP * VC : 0.0); float k = exp(-t * 0.004), n1 = noise(g * vec2(0.10, 0.25) + uTime * vec2(0.3, 0.22)) - 0.5, n2 = noise(g * vec2(0.45, 0.9) - uTime * vec2(0.5, 0.35)) - 0.5, n3 = noise(rd.xz / max(-rd.y, 0.01) * 0.6 + uTime * 0.5) - 0.5;
  vec3 n = normalize(vec3((n1 * 0.10 + n2 * 0.09 * k), 1.0, n1 * 0.10 + n2 * 0.10 * k + n3 * 0.02)), r = reflect(rd, n); r.y = abs(r.y) * 0.9 + 0.012 + 0.05 * hash(gl_FragCoord.xy + 7.0 * uSeed) * abs(n2 + n1 + 0.4); r = normalize(r); float F = 0.03 + 0.97 * pow(1.0 - max(dot(-rd, n), 0.0), 5.0);
  if (V != 2) return env(P, r, 5, 2.0) * F * 0.95 + vec3(0.0002, 0.0014, 0.0020);
  // from above: the far city stands on its head in the swell, long broken strokes of light; the moon lays a road of sparks
  float hs = hash(gl_FragCoord.xy + 7.0 * uSeed); vec3 rf = normalize(vec3(rd.x + 0.03 * n1, 0.010 + 0.035 * hs + 0.13 * abs(n1 + 0.6 * n2), rd.z)); vec3 e = env(P, rf, 4, 3.0); e = max(e - vec3(0.030, 0.016, 0.012), 0.0) * vec3(0.85, 1.15, 1.35);
  float br = smoothstep(-0.28, 0.35, n1 + 0.8 * n2), azm = atan(rd.x, rd.z) - 0.62, gl = noise(g * vec2(1.5, 3.4) + uTime * vec2(0.9, 1.3)) * noise(g * vec2(2.3, 1.7) - uTime * vec2(0.8, 0.6));
  vec3 c = e * (0.16 + 0.62 * br) * (0.55 + 0.45 * exp(-t / 500.0)) + vec3(0.0010, 0.0085, 0.0125) * (0.4 + 1.3 * br);
  c += vec3(0.62, 0.78, 0.95) * exp(-azm * azm / 0.022) * (0.030 * br + 0.42 * smoothstep(0.36, 0.66, gl) * (0.3 + br)) * exp(-t / 1100.0) * (1.0 - 0.6 * BR);
  float X = R - length(vec2(P.x - R, P.z)); return c + bangCol() * bang() * 0.030 * (0.3 + br) * exp(-t / 500.0) + SOD * (0.03 + 0.20 * act(0, 0.0)) * exp(-max(X - 13.0, 0.0) / 14.0) * br;
}
// The ferry and small boats, seen from above: hull, rows of lit windows, lamps on the masts and their strokes in the water.
void boats(vec2 p, vec3 ro, mat3 M, float zoom, float tw, inout vec3 col) {
  float bx = inv(ro).x, lt = 0.75 + 2.0 * act(3, 0.0);
  for (int i = 0; i < 9; i++) { float n = float(i), h = hash(n + 0.7), h2 = hash(n + 5.3); bool fer = i == 0; vec3 B = fer ? W(bx + 52.0 + 8.0 * sin(uTime * 0.05), SEA, 3.9 + 0.7 * sin(uTime * 0.037)) : W(bx + 26.0 + 150.0 * h, SEA, mod(h2 * 26.0 + n * 3.1 - TR * 0.5 + uTime * 0.02, 26.0) + 1.0);
    vec3 v = (B - ro) * M; if (v.z < 5.0) continue; float s = 1.0 / (v.z * zoom), L = fer ? 24.0 : 3.6; vec2 q = (p - v.xy * s) / s; if (abs(q.x) > L + 12.0 || q.y > 22.0 || q.y < -48.0) continue; float fp = v.z * PX;
    q.x += 0.0; float dir = h > 0.5 ? 1.0 : -1.0; vec3 lc = i % 3 == 1 ? TEAL * 2.0 : i % 3 == 2 ? MAG * 1.2 : WARM;
    if (q.y < 0.6) { float w = noise(vec2(q.x * 0.5, q.y * 0.9 + uTime * 1.3) + n * 9.0), fall = exp(q.y / (fer ? 6.5 : 9.0)) * smoothstep(0.6, -0.5, q.y); if (fer) col += (WARM * 0.42 * smoothstep(L - 1.0, L - 13.0, abs(q.x)) * (0.35 + 0.65 * step(0.4, fract(q.x / 5.0))) + TEAL * 0.5 * exp(-pow((q.x + 18.0) / 2.0, 2.0))) * fall * w * w * 1.6 * lt; else col += lc * exp(-q.x * q.x / 1.4) * fall * w * 1.6 * lt; }
    float hull = fer ? max(sbox(q - vec2(0.0, 1.6), vec2(L - 0.7 * (2.6 - q.y), 1.6)), -9.0) : sbox(q - vec2(0.0, 0.5), vec2(L - 0.9 * (1.0 - q.y), 0.5)), k = smoothstep(fp, -fp, hull); col = mix(col, vec3(0.006, 0.009, 0.012) + SOD * 0.03 * smoothstep(2.2, 3.2, q.y), k);
    if (fer) { for (int d = 0; d < 2; d++) { float hw = d == 0 ? 20.0 : 14.0; vec2 a = q - vec2(d == 0 ? 0.0 : -2.0, 4.9 + 3.2 * float(d)); float bd = sbox(a, vec2(hw, 1.5)), kb = smoothstep(fp, -fp, bd); float win = smoothstep(0.95 + fp, 0.95 - fp, abs(a.y)) * smoothstep(0.40 + fp * 0.4, 0.40 - fp * 0.4, abs(fract(a.x / 2.6) - 0.5)); col = mix(col, vec3(0.03, 0.028, 0.025) + WARM * 0.50 * win * (0.35 + 0.65 * hash(floor(a.x / 2.6) + 9.0 * float(d))) * lt, kb); }
      vec2 f = q - vec2(3.0, 13.0); float kf = smoothstep(fp, -fp, sbox(f, vec2(1.8, 2.0))); col = mix(col, RED * 0.12 + SOD * 0.05, kf); float st = abs(q.x) < 20.0 ? exp(-pow((q.y - 10.6 - 0.012 * q.x * q.x * 0.0) / max(0.25, fp), 2.0)) * smoothstep(0.35, 0.15, abs(fract(q.x / 2.0) - 0.5)) : 0.0; col += SOD * 1.6 * st * lt; }
    else { float d = length(q - vec2(0.0, 4.2)); col += lc * (1.8 * exp(-d * d / max(0.12, fp * fp)) + 0.10 * exp(-d * 0.7)) * lt; col = mix(col, vec3(0.01), smoothstep(fp, -fp, sbox(q - vec2(0.0, 2.4), vec2(0.07, 1.7))) * 0.6); }
  }
}

// ---- cars: the outline seen from behind or in front, in the plane of the lamps
void cars(vec3 ro, vec3 rd, float tmax, inout vec3 col, inout float dep) {
  for (int i = 0; i < 7; i++) {
    vec4 a; if (i == 0) a = car(100); else if (i < 4) { float n0 = floor(mod((14.0 - (0.75 - VC) * T0) * 36.0 / 128.0, 36.0)) + float(i) - 1.0; a = car(int(mod(n0, 36.0))); } else { float n0 = floor(mod(((1.0 + VC) * T0 - 2.0) / 4.0 + 1.0, 32.0)) + float(i) - 4.0; a = car(36 + int(mod(n0, 32.0))); }
    if (a.y * SP < 0.8 || a.y > 12.0 || inTunnel(a.y) != (DIN < 0.0)) continue; float th = a.y * SP / R, cs = cos(th), sn = sin(th); vec3 P = W(a.x, 0.0, a.y), n = vec3(sn, 0, cs); float dn = dot(rd, n); if (dn < 0.02) continue; float t = dot(P - ro, n) / dn; if (t < 0.3 || t > tmax) continue;
    vec3 q = ro + rd * t - P; vec2 p = vec2(q.x * cs - q.z * sn, q.y); if (abs(p.x) > 1.3 || p.y > 1.8 || p.y < 0.0) continue; float fp = t * PX, ax = abs(p.x);
    float body = sbox(vec2(ax, p.y - 0.62), vec2(0.70, 0.24)) - 0.10, cab = max(sbox(vec2(ax, p.y - 1.10), vec2(0.60 - 0.30 * (p.y - 0.95), 0.33)) - 0.06, -9.0), ty = sbox(vec2(ax - 0.62, p.y - 0.17), vec2(0.09, 0.17)), d = min(min(body, cab), ty), k = smoothstep(fp, -fp, d); if (k < 0.01) continue;
    float gl = smoothstep(0.02 + fp, -fp, sbox(vec2(ax, p.y - 1.13), vec2(0.50 - 0.28 * (p.y - 0.95), 0.16)) - 0.04); bool taxi = a.w < 0.62; float L = 0.5 + 0.9 * past(0, 0, a.y * 0.05), pass = exp(-pow((fract(TR + a.y + 0.5) - 0.5) * 3.2, 2.0)); vec3 up = SOD * L * (0.25 + pass) * (1.0 - 0.75 * float(inTunnel(a.y)));
    vec3 paint = taxi && p.y > 0.98 ? vec3(1.0, 0.62, 0.02) : vec3(0.05, 0.05, 0.055); vec3 c = paint * up * (0.05 + 0.30 * smoothstep(1.25, 1.50, p.y) + 0.10 * smoothstep(0.80, 0.95, p.y) * step(p.y, 1.0)) + SOD * 0.10 * up.r * exp(-pow((p.y - 0.93) / 0.02, 2.0)); if (taxi && p.y > 1.38) c += vec3(1.0, 0.60, 0.03) * up.r * 0.22;
    c = mix(c, vec3(0.004, 0.010, 0.012) + (a.z < 0.5 ? WARM * 0.05 * smoothstep(0.35, 0.0, ax) * exp(-abs(p.y - 1.1) * 6.0) : SOD * 0.02), gl); if (a.z < 0.5) { c += RED * (0.55 * exp(-length(vec2(ax - 0.62, p.y - 0.80)) * 6.0) + 0.03); float pl = sbox(p - vec2(0.0, 0.56), vec2(0.24, 0.05)); c += WARM * 0.14 * smoothstep(0.01 + fp, -fp, pl); }
    col = mix(col, c, k); if (k > 0.5) dep = min(dep, t - 0.4);
  }
}
float beads(vec2 p) { float s = 0.0; for (int i = 0; i < 2; i++) { vec2 q = p * (i == 0 ? 1.0 : 1.9) + 7.0 * float(i), id = floor(q), h = hash2(id + 3.0); float r = 0.08 + 0.26 * h.x * h.y; vec2 e = fract(q) - 0.5 - (h - 0.5) * (0.9 - 2.0 * r); float d = length(e) / r; s += step(0.35, hash(id)) * (smoothstep(1.0, 0.75, d) * smoothstep(-0.6, 0.9, -e.y / r) * 0.35 + 1.6 * exp(-dot(e / r - vec2(-0.25, 0.4), e / r - vec2(-0.25, 0.4)) * 14.0)); } return s; }
float lampOver(vec3 ro, vec3 r, float soft) {                     // the row of lamps above, as a sheet of light: for paint and chrome
  if (r.y < 0.03) return 0.0; float t = (8.5 - ro.y) / r.y; vec3 p = ro + r * t; float u = TR + p.z / SP, dz = (fract(u + 0.5) - 0.5) * SP, x1 = p.x + 4.2, x2 = p.x - 5.0, s = soft * (1.0 + t * 0.05);
  if (DIN < 0.0) return exp(-dz * dz / (s * s * 1.5)) * exp(-t / 60.0); return (exp(-(dz * dz * 0.35 + x1 * x1) / (s * s)) + exp(-(dz * dz * 0.35 + x2 * x2) / (s * s))) * exp(-t / 90.0);
}
vec3 world3(vec3 ro, vec3 rd, out float dep) {
  vec3 col; dep = 4000.0; float tg = rd.y < 0.0 ? -ro.y / rd.y : 1e5; SEA = -3.0 - 15.0 * BR; bool in_ = DIN < 0.0;
  if (in_) { float t = tubeHit(ro, rd); vec3 p = inv(ro + rd * min(t, tg)); if (p.z < DOUT) { if (tg < t) { float w; col = road(ro, rd, tg, w); dep = -tg; } else { col = tube(ro, rd, t); dep = t; } col = min(col, vec3(9)); cars(ro, rd, abs(dep), col, dep); return col; } }
  Hit h; h.t = min(tg, 4000.0); bool c = city(ro, rd, V == 2 ? 22 : 14, h);
  if (c) { col = haze(facade(h, h.t * PX, 1.0), h.t); dep = h.t; }
  else if (rd.y < 0.0) { float X = R - length(vec2(ro.x + rd.x * tg - R, rd.z * tg + ro.z)), du = atan(ro.z + rd.z * tg, R - ro.x - rd.x * tg) * R / SP; bool land = X < 12.6 && (X > -12.4 || BR < 0.5) && shore(du);
    if (land) { float w; col = haze(road(ro, rd, tg, w), tg); dep = -tg; }
    else { float ts = (SEA - ro.y) / rd.y; col = haze(water(ro, rd, ts), min(ts, 2500.0)); dep = -ts; if (BR < 0.5) { float e = smoothstep(0.9, 0.0, X - 12.6); col = mix(col, SOD * 0.010, e); } } }
  else col = sky(rd);
  planes(ro, rd, abs(dep), V == 2 ? 0 : 8, true, col, dep); bridge(ro, rd, abs(dep), col, dep); if (V != 2) cars(ro, rd, abs(dep), col, dep);
  if (DIN < 90.0 && DIN > 0.0 && V != 2) { float th = DIN * SP / R, cs = cos(th), sn = sin(th); vec3 P = vec3(R - R * cs, 0, R * sn), n = vec3(sn, 0, cs); float t = dot(P - ro, n) / max(dot(rd, n), 0.01); vec3 q = ro + rd * t - P; vec2 p = vec2(q.x * cs - q.z * sn, q.y); float fp = t * PX, d = length(p - vec2(0, 0.6)) - TRAD; 
    if (p.y > 0.0 && t > 0.0 && d < 9.0 && p.y < 15.0) { vec3 c2; float a = atan(p.y - 0.6, p.x); if (d < 0.0) { vec3 o = ro + rd * t; float cw = (1.0 - length(vec2(p.x, p.y - 0.6)) / TRAD); c2 = SOD * (0.05 + 0.25 * exp(-3.0 * cw)) * (0.6 + past(0, 0, DIN * 0.05)); for (int k = 0; k < 6; k++) { float r = TRAD * (1.0 + 0.0) , z = DIN * SP + float(k) * SP * 0.5 + 6.0, f = z / (DIN * SP); vec2 e = (p - vec2(-2.6, 1.4)) * f + vec2(-2.6, 1.4); float dr = abs(length(e - vec2(0, 0.6)) - TRAD * 0.97); c2 += SOD * 2.2 * exp(-pow(dr / (0.10 + fp * f), 2.0)) * step(0.2, e.y) / (1.0 + 0.4 * float(k)); } }
      else c2 = SOD * (0.03 + 0.05 * past(0, 0, DIN * 0.05)) * exp(-d * 0.35) * (0.7 + 0.3 * step(0.05, fract(p.y * 0.8))) + SOD * 3.0 * exp(-pow((d - 0.3) / max(0.10, fp), 2.0));
      if (t < abs(dep) || dep < 0.0 && t < -dep) { col = c2; dep = t; } } }
  return min(col, vec3(9));
}

// ---- view 1: through the wet windscreen. The lamps are soft discs (places come from sim), every drop is a small lens that shows them upside down
vec3 soft(vec2 p, float k, vec3 ro, mat3 M, float zoom) {
  vec3 rd = normalize(M * vec3(p * zoom, 1.0)), c; float hor = rd.y;
  if (DIN < 0.0) c = (mix(MAG * 0.030, TEAL * 0.030, smoothstep(-0.5, 0.5, rd.x + 0.6 * hor)) + SOD * 0.03 * exp(-abs(hor) * 7.0)) * (0.6 + 1.4 * S(3, 2).x);
  else { float g = exp(-abs(hor) * 9.0); c = (SOD * 0.040 + TEAL * 0.030) * g + vec3(0.001, 0.004, 0.006) + SOD * 0.05 * smoothstep(0.02, -0.25, hor) * (0.25 + 0.8 * S(3, 2).x) * exp(-rd.x * rd.x * 6.0);
    for (int l = 0; l < 2; l++) {                                  // windows of the houses and the far shore, melted into small discs
      float s = l == 0 ? 0.13 : 0.085; vec2 q = vec2(atan(rd.x, rd.z) + (l == 0 ? T0 * 0.01 : T0 * 0.002), hor) / (s * zoom), id = floor(q); for (int k2 = 0; k2 < 4; k2++) { vec2 b = id + vec2(k2 & 1, k2 >> 1) - vec2(step(fract(q.x), 0.5), step(fract(q.y), 0.5)), r = hash2(b + 17.0 * float(l) + floor(uViewSeed)); float hh = (b.y + 0.5) * s * zoom, d = length(q - b - 0.5 - 0.5 * (r - 0.5)), o = step(hash(b + 5.0), 0.30 + 0.8 * LIT) * smoothstep(l == 0 ? 0.42 : 0.16, 0.0, abs(hh)) * smoothstep(-0.02 - 0.2 * float(1 - l), 0.03, hh + (l == 0 ? 0.0 : 0.05)) * (l == 0 ? smoothstep(0.1, -0.2, rd.x) : smoothstep(-0.1, 0.2, rd.x));
        c += (r.x < 0.45 ? mix(SOD, WARM, r.x) : r.x < 0.62 ? WARM * 0.7 : r.x < 0.84 ? TEAL * 1.4 : MAG) * o * smoothstep(0.52, 0.44, d) * (0.6 + 0.9 * d) * (0.03 + 0.08 * r.y * r.y + 0.42 * act(l == 0 ? 1 : 3, 0.12 * r.x) * step(0.35, r.y)); } }
  }
  for (int i = 0; i < 96; i++) { vec4 a = texelFetch(uSim, ivec2(i, 3), 0); if (a.z <= 0.0) continue; vec2 e = p - a.xy; float rr = a.z * k; float st = min(SH * 2.6 + HOLD * 0.2, 1.6) * (0.10 + 0.25 * length(a.xy)) * (1.0 - 0.7 * HOLD) + HOLD * 0.62 * length(a.xy - vec2(-0.15, -0.1)); vec2 dir = normalize(a.xy - vec2(-0.15, -0.1) + 1e-4); float al = clamp(dot(e, dir), -st, 0.0); vec2 e2 = e - dir * al; 
    float d = length(e2) / rr; if (d > 1.12) { continue; } vec3 lc = texelFetch(uSim, ivec2(i, 4), 0).rgb; c += lc * smoothstep(1.03, 0.94, d) * (0.42 + 0.55 * d * d * d * d) * 0.95 * mix(1.0, 0.45, sat(st / rr * 0.4) * (1.0 - 0.6 * HOLD)); }
  return c;
}
float wiperAge(vec2 p, vec2 pv, float ph, float P, float D, out float line) {   // seconds since the blade passed here; line = how close it is now
  vec2 q = p - pv; float l = length(q), a = atan(q.y, -q.x), A = 2.05, now = ph < D ? 0.12 + 0.5 * A * (1.0 - cos(6.2832 * ph / D)) : 0.12; line = abs(a - now) * l + (l > 1.62 || l < 0.25 ? 9.0 : 0.0); if (l > 1.62 || a < 0.12 || a > A + 0.12) return 99.0;
  float t1 = acos(clamp(1.0 - 2.0 * (a - 0.12) / A, -1.0, 1.0)) / 6.2832 * D, t2 = D - t1; return ph > t2 ? ph - t2 : ph > t1 ? ph - t1 : ph + P - t2;
}
vec3 windscreen(vec2 p, vec3 ro, mat3 M, float zoom) {
  vec4 wp = S(14, 2); float P = wp.y, D = wp.w, ph = wp.x, l1, l2, age = min(wiperAge(p, vec2(-0.35, -1.25), ph, P, D, l1), wiperAge(p, vec2(1.25, -1.25), ph, P, D, l2)), cyc = wp.z; if (age < 90.0) cyc -= step(ph, age - 0.001); else cyc = 0.0;
  vec2 ofs = vec2(0); float mask = 0.0, sh = 1.0, hl = 0.0;
  for (int k = 0; k < 4; k++) {                                    // drops of four sizes; the big ones slide down now and then
    float s = k == 0 ? 0.36 : k == 1 ? 0.21 : k == 2 ? 0.115 : 0.062, n = float(k); vec2 q = rot(0.03 * n) * p / s + 0.37 * n; q.x += 0.35 * sin(floor(q.y) * 2.4 + n) * step(1.5, n); float cx = floor(q.x), sl = k < 2 ? (hash(vec2(cx, cyc + n)) * 9.0 + 0.0) : 0.0; vec2 id = vec2(cx, floor(q.y + sl)), h = hash2(id + n * 31.0 + cyc * 7.0), f = vec2(fract(q.x), fract(q.y + sl)) - 0.5; float seed = hash(id + 3.0 + n + cyc * 3.0);
    if (seed < (k == 0 ? 0.55 : k == 1 ? 0.50 : 0.52) + 1.1 * (noise(p * 1.7 + n * 5.0 + cyc) - 0.45)) continue; float grow = sat((min(age, 30.0) - 0.4 - 3.5 * h.x * (k > 1 ? 0.5 : 1.0)) * 0.9); float rr = (0.10 + 0.22 * hash(id + 8.0 + n) * hash(id + 2.0)) * sqrt(grow); if (rr < 0.02) continue;
    float run = k < 2 ? smoothstep(0.0, 1.0, sat((age - 4.0 - 2.5 * h.x) * 0.5)) * 0.35 : 0.0; vec2 c = (h - 0.5) * (0.92 - 2.0 * rr) + vec2(0.0, k < 2 ? 0.10 - run : 0.0); vec2 e = f - c; e.x += 0.10 * rr * sin(e.y * 9.0 + seed * 20.0); e.y *= e.y > 0.0 ? 0.80 : 1.05; float d = length(e) / rr; if (d < 1.0) { ofs = e / rr; mask = smoothstep(1.0, 0.86, d); sh = 1.0 - 0.75 * smoothstep(0.55, 1.0, d) * (0.5 + 0.5 * ofs.y); hl = exp(-dot(ofs - vec2(-0.32, 0.42), ofs - vec2(-0.32, 0.42)) * 26.0); }
  }
  float film = 0.0; if (age < 90.0) film = exp(-age * 1.6); vec3 base = soft(mask > 0.5 ? p * 0.35 - ofs * vec2(1.25, 0.85) * (1.0 - 0.25 * dot(ofs, ofs)) + vec2(0, 0.05) : p + 0.03 * film * vec2(noise(p * vec2(9.0, 60.0)) - 0.5, noise(p * vec2(60.0, 9.0)) - 0.5), mask > 0.5 ? 0.9 : 1.0, ro, M, zoom);
  base = base * (1.0 + 0.8 * bang()) + bangCol() * bang() * 0.028 * bangAt(p.x) * exp(-dot(p, p) * 0.45);
  if (mask > 0.0) base = base * mix(1.0, 0.85 * sh, mask) + hl * mask * (SOD * (0.10 + 0.5 * S(3, 2).x) + TEAL * 0.08);
  float ln = min(l1, l2); base *= 1.0 - 0.96 * smoothstep(0.022, 0.012, ln); base += SOD * 0.10 * S(3, 2).x * exp(-pow((ln - 0.020) / 0.004, 2.0));
  // dashboard and mirror: near black, the passing lamp slides over them
  float pass = exp(-pow((fract(TR + 0.5) - 0.5) * 3.4, 2.0)) * (1.0 - QT), y0 = -0.84 - 0.03 * p.x * p.x + 0.13 * exp(-pow(abs(p.x + 0.72) / 0.42, 4.0)), dk = smoothstep(y0 + 0.02, y0 - 0.02, p.y);
  vec3 dash = SOD * (0.0015 + 0.12 * pass * (0.5 + 0.8 * S(3, 2).x) * exp(-pow((p.y - y0 + 0.012) * 50.0, 2.0)) * exp(-pow(p.x - 1.6 + 3.2 * fract(TR + 0.5), 2.0) * 1.2)) + SOD * 0.012 * exp(-pow((p.y - y0) * 60.0, 2.0)); base = mix(base, dash, dk);
  vec2 mp = rot(-0.05) * (p - vec2(0.42, 0.86)); float md = sbox(mp, vec2(0.27, 0.052)) - 0.045; vec3 mc = md < -0.022 ? soft(vec2(-mp.x * 2.0 - 0.3, mp.y * 2.2 + 0.04), 0.35, ro, M, zoom) * vec3(1.0, 0.55, 0.5) * 0.6 : vec3(0.002) + SOD * 0.06 * pass * exp(-pow((md + 0.006) / 0.007, 2.0)) * step(0.0, mp.y); base = mix(base, mc, smoothstep(0.006, -0.006, md));
  float sw = 0.10 * sin(uTime * 2.1) * (0.3 + 0.7 * uEnergy) * (1.0 - QT); vec2 g0 = vec2(0.42, 0.80), gp = rot(sw) * (p - g0); float st = max(abs(gp.x) - 0.003, max(gp.y, -0.20 - gp.y)), bead = length(vec2(gp.x, mod(gp.y, 0.036) - 0.018)) - 0.013; if (gp.y > 0.0 || gp.y < -0.20) bead = 1.0; float tas = max(abs(gp.x) - 0.016 - 0.10 * (-0.20 - gp.y), max(gp.y + 0.20, -0.33 - gp.y)); float cd = min(min(st, bead), tas);
  base = mix(base, SOD * (0.006 + 0.22 * pass * smoothstep(-0.012, 0.0, cd) * step(gp.x, 0.0)) + MAG * 0.02 * S(3, 2).y, smoothstep(0.004, -0.004, cd));
  return base;
}

// ---- what belongs to our own car
void own(vec2 p, vec3 ro, vec3 rd, inout vec3 col, inout float dep) {
  if (V == 0) { float x = p.x + 0.12, y0 = -0.80 - 0.10 * x * x - 0.05 * pow(abs(x), 4.0), d = p.y - y0; if (d > 0.01) return;    // the bonnet, black paint: lamps slide over it
    float cr = exp(-pow((abs(x) - 0.62) * 9.0, 2.0)), z = sat(-d * 4.5); vec3 n = normalize(vec3(0.55 * x + 0.5 * sign(x) * cr * (abs(x) - 0.62) * 4.0, 1.0, 0.62 * exp(-z * 3.0) - 0.16)), r = reflect(rd, n); r.y = abs(r.y) + 0.02; r = normalize(r); float F = 0.05 + 0.6 * pow(1.0 - max(dot(-rd, n), 0.0), 4.0);
    vec3 c = env(ro, r, 4, 3.0) * F * 0.8; float l = lampOver(ro, r, 0.8), l2 = lampOver(ro, r, 3.0); vec3 lc = DIN < 0.0 ? mix(SOD, vec3(1.0, 0.30, 0.16), smoothstep(0.45, 1.0, uBuild)) : SOD; c += lc * (l * 2.6 + l2 * 0.16) * (0.35 + 1.0 * S(3, 2).x) * (1.0 - 0.6 * QT); c *= 0.4 + 0.6 * smoothstep(0.0, 0.12, z);
    c += lc * beads(p * vec2(26.0, 40.0)) * (0.02 + 0.45 * l2) * smoothstep(0.0, 0.05, z); c += SOD * 0.05 * (0.3 + S(3, 2).x) * exp(-pow((d + 0.006) * 200.0, 2.0)); float k = smoothstep(0.004, -0.004, d); col = mix(col, c, k); if (k > 0.3) dep = 1.0; return; }
  if (V != 3) return; float XB = -1.86; if (rd.x > -0.001) return; float t = (XB - ro.x) / rd.x; vec3 q = ro + rd * t; float z = q.z, y = q.y, fp = t * PX; if (t < 0.0 || z > 2.55 || t > abs(dep)) return;
  float top = 0.98 - 0.10 * smoothstep(1.0, 2.5, z) - 0.55 * smoothstep(2.25, 2.62, z) + 0.75 * smoothstep(1.15, 0.45, z), d = max(y - top, 0.24 + 0.10 * smoothstep(1.9, 2.5, z) - y); vec2 w = vec2(z - 1.62, y - 0.33); float wl = length(w), arch = 0.40 - wl; d = max(d, arch); float k = smoothstep(fp, -fp, d);
  float pass = exp(-pow((fract(TR + 0.5) - 0.5) * 3.0, 2.0)) * (1.0 - QT); vec3 lc = DIN < 0.0 ? mix(SOD, vec3(1.0, 0.30, 0.16), smoothstep(0.45, 1.0, uBuild)) : SOD; if (arch > 0.0 && wl < 0.42) { col = mix(col, vec3(0.0006), smoothstep(-fp, fp, arch)); dep = t; }
  if (wl < 0.33) { float a = atan(w.y, w.x), hub = smoothstep(0.205 + fp, 0.205, wl); vec3 n = normalize(vec3(1.0, w.y * 3.0 * (1.0 - 2.0 * step(0.13, wl)), w.x * 3.0 * (1.0 - 2.0 * step(0.13, wl)))), r = reflect(rd, n); r.y = abs(r.y); float l = lampOver(q, r, 3.5); vec3 c = vec3(0.002) + lc * 0.018 * pass * smoothstep(0.26, 0.33, wl) * step(0.0, w.y + 0.1); float sp = 0.75 + 0.25 * cos(a * 8.0 + T0 * 40.0) * exp(-SH * 30.0);
    c = mix(c, (lc * (0.05 + 1.5 * l + 0.45 * pass * (0.4 + S(3, 2).x) * pow(abs(sin(a * 1.0 + 0.7)), 6.0)) + TEAL * 0.035) * sp * (1.0 - 0.65 * exp(-pow((wl - 0.13) / 0.014, 2.0))), hub); col = mix(col, c, smoothstep(0.33, 0.33 - fp * 1.5, wl)); dep = t; }
  if (k > 0.0) { float b = (y - 0.62) * 1.6 + 0.9 * smoothstep(0.80, 0.98, y) - 0.5 * smoothstep(0.42, 0.24, y); vec3 n = normalize(vec3(1.0, b + 0.5 * exp(-pow((wl - 0.44) / 0.05, 2.0)) * w.y / max(wl, 0.1), 0.10 * sin(z * 1.3) + 1.3 * smoothstep(2.0, 2.6, z))), r = normalize(reflect(rd, n)); float F = 0.05 + 0.75 * pow(1.0 - max(dot(-rd, n), 0.0), 4.0); vec3 e; if (r.y < 0.0) e = lc * 0.05 * (0.4 + pass); else { e = env(vec3(-1.8, y, z), r, 6, 2.0); }
    float l = lampOver(q, r, 1.0), l2 = lampOver(q, r, 4.0); vec3 c = e * F + lc * (l * 2.4 + l2 * 0.20) * (0.3 + S(3, 2).x) * (0.25 + F); float chrome = exp(-pow((y - 0.66) / 0.011, 2.0)); c = mix(c, lc * (0.20 + 0.8 * pass) + e, chrome * 0.8); float ys = smoothstep(0.012, 0.0, abs(y - 0.76) - 0.045); c += ys * vec3(1.0, 0.55, 0.02) * (0.02 + 0.16 * pass * (0.4 + S(3, 2).x)); c += lc * beads(vec2(z * 17.0, y * 22.0)) * (0.025 + 0.22 * pass * (0.4 + S(3, 2).x)); col = mix(col, c, k); if (k > 0.3) dep = t; }
}
void main() {
  world(); vec3 ro; mat3 M; float zoom, dep = 4000.0; camera(ro, M, zoom); PX = 2.0 * zoom / uRes.y; SEA = -3.0 - 15.0 * BR;
  vec2 p = (vUv - 0.5) * vec2(uRes.x / uRes.y, 1.0) * 2.0; vec3 col;
  if (V == 1) { col = windscreen(p, ro, M, zoom) * (1.0 - 0.45 * QT); oCol = vec4(clamp(col, 0.0, 9.0), 1.0); return; }
  vec3 rd = normalize(M * vec3(p * zoom, 1.0)); float mouth = uDropAge < 0.45 && S(6, 2).y > 0.5 && V != 2 ? 55.0 * pow(1.0 - uDropAge / 0.45, 1.5) : 0.0;
  col = world3(ro, rd, dep);
  if (mouth > 0.4) { float tp = mouth / max(rd.z, 0.05); vec2 q = ro.xy + rd.xy * tp - vec2(0, 0.6); if (length(q) > TRAD && q.y > -0.6) { float s = DIN; float t = tubeHit(ro, rd); col = SOD * 0.05 + tube(ro, rd, t) * 1.3; dep = t; } }     // the mouth of the tunnel flies past us
  if (V == 2 && dep < 0.0) boats(p, ro, M, zoom, 0.0, col);
  own(p, ro, rd, col, dep);
  col *= 1.0 - 0.45 * QT; if (any(isnan(col)) || any(isinf(col))) col = vec3(0);
  oCol = vec4(clamp(col, 0.0, 9.0), dep);
}
