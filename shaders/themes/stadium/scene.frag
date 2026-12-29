// name: Sea of lights
// views: 4
// sim: 8 1
// points: 136329
// mode: points
// ---- the stadium: this block stands word for word in scene.frag and points.vert ----
// Metres. The bowl is a circle stretched by KZ along z; the stage stands at the +z end. r = distance from the middle in the unstretched circle.
const float KZ = 1.2, PI2 = 6.2831853;
vec3 ro, cf, cr, cu, gf, gr, P0, colA, colB; float cz, eye, gLit, gFar, gBig, gSoft, gOn, gUp, gHold; int gPat; vec4 wv[3], sn, lm;   // three waves: where they start, age, strength; the last snare: section, age
float tierY(float r) { return r < 62.0 ? 0.0 : r < 100.0 ? 2.5 + (r - 62.0) * 0.487 : 30.0 + (r - 98.0) * 0.69; }
void near1(float t, float r, float r0, float r1, inout float best, inout int id, int me) { if (t > 0.05 && t < best && r >= r0 && r <= r1) { best = t; id = me; } }
void cone(vec3 o, vec3 d, float r0, float r1, float y0, float y1, inout float best, inout int id, int me) {
  float m = (r1 - r0) / (y1 - y0), a = r0 + (o.y - y0) * m, b = d.y * m, A = dot(d.xz, d.xz) - b * b, B = dot(o.xz, d.xz) - a * b, C = dot(o.xz, o.xz) - a * a, D = B * B - A * C; if (D < 0.0 || abs(A) < 1e-6) return;
  D = sqrt(D); float t = (-B - D) / A, u = (-B + D) / A; near1(t, a + b * t, r0, r1, best, id, me); near1(u, a + b * u, r0, r1, best, id, me);
}
void drum(vec3 o, vec3 d, float R, float y0, float y1, inout float best, inout int id, int me) {
  float A = dot(d.xz, d.xz), B = dot(o.xz, d.xz), C = dot(o.xz, o.xz) - R * R, D = B * B - A * C; if (D < 0.0) return; D = sqrt(D); float t = (-B - D) / A, u = (-B + D) / A; near1(t, o.y + d.y * t, y0, y1, best, id, me); near1(u, o.y + d.y * u, y0, y1, best, id, me);
}
float trace(vec3 o, vec3 d, float far, out int id) {   // 1 floor 2 lower tier 3 upper tier 4 front of the upper tier 5 wall behind the lower 6 barrier 7 roof 8 back wall 9 outside 10 screen 11 stage 12 town
  id = 0; float b = far; vec3 O = vec3(o.xy, o.z / KZ), E = vec3(d.xy, d.z / KZ);
  if (d.y < 0.0) { float t = (1.55 - O.y) / E.y, r = length(O.xz + E.xz * t); vec3 g = o + d * t; if (t > 0.05 && t < b && r < 62.0 && g.z < 42.5 && !(abs(g.x) < 2.6 && g.z > -1.0)) { b = t; id = 1; }
    t = -O.y / E.y; r = length(O.xz + E.xz * t); if (t < b) { if (r < 62.0) { b = t; id = 1; } else if (r > 153.0) { b = t; id = 12; } } }
  cone(O, E, 62.0, 100.0, 2.5, 21.0, b, id, 2); cone(O, E, 98.0, 150.0, 30.0, 66.0, b, id, 3); cone(O, E, 126.0, 153.0, 81.0, 84.0, b, id, 7);
  drum(O, E, 98.0, 26.5, 31.0, b, id, 4); drum(O, E, 100.5, 20.0, 30.0, b, id, 5); drum(O, E, 62.0, 0.0, 2.5, b, id, 6); drum(O, E, 151.0, 66.0, 83.0, b, id, 8); drum(O, E, 153.0, 0.0, 84.0, b, id, 9);
  float t = (58.0 - o.z) / d.z; vec3 h = o + d * t; if (t > 0.05 && t < b && abs(h.x) < 25.0 && h.y > 2.0 && h.y < 21.0) { b = t; id = 10; }
  if (o.z < 43.9) { t = (44.0 - o.z) / d.z; h = o + d * t; if (t > 0.05 && t < b && abs(h.x) < 27.0 && h.y < 2.0 && h.y > 0.0) { b = t; id = 11; } }
  t = (2.0 - o.y) / d.y; h = o + d * t; if (t > 0.05 && t < b && abs(h.x) < 27.0 && h.z > 44.0 && h.z < 60.0) { b = t; id = 11; }
  return b;
}
void palette(float k, out vec3 a, out vec3 b) {
  k = floor(5.0 * hash(k + 3.7)); a = vec3(1.0, 0.50, 0.12); b = vec3(1.0, 0.86, 0.62);
  if (k > 0.5) { a = vec3(0.04, 0.16, 1.0); b = vec3(0.24, 0.66, 1.0); } if (k > 1.5) { a = vec3(1.0, 0.03, 0.34); b = vec3(0.10, 0.16, 1.0); }
  if (k > 2.5) { a = vec3(1.0, 0.05, 0.03); b = vec3(1.0, 0.55, 0.14); } if (k > 3.5) { a = vec3(0.02, 0.75, 0.60); b = vec3(0.75, 1.0, 0.85); }
}
// The hands near the lens: sideways, how far, how high the wrist, all in metres from the camera's feet.
const int NH = 8;
bool hands() { return uView > 2.5; }
float slope() { return uView < 0.5 ? 0.57 : 0.0; }
float hop(float h, float lag) { float f = fract(uBeatPhase - lag - 0.10 * h); return 4.0 * f * (1.0 - f) * uDrums * (1.0 - uSlow) * (0.25 + 0.75 * gBig) * step(h, 0.35 + 0.5 * gBig); }
float handD(int i) { float k = float(i); return uView < 0.5 ? 4.1 + 0.80 * k : i == 0 ? 1.28 : 1.10 + 0.62 * k; }
vec3 hand(int i, out float lean, out float h) {
  float k = float(i); vec3 q = hash3(k * 7.3 + floor(uViewSeed) + 2.0); h = q.z; float D = handD(i), X, Y;
  if (uView < 0.5) { X = (fract(k * 0.618 + 0.13 * uViewSeed) * 2.0 - 1.0) * D * 1.45; Y = 2.02 + 0.22 * q.y; }
  else if (i == 0) { X = 0.20; Y = 2.16; }
  else { X = (fract(k * 0.618 + 0.27) * 2.0 - 1.0) * D * 1.15; if (abs(X / D) < 0.24) X += sign(X + 0.01) * 0.30 * D; Y = 2.05 + 0.20 * q.y + 0.02 * D; }
  if (uView > 2.5) Y += i == 0 ? 2.05 : 1.98; float s = sin(uBeatPhase * PI2 / mix(4.0, 8.0, gSoft) + 0.35 * X + (h - 0.5) * 1.1), am = mix(0.05, 0.15, gSoft) * (1.0 - 0.7 * uQuiet); lean = 0.9 * s * am / 0.15 * 0.5 + (h - 0.5) * 0.35;
  return vec3(X + s * am, D, Y + 0.20 * hop(h, 0.0) - 0.6 * uQuiet * step(0.5, float(i)) - 0.10 * abs(s) * gSoft - (i > 0 ? (1.0 - smoothstep(0.0, 0.25, gOn - 0.6 * hash(h + 3.0))) * 0.5 : 0.0) + 0.05 * gBig);
}
float cap(vec2 p, vec2 a, vec2 b, float ra, float rb) { vec2 e = b - a, q = p - a; float t = clamp(dot(q, e) / dot(e, e), 0.0, 1.0); return length(q - e * t) - mix(ra, rb, t); }
float smin(float a, float b, float k) { float h = max(k - abs(a - b), 0.0) / k; return min(a, b) - h * h * k * 0.25; }
float handShape(vec2 q, float h) {   // wrist at 0, fingers up; distance in metres
  if (abs(q.x) > 0.30 || q.y > 0.30) return 1.0; if (h > 0.5) q.x = -q.x; float d = smin(cap(q, vec2(0, -0.02), vec2(0.01, -0.30), 0.027, 0.045), cap(q, vec2(0.01, -0.30), vec2(0.09, -3.20), 0.045, 0.110), 0.03);
  d = smin(d, cap(q, vec2(-0.012, 0.045), vec2(0.014, 0.070), 0.036, 0.034), 0.03); float curl = mix(0.45, 1.0, fract(h * 7.0));
  for (int k = 0; k < 4; k++) { float x = float(k) - 1.5, l = (0.080 - 0.008 * x * x) * (k == 0 ? 1.0 : curl); d = smin(d, cap(q, vec2(x * 0.021, 0.085), vec2(x * (0.021 + 0.10 * l), 0.098 + l), 0.0100, 0.0082), 0.010); }
  return smin(d, cap(q, vec2(0.030, 0.030), vec2(0.078, 0.082), 0.0135, 0.0100), 0.020);
}
float headShape(vec2 q, float h, float D) {   // one person of a row, feet at 0
  float y = 1.47 + 0.30 * h, hr = fract(h * 23.0); q.x += (hr - 0.5) * 0.25 * max(q.y - y + 0.2, 0.0); float d = (length((q - vec2(0.0, y)) / vec2(0.78, 1.0)) - 0.112) * 0.85; if (hr > 0.6) d = smin(d, cap(q, vec2(0.0, y - 0.02), vec2(0.0, y - 0.22), 0.088, 0.10), 0.03); else if (hr < 0.18) d = min(d, length(q - vec2(0.0, y + 0.13)) - 0.045); d = smin(d, cap(q, vec2(0.0, y - 0.08), vec2(0.0, y - 0.18), 0.052, 0.062), 0.03);
  d = smin(d, cap(vec2(abs(q.x), q.y), vec2(0.03, y - 0.22), vec2(0.165, y - 0.30), 0.045, 0.058), 0.05); d = min(d, max(abs(q.x) - 0.215 - 0.05 * (y - 0.3 - q.y), q.y - (y - 0.24)));
  if (fract(h * 9.0) < 0.35) { float s = 0.10 * sin(uBeatPhase * PI2 / 4.0 + h * 9.0); vec2 el = vec2(0.25, y + 0.02), wr = vec2(0.22 + s, y + 0.27); d = smin(d, cap(q, vec2(0.18, y - 0.30), el, 0.052, 0.040), 0.03); d = smin(d, cap(q, el, wr, 0.040, 0.026), 0.02); d = smin(d, cap(q, wr, wr + vec2(0.3 * s, 0.085), 0.034, 0.030), 0.02); } return d;
}
const int NR = 4; float rowD(int k) { return uView < 0.5 ? 3.7 + 2.2 * float(k) : 3.2 * pow(1.50, float(k)); }
float rowAt(vec3 d, int k, float D, out float edge) {   // how much a row of people covers this ray; edge = distance to the outline in metres
  float t = D / max(dot(d, gf), 0.05); vec3 p = d * t; float w = 0.56, x = dot(p, gr) + 17.3 * float(k) + 0.2, y = p.y + eye + slope() * D, c = floor(x / w); edge = 1.0; if (y > 2.4 || y < 0.0) return y < 0.0 ? 1.0 : 0.0;
  for (int j = 0; j < 2; j++) { float n = c + (j == 0 ? 0.0 : fract(x / w) < 0.5 ? -1.0 : 1.0), h = hash(vec2(n, float(k) + 5.0)); if (h < 0.10) continue; vec2 q = vec2(x - (n + 0.5 + 0.35 * (h - 0.5)) * w - mix(0.03, 0.07, gSoft) * sin(uBeatPhase * PI2 / 8.0 + 6.0 * h) , y - 0.16 * hop(fract(h * 5.0), 0.004 * D)); edge = min(edge, headShape(q, fract(h * 13.0), D)); }
  float b = 0.004 + 0.030 / D + 0.0012 * D; return smoothstep(b, -b, edge);
}
float booth(vec3 d, out float e) {   // the one on the stage, seen from behind, at a table
  float D = 4.3, t = D / max(dot(d, gf), 0.05); vec3 p = d * t; vec2 q = vec2(dot(p, gr) - 0.95, p.y + eye); float s = sin(uBeatPhase * PI2 / 4.0), hp = hop(0.1, 0.0) * 0.05; q.x -= 0.03 * s; q.y -= hp; e = 1.0;
  if (abs(q.x) < 1.6 && q.y < 2.7) {
    vec2 h = q - vec2(0.02 * s, 1.62); e = (length(h / vec2(0.80, 1.0)) - 0.125) * 0.85; e = min(e, abs(length(h / vec2(0.92, 1.05)) - 0.137) < 0.012 && h.y > 0.0 ? -0.004 : 1.0); e = min(e, length((vec2(abs(h.x), h.y + 0.01) - vec2(0.115, 0.0)) / vec2(0.55, 1.0)) - 0.045);
    e = smin(e, cap(q, vec2(0.0, 1.50), vec2(0.0, 1.38), 0.055, 0.075), 0.05); e = smin(e, cap(q, vec2(-0.17, 1.30), vec2(0.17, 1.30), 0.085, 0.085), 0.10); e = smin(e, cap(q, vec2(0.0, 1.24), vec2(0.0, 0.92), 0.19, 0.155), 0.10);
    float up = max(gBig, 0.65 * gSoft); vec2 el = mix(vec2(0.36, 1.02), vec2(0.36, 1.58), up), wr = mix(vec2(0.26, 0.98), vec2(0.40 + 0.10 * s, 1.88), up); e = smin(e, cap(q, vec2(0.21, 1.30), el, 0.060, 0.046), 0.04); e = smin(e, cap(q, el, wr, 0.044, 0.028), 0.02);
    e = smin(e, max(handShape(rot(0.15 * s) * (q - wr), 0.2), wr.y - 0.02 - q.y), 0.01); e = smin(e, cap(q, vec2(-0.21, 1.30), vec2(-0.35, 1.03), 0.060, 0.046), 0.04); e = smin(e, cap(q, vec2(-0.35, 1.03), vec2(-0.24, 0.96), 0.044, 0.034), 0.02); q.y += hp;
    e = min(e, max(abs(abs(q.x) - 0.085) - 0.075, q.y - 0.95));
  }
  vec2 g = vec2(dot(p, gr) - 0.95, p.y + eye); e = min(e, max(abs(g.x) - 1.05, abs(g.y - 0.88) - 0.045)); e = min(e, max(abs(g.x) - 0.92, abs(g.y - 0.42) - 0.42)); e = min(e, max(abs(abs(g.x) - 0.68) - 0.17, abs(g.y - 0.95) - 0.05)); return smoothstep(0.006, -0.006, e);
}
bool hidden(vec3 d, float far) {   // is a point behind the people near the lens?
  float e, h, l; if (uView > 0.5 && uView < 1.5) return booth(d, e) > 0.5; if (!hands()) return false;
  if (uView > 2.5) for (int i = 0; i < 3; i++) { vec3 w = hand(i, l, h); vec3 p = d * (w.y / max(dot(d, gf), 0.05)); if (handShape(rot(-l) * vec2(dot(p, gr) - w.x, p.y + eye + slope() * w.y - w.z), h) < 0.0) return true; } return false;
}
void setup() {
  vec4 a = texelFetch(uSim, ivec2(0, 0), 0), b = texelFetch(uSim, ivec2(1, 0), 0); gLit = a.x; gFar = a.y; gBig = a.z; gSoft = a.w; gOn = b.x; gUp = b.y; gHold = b.z; sn = texelFetch(uSim, ivec2(2, 0), 0); lm = texelFetch(uSim, ivec2(7, 0), 0); for (int i = 0; i < 3; i++) wv[i] = texelFetch(uSim, ivec2(3 + i, 0), 0);
  float ph = floor(uBeat / 32.0); palette(ph + floor(uNight * 7.0) * 0.31 + step(0.5, gBig) * 11.0, colA, colB); float w = smoothstep(0.0, 0.7, gSoft); colA = mix(colA, vec3(1.0, 0.50, 0.20), w); colB = mix(colB, vec3(1.0, 0.76, 0.50), w); gPat = int(4.0 * hash(floor(uBeat / 16.0) + 0.5));
  float s1 = hash(uViewSeed), s2 = hash(uViewSeed + 7.3), sg = s2 < 0.5 ? -1.0 : 1.0, v = min(uViewAge, 90.0), br = sin(uTime * 0.23) * 0.5; vec3 ta; cz = 1.25; eye = 2.0; P0 = vec3(3.0 * sg, 2.1, -14.0);
  if (uView < 0.5) { float th = sg * (0.30 + 0.45 * s1) + sg * 0.0012 * v - 0.5 * PI, r = 112.0; ro = vec3(cos(th) * r, tierY(r), sin(th) * r * KZ); eye = 3.7; ta = vec3(0.0, -8.0 + 1.0 * br, 18.0); cz = 1.18; }
  else if (uView < 1.5) { ro = vec3(-1.5 + 0.012 * v, 2.0, 46.5); eye = 3.2; ta = vec3(-3.0, -13.0 + br, -70.0); cz = 1.32; P0 = vec3(-9.0, 2.1, 8.0); }
  else if (uView < 2.5) { float out1 = gBig * smoothstep(0.3, 4.0, uDropAge), th = s1 * PI2 + sg * uTime * 0.022, hi = step(0.6, s2 * 7.0 - floor(s2 * 7.0)); ro = vec3(cos(th) * mix(100.0, 34.0, hi) + 15.0 * out1, mix(108.0, 158.0, hi) - 0.10 * v + 26.0 * out1, sin(th) * (mix(112.0, 38.0, hi) + 15.0 * out1)); ro.x = cos(th) * (mix(100.0, 34.0, hi) + 15.0 * out1); eye = 0.0; ta = vec3(-cos(th), 0.0, -sin(th)) * mix(24.0, 4.0, hi) + vec3(0.0, 5.0, 0.0); cz = mix(1.35, 1.25, hi); }
  else { ro = vec3(9.0 * sg * (0.4 + s1), 0.0, -6.0 - 14.0 * s2); eye = 4.2 + 0.03 * br; ta = vec3(-4.0 * sg, -4.0, 58.0); cz = 1.30; }
  ro.y += eye; if (uView < 2.5) ta = mix(ta, P0, 0.45 * gUp); cz *= 1.0 + 0.22 * gUp + 0.05 * smoothstep(1.2, 0.0, uDropAge) + 0.02 * br;
  cf = normalize(ta - ro); cr = normalize(cross(cf, vec3(0, 1, 0))); cu = cross(cr, cf); gf = normalize(vec3(cf.x, 0.0, cf.z)); gr = cr;
  if (uView > 2.5) { float l, h; vec3 w = hand(0, l, h); P0 = ro + gr * w.x + gf * w.y; P0.y = w.z; }
}
// Pictures the crowd draws. Heart: 0 at the tip, 1 high. From above it lies in the bowl, from the floor it stands on the stands, six times round.
float heart(vec2 p) { p.x = abs(p.x); if (p.y + p.x > 1.0) return length(p - vec2(0.25, 0.75)) - 0.3536; vec2 a = p - vec2(0.0, 1.0), b = p - 0.5 * max(p.x + p.y, 0.0); return sqrt(min(dot(a, a), dot(b, b))) * sign(p.x - p.y); }
float heartAt(vec3 P, float th) {
  if (uView < 0.5 || uView > 1.5 && uView < 2.5) { vec2 g = normalize(gf.xz); return heart(vec2(P.x * -g.y + P.z * g.x, dot(P.xz, g) * (uView < 0.5 ? 0.72 : 1.0) + 72.0) / 165.0); }
  float u = (fract(th * 6.0 / PI2 + (uView < 1.5 ? 0.0 : 0.5)) - 0.5) * PI2 / 6.0 * 118.0; return heart(vec2(u, P.y - 7.0) / 50.0);
}
// What the band on one wrist does. P where, r and th in the bowl, k 0 floor 1 lower 2 upper, h this person's own number.
vec3 band(vec3 P, float r, float th, float k, float h, float h2) {
  float dp = length(P - P0), w = 0.0;
  for (int i = 0; i < 3; i++) { vec4 q = wv[i]; if (q.z < 0.02) continue;      // every kick: a wave from a new place, both ways round the stands and straight over the floor
    float d; if (k < 0.5) d = length(P.xz - vec2(cos(q.x), sin(q.x) * KZ) * 62.0); else { float a = abs(fract((th - q.x) / PI2 + 0.5) - 0.5) * PI2; d = a * 88.0 + (r - 62.0) * 0.35; }
    float x = 270.0 * q.y - d + 7.0 * (h - 0.5); w += q.z * smoothstep(-7.0, 0.0, x) * exp(-max(x, 0.0) / 36.0) * exp(-0.5 * q.y); }
  float g = 0.5 * lm.x + 0.4 * (k < 0.5 ? lm.y : k < 1.5 ? lm.w : lm.z) + 0.5 * uStreak * step(0.6, h2), calm = 1.0 - 0.9 * gHold;
  float mixc = smoothstep(-0.25, 0.25, sin(gPat == 2 ? r * 0.10 - uBeatPhase * PI2 / 16.0 : th * 2.0 - uBeatPhase * PI2 / 32.0 + 0.02 * r) + 0.25 * (h - 0.5));
  float sw = 0.5 + 0.5 * sin(uBeatPhase * PI2 / 16.0 + th * 2.0 + r * 0.05); vec3 c = mix(colA, colB, mixc);
  float l = mix(0.62, 1.15 + 0.55 * sw, gSoft) + (0.25 + 0.15 * sw) * gBig + 0.55 * g * mix(1.0, 0.6, gSoft);
  float ps = floor(uBeat / 16.0), po = uBeat - 16.0 * ps + uPhase, m = mod(ps, 8.0), pw = smoothstep(0.0, 1.0, po) * smoothstep(16.0, 15.0, po) * (1.0 - smoothstep(0.0, 0.2, gUp)) * (1.0 - gHold) * step(0.4, uDropAge);
  if (m == 1.0 || m == 6.0) { float f = fract((uBeat + uPhase) * 0.25), R = 165.0 * pow(f, 0.75), q = (r - R) / 9.0, o = exp(-q * q) * (1.0 - f * f * f); l = mix(l, 0.35 * l + 3.2 * o, pw); w *= 1.0 - 0.6 * pw; c = mix(c, colB, pw * o); }          // a huge ring opens on the bar
  if (m == 3.0) { float a = ps * 0.9, o = smoothstep(-0.25, 0.25, sin(dot(P.xz, vec2(cos(a), sin(a))) * 0.13 - uBeatPhase * PI2 / 8.0)); l = mix(l, 0.24 + 1.7 * o * l + 0.3 * o, pw); c = mix(c, mix(colA, colB, step(0.0, sin(dot(P.xz, vec2(cos(a), sin(a))) * 0.065 - uBeatPhase * PI2 / 16.0))), pw); }   // stripes
  l += 2.3 * w * calm; c = mix(c, mix(colB, vec3(1.0), 0.35), 0.65 * min(w * calm, 1.0));
  if (abs(fract(th / PI2 - sn.x + 0.5) - 0.5) < 0.045) l += 3.4 * exp(-7.0 * sn.y) * step(0.62, fract(h * 17.3 + floor(sn.y * 14.0) * 0.377)) * calm * uDrums;   // a snare: one section sparkles
  float hw = max(gHold, m == 5.0 ? pw : 0.0); if (hw > 0.01) { float s = heartAt(P, th), in1 = smoothstep(0.02, -0.02, s); if (k < 0.5 && (uView > 2.5 || uView > 0.5 && uView < 1.5)) { l = mix(l, 0.95 * l + 0.15, hw); c = mix(c, vec3(1.0, 0.10, 0.20), 0.8 * hw); } else {
    l = mix(l, 0.34 + in1 * (1.75 + 0.6 * sin(uBeatPhase * PI2 / 8.0 + s * 7.0) + 0.5 * l) + 0.6 * exp(-max(s, 0.0) * 16.0), hw); c = mix(c, mix(vec3(1.0, 0.03, 0.13), vec3(1.0, 0.42, 0.40), smoothstep(-0.05, -0.30, s) * 0.6), hw * max(in1, 0.75)); } }
  l *= (0.50 + 1.0 * h2 * h2) * (1.0 - 0.88 * uQuiet); if (h > gOn) l *= 0.03;
  float ord = k < 0.5 ? min(dp, 76.0) : 80.0 + floor((r - 62.0) / 5.5) * 5.5; l *= smoothstep(gLit + 1.5, gLit - 1.5, ord + 3.0 * h2) * (1.0 + 0.8 * gUp);             // the build: ring by ring to black
  float front = gFar - dp; l *= smoothstep(-2.0, 2.0, front); float hot = exp(-max(front, 0.0) / 34.0) * step(-2.0, front) * smoothstep(1.5, 0.5, uDropAge); c = mix(c, vec3(1.0, 0.90, 0.72), hot); l += 2.6 * hot;   // the drop: from one to all
  return c * l;
}
// ---- end of the shared block ----
in vec2 vUv; out vec4 oCol;
vec3 beam(vec3 d, float tmax, vec3 O, vec3 B, float w0, float open, float len) {   // light in the haze: nearest point between the ray and the beam
  vec3 v = O - ro; float b = dot(d, B), k = max(1.0 - b * b, 1e-4), dv = dot(d, v), bv = dot(B, v), u = (b * dv - bv) / k; u = clamp(u, 0.0, len); float t = dot(O + B * u - ro, d); if (t < 0.0) return vec3(0); t = min(t, tmax);
  u = clamp(dot(ro + d * t - O, B), 0.0, len); float w = w0 + open * u, q = length(ro + d * t - O - B * u) / w; return vec3(exp(-q * q) * w0 / w / sqrt(k + 0.01) * exp(-u / len * 3.0) * smoothstep(len, len * 0.6, u));
}
void main() {
  setup(); vec2 p = (vUv * 2.0 - 1.0) * vec2(uRes.x / uRes.y, 1.0); vec3 d = normalize(p.x * cr + p.y * cu + cz * cf), c;
  float alive = (1.0 - 0.9 * uQuiet), lit = smoothstep(0.0, 170.0, gLit) * smoothstep(0.0, 200.0, gFar), lamp = (0.10 + 0.55 * lm.x + 0.25 * gBig) * alive; vec3 mixcol = 0.5 * (colA + colB), key = mix(vec3(1.0, 0.80, 0.56), mixcol, 0.35);
  float dark = 1.0 - smoothstep(0.35, 0.95, gUp);
  // the people near the lens, nearest first, so that whatever they cover is never worked out
  vec3 acc = vec3(0); float tr = 1.0, e, cv, hh, l; vec3 rim = (mixcol * lit * (0.10 + 0.5 * lamp) + key * lm.w * 0.25 * dark) * alive;
  if (uView > 0.5 && uView < 1.5) { cv = booth(d, e); { float y = dot(d * (4.3 / max(dot(d, gf), 0.05)), vec3(0, 1, 0)) + eye; acc = cv * (vec3(0.0003) + rim * 0.8 * smoothstep(-0.022, 0.0, e) * smoothstep(0.80, 1.35, y)); tr = 1.0 - cv; } }
  if (hands() && d.y < 0.35) {
    for (int k = 0; k < NR && tr > 0.01; k++) { float D = rowD(k);
      for (int i = 0; i < NH; i++) { float hd = handD(i); if (hd > D || k > 0 && hd <= rowD(k - 1)) continue; vec3 q = d * (hd / max(dot(d, gf), 0.05)); vec3 w = hand(i, l, hh); float qx = dot(q, gr) - w.x; if (abs(qx) > 1.3) continue; vec2 m = rot(-l) * vec2(qx, q.y + eye + slope() * w.y - w.z); if (abs(m.x) > 0.25 || m.y > 0.25) continue; float f = handShape(m, hh); if (f > 0.02) continue;
        float bl = 0.0012 * w.y + 0.004 / w.y; cv = smoothstep(bl, -bl, f); vec3 W = ro + gr * w.x + gf * w.y; W.y = ro.y - eye - slope() * w.y + w.z; vec3 g = band(W, uView < 0.5 ? 112.0 : 20.0, atan(W.z / KZ, W.x), uView < 0.5 ? 2.0 : 0.0, 0.0, 0.75); if (i == 0 && uView > 2.5) g = max(g, vec3(1.0, 0.80, 0.52) * 1.3 * gUp);
        float bd = smoothstep(0.014, 0.010, abs(m.y + 0.012)); vec3 s = vec3(0.0004) + rim * 0.5 * smoothstep(-0.012, 0.0, f) * smoothstep(-0.45, 0.0, m.y) + g * (0.16 * exp(-abs(m.y + 0.012) / 0.05) * (0.35 + 0.65 * smoothstep(-0.03, 0.0, f)) + 1.8 * bd); acc += tr * cv * s; tr *= 1.0 - cv; }
      cv = rowAt(d, k, D, e); if (cv > 0.0) { float y = d.y * D / max(dot(d, gf), 0.05) + eye + slope() * D; acc += tr * cv * (vec3(0.0002) + mixcol * lit * alive * (0.012 + 0.05 * lamp + 0.03 * gSoft) * smoothstep(-0.4, 1.7, y) + rim * 0.06 * smoothstep(-0.05, 0.0, e) * smoothstep(0.9, 1.7, y)); tr *= 1.0 - cv; }
    }
    if (tr < 0.01) { oCol = vec4(acc, 0.0); return; }
  }
  int id; float t = trace(ro, d, 2000.0, id); vec3 h = ro + d * t; float r = length(vec2(h.x, h.z / KZ)), th = atan(h.z / KZ, h.x);
  // night: a dark blue sky, the glow of the bowl on the haze above it
  float up = max(d.y, 0.0); c = vec3(0.0016, 0.0022, 0.0050) * exp(-2.0 * up) + mixcol * lit * (0.004 + 0.012 * lamp) * exp(-7.0 * up);
  if (id == 1 || id == 2 || id == 3) {      // the people as a glowing ground under their own lights
    float k = id == 1 ? 0.0 : id == 2 ? 1.0 : 2.0; vec3 g = band(h, r, th, k, 0.3, 0.55); float ai = 1.0; if (id > 1) { float a = abs(fract(th * 40.0 / PI2) - 0.5) * PI2 / 40.0 * r; ai = smoothstep(0.5, 1.0, a); float rows = fract(r / 1.45); ai *= 0.75 + 0.5 * smoothstep(0.35, 0.5, abs(rows - 0.5)) * smoothstep(220.0, 40.0, t); }
    c = g * 0.075 * ai + key * 0.004 * ai * lamp * lit; if (id == 1) c *= mix(1.0, 0.55 + 0.6 * smoothstep(0.2, 0.9, noise(h.xz * 1.3)), smoothstep(50.0, 10.0, t)) * (0.35 + 0.65 * smoothstep(4.0, 34.0, t)); if (id == 1) { float x = abs(h.x), s = h.z; c += key * lm.y * 0.10 * exp(-length(h.xz - vec2(0.0, 44.0)) / 18.0) * 0.4 * smoothstep(3.0, 25.0, t); if (h.y < 1.0 && x < 2.7 && s > -1.5 && s < 44.0) c = key * (0.004 + 0.02 * lm.y + (0.05 + 0.9 * lm.y) * smoothstep(0.35, 0.15, abs(x - 2.1)) * step(0.35, fract(s * 0.5))) * alive; }
    c *= exp(-max(t - 60.0, 0.0) / 420.0);
  } else if (id == 4) {                     // a ribbon of light round the front of the upper tier
    float y = (h.y - 26.5) / 4.5, run = 0.5 + 0.5 * sin(th * 6.0 - uBeatPhase * PI2 / 8.0); c = mixcol * smoothstep(0.42, 0.50, y) * smoothstep(0.72, 0.64, y) * (0.02 + 0.55 * pow(run, 4.0) * (0.25 + lamp) + 0.40 * lm.z * run) * alive * lit * smoothstep(-2.0, 6.0, gFar - length(h - P0));
  } else if (id == 5) c = vec3(1.0, 0.7, 0.4) * 0.010 * step(0.25, fract(th * 60.0)) * lit;
  else if (id == 7) { float e = (r - 126.0) / 27.0; c = mixcol * lit * lamp * 0.035 * exp(-e * 3.0) * (0.4 + 0.6 * smoothstep(0.06, 0.12, abs(fract(th * 72.0 / PI2) - 0.5))); if (ro.y > 84.0) c *= 0.5; }
  else if (id == 8) c = mixcol * 0.010 * lit * lamp; else if (id == 6) c = key * 0.02 * lamp * lit; else if (id == 9) c = key * 0.015 * smoothstep(0.2, 0.0, abs(fract(th * 48.0 / PI2) - 0.5) - 0.1) * smoothstep(84.0, 0.0, h.y);
  else if (id == 12) { vec2 g = floor(h.xz / 26.0), f = fract(h.xz / 26.0) - 0.5; float n = hash(g); c = vec3(0.0012, 0.0013, 0.0022) + vec3(1.0, 0.55, 0.22) * 0.05 * step(0.45, n) * exp(-dot(f, f) * 300.0) * exp(-t / 500.0); }
  else if (id == 10) {                      // the light wall: columns that stand as tall as the sound in them, mirrored
    if (d.z > 0.0) { vec2 q = vec2(h.x, h.y - 11.0), g = (floor(q / 0.5) + 0.5) * 0.5, f = abs(fract(q / 0.5) - 0.5); float R = length(g), s = spec(0.06 + 0.80 * abs(atan(g.x, -g.y)) / PI, R * 0.028), led = mix(1.0, 1.6 * smoothstep(0.45, 0.25, max(f.x, f.y)), smoothstep(110.0, 30.0, t));
      float sun = (exp(-pow((R - 4.4) / 0.6, 2.0)) + 0.35 * step(R, 4.4) * pow(R / 4.4, 3.0)) * (0.25 + 0.8 * uBass + 1.3 * lm.y); c = (mix(colB, vec3(1.0, 0.85, 0.65), 0.6) * sun + mix(colA, colB, 0.5 + 0.5 * sin(R * 0.5 - uBeatPhase * PI2 / 4.0)) * step(4.6, R) * (0.03 + 1.5 * s * s * (0.5 + 0.9 * lm.y)) * exp(-R / 22.0)) * led * alive * (1.0 - 0.85 * smoothstep(0.7, 1.0, gUp)); } else c = vec3(0.0);
  } else if (id == 11) c = key * (0.0015 + 0.02 * lm.y * exp(-0.1 * t)) * alive;
  // searchlights: eight behind the stage, sixteen round the roof
  float hz = (0.75 + 0.5 * noise(d * 5.0 + uTime * 0.05)), sp = smoothstep(0.35, 1.1, uDropAge); vec3 bs = vec3(0);
  if (uView < 0.5 || uView > 1.5) for (int i = 0; i < 8; i++) { float k = float(i) - 3.5, sw = sin(uBeatPhase * PI2 / 32.0 + abs(k) * 0.5); vec3 O = vec3(k * 6.4, 21.0, 58.0), B = normalize(vec3(k * (0.10 + 0.16 * gBig + 0.05 * sw), 1.0, -0.35 - 0.45 * gBig * (0.5 + 0.5 * sw) - 0.15 * sw)); bs += beam(d, t, O, B, 0.45, 0.009, 420.0) * (0.10 + 1.1 * lm.y + 0.8 * lm.w) * mix(colB, vec3(1.0, 0.9, 0.75), 0.5); }
  for (int i = 0; i < 12; i++) { float a = (float(i) + 0.5) / 12.0 * PI2, m = mod(float(i), 2.0), sw = sin(uBeatPhase * PI2 / 32.0 + m * PI); vec3 O = vec3(cos(a) * 126.0, 84.0, sin(a) * 126.0 * KZ), in1 = vec3(-cos(a), 0.0, -sin(a));
    vec3 B = normalize(in1 * mix(0.9, 0.25 + 0.55 * sw, gBig) + vec3(0.0, mix(-0.42 + 0.12 * sw, 1.0, gBig), 0.0) + 0.35 * sw * vec3(-in1.z, 0.0, in1.x)); float on = 0.9 * lm.z * (m > 0.5 ? 1.0 : 0.6) + 1.2 * uStreak * step(0.5, hash(float(i) + uStreakSeed)) + 0.35 * gBig * sp + 0.10 * gSoft * uHold; if (on < 0.015) continue; bs += beam(d, t, O, B, 0.5, 0.010, 420.0) * on * mix(colA, vec3(1.0), 0.25); if (t > dot(O - ro, d) - 2.0 && dot(O - ro, d) > 0.0) { float q = length(cross(O - ro, d)) / (0.7 + 0.004 * length(O - ro)); bs += (exp(-q * q) + 0.05 / (1.0 + q * q)) * on * 1.6; } }
  c += bs * hz * dark * alive * 0.75 * smoothstep(0.0, 200.0, gFar);
  c += mixcol * lit * lamp * 0.007 * (1.0 - exp(-t / 260.0)) + key * lm.y * 0.05 * dark * exp(-6.0 * length(cross(d, normalize(vec3(0.0, 11.0, 58.0) - ro)))) * step(uView, 0.5 + 2.6 * step(2.5, uView));
  c = c * tr + acc;
  oCol = vec4(max(c, 0.0), 0.0);
}
