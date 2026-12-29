// Iron giants, the thinking: springs and joints (rows 0 to 2), then a small depth picture and the shadows the giants cut into the back light.
in vec2 vUv; out vec4 oCol;
#define ROW 1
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
vec4 qmul(vec4 a, vec4 b) { return vec4(a.w * b.xyz + b.w * a.xyz + cross(a.xyz, b.xyz), a.w * b.w - dot(a.xyz, b.xyz)); }
vec4 qe(float pitch, float yaw, float roll) { vec4 x = vec4(sin(-pitch * 0.5), 0, 0, cos(pitch * 0.5)), y = vec4(0, sin(yaw * 0.5), 0, cos(yaw * 0.5)), z = vec4(0, 0, sin(roll * 0.5), cos(roll * 0.5)); return qmul(y, qmul(x, z)); }   // pitch + = bows forward
vec3 ik(vec3 a, inout vec3 c, float l1, float l2, vec3 pole) {
  vec3 d = c - a; float L = length(d), m = (l1 + l2) * 0.995; d /= max(L, 1e-3); L = clamp(L, 2.0, m); c = a + d * L;
  float x = (l1 * l1 - l2 * l2 + L * L) / (2.0 * L), h = sqrt(max(l1 * l1 - x * x, 0.0)); pole -= d * dot(pole, d); return a + d * x + normalize(pole) * h;
}
float beatNow() { return uBeat + uPhase + 0.10; }        // the body starts a tenth of a beat early, so the weight lands on the beat
float party() { return uDrums * (1.0 - uSlow) * (1.0 - uQuiet) * step(1.0, uBpm); }
float spbN() { return 60.0 / max(uBpm, 60.0); }
float da() { return uSlow > 0.5 ? 99.0 : uDropAge; }      // a slow song has no leap, its big moment is a swell
float dropW() { return (da() < 32.0 * spbN() ? 1.0 : 0.0) * uDrums; }      // eight bars
float figure() { return floor(da() / spbN() / 8.0); }                        // the dance: a new figure every two bars, 0..3
float now() { return uBeat + uPhase; }
float stp() { return uBpm > 108.0 ? 2.0 : 1.0; }        // big things move slowly: in fast songs one move takes two beats
bool leapt() { return da() < 32.0 * spbN() && uDrums > 0.3; }
float bd() { return leapt() ? now() - S(84, 0).x : 99.0; }     // beats since they landed, -4..0 in the air
bool slam() { float b = bd(); return b > -0.45 && b < 1.4; }
float move(int g, float b) { return mod(floor(b / 16.0) + float(g) + floor(hash(floor(b / 64.0) + 2.0) * 4.0), 4.0); }      // four moves, never the same one twice at a time
float kneelW() { return da() < 4.0 ? 0.0 : smoothstep(0.12, 0.40, uBuild) * (1.0 - uSlow); }
float sitW() { return max(uSlow, 1.0 - uDrums) * (1.0 - kneelW()) * (da() < 6.0 ? 0.0 : 1.0); }
// The leap: x = beat of the landing, y = way through it 0..1, z = seconds since the landing (99 = not yet), w = age of the drop a frame ago.
float hop(int g) { vec4 s = S(84, 0); float q = sat((s.y - 0.13) / 0.87), T = 3.5 * spbN(); return s.z > 90.0 ? clamp(4.2 * T * T, 5.5, 9.5) * (1.0 - 0.10 * float(g)) * 4.0 * q * (1.0 - q) : 0.0; }
vec4 leap() {
  vec4 s = S(84, 0); float n = now(), dt = min(uDt, 0.05); if (s.x == 0.0 && s.w == 1.0) s = vec4(1.0, 1.0, 50.0, 999.0);
  if (uDropAge < s.w - 0.5 && uDropAge < 1.0 && uSlow < 0.5) { s.x = floor(n + 0.5) + 4.0; s.y = 0.0; s.z = 99.0; }
  else if (s.z > 90.0) { float left = (s.x - n) * spbN(); if (left <= dt * 0.5 || left > 6.0) { s.y = 1.0; s.z = 0.0; } else s.y += (1.0 - s.y) * dt / max(left, dt); } else s.z = min(s.z + dt, 50.0);
  s.w = uDropAge; return s;
}
// The light in the palm: in calm songs one of them cradles a small light, lifts it over the people and lets it go. x = who, y = seconds into it
vec2 story() { return vec2(mod(floor(uTime / 44.0), 3.0), mod(uTime, 44.0)); }
vec4 orb() {
  vec2 e = story(); int g = int(e.x), s = g == 1 ? 0 : 1; vec4 o = S(85, 0); vec3 p = J(g, 6 + s * 3) + fore(g, s)[1] * 1.7 + vec3(0, 2.0, 0);
  if (e.y < 23.0) o.xyz = toW(p, g); else o.xyz += min(uDt, 0.05) * vec3(0.9 * wob(uTime * 0.25, 31.0), 1.7 * smoothstep(23.0, 27.0, e.y), -0.35);
  o.w = smoothstep(5.0, 10.0, e.y) * (1.0 - smoothstep(35.0, 43.0, e.y)) * smoothstep(0.6, 0.95, S(g * 24, 0).x) * (1.0 - uQuiet); return o;
}
bool meet() { return party() > 0.5 && !leapt() && kneelW() < 0.1 && mod(uBeat, 64.0) > 53.5; }      // before a new phrase all six eyes search the crowd together, one pool of light
vec2 toOrb(int g) { vec3 q = S(85, 0).w > 0.15 ? S(85, 0).xyz : vec3(15.0 * sin(uBeatPhase * PI / 8.0), 1.5, -33.0 + 5.0 * sin(uBeatPhase * PI / 6.0)), d = toL(q, g) - J(g, 2); return vec2(clamp(atan(-d.x, -d.z), -1.0, 1.0), clamp(-atan(d.y, length(d.xz)), -0.65, 0.80)); }
// Where each spring wants to be, its speed in Hz and its damping.
vec3 goal(int g, int c) {
  float G = float(g), b = floor(beatNow()), t = uTime, P = party(), D = dropW(), kneel = kneelW(), spb = spbN(), st = stp(), l = bd(), look = floor(t / 7.0 + G * 0.37), mv = move(g, b); bool S1 = slam(), see = S(85, 0).w > 0.15 || meet();
  float pa = mod(floor((now() + 0.20 / spb) / st), 2.0) * 2.0 - 1.0, fig = leapt() && l >= 4.0 ? max(figure(), 1.0) : -1.0;
  if (c == 0) return vec3(sitW(), 0.28 + 0.03 * G, 0.95);
  if (c == 1) return vec3(kneel, da() < 2.0 ? 2.3 : 0.75, da() < 2.0 ? 0.9 : 0.75);
  if (c == 2) return vec3(leapt() && !S1 && l < 4.0 ? 1.0 : 0.0, l < 0.0 ? 1.7 - 0.12 * G : 1.3, 0.60);
  if (c == 3) return vec3(leapt() && l >= 4.0 ? 1.0 : 0.0, 1.0, 0.7);
  if (c == 4) return vec3(uQuiet, 0.35, 0.6);
  if (c == 5) return vec3(uHold * (1.0 - kneel) * (1.0 - D) * (g == 0 ? 1.0 : 0.6), 0.30, 0.9);
  if (c == 6) return vec3(0.0, 2.1, 0.40);
  if (c == 7) return vec3(0.0, 2.2, 0.35);
  if (c == 8 && see) return vec3(toOrb(g).x, P > 0.5 ? 1.1 : 0.30, 0.95);
  if (c == 8) return vec3((hash(vec2(P > 0.5 ? floor(b / 8.0) : look, G + 3.0)) - 0.5) * (P > 0.5 ? 0.8 : 1.3), P > 0.5 ? 1.0 : 0.20, 0.8);
  if (c == 9) return vec3((hash(vec2(P > 0.5 ? floor(b / 4.0) : look, G + 9.0)) - 0.5) * (P > 0.5 ? 0.40 : 0.5), P > 0.5 ? 1.6 : 0.20, 0.6);
  if (c == 10) return vec3(fig == 2.0 ? pa * (g == 0 ? 0.50 : -0.50) : P * (1.0 - kneel) * (fig < 0.0 && !leapt() && mv == 1.0 ? 0.26 * pa : 0.0), 1.7, 0.55);      // the twist
  if (c == 11) return vec3(see ? toOrb(g).y : 0.0, P > 0.5 ? 1.1 : 0.30, 0.95);
  if (c == 22) return vec3(meet() ? 1.0 : 0.0, 0.9, 0.95);
  if (c == 12) return vec3(S1 ? 1.0 : 0.0, l < 0.5 ? 2.6 : 1.1, 0.70);                           // the landing: deep in the knees, fists to the floor
  if (c == 15) { float bl = fract(t / 5.3 + G * 0.41), ph = floor(t / 5.3 + G * 0.41); return vec3((uQuiet > 0.5 ? 0.12 : kneel > 0.5 ? 0.10 : 1.0) * (abs(bl - 0.3 - 0.4 * hash(ph + G)) < 0.013 ? 0.05 : 1.0), 6.0, 1.0); }
  if (c == 16) return vec3(max(max(uBuild * 1.05 * step(4.0, da()), da() < 16.0 ? 0.55 + 0.45 * exp(-da() * 0.25) : 0.0), 0.75 * uHold), da() < 1.0 ? 5.0 : 0.8, 1.0);
  if (c == 18) return vec3((mod(floor(b / 2.0) + G, 2.0) * 2.0 - 1.0) * 0.05 * P * (1.0 - kneel), 1.6, 0.5);
  if (c == 19) return vec3(fig == 1.0 ? pa : fig < 0.0 && !leapt() && mv == 3.0 ? 0.55 * pa * P : 0.0, 1.5, 0.6);          // everything swings over to one side
  if (c == 20) return vec3(fig == 3.0 ? (pa < 0.0 ? -0.25 : 1.0) : fig < 0.0 && !leapt() && mv == 2.0 ? (pa < 0.0 ? 0.5 : -0.1) * P : 0.0, 1.8, 0.55);     // down low, then up on the bar line
  if (c == 21) return vec3(S1 || kneel > 0.4 ? 0.0 : leapt() ? (fig > 1.5 ? 0.1 : 1.0) : P < 0.4 ? (uQuiet > 0.5 ? 0.35 : 0.45 + 0.5 * step(0.15, S(85, 0).w)) : mv == 3.0 ? 1.0 : 0.05, 1.5, 0.9);      // hands open or fists
  return vec3(0.0, 1.0, 1.0);
}
// Which foot stamps on beat b: 0 none, 1 left, 2 right. One of them marches, the others put a foot down now and then; after a drop all three march.
float stampAt(int g, float b) {
  float q = mod(b, 4.0), G = float(g); if (mod(q, 2.0) > 0.5) return 0.0;
  if (leapt() || mod(floor(b / 16.0) + floor(hash(floor(b / 48.0) + 6.0) * 3.0), 3.0) == G) return q < 0.5 ? 1.0 : 2.0;
  return mod(floor(b / 4.0) + G, 2.0) < 0.5 && q == (g == 1 ? 2.0 : 0.0) ? 1.0 + mod(floor(b / 8.0) + G, 2.0) : 0.0;
}
vec2 stance(int g, int s) {      // where a foot belongs
  float o = s == 0 ? -1.0 : 1.0, G = float(g), k = floor(now() / 8.0) + G * 13.0 + float(s) * 5.0;
  if (sitW() > 0.5) return s == 0 ? vec2(-4.3, -4.4 - G * 0.7) : vec2(4.4, -5.6 + G * 0.6);
  if (kneelW() > 0.35) return s == 0 ? vec2(-3.6, -4.6) : vec2(3.6, 7.2);
  if (leapt()) return vec2(o * 4.8, o * -0.45);
  return vec2(o * (3.3 + 1.3 * hash(k)), o * -0.4 - 1.5 * hash(k + 50.0) * party());
}
// A foot stands where it stands until it is lifted. k 0: place, seconds left of the step; 1: from, to; 2: length, height, seconds since the landing, how hard
vec4 foot(int g, int s, int k) {
  vec4 A = F4(g, s, 0), B = F4(g, s, 1), C = F4(g, s, 2), O = F4(g, 1 - s, 0); float dt = min(uDt, 0.05), n = now(), h = hop(g), spb = spbN(); vec2 to = stance(g, s);
  if (C.x == 0.0) { A = vec4(to.x, 2.4, to.y, 0.0); B = to.xyxy; C = vec4(1.0, 0.0, 9.0, 0.0); }
  C.z = min(C.z + dt, 9.0); float q = sat((S(84, 0).y - 0.13) / 0.87);
  if (h > 0.0) { A.xz = mix(A.xz, to, 1.0 - exp(-dt * 6.0)); A.y = 2.4 + h + 1.6 * sin(PI * q) * (s == 0 ? 1.0 : 0.55); A.w = 0.0; C.y = -1.0; }
  else if (C.y < 0.0) { A.y = 2.4; C.yzw = vec3(0.0, 0.0, 2.2); }
  else if (A.w > 0.0) {
    A.w -= dt; float u = 1.0 - max(A.w, 0.0) / C.x, f = sat((u - 0.74) / 0.26); A.xz = mix(B.xy, B.zw, smoothstep(0.10, 0.85, u)); A.y = 2.4 + C.y * smoothstep(0.0, 0.62, u) * (1.0 - f * f);
    if (A.w <= 0.0) { A = vec4(B.z, 2.4, B.w, 0.0); C.z = 0.0; C.w = C.y / 4.8; }
  } else if (O.w <= 0.0 && S(84, 0).z < 90.0) {
    float left = 0.0, high = 0.0, far = length(to - A.xz); bool dance = party() > 0.5 && kneelW() < 0.1 && S(g * 24 + 1, 0).x < 0.3 && S(g * 24, 0).x < 0.3 && !slam();
    if (dance) for (float i = 1.0; i < 2.5; i++) { float bl = floor(n) + i, l = bl - n; if (l > 0.55 && l < (stp() > 1.5 ? 1.70 : 0.95) && stampAt(g, bl) == float(s + 1)) { left = l * spb; high = 4.8; } }
    if (left == 0.0 && far > (dance ? 1.6 : 0.5) && (s == 0 || length(stance(g, 0) - O.xz) < 0.5)) { left = party() > 0.5 ? (1.0 - uPhase) * spb : 1.3; if (left < 0.40) left += spb; high = 0.7 + 0.20 * far; }
    if (left > 0.0) { A.w = left; B = vec4(A.xz, to); C.x = left; C.y = high; }
  }
  return k == 0 ? A : k == 1 ? B : C;
}
// Where a hand wants to be (xyz) and how fast it goes there (w, Hz).
vec4 reach(int g, int s) {
  float o = s == 0 ? -1.0 : 1.0, G = float(g), W = g == 0 ? 5.0 : g == 1 ? 4.0 : 5.7, st = stp(), n = now() + 0.22 / spbN(), b = floor(n), pa = mod(floor(n / st), 2.0) * 2.0 - 1.0, l = bd(), mv = move(g, b), f = clamp(uBpm / 125.0, 0.75, 1.15) * 1.75; bool S1 = slam();
  if (uQuiet > 0.5) return vec4(o * (W + 2.8), sitW() > 0.5 ? 6.5 : 11.0, -2.0, 0.35);
  if (S1) return vec4(o * (W + 1.2), 4.2, -7.0, 2.7);
  if (leapt() && l < 4.0) return vec4(o * (W + 8.5), l < 0.0 ? 32.0 : 30.0, -3.5, l < 0.0 ? 1.9 : 1.35);
  if (leapt()) {
    float fig = max(figure(), 1.0);
    if (fig == 1.0) return vec4(o * (W + 4.0) + 4.5 * pa, 30.0 - 3.0 * o * pa, -3.5, f);
    if (fig == 2.0) return o * pa * (g == 0 ? 1.0 : -1.0) > 0.0 ? vec4(o * (W + 4.5), 17.5, -8.0, f) : vec4(o * (W + 5.5), 15.0, 1.0, f);
    return pa < 0.0 ? vec4(o * (W + 4.0), 33.0, -3.0, f) : vec4(o * (W + 4.5), 13.0, -6.5, f);
  }
  if (kneelW() > 0.35) return vec4(o * (W + 0.8), 3.4, -7.5, 0.85);
  if (sitW() > 0.5) {
    vec2 e = story(); if (int(e.x) == g && s == (g == 1 ? 0 : 1) && e.y > 2.0 && e.y < 28.0) return e.y < 13.0 ? vec4(o * 3.4, 8.2, -8.6, 0.22) : vec4(o * 4.5, 23.0, -6.5, 0.16);
    if (uSlow > 0.5 && uDropAge < 14.0) return vec4(o * (W + 6.5), 20.5, -5.0, 0.20);       // the big moment of a slow song: they open their arms
    return s == 0 ? vec4(-W - 1.4, 8.4, -2.8, 0.30) : g == 1 ? vec4(6.9, 2.8, 7.5, 0.30) : vec4(W + 1.4, 8.2, -3.6, 0.30);
  }
  if (uHold > 0.5) return vec4(o * (W + 7.5), 18.0, -4.0, 0.5);
  if (party() < 0.4) return vec4(o * (W + 3.2), 12.0, -2.2, 0.5);
  if (mv < 0.5) return s == int(mod(floor(b / 16.0) + G, 2.0)) ? (pa < 0.0 ? vec4(o * (W + 3.0), 32.5, -3.5, f) : vec4(o * (W + 3.5), 20.5, -7.5, f)) : vec4(o * (W + 2.6), 13.0, -3.4, f);     // one fist in the air
  if (mv < 1.5) return o * pa > 0.0 ? vec4(o * (W + 1.8), 18.0, -8.5, f) : vec4(o * (W + 3.6), 11.5, 2.5, f);                    // the march, arms against the legs
  if (mv < 2.5) return pa < 0.0 ? vec4(o * (W + 1.0), 14.5, -8.8, f) : vec4(o * (W + 2.0), 28.5, -6.5, f * 0.85);                  // both fists hammer down on the one
  return vec4(o * (W + 3.5) + 3.4 * pa, 29.5 - 2.5 * o * pa, -3.0, f * 0.9);                                                 // open hands sway overhead
}
vec4 hand(int g, int s, int k) {
  vec3 p = F4(g, s, 3).xyz, v = F4(g, s, 4).xyz; vec4 r = reach(g, s); if (p == vec3(0)) { p = r.xyz; v = vec3(0); } float w = 6.2832 * r.w, z = r.w < 1.0 ? 0.95 : 0.62, d = min(uDt, 0.034) * 0.25;
  for (int i = 0; i < 4; i++) { v += (w * w * (r.xyz - p) - 2.0 * z * w * v) * d; p += v * d; } return vec4(k == 0 ? p : v, 0.0);
}
vec4 springs(int g, int c) {
  vec4 s = S(g * 24 + c, 0); float b = floor(beatNow());
  if (c == 17) return vec4(b, 0, 0, 0);
  float hit = abs(b - S(g * 24 + 17, 0).x) > 0.5 ? max(party(), 0.0) * (0.55 + 0.45 * uEnergy) * (S(84, 0).z > 90.0 ? 0.0 : 1.0) : 0.0, dt = min(uDt, 0.05); vec3 k = goal(g, c); float w = 6.2832 * k.y, d = min(uDt, 0.034) * 0.25;
  vec2 down = vec2(0); for (int i = 0; i < 2; i++) { vec4 A = F4(g, i, 0); if (A.w > 0.0 && A.w <= dt) down[i] = F4(g, i, 2).y / 4.8; } float th = down.x + down.y, all = S(84, 0).z == 0.0 ? 1.0 : 0.0;      // the moment a foot, or all six feet, hit the floor
  if (c == 6) s.y -= hit * 7.0 + 28.0 * th + 34.0 * all; if (c == 7) s.y += hit * 2.2 + 8.0 * th + 9.0 * all; if (c == 18) s.y += 0.9 * (down.x - down.y);
  for (int i = 0; i < 4; i++) { s.y += (w * w * (k.x - s.x) - 2.0 * k.z * w * s.y) * d; s.x += s.y * d; }
  return vec4(s.xy, 0, 0);
}
// Whole-picture flashes: at most three a second, in the drop too. A hit that comes too soon only gets a small share of the big lamps; the eyes still take it.
// x = seconds since the last big one, y = level just before, z = share now
vec4 guard() {
  vec4 s = S(80, 0); float F = max(max(max(uFlash, uBack), max(uLeft, uRight)), max(max(uTop, uStage), uWhite)), dt = min(uDt, 0.05), next = (1.0 - uPhase) * 60.0 / max(uBpm, 60.0); s.x += dt; bool on = uBpm > 0.0 && (uBeatAge < 0.07 || uPhase > 0.94);
  if (F > s.y + 0.10) { bool ok = on ? s.x > 0.35 : s.x > 0.40 && next > 0.34; if (s.x > 0.05 || s.z < 0.5) { s.z = ok ? 1.0 : s.x < 0.05 ? s.z : 0.09; if (ok) s.x = 0.0; } }
  s.y = max(F, s.y * exp(-dt * 30.0)); return s;
}
// The big lamps after the gate. They light at once and cool like real lamps; in slow songs they only swell. 81: flash, back, left, right. 82: top, stage, the light of the drop and how fast it may come
vec4 cool(int k) {
  float dt = min(uDt, 0.05), gt = max(guard().z, uHold), sl = smoothstep(0.3, 0.7, uSlow); vec4 o = S(81 + k, 0), x = gt * (k == 0 ? vec4(uFlash, uBack, uLeft, uRight) : vec4(uTop, uStage, 0, 0)); if (o == vec4(0, 0, 0, 1)) o = vec4(0);
  vec4 a = max(x, o * exp(-dt * 22.0)), c = o + (x - o) * (1.0 - exp(-dt * mix(vec4(0.9), vec4(1.6), step(o, x)))), r = mix(a, c, sl);
  if (k == 1) { float la = S(84, 0).z, fx = S(80, 0).x, g = max(exp(-uDropAge * 1.3), la < 5.0 ? 0.9 * exp(-la * 2.0) : 0.0) * (1.0 - sl); r.w = uDropAge < 0.03 || la == 0.0 ? (fx > 0.28 || fx < 0.04 ? 90.0 : 3.0) : o.w; r.z = g > o.z ? o.z + (g - o.z) * (1.0 - exp(-dt * r.w)) : g; }      // the leap and the landing light up; just after a flash the light swells into the next beat instead of flashing again
  return r;
}
// How warm the haze is after a drop and how near the drop still is: at once in a party, a slow sunrise in a slow song
vec4 after() { vec4 o = S(83, 0); vec2 x = vec2(smoothstep(16.0, 0.0, uDropAge) * 0.55 + 0.45 * smoothstep(5.0, 1.0, uDropAge), smoothstep(16.0, 0.0, uDropAge)); return vec4(mix(o.xy, x, uSlow > 0.5 ? 1.0 - exp(-min(uDt, 0.05) * 0.6) : 1.0), 0, 0); }
float V(int g, int c) { return S(g * 24 + c, 0).x; }
vec4 joint(int g, int i) {
  float G = float(g), t = uTime, W = g == 0 ? 5.0 : g == 1 ? 4.0 : 5.7, br = sin(t * 0.9 + G * 1.7), hp = hop(g);
  float sit = sat(V(g, 0)), kn = sat(V(g, 1)), op = V(g, 2), rv = sat(V(g, 3)), sl = V(g, 4), ho = V(g, 5), P = party(), stand = (1.0 - sit) * (1.0 - kn), ld = V(g, 12);
  vec3 a = vec3(0, 13.9, 0); vec2 bow = vec2(0.05); vec3 f0 = F4(g, 0, 0).xyz, f1 = F4(g, 1, 0).xyz;       // pelvis; torso and head bow
  a = mix(a, vec3(0, 3.6, 3.6), sit); bow = mix(bow, vec2(g == 1 ? -0.16 : 0.16, 0.10), sit);
  a = mix(a, vec3(0, 7.2, 1.0), kn); bow = mix(bow, vec2(0.62, 0.50), kn);
  bow = mix(bow, vec2(-0.08, -0.30), 0.75 * ho * stand); a = mix(a, vec3(0, 14.2, 0), rv); bow = mix(bow, vec2(-0.05, -0.02), rv);
  a = mix(a, vec3(0, 14.5, -0.4), op); bow = mix(bow, vec2(-0.17, -0.30), op); bow = mix(bow, vec2(0.34, 0.62), sl); a.y -= 0.8 * sl * stand; bow = mix(bow, vec2(0.50, 0.10), ld); a += vec3(0, -4.6, 1.4) * ld;
  float lL = sat((f0.y - 2.4 - hp) / 4.8), lR = sat((f1.y - 2.4 - hp) / 4.8), li = (lL - lR) * stand, sw = V(g, 19) * stand, sq = V(g, 20) * stand, dip = V(g, 6) * (0.35 + 0.65 * stand);
  a.xz += (f0.xz + f1.xz) * vec2(0.5, 0.35) * stand; a.x += 2.1 * li; a.y += 0.35 * abs(li) + dip + 0.12 * br * (1.0 - P) + hp; a += vec3(1.9 * sw, -2.8 * max(sq, -0.3) - 0.5 * abs(sw), 0);
  a.x += kn * uBuild * uBuild * 0.10 * sin(t * 47.0 + G * 2.0);
  vec2 hip = vec2(-0.17 * li - 0.10 * sw, -0.12 * li + 0.35 * V(g, 10)); vec4 hq = normalize(vec4(0.0, hip.y * 0.5, hip.x * 0.5, 1.0));
  vec4 T = qe(bow.x + 0.030 * br * (1.0 - P) + 0.10 * V(g, 7), V(g, 10) + 0.25 * V(g, 8) * (1.0 - 0.6 * sit) + 0.20 * li, V(g, 18) - 0.06 * li - 0.16 * sw);
  vec3 chest = a + rq(qe(bow.x * 0.6, 0.0, V(g, 18) * 0.7 - 0.05 * li), vec3(0, 6.5 + 0.15 * br * (1.0 - P), 0));
  vec4 H = qmul(qe(bow.x * 0.35, V(g, 10) * 0.6, 0.0), qe(bow.y + 0.62 * V(g, 7) + 0.6 * V(g, 11), V(g, 8), V(g, 9)));
  vec3 head = chest + rq(T, vec3(0, g == 2 ? 5.7 : 6.6, -0.5)) + rq(H, vec3(0, 0.9, -0.1));
  if (i == 0) return vec4(a, max(V(g, 16), 0.0)); if (i == 1) return vec4(chest, max(V(g, 15), 0.0)); if (i == 2) return vec4(head, sat(op + 0.4 * rv + 0.4 * abs(V(g, 7))));
  if (i == 3) return vec4(lL, lR, hip); if (i == 17) return T; if (i == 18) return H;
  if (i == 19) {   // the way the eyes shine
    float sw = uBeatPhase * PI / 8.0 * (1.0 - 0.6 * uSlow) + G * 2.1, gy = V(g, 8) + (0.28 + 0.30 * uDrums) * sin(sw), gp = 0.40 + 0.15 * sin(sw * 0.7 + G * 1.9) + 0.10 * V(g, 7) - 0.62 * op + 0.3 * kn, k = max(smoothstep(0.0, 0.5, S(85, 0).w), sat(V(g, 22)));
    gy = mix(gy, V(g, 8), k); gp = mix(gp, V(g, 11), k); return vec4(-sin(gy) * cos(gp), -sin(gp), -cos(gy) * cos(gp), 1.0);
  }
  for (int s = 0; s < 2; s++) {
    float o = s == 0 ? -1.0 : 1.0; vec3 A = chest + rq(T, vec3(o * (W + 1.9), 2.5, 0)), C = F4(g, s, 3).xyz + vec3(0, hp + 0.8 * dip * stand, 0), q = C - chest;
    C.z = mix(C.z, min(C.z, chest.z - 5.6), smoothstep(W + 2.4, W + 0.8, abs(q.x) + max(q.y - 4.0, 0.0) * 0.4) * smoothstep(-10.0, -8.0, q.y) * smoothstep(13.0, 11.0, q.y)); C.y = max(C.y, 3.0);         // a hand goes round the body, not through it
    vec3 B = ik(A, C, 5.4, 5.8, vec3(o * 0.9, -0.55, 0.9 - 0.7 * sat(op))); int m = 4 + s * 3;
    if (i == m) return vec4(A, 0); if (i == m + 1) return vec4(B, 0); if (i == m + 2) return vec4(C, sat(V(g, 21)));
    if (i == 20 + s * 2 || i == 21 + s * 2) { vec3 y = normalize(C - B); if (i % 2 == 0) return vec4(y, 0); vec3 d = normalize(vec3(o * 0.6, 0.6, -0.5)), z = normalize(vec3(0, 0.5, 0.6)), x = cross(d, y); return vec4(normalize(z + cross(x, z) + cross(x, cross(x, z)) / max(1.0 + dot(d, y), 0.05)), 0); }     // the wrist turns the short way, it never flips
    A = a + rq(hq, vec3(o * 2.7, -0.6, 0)); C = s == 0 ? f0 : f1; if (s == 1) C.y -= 0.5 * kn; B = ik(A, C, 6.0, 6.3, vec3(o * 0.28, 0.0, -1.0)); m = 11 + s * 3;
    if (i == m) return vec4(A, 0); if (i == m + 1) return vec4(B, 0); if (i == m + 2) return vec4(C, -0.35 * (s == 0 ? lL : lR) * (1.0 - step(0.01, hp)) + (s == 1 ? 0.75 * kn : 0.0) + 0.5 * smoothstep(0.0, 3.0, hp));
  }
  return vec4(0);
}
float shaft(vec2 uv, vec3 lamp, float j) {      // how much of the way to the lamp is open, on the last depth picture
  vec3 l = proj(lamp); if (l.z < 1.0) return 0.0; vec2 st = (l.xy - uv) / 22.0; float o = 0.0, n = 0.0, w = 1.0;
  for (int i = 0; i < 22; i++) { vec2 q = uv + st * (float(i) + j); w *= 0.95; n += w; if (q.x < 0.0 || q.y < 0.0 || q.x > 1.0 || q.y > 1.0) { o += w * 0.8; continue; } o += w * step(400.0, texture(uSim, vec2(q.x, (4.0 + clamp(q.y * PH, 0.5, PH - 0.5)) / SH)).r); }
  return o / n;
}
void main() {
  ivec2 I = ivec2(gl_FragCoord.xy); int g = I.x / 24, c = I.x % 24; camera();
  if (I.y < 4) {
    oCol = vec4(0);
    if (I.y == 0 && I.x == 80) oCol = guard(); else if (I.y == 0 && (I.x == 81 || I.x == 82)) oCol = cool(I.x - 81); else if (I.y == 0 && I.x == 83) oCol = after(); else if (I.y == 0 && I.x == 84) oCol = leap(); else if (I.y == 0 && I.x == 85) oCol = orb();
    else if (I.y == 0 && I.x > 95 && I.x < 144) { g = (I.x - 96) / 16; int s = (I.x / 8) % 2, k = I.x % 8; if (k < 3) oCol = foot(g, s, k); else if (k < 5) oCol = hand(g, s, k - 3); }
    else if (I.y == 3) { if (I.x < 33) oCol = ball(I.x / 11, I.x % 11); else if (I.x == 40) oCol = vec4(Cam, Zoom); else if (I.x == 41) oCol = vec4(Fw, 0); else if (I.x == 42) oCol = vec4(Rt, 0); else if (I.x == 43) oCol = vec4(Up, 0);
      else if (I.x > 49 && I.x < 56) { g = (I.x - 50) / 2; oCol = I.x % 2 == 0 ? vec4(toW(J(g, 2) + rq(J4(g, 18), vec3(0, 0.25, -2.5)), g), 0) : vec4(normalize(dirW(J(g, 19), g)), 0); } }
    else if (g < NG) { if (I.y == 0) oCol = springs(g, c); else if (I.y == 1) oCol = joint(g, c); else oCol = S(I.x, 1); } return; }
  bool two = I.y >= 274; vec2 uv = vec2(vUv.x, (gl_FragCoord.y - (two ? 274.0 : 4.0)) / PH); vec3 N = ray(uv);
  if (two) {   // slow smoke, wisps for the beams, and the dust a landing foot throws up
    float D = texelFetch(uSim, I - ivec2(0, 270), 0).r; if (N.y < -1e-4) D = min(D, -Cam.y / N.y); vec3 sm = Cam + N * 42.0; float dr = uTime * 0.25, fo = 0.45 + 1.1 * fbm(vec3(sm.xy * 0.075 + vec2(dr * 0.3, -dr * 0.12), sm.z * 0.05 + dr * 0.10)), du = 0.0;
    for (int k = 0; k < 6; k++) { int g = k / 2; vec4 L = F4(g, k % 2, 2); float a = L.z; if (a > 2.5 || L.w < 0.3) continue; vec4 A = F4(g, k % 2, 0); vec3 ft = toW(vec3(A.x, 0, A.z - 1.0), g), w = ft - Cam, e = Cam + N * clamp(dot(w, N), 0.0, D) - ft; float R = 2.5 + 10.0 * L.w * (1.0 - exp(-a * 2.6)), q = (length(e.xz) - R) / 3.5; du += L.w * smoothstep(-15.0, -8.0, e.z + ft.z) * exp(-q * q) * exp(-max(e.y, 0.0) / (1.2 + 3.0 * a * L.w)) * exp(-a * 2.0) * (0.2 + 1.4 * noise(vec3(e.xz * 0.5, a * 2.0 + e.y * 0.6))); }
    oCol = vec4(fo * fo, 0.35 + 1.3 * noise(vec3(sm.xy * 0.22 - vec2(uTime * 0.35, 0), sm.z * 0.2)), du * uDrums * (1.0 - uSlow), 0.0);
    for (int k = 0; k < 4; k++) { int g = k / 2 * 2; vec3 O = toW(J(g, 1) + rq(J4(g, 17), vec3(k % 2 == 0 ? -3.0 : 3.0, 7.6, 3.4)), g), w = O - Cam; float wd = uTime * 0.6 + float(k) * 3.0;     // steam from the chimneys, a new puff on every beat
      float s = dot(w.xz, N.xz) / max(dot(N.xz, N.xz), 1e-3); if (s < 0.0 || s > D) continue; vec3 e = Cam + N * s - O; float h = e.y; if (h < 0.0 || h > 22.0) continue; e.x -= 0.035 * h * h * 0.5 + 0.5 * h * (noise(vec2(h * 0.25 - uTime * 0.8, float(k))) - 0.5); float R = 0.65 + 0.20 * h, a = length(e.xz) / R, n = fbm(vec3(e.x * 0.55 / (1.0 + 0.04 * h), h * 0.38 - uTime * 2.2, wd * 0.3));
      oCol.w += smoothstep(0.35, 0.75, n * (1.35 - 0.55 * a)) * exp(-h * 0.13) * (0.5 + 0.5 * uDrums * exp(-pow((h - 9.0 * uBeatAge - 0.5) * 0.35, 2.0)) + 0.4 * J4(g, 0).w) * sat(1.6 - a); }
    return; }
  for (int g = 0; g < NG; g++) if (near(g, Cam, N, 2.0 / (PH * Zoom))) for (int k = 0; k < 11; k++) touch(ball(g, k), 1u << uint(k), g, Cam, N, 2.0 / (PH * Zoom));
  float t = 1.0, k = 0.62 / (PH * Zoom), hit = 0.0; if ((Mk.x | Mk.y | Mk.z) != 0u) for (int i = 0; i < 60; i++) { float d = map(Cam + N * t).x; if (d < k * t * 1.3) { hit = 1.0; break; } t += d - k * t * 0.5; if (t > 130.0) break; }
  float j = hash(gl_FragCoord.xy + 97.0 * uSeed); vec3 s = vec3(shaft(uv, LM, j), shaft(uv, LL, j), shaft(uv, LR, j)); vec4 o = texelFetch(uSim, I, 0);
  oCol = vec4(hit > 0.5 ? max(t - k * t, 0.5) : 999.0, uViewAge < 0.05 ? vec3(0.45) : mix(s, o.yzw, uViewAge < 0.12 ? 0.0 : 0.72));
}
