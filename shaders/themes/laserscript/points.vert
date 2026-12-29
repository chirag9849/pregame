// Every stroke is a thin rectangle placed here from its number. Strokes 0..11263: 64 signs, 44 strokes each, four parts (quarters of each stroke, or halves and a mirrored copy);
// at a drop the same strokes fly off and build a space. The next 1024: the slow curve (8 echoes of 128). Then a few single beams.
flat out vec4 vAB; flat out vec4 vW; flat out vec4 vCore; flat out vec3 vHalo;
const int GS = 44, NG = 11264, NC = 1024; const vec3 ICE = vec3(0.80, 0.93, 1.0);
vec4 S(int i) { return texelFetch(uSim, ivec2(i, 0), 0); }
vec3 laser(float i) { i = mod(i, 6.0); return i < 0.5 ? vec3(0.0, 0.80, 1.0) : i < 1.5 ? vec3(1.0, 0.03, 0.05) : i < 2.5 ? vec3(0.06, 1.0, 0.22) : i < 3.5 ? vec3(1.0, 0.36, 0.0) : i < 4.5 ? vec3(0.13, 0.14, 1.0) : vec3(1.0, 0.02, 0.50); }
// The second beam: it only comes on at the drop.
vec3 laser2(float i) { i = mod(i, 6.0); return i < 0.5 ? vec3(1.0, 0.0, 0.55) : i < 1.5 ? vec3(0.75, 0.85, 1.0) : i < 2.5 ? vec3(0.10, 0.22, 1.0) : i < 3.5 ? vec3(1.0, 0.0, 0.30) : i < 4.5 ? vec3(0.0, 0.95, 0.75) : vec3(0.0, 0.75, 1.0); }
vec2 dir(float a) { return vec2(cos(a), sin(a)); }
vec2 poly(float n, float t, float a) { float k = floor(t * n), f = t * n - k; return mix(dir(6.28318 * k / n + a), dir(6.28318 * (k + 1.0) / n + a), f); }
// The alphabet. Invented signs, each of one body (24 strokes), one second stroke (10) and one small mark (10). t runs along the part, corner = where the beam turns.
const vec2 SPIRAL[8] = vec2[8](vec2(-0.9, -0.9), vec2(-0.9, 0.9), vec2(0.9, 0.9), vec2(0.9, -0.6), vec2(-0.35, -0.6), vec2(-0.35, 0.35), vec2(0.35, 0.35), vec2(0.35, 0.35));
vec2 body(int k, float r, float t, out float turn) {
  float q = floor(r * 4.0) * PI * 0.5; turn = 0.0;
  if (k == 0) return 0.92 * dir(6.28318 * t + q);
  if (k == 1) return 0.95 * dir(4.71 * t + q);
  if (k == 2) { turn = 4.0; return 1.08 * poly(4.0, t, PI * 0.25); }
  if (k == 3) { turn = 3.0; return 1.12 * poly(3.0, t, r < 0.5 ? PI * 0.5 : -PI * 0.5) - vec2(0.0, r < 0.5 ? 0.2 : -0.2); }
  if (k == 4) { turn = 6.0; float s = t * 6.0, z = floor(s); vec2 a = SPIRAL[int(z)], b = SPIRAL[int(z) + 1]; return rot(q) * mix(a, b, s - z); }
  if (k == 5) return mix(0.18, 0.98, t) * dir(11.8 * t + q);
  if (k == 6) { turn = 3.0; vec2 p = t < 0.6667 ? dir(PI * t * 1.5) * 0.98 : vec2(mix(-0.98, 0.98, (t - 0.6667) * 3.0), 0.0); return rot(q) * (p - vec2(0.0, 0.42)); }
  if (k == 7) { turn = 2.0; return t < 0.5 ? dir(PI * 1.55 * t * 2.0 + q) : 0.6 * dir(PI * (1.0 + 1.55 * (t - 0.5) * 2.0) + q); }
  if (k == 8) return (0.62 + 0.42 * cos(18.8496 * t)) * dir(6.28318 * t + (r < 0.5 ? 0.5236 : -0.5236));
  turn = 6.0; return 1.0 * poly(6.0, t, 0.0);
}
vec2 second(int k, float r, float t) {
  if (k == 0) return 0.34 * dir(6.28318 * t);
  if (k == 1) { float x = r < 0.5 ? 0.0 : 0.3; return vec2(x, mix(1.6, -1.5, t)); }
  if (k == 2) return vec2(mix(-1.0, 1.0, t), -1.32);
  if (k == 3) return vec2(mix(-0.55, 0.55, t), 0.45 - 0.9 * abs(t - 0.5)) * vec2(1.0, r < 0.5 ? 1.0 : -1.0);
  if (k == 4) return 1.28 * dir(mix(0.15, 1.75, t) + floor(r * 4.0) * PI * 0.5);
  return mix(vec2(-1.1, -1.25), vec2(1.1, 1.25), t) * vec2(r < 0.5 ? 1.0 : -1.0, 1.0);
}
vec2 mark(int k, float r, float t) {
  float x = r < 0.33 ? -0.6 : r < 0.66 ? 0.0 : 0.6;
  if (k == 0) return vec2(x, 1.5) + 0.13 * dir(6.28318 * t);
  if (k == 1) return vec2(x, -1.5) + 0.13 * dir(6.28318 * t);
  if (k == 2) return vec2(mix(-0.5, 0.5, t), 1.45);
  return vec2(1.2, -0.9) + 0.22 * dir(4.4 * t);
}
// Stroke i of the sign with this seed. cap: the beam starts, stops or turns there.
void sign_(float seed, int i, vec2 part, out vec2 a, out vec2 b, out vec2 cap) {   // part: which piece of the stroke, 0..1
  vec3 h = hash3(seed * 917.0 + 1.0), g = hash3(seed * 531.0 + 7.0); float t0 = float(i) + part.x, t1 = float(i) + part.y;
  if (i < 24) { int k = int(h.x * 10.0); float turn, u; a = body(k, g.x, t0 / 24.0, turn); b = body(k, g.x, t1 / 24.0 - 1e-5, u); cap = vec2(i == 0, i == 23);
    if (turn > 0.5) { int m = int(24.0 / turn + 0.5); cap = max(cap, vec2(i % m == 0, i % m == m - 1)); } if (k == 0) cap = vec2(0.0); }
  else if (i < 34) { int k = int(h.y * 6.0); int kb = int(h.x * 10.0); if ((k == 0 || k == 3) && kb == 3) k = 2; if (k == 1 && (kb == 2 || kb == 4 || kb == 9)) k = 4; if (k == 5 && kb == 0) k = 0;   /* no crosses, stars or letters */ a = second(k, g.y, (t0 - 24.0) / 10.0); b = second(k, g.y, (t1 - 24.0) / 10.0); cap = vec2(i == 24, i == 33); if (k == 0) cap = vec2(0.0); if (k == 3) cap = max(cap, vec2(i == 29, i == 28)); }
  else { int k = int(h.z * 5.0), k2 = int(h.y * 6.0); if (k == 2 && (k2 == 1 || k2 == 5)) k = 0; a = mark(k, g.z, (t0 - 34.0) / 10.0); b = mark(k, g.z, (t1 - 34.0) / 10.0); cap = vec2(i == 34, i == 43) * float(k > 1); if (k == 4) a = b = vec2(99.0); }
  if (part.y < 0.99) cap.y = 0.0; if (part.x > 0.01) cap.x = 0.0;
}
vec3 turn3(vec3 p, float a, float b) { p.xz = rot(a) * p.xz; p.yz = rot(b) * p.yz; return p; }
// Where a sign stands in each view, in front of a camera at 0 looking down -z (the frame is 1 high at z = -1).
vec3 place(int v, int copy, float k, vec2 p, vec4 s3, vec4 s4, vec4 s5, out float width, out float dim) {
  float col = mod(k - 1.0, 8.0), row = floor((k - 1.0) / 8.0), rel = max(s3.x - k, 0.0), sway = sin(uTime * 0.13 + uViewSeed); dim = 1.0;
  if (v == 0) { float rows = clamp(s5.x - floor(s4.x / 8.0), 0.0, 2.0); width = 0.0036;
    vec3 q = vec3((col - 3.5) * 0.205, (s5.x - row) * 0.305 - 0.152 * rows, 0.0) + vec3(p * 0.084, 0.0); float near = 1.0 - smoothstep(0.05, 0.6, s5.y); q.x -= near * 0.70 * (S(6).x - 3.5) * 0.205; q = turn3(q, 0.10 * sway, 0.05 * cos(uTime * 0.11));   // the camera reads along, and steps back in the build
    if (uSlow > 0.5) { q.y -= 0.21 - 0.152 * rows; dim *= exp(-5.0 * max(s5.x - row, 0.0)); }   // slow songs: one line of signs under the curve
    return q * (1.04 + 0.46 * near) - vec3(0.0, 0.0, 1.0); }
  if (v == 1) { width = 0.0062; float up = copy == 0 ? -1.0 : 1.0, z = -1.50 - (s5.x - row) * 0.62 - p.y * 0.20; vec3 q = vec3((col - 3.5) * 0.35 + p.x * 0.155, up * 0.56, z); dim = exp(-0.13 * (s5.x - row)) * (copy == 0 ? 1.0 : 0.55); q.xy = rot(0.10 * sway) * q.xy; q.x += 0.03 * sway * q.z; return q; }
  if (v == 2) { width = 0.0075; float a = k * 0.9 + 0.7 * s3.z + (copy == 1 ? PI : 0.0), z = -1.0 - rel * 0.26; vec2 d = dir(a), e = vec2(-d.y, d.x); dim = exp(-0.028 * rel); vec3 q = vec3(d * 0.78 + e * p.x * 0.20, z - p.y * 0.25); q.xy += vec2(sin(z * 0.35 + uTime * 0.2), cos(z * 0.3 + uTime * 0.17)) * 0.05 * z; return q; }
  width = 0.0078; float z = -1.0 - rel * 0.60; dim = (rel < 0.5 ? 1.0 : 0.55 * exp(-0.13 * rel)); vec3 q = vec3(p * 0.40, 0.0); q.xy = rot(0.05 * rel * sway) * q.xy; q = turn3(q, 0.35 * sway, 0.12 * cos(uTime * 0.17)); float to = fract(uViewSeed * 0.37) < 0.5 ? 1.0 : -1.0; return q + vec3(to * (0.36 * rel - 0.30), 0.06 * rel - 0.02, z);
}
const float PH = 1.61803399;
vec3 ico(int i) { int k = i / 4, m = i % 4; vec2 s = vec2((m & 1) == 0 ? 1.0 : -1.0, (m & 2) == 0 ? PH : -PH); return (k == 0 ? vec3(0.0, s) : k == 1 ? vec3(s, 0.0) : vec3(s.y, 0.0, s.x)) / 1.902113; }
const int IE[60] = int[60](0,1, 0,8, 0,10, 0,4, 0,5, 1,8, 1,10, 1,6, 1,7, 2,3, 2,9, 2,11, 2,4, 2,5, 3,9, 3,11, 3,6, 3,7, 4,5, 4,8, 4,9, 5,10, 5,11, 6,7, 6,8, 6,9, 7,10, 7,11, 8,9, 10,11);
vec3 geode(int j, float t, vec4 s3, vec4 s5, out float I) {
  int sh = j / 360; I = 0.0; if (sh < 4) { int e = (j % 360) / 12; float f = (float(j % 12) + t) / 12.0, r = sh == 0 ? 0.30 : sh == 1 ? 0.74 : sh == 2 ? 1.65 : 3.6; r *= 1.0 + 0.10 * s5.w; vec3 p = mix(ico(IE[e * 2]), ico(IE[e * 2 + 1]), f) * r;
    I = sh == 0 ? 1.0 : sh == 1 ? 1.0 : 0.8; float w = s3.z * (sh % 2 == 0 ? 1.0 : -0.62); return turn3(p, w + float(sh), w * 0.37 + 0.4) - vec3(0.0, 0.0, 1.45); }
  j -= 1440; if (j < 480) { int e = j / 40; float f = (float(j % 40) + t) / 40.0; I = 0.5; vec3 p = ico(e) * mix(0.30, 4.0, f * f); return turn3(p, s3.z, s3.z * 0.37 + 0.4) - vec3(0.0, 0.0, 1.45); }
  return vec3(0.0);
}
vec3 vault(int j, float t, vec4 s3, vec4 s5, out float I) {
  float D = 0.95, go = fract(s3.y * 0.9), H = 0.10; vec3 q; I = 0.0; float n = floor(s3.y * 0.9);
  if (j < 896) { float k = float(j / 56), f = (float(j % 56) + t) / 56.0; float a = PI * f; q = vec3(-1.55 * cos(a), 1.30 * sin(a), -(k + 1.0 - go) * D); I = 1.1; }
  else if (j < 2944) { j -= 896; int l = j / 64; float s = l % 2 == 0 ? 1.0 : -1.0, f = (float(j % 64) + t) / 4.0, a = (float(l / 2) + s * (f - go)) / 16.0; a = fract(a + 1.0 - s * mod(n, 16.0) / 16.0 * 0.0); float side = step(0.0, a) ; q = vec3(-1.55 * cos(PI * a), 1.30 * sin(PI * a), -(f + 1.0 - go) * D); I = 0.42 * side; }
  else if (j < 3400) { j -= 2944; float l = float(j / 38), f = (float(j % 38) + t) / 38.0; q = vec3((l - 5.5) / 5.5 * 1.55, 0.0, -0.4 - f * f * 15.0); I = 0.55; }
  else return vec3(0.0);
  q.y -= 0.50; q.xy = rot(0.12 * sin(s3.z * 0.7)) * q.xy; q.x += 0.02 * q.z * sin(s3.z); return q;
}
vec3 warp(int j, float t, vec4 s3, vec4 s5, out float I) {
  float D = 0.42, n = floor(s3.y * 2.6), go = fract(s3.y * 2.6); I = 0.0; float sides = mod(S(4).z, 2.0) < 0.5 ? 4.0 : 3.0; vec3 q; float z, k;
  if (j < 1920) { k = float(j / 48); z = k + 1.0 - go; q.xy = poly(sides, (float(j % 48) + t - 1e-3) / 48.0, PI * 0.25); I = mod(k + n, 4.0) < 0.5 ? 1.3 : 0.5; }
  else if (j < 1920 + 160 * int(sides)) { j -= 1920; float l = float(j / 160); z = (float(j % 160) + t) * 0.25 + 0.2; q.xy = dir(6.28318 * l / sides + PI * 0.25); I = 0.8; }
  else return vec3(0.0);
  float r = 1.05 + 0.12 * sin(z * 0.8 - s3.y) + 0.12 * s5.w; q.xy = rot(z * 0.085 * sin(s3.z * 0.5 + 1.0) * 1.1 + s3.z * 0.6) * q.xy * r; q.x *= 1.35; q.z = -z * D; q.xy += vec2(sin(s3.z * 0.8), cos(s3.z * 0.6)) * 0.007 * z * z * D; return q;
}
vec3 tess(int j, float t, vec4 s3, vec4 s5, out float I) {
  int c = j / 512; I = 0.0; if (c > 5) return vec3(0.0); j %= 512; int e = j / 16, ax = e / 8, b = e % 8; float f = (float(j % 16) + t) / 8.0 - 1.0; vec3 o = vec3((b & 1) == 0 ? -1.0 : 1.0, (b & 2) == 0 ? -1.0 : 1.0, (b & 4) == 0 ? -1.0 : 1.0);
  vec4 p = ax == 0 ? vec4(f, o) : ax == 1 ? vec4(o.x, f, o.yz) : ax == 2 ? vec4(o.xy, f, o.z) : vec4(o, f); float w = s3.z * 1.1 - float(c) * 0.075;
  p.xw = rot(w) * p.xw; p.yz = rot(w * 0.7) * p.yz; p.zw = rot(w * 0.43 + 0.5) * p.zw; vec3 q = p.xyz / (2.35 - p.w) * (1.05 + 0.10 * s5.w); q = turn3(q, w * 0.31, 0.35); I = c == 0 ? 1.25 : 0.42 * exp(-0.35 * float(c)); return q * vec3(1.15, 1.0, 1.0) - vec3(0.0, 0.0, 1.55);
}
vec3 space3(int type, int j, float t, vec4 s3, vec4 s5, out float I) { return type == 0 ? geode(j, t, s3, s5, I) : type == 1 ? vault(j, t, s3, s5, I) : type == 2 ? warp(j, t, s3, s5, I) : tess(j, t, s3, s5, I); }
vec3 curve(float t, float ph, vec4 s2) {
  float m = ph * 0.35, k = floor(m), f = smoothstep(0.35, 1.0, fract(m)); vec3 h = hash3(k + 5.0), g = hash3(k + 6.0); vec2 a = vec2(1.0 + floor(h.x * 2.99), 2.0 + floor(h.y * 2.99)), b = vec2(1.0 + floor(g.x * 2.99), 2.0 + floor(g.y * 2.99)); t *= 6.28318;
  vec3 p = mix(vec3(sin(a.x * t + ph), sin(a.y * t + ph * 0.6), cos(a.x * t + ph * 0.8)), vec3(sin(b.x * t + ph), sin(b.y * t + ph * 0.6), cos(b.x * t + ph * 0.8)), f); return p * vec3(0.66, 0.38, 0.45);
}
void main() {
  int seg = gl_VertexID / 6, cr = gl_VertexID % 6, v = int(uView + 0.5); vec4 s0 = S(0), s1 = S(1), s2 = S(2), s3 = S(3), s4 = S(4), s5 = S(5), s6 = S(6), s7 = S(7);
  gl_Position = vec4(2.0, 2.0, 0.0, 1.0); vAB = vec4(0.0); vW = vec4(1.0); vCore = vec4(0.0); vHalo = vec3(0.0);
  vec3 A, B, acc = laser(s1.x); vec2 cap = vec2(0.0); float I = 0.0, hot = 0.0, W = 0.003, space = s2.x * step(0.5, s2.y), live = (1.0 - s2.z) * (1.0 - s2.w);
  float party = (1.0 - uSlow) * (1.0 - 0.75 * uGentle) * live, K = exp(-7.0 * s7.z) * (1.0 - uSlow) * (1.0 - 0.75 * uGentle) * (1.0 - s2.w), spb = uBpm > 1.0 ? 60.0 / uBpm : 0.47;   // K: 1 on the kick, gone before the next
  float lamps = uFlash * 0.45 + uStage * 0.55;
  if (seg < NG) {
    int id = seg / GS, i = seg % GS, piece = id / 64, slot = id % 64; bool solo = v == 0 || v == 3; int copy = solo ? 0 : piece % 2; float hl = solo ? 0.25 : 0.5; vec2 part = (solo ? float(piece) : float(piece / 2)) * hl + vec2(0.0, hl); vec4 g = texelFetch(uSim, ivec2(slot, 1), 0); bool have = g.z > 0.5 && !(space < 0.5 && g.z <= s4.x && s4.y > 0.5 * (mod(g.z - 1.0, 8.0) + 0.5) / 8.0);
    float head = g.x / max(g.w, 0.01) * float(GS), dim = 0.0; vec2 a = vec2(0.0), b = vec2(0.0); A = B = vec3(0.0, 0.0, -1.0);
    if (have) {
      float h0 = float(i) + part.x; sign_(g.y, i, part, a, b, cap); if (a.x > 50.0 || head < h0) { have = false; a = b = vec2(0.0); } else if (head < h0 + hl) { b = mix(a, b, (head - h0) / hl); cap.y = 1.0; }
      float shake = s5.y * s5.y * 0.10; if (shake > 0.001) { vec2 j = vec2(noise(vec2(uTime * 23.0, g.z)), noise(vec2(uTime * 21.0, g.z + 40.0))) - 0.5; a += j * shake * 2.0; b += j * shake * 2.0; }
      A = place(v, copy, g.z, a, s3, s4, s5, W, dim); float d; B = place(v, copy, g.z, b, s3, s4, s5, W, d);
      // Every beat strikes its sign at giant size in the middle, then it flies to its place in the sentence. In view 1 it stands there until the next one comes.
      float struck = g.w < 0.05 ? 1.0 - smoothstep(0.22, 0.72, g.x / spb) : 0.0; if (v == 1 && g.w < 0.05) struck = max(struck, 1.0 - smoothstep(0.02, 0.9, s3.x - g.z)); struck *= party;
      W *= 1.0 + (v == 0 ? 0.5 : 1.3) * K;
      if (struck > 0.001) { float sc = v == 3 ? 0.50 : v == 1 ? 0.35 : 0.29, w1 = 0.0055 * (1.0 + 1.7 * K); vec3 c = v == 3 ? place(3, 0, g.z, vec2(0.0), s3, s4, s5, d, d) : vec3(0.0, 0.0, v == 1 ? -1.35 : -1.0); A = mix(A, c + vec3(a * sc, 0.0), struck); B = mix(B, c + vec3(b * sc, 0.0), struck); W = mix(W, w1, struck); if (copy == 1) dim *= 1.0 - struck; }
      else if (v != 3) dim *= 1.0 - 0.55 * K;
      float fresh = exp(-max(g.x - g.w, 0.0) * 3.2), pick = hash(g.z + 0.37 * uStreakSeed), side = A.x < 0.0 ? uLeft : uRight, r = hash(g.z * 1.7 + floor(uBeat));
      float relit = (r < 0.25 ? uStage : r < 0.5 ? uTop : r < 0.75 ? side : uBack) + (pick < 0.3 ? uStreak : 0.0);
      I = (0.30 + 1.9 * fresh + 1.5 * relit * step(0.3, hash(g.z + floor(uBeat) * 3.1)) + 0.5 * s5.y) * dim * mix(live, 0.12 * (1.0 - s2.w), s2.z); hot = sat(fresh * 1.2 + 0.7 * relit); I += struck * dim * (0.5 + 1.0 * K); I += have ? 1.5 * exp(-0.35 * max(head - float(i), 0.0)) * dim * live : 0.0;
    }
    if (!have) { I = 0.0; dim = 0.0; }
    if (space > 0.5) {
      int type = int(mod(uView + s4.z + 3.0, 4.0)); float ia, ib; vec3 P = space3(type, seg, 0.0, s3, s5, ia), Q = space3(type, seg, 1.0, s3, s5, ib);
      float e = clamp((s5.z - 0.03 - 0.12 * hash(float(seg / 11) * 0.37)) / 0.24, 0.0, 1.0); e = 1.0 - pow(1.0 - e, 3.0); vec3 burst = (hash3(float(seg / 11)) - 0.5) * sin(PI * e) * vec3(1.6, 1.0, 1.2);
      if (ia <= 0.0) { P = A * 3.0; Q = B * 3.0; } A = mix(A, P, e) + burst; B = mix(B, Q, e) + burst; W = mix(W, 0.0072, e); cap = mix(cap, type == 0 && seg < 1440 ? vec2(seg % 12 == 0, seg % 12 == 11) : type == 3 && seg < 512 ? vec2(seg % 16 == 0, seg % 16 == 15) : vec2(0.0), step(0.5, e));
      float zone = -A.z, run = exp(-pow((zone - uKickAge * 9.0) * 0.9, 2.0) - 1.5 * uKickAge) * uEnergy * (1.0 - 0.7 * uGentle), grp = A.x < -0.25 ? uLeft : A.x > 0.25 ? uRight : uStage;
      float J = ia * (0.55 + 0.35 * K + 0.10 * uFlash + 0.5 * run + 0.15 * uBack + 0.25 * grp) * exp(-0.17 * zone); I = mix(max(I, 0.9 * step(0.001, dim)), J, e) + 0.5 * exp(-6.0 * s5.z) * float(ia > 0.0 || e < 0.5); hot = mix(1.0, ia > 0.9 ? 0.22 + 0.25 * K : 0.35 * run, e); W *= 1.0 + 0.8 * K * e;
      bool two = type == 0 ? seg / 360 % 2 == 0 || seg >= 1440 : type == 1 ? seg >= 896 && seg < 2944 && (seg - 896) / 64 % 2 == 0 : type == 2 ? seg < 1920 && mod(float(seg / 48) + floor(s3.y * 2.6), 2.0) < 0.5 : seg / 512 >= 2; if (two) acc = mix(acc, laser2(s1.x), e); if (ia <= 0.0) I *= 1.0 - e;
    } else if (s2.x > 0.01 && s5.z > 1.0 && !have) {   // the space folds up into the point it came from
      int type = int(mod(uView + s4.z + 3.0, 4.0)); float ia, ib; A = space3(type, seg, 0.0, s3, s5, ia); B = space3(type, seg, 1.0, s3, s5, ib); vec3 c = vec3(0.0, 0.0, -1.4); A = mix(c, A, s2.x); B = mix(c, B, s2.x); I = ia * 0.5 * s2.x; W = 0.004; cap = vec2(0.0);
    }
  } else if (seg < NG + NC) {
    int j = seg - NG, c = j / 128; float t = float(j % 128), ph = s3.w * 2.2 - float(c) * 0.085 * (1.0 + s4.w), show = max(s2.z, max(0.9 * s4.w * uGentle, 0.75 * uSlow)) * (1.0 - 0.7 * space); if (show < 0.01) return;
    A = curve(t / 128.0, ph, s2); B = curve((t + 1.0) / 128.0, ph, s2); float still = 1.0 - 0.93 * s2.w, big = (0.86 + 0.16 * s4.w + 0.05 * sin(uTime * 0.7)) * still, w0 = wave(t / 128.0), w1 = wave((t + 1.0) / 128.0); A.y += w0 * 0.05 * s4.w; B.y += w1 * 0.05 * s4.w;
    float sw = sin(uTime * 0.1 + uViewSeed); vec3 off = vec3(0.0, v == 0 ? 0.13 * uSlow * (1.0 - s2.w) : 0.0, -1.35); big *= v == 2 ? mix(0.55, 1.0, s2.z) : v == 0 ? mix(1.22, 0.78, uSlow) : 1.0; if (v == 3) show *= mix(0.4, 1.0, s2.z);
    if (v == 1) { A = A.xzy * vec3(1.5, 0.35, 1.9); B = B.xzy * vec3(1.5, 0.35, 1.9); off = vec3(0.0, -0.20 - 0.02 * float(c), -1.75); }
    if (v == 2) off.z = -1.0 - 0.34 * float(c);
    if (v == 3) { A = turn3(A * 1.9, 0.7 + 0.3 * sw, 0.35); B = turn3(B * 1.9, 0.7 + 0.3 * sw, 0.35); off = vec3(0.0, 0.0, -1.5); } else { A = turn3(A, 0.35 * sw, 0.0); B = turn3(B, 0.35 * sw, 0.0); }
    A = A * big + off; B = B * big + off; W = v == 3 ? 0.0075 : 0.0048; float bead = exp(-14.0 * fract(t / 128.0 - s3.w * 1.1)); I = show * (c == 0 ? 1.0 : 0.38 * exp(-0.28 * float(c))) * (0.42 + 0.8 * s4.w + 0.35 * uFlash + (c == 0 ? 1.6 * bead : 0.0)) * mix(1.0, 0.20 + 0.10 * sin(uTime * 0.8), s2.w); hot = c == 0 ? sat(0.35 + bead + 0.4 * s4.w) : 0.0;
  } else {
    int j = seg - NG - NC; float ans = s7.x, F = exp(-5.0 * ans) * (1.0 - uSlow) * (1.0 - 0.75 * uGentle) * (1.0 - s2.w) * max(live, space), open = 1.0 - 0.75 * exp(-13.0 * ans); if (j >= 256) return;
    if (v == 0 && j == 0 && s4.y < 0.5 && space < 0.5 && s4.x > 0.5) { float x = mix(-0.95, 0.95, s4.y * 2.0); A = vec3(x, 0.6, -1.0); B = vec3(x, -0.6, -1.0); I = 2.0; hot = 1.0; W = 0.004; }
    else if (j >= 8 && j < 40 && F > 0.01) {   // the snare: a fan of beams opens. At the drop it bursts out of the far end of the space, in the second colour
      float f = float(j - 8) / 31.0, side = mod(s6.z, 2.0) < 0.5 ? 1.0 : -1.0; I = 1.2 * F; hot = 0.45; W = 0.0045 * (1.0 + F);
      if (space > 0.5 || v == 2) { vec2 d = dir(6.28318 * (f * 0.96875 + 0.5 * hash(s6.z))); if (j % 4 != 0) return; float r = mix(0.10, 0.9, open); A = vec3(d * r * 0.30, -1.0); B = vec3(d * (r + 0.75 * open) * vec2(1.2, 1.0), -1.0); if (space > 0.5) { acc = laser2(s1.x); hot = 0.1; I = 1.6 * F; } }
      else if (v == 3 || j % 4 != 0) return;
      else { float a = (f / 0.9032 - 0.5) * 2.5 * open; vec2 d = vec2(sin(a), cos(a) * side); A = vec3(0.0, -0.56 * side, -1.0); B = A + vec3(d * 1.9, v == 1 ? -0.8 : 0.0); }
    }
    else if (v == 1 && j >= 40 && j < 72 && space < 0.5 && live > 0.05) {   // view 1: a hall of standing beams between floor and ceiling; every kick lights others
      int c = (j - 40) % 8, r = (j - 40) / 8; float x = (float(c) - 3.5) * 0.35, z = -1.9 - float(r) * 0.75, on = step(hash(float(j) * 1.37 + s6.y * 0.73), 0.38); if (abs(x) < 0.3 && r < 1) return;
      A = vec3(x, 0.56, z); B = vec3(x, -0.56, z); I = smoothstep(0.3, 0.9, live) * (0.16 + on * (0.25 + 1.2 * K)) * exp(-0.15 * float(r)); hot = on * K; W = 0.0045 * (1.0 + 1.8 * K * on); cap = vec2(1.0);
    }
    else if (v == 3 && j >= 72 && j < 248 && space < 0.5 && F > 0.01) {   // view 3: the snare answers with the mirrored figure
      int i = (j - 72) % GS; float q = float((j - 72) / GS) * 0.25; vec4 g = texelFetch(uSim, ivec2(int(mod(s0.y - 1.0 + 64.0, 64.0)), 1), 0); if (g.z < 0.5) return; vec2 a, b; float d; sign_(g.y, i, vec2(q, q + 0.25), a, b, cap); if (a.x > 50.0) return;
      A = place(3, 0, g.z, a, s3, s4, s5, W, d) * vec3(-1.0, 1.0, 1.0); B = place(3, 0, g.z, b, s3, s4, s5, W, d) * vec3(-1.0, 1.0, 1.0); W *= 1.0 + 1.2 * F; I = 2.2 * F; hot = 0.6 * F + 0.2;
    }
    else return;
  }
  if (I < 0.004) return;
  // Cut at the lens, project, and lay a rectangle over the stroke.
  const float N = 0.09; if (A.z > -N && B.z > -N) return; if (A.z > -N) { A = mix(B, A, (-N - B.z) / (A.z - B.z)); cap.x = 0.0; } else if (B.z > -N) { B = mix(A, B, (-N - A.z) / (B.z - A.z)); cap.y = 0.0; }
  vec2 a = A.xy / -A.z * uRes.y, b = B.xy / -B.z * uRes.y; vec2 lim = uRes * 0.5 + 60.0; if (min(a.x, b.x) > lim.x || max(a.x, b.x) < -lim.x || min(a.y, b.y) > lim.y || max(a.y, b.y) < -lim.y) return;
  vec2 w = vec2(W / -A.z, W / -B.z) * uRes.y * 0.62; float low = min(1.0, max(w.x, w.y) / (0.0011 * uRes.y)); I *= mix(0.35, 1.0, low); w = clamp(w, vec2(0.0011, 0.0011) * uRes.y, vec2(0.0085 * (1.0 + 0.7 * K)) * uRes.y);
  a += uRes * 0.5; b += uRes * 0.5; vec2 d = b - a; float L = length(d); if (L < 0.01) { if (cap.x + cap.y < 0.5) return; d = vec2(1.0, 0.0); } else d /= L; vec2 n = vec2(-d.y, d.x); float e = max(w.x, w.y) * 5.2 + 2.0;
  vec2 c = cr == 0 ? vec2(0, -1) : cr == 1 || cr == 3 ? vec2(1, -1) : cr == 2 || cr == 4 ? vec2(0, 1) : vec2(1, 1); vec2 p = mix(a, b, c.x) + n * c.y * e + d * (c.x > 0.5 ? (cap.y > 0.5 ? e : 1.0 + 0.5 * min(L, 12.0)) : (cap.x > 0.5 ? -e : -1.0 - 0.5 * min(L, 12.0)));
  vAB = vec4(a, b); vW = vec4(w, cap); vCore = vec4(mix(acc * 1.3, ICE, smoothstep(0.25, 0.75, hot)) * I * 1.5, 0.8); vHalo = acc * I * 0.55; gl_Position = vec4(p / uRes * 2.0 - 1.0, 0.0, 1.0);
}
