// name: Iron giants
// views: 4
// sim: 480 544
// Three steel robots as tall as a ten storey house in a night arena. Eyes, furnace and seams are warm, the light behind them is cold.
in vec2 vUv; out vec4 oCol;
#define ROW 2
// ---- shared by scene.frag and sim.frag (keep the two copies equal) ----
// uSim, 480 x 544: row 0 springs, row 1 joints of now, row 2 joints of the last frame (the depth picture belongs to these), row 3 camera, eyes and the balls round every limb,
// row 0 from 80: flash gate, lamps (81, 82), the leap (84), the light in the palm (85); from 96: 16 cells a giant, 8 a side: foot now, its step, its landing, hand, speed of the hand.
// rows 4.. small depth picture + light shafts, rows 274.. smoke and dust.
#define NG 3
const float SW = 480.0, SH = 544.0, PH = 270.0;
vec3 Cam, Fw, Rt, Up, LM, LL, LR; float Zoom; uvec3 Mk = uvec3(0u);      // camera, three lamps far behind, zoom, limbs this ray can touch
const vec4 Root[NG] = vec4[NG](vec4(0.0, 0.0, 0.0, 1.0), vec4(-26.0, 15.0, 0.24, 0.92), vec4(26.0, 10.0, -0.22, 0.97));   // x, z, turn, size
const vec2 Turn[NG] = vec2[NG](vec2(1.0, 0.0), vec2(0.971338, 0.237703), vec2(0.975897, -0.218230));
vec4 S(int x, int y) { return texelFetch(uSim, ivec2(x, y), 0); }
vec4 J4(int g, int i) { return S(g * 24 + i, ROW); }
vec3 J(int g, int i) { return S(g * 24 + i, ROW).xyz; }
vec3 rq(vec4 q, vec3 v) { return v + 2.0 * cross(q.xyz, cross(q.xyz, v) + q.w * v); }
vec3 iq(vec4 q, vec3 v) { return v + 2.0 * cross(q.xyz, cross(q.xyz, v) - q.w * v); }
vec3 toL(vec3 p, int g) { p.xz -= Root[g].xy; p /= Root[g].w; return vec3(Turn[g].x * p.x - Turn[g].y * p.z, p.y, Turn[g].y * p.x + Turn[g].x * p.z); }
vec3 dirW(vec3 v, int g) { return vec3(Turn[g].x * v.x + Turn[g].y * v.z, v.y, -Turn[g].y * v.x + Turn[g].x * v.z); }
vec3 toW(vec3 p, int g) { p = dirW(p, g) * Root[g].w; p.xz += Root[g].xy; return p; }
mat3 fore(int g, int s) { vec3 y = J(g, 20 + s * 2), z = J(g, 21 + s * 2); return mat3(cross(y, z), y, z); }   // frame of a forearm
// Whose kick is it: beat 0 of the bar belongs to all three, the other three to one giant each, in an order that changes every four bars.
float act(int g, float b) { float q = mod(b, 4.0); if (q < 0.5) return 1.0; float o = floor(hash(floor(b / 16.0) + 3.0) * 3.0), d = hash(floor(b / 16.0) + 8.0) < 0.5 ? 1.0 : 2.0; return mod(o + d * q, 3.0) == float(g) ? 1.0 : 0.0; }
vec4 F4(int g, int s, int k) { return S(96 + g * 16 + s * 8 + k, 0); }
vec4 hipQ(int g) { vec2 h = J4(g, 3).zw; return normalize(vec4(0.0, h.y * 0.5, h.x * 0.5, 1.0)); }      // the hips tilt and turn with the legs
float wob(float t, float s) { return noise(vec2(t, s)) * 2.0 - 1.0; }
void lamps() { if (uView < 2.5) { LM = vec3(0.0, 31.0, 62.0); LL = vec3(-50.0, 40.0, 46.0); LR = vec3(50.0, 40.0, 46.0); } else { LM = vec3(-6.0, 26.0, -100.0); LL = vec3(-58.0, 34.0, -84.0); LR = vec3(46.0, 34.0, -88.0); } }
void camera() {
  lamps();
  float t = uTime, a = min(uViewAge, 60.0), sd = uViewSeed, m = hash(sd) * 2.0 - 1.0; vec3 at; float fov;
  float shake = 0.10 * uDrums * exp(-9.0 * uBeatAge) * (0.4 + uEnergy), la = S(84, 0).z, op = S(2, 0).x; if (la < 2.0) shake += 1.1 * exp(-4.5 * la) * cos(20.0 * la);      // the whole hall jolts when three giants land
  if (uView < 0.5) {            // calm and wide: three giants over the sea of heads
    Cam = vec3(m * 9.0 + 1.5 * wob(t * 0.05, 1.0), 7.0 + 0.8 * wob(t * 0.06, 2.0), -66.0 + 7.0 * (1.0 - exp(-a * 0.03)) + 4.0 * uBuild); at = vec3(m * 1.5, 14.6 + 2.2 * op, 0.0); fov = 37.0 + 5.0 * op;
  } else if (uView < 1.5) {     // standing in the crowd, looking up
    Cam = vec3(m * 7.0 + 0.3 * wob(t * 0.11, 3.0), 2.05 + 0.05 * wob(t * 0.2, 4.0), -25.0 + 0.3 * wob(t * 0.07, 5.0)); at = Cam + vec3(-Cam.x * 0.9, 11.6, 25.0); fov = 68.0; shake *= 0.5;
  } else if (uView < 2.5) {     // face to face
    int g = int(mod(sd, 3.0)); vec3 h = toW(vec3(J(g, 2).x * 0.5, J(g, 1).y * 0.8 + 10.4, J(g, 2).z * 0.8), g), f = dirW(vec3(0, 0, -1), g); float o = m > 0.0 ? 1.0 : -1.0;
    Cam = h + f * 17.5 + vec3(o * (5.5 + 1.2 * wob(t * 0.05, 6.0)), -4.2 + 0.6 * wob(t * 0.06, 7.0), 0.0); at = h + vec3(o * 1.6, -0.9, 0.0); fov = 45.0; shake *= 0.3;
  } else {                      // behind a shoulder, down on the people
    Cam = vec3(9.5 + 1.5 * wob(t * 0.04, 8.0), 21.4 + 0.6 * J(0, 1).y + 0.7 * wob(t * 0.05, 9.0), 19.5 - 2.0 * (1.0 - exp(-a * 0.05))); at = vec3(-4.0, 0.6 * J(0, 1).y + 0.7, -22.0); fov = 50.0; shake *= 0.3;
  }
  at.y -= shake; Fw = normalize(at - Cam); Rt = normalize(cross(vec3(0.012 * wob(t * 0.07, 11.0), 1, 0), Fw)); Up = cross(Fw, Rt); Zoom = 0.5 / tan(radians(fov) * 0.5);
}
vec3 ray(vec2 uv) { vec2 p = (uv - 0.5) * vec2(16.0 / 9.0, 1.0); return normalize(Fw * Zoom + Rt * p.x + Up * p.y); }
vec3 proj(vec3 P) { vec3 d = P - Cam; float z = dot(d, Fw); return vec3(vec2(dot(d, Rt) * 9.0 / 16.0, dot(d, Up)) * Zoom / max(z, 0.01) + 0.5, z); }
vec4 ball(int g, int k) {   // chest, waist, head, upper arms, forearms, thighs, shins
  vec3 a, b; if (k == 0) return vec4(toW(J(g, 1) + rq(J4(g, 17), vec3(0, 1.0, 0.8)), g), 8.9 * Root[g].w); if (k == 1) return vec4(toW(mix(J(g, 0), J(g, 1), 0.32), g), 5.2 * Root[g].w); if (k == 2) return vec4(toW(J(g, 2), g), 5.5 * Root[g].w);
  int s = (k - 3) % 2, l = (k - 3) / 2; int m = (l < 2 ? 4 : 11) + s * 3 + (l % 2); a = J(g, m); b = J(g, m + 1); float t = l == 0 ? 0.5 : l == 1 ? 0.86 : l == 2 ? 0.5 : 0.62, r = l == 0 ? 5.2 : l == 1 ? 5.4 : l == 2 ? 5.0 : 6.9; return vec4(toW(mix(a, b, t), g), r * Root[g].w);
}
void touch(vec4 b, uint bit, int g, vec3 C, vec3 N, float wide) { vec3 w = b.xyz - C; float a = dot(w, N), R = b.w + wide * max(a, 0.0); if (dot(w, w) - a * a < R * R && a > -R) Mk[g] |= bit; }

// One ball round a whole giant first: most rays miss two of the three and never ask for their limbs.
bool near(int g, vec3 C, vec3 N, float wide) { vec3 w = toW(J(g, 1) - vec3(0, 0.5, 0), g) - C; float a = dot(w, N), R = 24.5 * Root[g].w + wide * max(a, 0.0); return dot(w, w) - a * a < R * R && a > -R; }

float box(vec3 p, vec3 b, float r) { vec3 q = abs(p) - b + r; return length(max(q, 0.0)) + min(max(q.x, max(q.y, q.z)), 0.0) - r; }
float cyl(vec2 a, float h, float r, float b) { vec2 q = vec2(length(a) - r, abs(h)) - vec2(0.0, b); return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0); }   // h along the axis, b half length
float cone(vec3 p, vec3 a, vec3 b, float r1, float r2) { vec3 d = b - a; float h = clamp(dot(p - a, d) / dot(d, d), 0.0, 1.0); return (length(p - a - d * h) - mix(r1, r2, h)) * 0.93; }
vec2 u2(vec2 a, vec2 b) { return a.x < b.x ? a : b; }
// One giant in its own metres: 30 m tall, looks along -z. y = which part.
vec2 giant(vec3 p, int g) {
uint l = Mk[g]; vec3 c, h, q; vec4 Q; float W = g == 0 ? 5.0 : g == 1 ? 4.0 : 5.7, k; vec2 d = vec2(1e3, 0.0);
  if ((l & 3u) != 0u) c = iq(J4(g, 17), p - J(g, 1));
  if ((l & 1u) != 0u) {
  // chest: a boiler plate box that narrows to the waist, with a round furnace door
  k = mix(0.70, 1.0, smoothstep(-4.2, 2.2, c.y)); q = vec3(c.x / k, c.y, c.z / mix(0.85, 1.0, k));
  d = vec2(max(box(q, vec3(W, 3.7, 3.0), 1.0) * 0.8, -cyl(c.xy + vec2(0, 0.3), c.z + 3.0, 1.95, 0.75)), 1.0);
  k = length(vec2(length(c.xy + vec2(0, 0.3)) - 2.15, c.z + 2.95)) - 0.32; d = u2(d, vec2(k, 12.0));
  d = u2(d, vec2(box(c - vec3(0, 2.7, 0.2), vec3(W + 1.7, 0.75, 1.5), 0.35), 12.0));
  d = u2(d, vec2(cyl(c.xz, c.y - 4.2, 1.75, 0.55) - 0.1, 12.0));
  q = vec3(abs(c.x), c.yz); if (g != 1) { k = cyl(q.xz - vec2(3.0, 3.4), q.y - 3.2, 0.72, 4.4); k = min(k, cyl(q.xz - vec2(3.0, 3.4), q.y - 7.3, 0.95, 0.35)); d = u2(d, vec2(k, 14.0)); }
  else { k = box(c - vec3(0.0, 1.0, 4.2), vec3(2.7, 3.4, 1.4), 0.9); k = min(k, cyl(q.xz - vec2(2.2, 4.4), q.y - 5.5, 0.16, 4.5)); d = u2(d, vec2(k, 14.0)); }
  }
  if ((l & 2u) != 0u) { // belly: a stack of rings; pelvis
  vec3 a = J(g, 0); q = p - a; vec3 up = J(g, 1) - a; float L = length(up); up /= L; float y = dot(q, up); k = length(q - up * y);
  d = u2(d, vec2(max(k - (g == 1 ? 1.7 : 2.3) - 0.22 * cos(y * 5.2), abs(y - L * 0.32) - L * 0.32) * 0.7, 2.0));
  d = u2(d, vec2(box(iq(hipQ(g), q), vec3(3.0, 1.35, 2.1), 0.6), 3.0)); }
  if ((l & 4u) != 0u) { vec4 hj = J4(g, 2); h = iq(J4(g, 18), p - hj.xyz); // head
  q = vec3(abs(h.x), h.yz); float ex = g == 2 ? 1.45 : 0.98, er = g == 1 ? 0.92 : 0.80, ey = 0.25, ez = g == 1 ? -1.75 : -1.95;
  if (g == 0) {
    k = min(box(h, vec3(2.05, 1.75, 1.9), 0.55), length(vec3(h.x, (h.y - 1.1) * 1.25, h.z)) - 1.95);
    float x = clamp(q.x - 2.0, 0.0, 2.7), r = 0.38 + 0.19 * x * x; d = u2(d, vec2(max(abs(length(q.yz - vec2(0.1, 0.2)) - r) - 0.10, abs(q.x - 3.35) - 1.35) * 0.6, 13.0));          // two horns for ears
  } else if (g == 1) { k = min(cyl(h.xz, h.y, 1.72, 1.9) - 0.12, cyl(h.xz, h.y - 1.95, 2.5, 0.10) - 0.08); k = min(k, cyl(h.xz, h.y - 2.7, 1.25, 0.8) - 0.1); }
  else { k = box(h, vec3(2.9, 1.45, 1.9), 1.1); k = min(k, cone(q, vec3(2.7, 0.6, 0.3), vec3(3.6, 3.4, 0.8), 0.16, 0.10)); k = min(k, length(q - vec3(3.6, 3.5, 0.8)) - 0.34); }
  k = min(k, box(q - vec3(ex, 1.18, ez - 0.05), vec3(er + 0.25, 0.20, 0.62), 0.12)); d = u2(d, vec2(k, 4.0));
  k = max(cyl(q.xy - vec2(ex, ey), h.z - ez, er + 0.16, 0.42), -cyl(q.xy - vec2(ex, ey), h.z - ez + 0.45, er, 0.30)); d = u2(d, vec2(k, 5.0));
  d = u2(d, vec2(box(h - vec3(0, -1.75 - 0.25 * hj.w, -0.75), vec3(g == 2 ? 2.2 : 1.45, 0.50, 1.25), 0.25), 15.0));
  d = u2(d, vec2(cone(p, J(g, 1) + rq(J4(g, 17), vec3(0, 4.0, 0)), hj.xyz, 1.0, 0.9), 2.0)); }
  // arms and legs
  for (int s = 0; s < 2; s++) {
    float z = s == 0 ? 0.0 : 20.0; int m = 4 + s * 3, n = 11 + s * 3; vec3 A, B, C; vec4 C4; uint sb = uint(s);
    if ((l & (8u << sb)) != 0u) { A = J(g, m); B = J(g, m + 1); k = max(length(p - A) - 2.35, -dot(iq(J4(g, 17), p - A), vec3(s == 0 ? -0.45 : 0.45, 0.9, 0)) - 0.9); d = u2(d, vec2(k, 6.0 + z));
    k = min(cone(p, A, B, 1.05, 0.95), length(p - B) - 1.35); d = u2(d, vec2(k, 7.0 + z)); }
    if ((l & (32u << sb)) != 0u) { C4 = J4(g, m + 2); vec3 f = (p - C4.xyz) * fore(g, s); float Lf = 5.8; float v = clamp((f.y + Lf) / Lf, 0.0, 1.0); k = (cyl(f.xz, f.y + Lf * 0.48, mix(1.15, 2.0, v * v) , Lf * 0.42) - 0.1) * 0.85; k = min(k, cyl(f.xz, f.y + 0.55, 2.15, 0.28) - 0.08); d = u2(d, vec2(k, 8.0 + z));
    q = f - vec3(0, 0.75, 0); k = box(q, vec3(1.5, 0.80, 0.80), 0.25); float open = C4.w, ix = clamp(floor(q.x / 1.04 + 0.5), -1.0, 1.0), cu = -(0.10 + 0.95 * (1.0 - open) + 0.07 * ix); q.x -= ix * 1.04; q.y -= 0.85;   // three fingers, each of three links on hinges
    float fx = abs(q.x); k = min(k, max(length(q.yz) - 0.43, fx - 0.42)); k = min(k, box(q - vec3(0, 0.50, 0), vec3(0.33, 0.44, 0.33), 0.08)); q.y -= 0.98; q.yz = rot(cu) * q.yz;
    k = min(k, max(length(q.yz) - 0.39, fx - 0.40)); k = min(k, box(q - vec3(0, 0.44, 0), vec3(0.30, 0.38, 0.29), 0.08)); q.y -= 0.86; q.yz = rot(cu) * q.yz; k = min(k, max(length(q.yz) - 0.34, fx - 0.37)); k = min(k, box(q - vec3(0, 0.40, 0), vec3(0.27, 0.40, 0.25), 0.14));
    float tx = s == 0 ? 1.0 : -1.0; vec3 tb = vec3(2.05 * tx, 1.15, -0.55); k = min(k, min(cone(f, vec3(1.2 * tx, 0.5, -0.3), tb, 0.46, 0.34), min(length(f - tb) - 0.43, cone(f, tb, vec3((2.45 - 0.7 * (1.0 - open)) * tx, 2.2, -1.0), 0.33, 0.27)))); d = u2(d, vec2(k, 9.0 + z)); }
    if ((l & (128u << sb)) != 0u) { A = J(g, n); B = J(g, n + 1); k = min(cone(p, A, B, 1.65, 1.25), cyl((p - B).yz, p.x - B.x, 1.55, 1.35) - 0.12); d = u2(d, vec2(k, 10.0 + z)); }
    if ((l & (512u << sb)) != 0u) { B = J(g, n + 1); C4 = J4(g, n + 2); C = C4.xyz; k = cone(p, B, C, 1.25, 1.95); d = u2(d, vec2(k, 11.0 + z));
    q = p - C - vec3(0, -0.85, -0.9); q.yz = rot(C4.w) * q.yz; k = max(box(q, vec3(2.05, 1.55, 3.2), 0.75), -(q.y + 1.35)); k = min(k, box(q + vec3(0, 1.15, 0), vec3(2.3, 0.22, 3.45), 0.15)); d = u2(d, vec2(k, 16.0 + z)); }
  }
  return d;
}
vec2 one(vec3 P, int g) { vec2 e = giant(toL(P, g), g); return vec2(e.x * Root[g].w, e.y + 100.0 * float(g)); }
vec2 map(vec3 P) {   // y = part + 100 * giant
  vec2 d = vec2(1e3, 0.0); if (Mk.x != 0u) d = one(P, 0); if (Mk.y != 0u) d = u2(d, one(P, 1)); if (Mk.z != 0u) d = u2(d, one(P, 2)); return d;
}
const vec3 Moon = vec3(1.0, 0.86, 0.62);      // the small light from the palm
vec4 LA, LB, Ob;      // the big lamps after the gate, the small light
vec3 song; float Kg[NG], Rim, haze;      // the colour of this song, whose kick it is, the standing edge light, how warm the haze is
vec3 cold, warm; float Ch, Lm, Ll, Lr, Ltop, Lft, Ey[NG]; vec3 Eo[NG], Ed[NG];
float air(vec3 C, vec3 N, vec3 L, float T, float h0) { vec3 v = L - C; float b = dot(v, N), h = sqrt(max(dot(v, v) - b * b, 0.0) + h0 * h0); return (atan((T - b) / h) + atan(b / h)) / h; }   // light a lamp leaves in the fog along the ray
// Height of plates, seams and rivets at a place on the steel. x = height, y = seam
vec2 plate(vec2 u, float s) {
  vec2 c = vec2(3.3, 2.7) * s; float r = floor(u.y / c.y); u.x += 0.5 * c.x * mod(r, 2.0); vec2 f = abs(fract(u / c) - 0.5) * c, e = c * 0.5 - f; float m = min(e.x, e.y), seam = smoothstep(0.065, 0.02, m);
  vec2 g = e.x < e.y ? vec2(e.x, u.y) : vec2(e.y, u.x); g.x -= 0.24; g.y = (fract(g.y / 0.46) - 0.5) * 0.46; float b = length(g); return vec2(-0.05 * seam + sqrt(max(0.0081 - b * b, 0.0)) * 0.75, seam);
}
mat3 qm(vec4 q) { vec3 a = q.xyz * 2.0, x = a * q.x, y = a * q.y, w = a * q.w; float zz = a.z * q.z; return mat3(1.0 - y.y - zz, x.y + w.z, x.z - w.y, x.y - w.z, 1.0 - x.x - zz, y.z + w.x, x.z + w.y, y.z - w.x, 1.0 - x.x - y.y); }
float ggx(float nh, float a) { a *= a; float d = nh * nh * (a - 1.0) + 1.0; return a / (PI * d * d); }
vec3 lamp(vec3 n, vec3 v, vec3 l, float ro, vec3 f0, vec3 al) { vec3 h = normalize(l + v); float nl = max(dot(n, l), 0.0), f = pow(1.0 - max(dot(v, h), 0.0), 5.0); return nl * (al * 0.32 + (f0 + (1.0 - f0) * f) * min(ggx(max(dot(n, h), 0.0), ro * ro) * 0.30 / (0.15 + max(dot(n, v), 0.0)), 14.0)); }
// light in the eye beams of giant g: along the ray (fog) or at a point (people, steel)
float beamFog(vec3 O, vec3 D, vec3 N, float T, float r0) {
  vec3 w = O - Cam; float b = dot(D, N), d = dot(D, w), e = dot(N, w), q = max(1.0 - b * b, 1e-3), s = (b * e - d) / q; s = clamp(s, 0.0, 90.0); float t = clamp(dot(O + D * s - Cam, N), 0.0, T); s = clamp(dot(Cam + N * t - O, D), 0.0, 90.0);
  vec3 g = Cam + N * t - O - D * s; float r = r0 + 0.022 * s, q2 = dot(g, g) / (r * r), k = 0.65 * exp(-q2 * 1.6) + 0.55 * exp(-q2 * 9.0), mu = dot(D, -N), ph = 0.55 / pow(1.36 - 1.2 * mu, 1.5);
  return k * ph * r / (r * r * sqrt(q + 0.03)) * exp(-s * 0.028) * smoothstep(-0.5, 1.5, s);
}
float beamAt(vec3 P, vec3 O, vec3 D) { vec3 w = P - O; float s = dot(w, D), r = 0.9 + 0.034 * max(s, 0.0); w -= D * s; return s < 0.5 ? 0.0 : exp(-dot(w, w) / (r * r) * 1.2) * 60.0 / (r * r * 9.0 + 15.0); }
vec3 steel(vec3 P, vec3 N, float t, float id) {
  int g = int(id / 100.0); id = mod(id, 100.0); for (int k = 0; k < NG; k++) if (k != g) Mk[k] = 0u; int side = id > 19.5 && id < 40.0 && id > 25.0 ? 1 : 0; id = side == 1 ? id - 20.0 : id; vec2 e = vec2(1, -1) * max(0.0012 * t, 0.004);
  vec3 n = normalize(e.xyy * map(P + e.xyy).x + e.yyx * map(P + e.yyx).x + e.yxy * map(P + e.yxy).x + e.xxx * map(P + e.xxx).x), p = toL(P, g), q, c1 = J(g, 1); mat3 M = mat3(1.0);
  // coordinates that travel with the part
  if (id < 1.5 || id > 11.5 && id < 12.5 || id == 14.0) { M = qm(J4(g, 17)); q = (p - c1) * M; } else if (id > 3.5 && id < 5.5 || id == 13.0 || id == 15.0) { M = qm(J4(g, 18)); q = (p - J(g, 2)) * M; }
  else if (id == 8.0 || id == 9.0) { M = fore(g, side); q = (p - J(g, 6 + side * 3)) * M; } else q = p - J(g, id == 2.0 || id == 3.0 ? 0 : (id < 7.5 ? 4 : id > 10.5 ? 13 : 12) + side * 3);
  vec3 ln = vec3(Turn[g].x * n.x - Turn[g].y * n.z, n.y, Turn[g].y * n.x + Turn[g].x * n.z) * M, an = abs(ln); vec2 u; vec3 tu, tv; float sc = id > 3.5 && id < 5.5 || id == 13.0 || id == 15.0 ? 0.62 : 1.0;
  if (id == 8.0 || id == 7.0 || id == 10.0 || id == 11.0 || id == 2.0) { u = vec2(atan(q.x, q.z) * 1.9, q.y); tu = normalize(vec3(q.z, 0, -q.x) + 1e-4); tv = vec3(0, 1, 0); }
  else if (an.z > an.x && an.z > an.y) { u = q.xy; tu = vec3(1, 0, 0); tv = vec3(0, 1, 0); } else if (an.x > an.y) { u = q.zy; tu = vec3(0, 0, 1); tv = vec3(0, 1, 0); } else { u = q.xz; tu = vec3(1, 0, 0); tv = vec3(0, 0, 1); }
  u += id * 1.37; float fine = sat(1.6 - t * 0.012 / Zoom), dx = 0.03 + 0.0006 * t; vec2 h0 = plate(u, sc), h1 = plate(u + vec2(dx, 0), sc), h2 = plate(u + vec2(0, dx), sc);
  float grime = fbm(u * 0.55 + 31.0 * float(g)), drip = noise(vec2(u.x * 2.6, u.y * 0.22 + 7.0)), pit = noise(u * 7.0);
  vec3 b = (tu * (h1.x - h0.x) + tv * (h2.x - h0.x)) / dx * fine + (tu * (noise(u * 0.8 + 5.0) - 0.5) + tv * (noise(u * 0.8 + 45.0) - 0.5)) * 0.16 + (tu * (pit - 0.5) + tv * (noise(u * 7.0 + 9.0) - 0.5)) * 0.10 * fine;
  b -= ln * dot(b, ln); ln = normalize(ln - b * 0.9); vec3 lg = M * ln; n = normalize(dirW(lg, g));
  float ao = 1.0; { vec3 m0 = P + n * 0.5, m1 = P + n * 1.7; ao = sat(0.25 + 0.75 * map(m0).x / 0.5) * sat(0.30 + 0.70 * map(m1).x / 1.7); }
  float rust = smoothstep(0.46, 0.66, grime * 0.75 + drip * 0.30 + 0.10 * h0.y), wet = smoothstep(0.52, 0.78, noise(vec2(u.x * 1.7 + 40.0, u.y * 0.16))) * (1.0 - an.y * 0.3);
  vec3 al = mix(vec3(0.20, 0.215, 0.23), vec3(0.24, 0.085, 0.032), rust) * (0.6 + 0.7 * pit), f0 = mix(vec3(0.42, 0.44, 0.47), vec3(0.09, 0.05, 0.03), rust); float ro = mix(mix(0.42, 0.78, rust), 0.20, wet * 0.85);
  al *= 1.0 - 0.7 * h0.y; vec3 v = -N, c = vec3(0);
  vec3 d; d = LM - P; c += cold * Lm * 3.2 * lamp(n, v, normalize(d), ro, f0, al); d = LL - P; c += cold * Ll * 3.6 * lamp(n, v, normalize(d), ro, f0, al); d = LR - P; c += cold * Lr * 3.6 * lamp(n, v, normalize(d), ro, f0, al);
  c += mix(cold, vec3(1), 0.4) * Ltop * 1.5 * lamp(n, v, normalize(vec3(0.12, 1, -0.10)), ro, f0, al) * smoothstep(4.0, 24.0, P.y);
  vec3 F = vec3(clamp(P.x, -18.0, 18.0), 1.5, -15.0) - P; float q2 = dot(F, F); c += mix(cold, warm, 0.25) * Lft * 260.0 / (60.0 + q2) * lamp(n, v, F / sqrt(q2), ro, f0, al);
  // the bright fog behind them, mirrored in wet steel: this draws the hard edge
  vec3 r = reflect(N, n); float fr = pow(1.0 - max(dot(n, v), 0.0), 4.0); float em = max(dot(r, normalize(LM - P)), 0.0), el = max(dot(r, normalize(LL - P)), 0.0), er = max(dot(r, normalize(LR - P)), 0.0); em *= em; el *= el; er *= er;
  c += cold * (f0 * 0.35 + fr) * (Lm * em * em + 0.8 * Ll * el * el * el + 0.8 * Lr * er * er * er + 0.02) * (1.0 - 0.6 * ro) * 1.6; c *= ao;
  // always there, so that a body reads on the wall: a hard edge from behind on both sides, a warm glow from the pit in front
  { vec3 up = vec3(0, 0.55, 0), l1 = normalize(N * 0.75 - Rt * 0.85 + up), l2 = normalize(N * 0.75 + Rt * 0.85 + up); float e1 = max(dot(n, l1), 0.0), e2 = max(dot(n, l2), 0.0), ed = pow(1.0 - max(dot(n, v), 0.0), 2.2), k = Rim * (1.0 + 1.3 * Kg[g]); float wr = sat(0.18 + 0.82 * dot(n, normalize(-Rt * 0.75 - vec3(0, 0.35, 0) - N * 0.55)));
    c += (mix(cold, song, 0.25) * e1 + mix(cold, song, 0.75) * e2) * ed * k * (0.95 + 0.6 * f0.x + 0.5 * wet) * (0.5 + 0.5 * ao); c += (mix(warm, vec3(1.0, 0.80, 0.60), 0.70) * mix(al, vec3(0.165, 0.17, 0.175), 0.62) * (0.05 + 0.95 * wr * wr) + warm * 0.10 * pow(max(dot(reflect(N, n), normalize(-Rt * 0.8 - vec3(0, 0.3, 0) - N * 0.4)), 0.0), 9.0) * (1.0 - 0.7 * ro)) * ao * 1.0 * k * (1.0 - 0.65 * haze); }
  // own light: eyes, furnace, seams
  float ch = J4(g, 0).w, ey = Ey[g]; vec3 hot = mix(warm, vec3(1.0, 0.86, 0.62), 0.35);
  if (id == 5.0) { float o = q.x > 0.0 ? 1.0 : -1.0, er2 = g == 1 ? 0.92 : 0.80; vec2 k = vec2(q.x - o * (g == 2 ? 1.45 : 0.98), q.y - 0.25); float rr = length(k) / er2, lid = smoothstep(0.0, 0.10, J4(g, 1).w * 1.08 - abs(k.y) / er2);
    if (rr < 0.99) { float ringy = 0.75 + 0.25 * cos(rr * 22.0); c = c * 0.3 + mix(hot, vec3(1.0, 0.95, 0.85), sat(1.0 - rr * 1.2)) * lid * (0.10 + 5.0 * ey) * mix(1.0, 0.25, rr) * ringy; } }
  if (id == 1.0 && q.z < -1.8 && length(q.xy + vec2(0, 0.3)) < 1.96) { float fire = 0.35 + 0.9 * noise(vec3(q.xy * 1.3 - vec2(0, uTime * 1.6), uTime * 0.7)), bars = smoothstep(0.10, 0.17, abs(fract(q.x * 1.25) - 0.5)); float rr = length(q.xy + vec2(0, 0.3)); c = c * 0.3 + warm * vec3(1.0, 0.8, 0.6) * bars * fire * (0.10 + 0.25 * uSub * uDrums + 5.5 * (ch * ch + 0.22 * Kg[g])) * (1.25 - 0.45 * rr * 0.5); }
  float far = length(p - c1), glow = ch * smoothstep(0.0, 6.0, ch * 30.0 - far); float crack = smoothstep(0.42, 0.72, noise(u * 0.45 + 60.0)) * exp(-far * mix(0.22, 0.09, smoothstep(16.0, 0.0, uDropAge))); c += warm * h0.y * glow * ch * crack * 5.0 * fine; if (id == 2.0) c += warm * ch * ch * 0.5 * smoothstep(-0.3, -0.9, cos((dot(p - J(g, 0), normalize(c1 - J(g, 0)))) * 5.2));
  { vec3 fd = c1 + rq(J4(g, 17), vec3(0, -0.3, -4.6)) - p; float dd = dot(fd, fd); vec3 w = dirW(fd / sqrt(dd), g); c += warm * (ch * ch + 0.30 * Kg[g]) * 14.0 / (4.0 + dd) * lamp(n, v, w, ro, f0, al) * 1.6; }
  for (int k = 0; k < NG; k++) if (k != g) c += hot * Ey[k] * 1.3 * beamAt(P, Eo[k], Ed[k]) * lamp(n, v, -Ed[k], ro, f0, al);
  if (Ob.w > 0.01) { d = Ob.xyz - P; float dd = dot(d, d); c += Moon * Ob.w * 95.0 / (9.0 + dd) * lamp(n, v, d / sqrt(dd), ro, f0, al) * ao; }
  return c;
}
float person(vec2 q, vec4 k) {   // k: left arm up, right arm up, two random numbers
  float d = length(q * vec2(1.15, 0.92)) - 0.112; float lw = smoothstep(-0.75, -1.0, q.y); vec2 b = abs(q + vec2(0, 0.98)) - vec2(0.09 - 0.05 * lw, 0.60); d = min(d, length(max(b, 0.0)) - 0.15 + min(max(b.x, b.y), 0.0)); d = min(d, max(abs(q.x) - 0.05, abs(q.y + 0.15) - 0.1));
  for (int s = 0; s < 2; s++) if (k[s] > 0.5) { vec2 a = vec2(s == 0 ? q.x : -q.x, q.y) - vec2(0.19, -0.32), e = vec2(0.055 + 0.04 * k.z, 0.27), f = vec2(-0.05 + 0.08 * k.w, 0.30 + 0.06 * k.z); float u = clamp(dot(a, e) / dot(e, e), 0.0, 1.0); d = min(d, length(a - e * u) - 0.050); a -= e; u = clamp(dot(a, f) / dot(f, f), 0.0, 1.0); d = min(d, length(a - f * u) - 0.042 + 0.008 * u); d = min(d, length((a - f * 1.12) * vec2(1.3, 0.9)) - 0.052); }
  return d;
}
// People: rows of cut-outs, each row a plane across the hall. rgb light, a cover
vec4 people(vec3 C, vec3 N, float T, out float tOut) {
  tOut = T; vec4 o = vec4(0, 0, 0, 0); const float dz = 1.15; float la = S(84, 0).z, H = la < 3.0 ? 3.7 : 2.95; float s = N.z > 0.0 ? 1.0 : -1.0; float t0 = C.y > H ? (N.y < -1e-4 ? (H - C.y) / N.y : 1e4) : 0.6, t1 = N.y > 1e-4 ? (H - C.y) / N.y : N.y < -1e-4 ? -C.y / N.y : 200.0; if (C.y > H && N.y > -1e-4) return o; t1 = min(t1, T);
  float k = floor((C.z + N.z * t0) / dz * s) + 1.0, px;
  for (int i = 0; i < 13; i++) {
    float r = (k + float(i)) * s, z = r * dz, t = (z - C.z) / N.z; if (t > t1 || o.a > 0.98) break; if (t < 2.4 || z > -13.5) continue;
    vec3 P = C + N * t; t += ((noise(vec2(P.x * 0.75, r * 5.3)) - 0.5) * 1.5 + (noise(vec2(P.x * 0.12, r * 0.31)) - 0.5) * 1.2) / N.z; if (t > t1 || t < 2.4) continue; P = C + N * t; float x = P.x / 0.70 + 7.31 * hash(r * 1.7) + 0.55 * noise(vec2(P.x * 0.6, r * 2.9)), id = floor(x), d = 9.0; px = t / (uRes.y * Zoom); vec4 h = vec4(hash2(vec2(id, r)), hash2(vec2(r, id + 77.0))); if (h.x > 0.93 - 0.55 * smoothstep(0.62, 0.8, noise(P.xz * 0.23))) continue;
    float go = uDrums * (1.0 - uSlow), ju = go * (0.05 + 0.32 * h.w * smoothstep(12.0, 0.0, uDropAge) + 0.10 * uEnergy) * pow(abs(sin(PI * (uBeatPhase + 0.16 * (h.y - 0.5)))), 0.8), wa = 0.0; if (la < 3.0) { wa = (length(vec2(P.x - (x - id - 0.5) * 0.70, z)) - 8.0 - 24.0 * la) / 3.2; wa = exp(-wa * wa - la * 0.5); ju += 0.65 * wa * (0.6 + 0.4 * h.y) * go; } float y = P.y - ju - 0.03 * sin(uBeatPhase * PI / 4.0 + h.y * 40.0), sway = 0.05 * sin(uBeatPhase * PI / 4.0 + h.x * 30.0);
    vec2 q = vec2((x - id - 0.5 - 0.34 * (h.z - 0.5)) * 0.70 - sway * y * 0.3, y - 1.48 - 0.42 * h.y); float hands = mix(0.10, 0.62, max(uBuild, smoothstep(14.0, 2.0, uDropAge))) * (0.4 + 0.6 * uDrums) * (1.0 - 0.8 * uSlow) + (uView > 2.5 ? 0.22 * uDrums : 0.0);
    vec4 k4 = vec4(h.z < hands ? 1.0 : 0.0, h.z < hands && h.w > 0.35 ? 1.0 : 0.0, h.w, h.y); d = person(q, k4); float cv = smoothstep(px, -px, d); if (cv <= 0.0) continue; if (tOut >= T) tOut = t;
    float e = 0.03 + px, rim = sat((person(q + vec2(0, e), k4) - d) / e * 1.3 - 0.25) * exp(min(d, 0.0) / (0.016 + px)), fog = 1.0 - exp(-t * 0.010);
    vec3 c = cold * (rim * (q.y > -0.2 ? 1.0 : 0.4) * (0.15 + 1.1 * h.y * h.y) * (uView > 2.5 ? 2.0 : 1.0) * (0.10 * Rim + 0.45 * Lm + 0.25 * Ll + 0.25 * Lr + 0.10 * Ltop) * smoothstep(0.0, 9.0, t) + fog * 0.03 * Lm); for (int g = 0; g < NG; g++) c += warm * Ey[g] * (uView > 2.5 ? 1.3 : 0.25 + 1.1 * rim) * beamAt(P, Eo[g], Ed[g]); c += warm * rim * 0.12 * Ch * Ch + mix(cold, warm, 0.6) * rim * wa * 0.7; if (Ob.w > 0.01) { vec3 d = Ob.xyz - P; c += Moon * Ob.w * (0.15 + rim) * 45.0 / (60.0 + dot(d, d)); }
    if (h.w > 0.988) c += vec3(0.8, 0.9, 1.0) * 1.5 * smoothstep(0.09, 0.03, length(q - vec2(0.0, 0.14)));
    o.rgb += (1.0 - o.a) * cv * c; o.a += (1.0 - o.a) * cv;
  }
  return o;
}
float plan(float k) { return mod(k + floor(hash(floor(k / 4.0) + 7.0) * 4.0), 4.0); }
void main() {
  { vec4 a = S(40, 3); Cam = a.xyz; Zoom = a.w; Fw = S(41, 3).xyz; Rt = S(42, 3).xyz; Up = S(43, 3).xyz; lamps(); } vec3 N = ray(vUv), c = vec3(0); for (int g = 0; g < NG; g++) { Eo[g] = S(50 + g * 2, 3).xyz; Ed[g] = S(51 + g * 2, 3).xyz; } Ch = J4(0, 0).w; vec4 lo = texelFetch(uSim, ivec2(vUv.x * SW, 4.0 + min(vUv.y * PH, PH - 1.0)), 0), sh = texture(uSim, vec2(vUv.x, (4.0 + clamp(vUv.y * PH, 0.5, PH - 0.5)) / SH));
  float pal = hash(floor(uBeat / 128.0) + 4.0); float sc = hash(floor(uBeat / 128.0) + 11.0); song = sc < 0.34 ? vec3(0.10, 0.45, 1.0) : sc < 0.67 ? vec3(0.95, 0.12, 0.55) : vec3(0.42, 0.20, 1.0); cold = mix(vec3(0.62, 0.80, 1.0), vec3(0.90, 0.95, 1.0), uFlash * 0.6); warm = pal < 0.6 ? vec3(1.0, 0.42, 0.10) : pal < 0.85 ? vec3(1.0, 0.20, 0.06) : vec3(1.0, 0.62, 0.22);
  LA = S(81, 0); LB = S(82, 0); Ob = S(85, 0);
  float big = S(83, 0).y, base = (1.0 - 0.85 * uQuiet) * (uView > 2.5 ? 2.4 : 1.0), gl = LB.z; Lm = 0.13 * base + 0.80 * LA.y + (0.15 + 0.35 * big) * LA.x + 0.35 * uHold + 0.42 * gl; Ll = 0.06 * base + LA.z + 0.2 * LA.x + 0.30 * gl; Lr = 0.05 * base + LA.w + 0.2 * LA.x + 0.30 * gl; Ltop = 0.02 + 0.45 * gl + LB.x; Lft = 0.02 * base + 0.8 * LB.y + 0.35 * big * LA.x;
  Rim = (1.0 - 0.80 * uQuiet) * mix(1.35, 1.0, big); haze = S(83, 0).x;
  float held = sat(uHold * 1.6) * uDrums * (1.0 - uSlow), pu = exp(-6.0 * uBeatAge), ob = 1.0 - 0.6 * smoothstep(0.10, 0.17, uBeatAge);      // while a long note holds the big lamps still, eyes and furnaces keep the beat; hits between the beats get less of them
  for (int g = 0; g < NG; g++) { Kg[g] = mix(act(g, uBeat) * sat(max(uFlash, max(uStage, uStreak))) * (1.0 - 0.5 * uSlow) * ob, pu * (0.5 + 0.5 * act(g, uBeat)), held) * uDrums; Ey[g] = J4(g, 1).w * (0.9 * held * pu + 0.30 * (1.0 - 0.8 * uQuiet) + (0.25 + 0.85 * act(g, uBeat)) * (0.8 * uStreak + 0.35 * uFlash) * ob + 0.4 * uHold); }
  // steel
  float t = lo.x, id = -1.0; if (t < 900.0) { for (int g = 0; g < NG; g++) if (near(g, Cam, N, 0.002)) for (int k = 0; k < 11; k++) touch(S(g * 11 + k, 3), 1u << uint(k), g, Cam, N, 0.002);
    for (int i = 0; i < 48; i++) { vec2 d = map(Cam + N * t); if (d.x < 0.0004 * t) { id = d.y; break; } t += d.x; if (t > 130.0) break; } }
  float T = id >= 0.0 ? t : 1e3; float gd = N.y < -1e-4 ? -Cam.y / N.y : 1e3, wt = (LM.z - Cam.z) / N.z; if (wt > 0.0 && wt < gd) gd = 1e3; bool floorHit = gd < T; float D = min(min(T, gd), 170.0);
  if (floorHit) { vec3 P = Cam + N * gd; float w = noise(P.xz * 0.5) * 0.6 + 0.4 * noise(P.xz * 2.1); vec3 r = normalize(vec3(N.x, -N.y, N.z) + vec3(w - 0.5, 0, 0) * 0.12); float s = max(dot(r, normalize(LM * vec3(1, 0.45, 1) - P)), 0.0); s *= s; s *= s; s *= s; c = (P.z < -13.0 ? 0.12 : 1.0) * cold * s * s * (0.15 + 0.6 * smoothstep(0.45, 0.6, w)) * Lm * 0.8 * exp(-gd * 0.010); c += (P.z < -13.0 ? 0.1 : 1.0) * warm * 0.5 * Ch * Ch / (1.0 + 0.02 * dot(P.xz - Root[0].xy + vec2(0, 5), P.xz - Root[0].xy + vec2(0, 5))); }
  else if (id >= 0.0) c = steel(Cam + N * t, N, t, id);
  else {  // the wall of lamps far behind
    vec3 L = LM; float tt = (L.z - Cam.z) / N.z; if (tt > 0.0) { vec2 q = (Cam + N * tt).xy - L.xy; float rr = length(q) / 2.7, ri = floor(rr), n = max(floor(6.2832 * (ri + 0.5) * 0.95), 1.0), a = (atan(q.y, q.x) / 6.2832 + 0.5) * n; vec2 f = vec2((fract(a) - 0.5) * 6.2832 * (ri + 0.5) / n, rr - ri - 0.5);
      float on = step(rr, 6.0), l = length(f); c += mix(cold, vec3(1), 0.6) * on * (smoothstep(0.30, 0.16, l) * (0.012 + 5.0 * LA.y * (0.4 + big) + 2.5 * LA.x * big) + 0.02 * smoothstep(0.03, 0.0, abs(l - 0.36))); }
  }
  float tp; vec4 pe = people(Cam, N, min(T, 150.0), tp); float ext = exp(-min(D, tp) * 0.0065); c = c * (id >= 0.0 || floorHit ? exp(-D * 0.0065) : 0.6); c = c * (1.0 - pe.a) + pe.rgb * ext; D = min(D, mix(D, tp, pe.a));
  { float tt = (-12.2 - Cam.z) / N.z; if (tt > 0.0 && tt < min(T, tp)) { vec2 q = (Cam + N * tt).xy; float px = tt / (uRes.y * Zoom); if (abs(q.x) < 9.0 && q.y < 6.0 && q.y > 0.0) {
    float d = person(vec2(q.x, q.y - 2.62 - 0.05 * exp(-5.0 * uBeatAge) * uDrums), vec4(0, uDropAge < 16.0 ? 1.0 : 0.0, 0.5, 0.5)); vec2 b = abs(q - vec2(0, 1.0)) - vec2(1.9, 1.0); d = min(d, max(b.x, b.y)); float a = smoothstep(px, -px, d), hz = exp(-dot(q - vec2(0, 2.3), q - vec2(0, 2.3)) * 0.22);
    c = mix(c + mix(cold, vec3(1), 0.5) * hz * (0.10 + 0.25 * uStage), vec3(0.002) + cold * 0.5 * smoothstep(0.05, 0.02, abs(q.y - 2.0)) * step(abs(q.x), 1.9), a); } } }
  // fog, cut by the giants
  vec4 ai = texture(uSim, vec2(vUv.x, (274.0 + clamp(vUv.y * PH, 0.5, PH - 0.5)) / SH)); float fo = ai.x, low = 1.0 + 0.7 * exp(-max(Cam.y + N.y * 42.0, 0.0) * 0.12);
  vec3 vi = mix(vec3(0.04), vec3(1.0), sh.yzw * sh.yzw), ph = vec3(dot(N, normalize(LM - Cam)), dot(N, normalize(LL - Cam)), dot(N, normalize(LR - Cam))); ph = max(ph, 0.0); ph *= ph; ph *= ph; ph *= ph; ph = 0.035 + 1.45 * ph * (0.4 + 0.6 * ph);
  // between the drops the light behind them has its own plan, a new one every eight bars: cold, song colour from the sides, amber from the middle, both
  vec3 t2 = mix(song, vec3(lum(song)), 0.15) * 1.5, a2 = mix(warm, vec3(1.0, 0.7, 0.4), 0.3); vec2 pn = vec2(plan(floor(uBeat / 32.0)), plan(floor(uBeat / 32.0) - 1.0)); float pw = smoothstep(0.0, 1.0, mod(uBeat, 32.0) + uPhase), ps = (1.0 - uQuiet) * 0.75;
  vec2 pc = mix(vec2(pn.y > 1.5, pn.y == 1.0 || pn.y > 2.5), vec2(pn.x > 1.5, pn.x == 1.0 || pn.x > 2.5), pw) * ps;
  vec3 hM = mix(mix(cold, a2, pc.x), warm * 1.15, haze), hL = mix(mix(cold, t2, pc.y), mix(song, warm, 0.15), haze); fo *= mix(1.0, smoothstep(0.18, 0.95, fo) * 1.15, haze); ph = max(ph - 0.028 * haze, 0.0); c += fo * low * (id >= 0.0 && !floorHit && pe.a < 0.5 ? 0.30 : 1.0) * (hM * Lm * vi.x * ph.x * air(Cam, N, LM, D, 9.0) * 3.2 + hL * Ll * vi.y * ph.y * air(Cam, N, LL, D, 5.0) * 2.2 + hL * Lr * vi.z * ph.z * air(Cam, N, LR, D, 5.0) * 2.2);
  { float zt = uView > 2.5 ? -48.0 : 27.0, tt = (zt - Cam.z) / N.z; if (tt > 0.0 && tt < D) { vec3 P = Cam + N * tt; float y = 47.0 - P.y, w = 0.5 + 0.055 * y, a = 0.0, id = floor(P.x / 11.0); if (y > 0.0) for (float o = -1.0; o < 1.5; o++) { float k = id + o, x = P.x - (k + 0.5) * 11.0 + (hash(k + floor(uBeat / 16.0)) - 0.5) * 0.25 * y; if (abs(k + 0.5) < 7.0) a += exp(-x * x / (w * w)); }
      c += mix(mix(cold, vec3(1), 0.4), mix(song, vec3(1), 0.12) * 1.3, haze) * Ltop * a * (1.2 / w) * exp(-y * 0.03) * smoothstep(-0.2, 1.5, y) * fo * 0.55;
      float ty = P.y - 48.4, tx = P.x / 2.8, bar = min(min(abs(ty - 1.3), abs(ty + 1.3)) - 0.16, abs(abs(fract(tx) - 0.5) * 2.0 - 0.5 - ty / 2.6) * 1.1 - 0.12), px = tt / (uRes.y * Zoom); if (abs(ty) < 1.6 && uView < 2.5) { float lm = smoothstep(0.55, 0.35, length(vec2((fract(P.x / 11.0) - 0.5) * 11.0, ty + 1.0))); c = mix(c * mix(1.0, 0.25, smoothstep(px, -px, bar)), mix(cold, vec3(1), 0.6) * 4.0 * Ltop, lm); } } }
  for (int g = 0; g < NG; g++) { vec3 B = Ed[g], o = rq(J4(g, 18), vec3(g == 2 ? 1.45 : 0.98, 0, 0)); o = dirW(o, g) * Root[g].w; vec3 wc = Cam - Eo[g]; float ws = dot(wc, B), wr = length(wc - B * ws) / (1.4 + 0.022 * max(ws, 0.0)), lens = ws < 0.0 ? 1.0 : 0.08 + 0.92 * smoothstep(1.2, 5.0, wr); float a = lens * beamFog(Eo[g] - o, B, N, D, 0.7) + lens * beamFog(Eo[g] + o, B, N, D, 0.7); c += mix(warm, vec3(1.0, 0.8, 0.55), 0.35) * (a / (1.0 + 0.5 * a)) * Ey[g] * ai.y * (uView > 1.5 && uView < 2.5 ? 0.45 : 0.95);
    float ch = J4(g, 0).w; vec3 v = toW(J(g, 1) + rq(J4(g, 17), vec3(0, -0.3, -4.0)), g) - Cam; float b = dot(v, N), h2 = max(dot(v, v) - b * b, 0.0); c += warm * ch * ch * 0.11 * air(Cam, N, v + Cam, D, 2.0) / (1.0 + 0.012 * h2) * (0.4 + fo); }
  if (Ob.w > 0.01) { vec3 v = Ob.xyz - Cam; float b = dot(v, N), h = sqrt(max(dot(v, v) - b * b, 0.0)), px = b / (uRes.y * Zoom); if (b > 0.0 && b < D + 0.8) c += Moon * Ob.w * (7.0 * smoothstep(0.62 + px, 0.40, h) + 0.55 / (0.5 + h * h)); c += Moon * Ob.w * air(Cam, N, Ob.xyz, D, 1.2) * exp(-h * 0.10) * (0.10 + 0.22 * fo); }
  c += (hM * (0.35 * Lm + 0.3 * Lft) + warm * 0.15 * Ch) * ai.z * 0.28; c += (cold * (0.05 + 0.5 * Lm + 0.35 * Ll + 0.35 * Lr) + warm * 0.25 * Ch * Ch) * ai.w * 0.55;
  float nr = pe.a * smoothstep(7.0, 2.0, tp); oCol = vec4(max(c, 0.0), 0.8 * nr);
}
