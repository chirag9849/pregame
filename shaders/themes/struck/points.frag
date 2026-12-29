in vec2 vE; in vec4 vK; out vec4 oCol;
// ---- the world, the same lines in scene, sim, points.vert ---- 1 = one km. The sea is y = 0, the storm stands at C.
const vec3 C = vec3(0.0, 0.0, 5.0);
vec4 gS1; float sA = 99.0, sK = 0.0;           // seconds since the last big strike, how big it was (1 = the drop)
vec3 gO; float gF, gH, gA;                       // eye, lens, height of the horizon in the picture, heading
void cam() {
  gS1 = texelFetch(uSim, ivec2(1, 0), 0); sA = gS1.x; sK = gS1.z;
  float s = hash(uViewSeed) - 0.5, d = sin(uTime * 0.043) * 0.5 + sin(uTime * 0.027 + 2.0) * 0.5;
  gO = vec3(0.10 * d, 0.010, 0.0); gF = 1.0; gH = -0.31; gA = 0.10 * s + 0.05;
  if (uView > 0.5) { gO = vec3(1.35 + 0.04 * d, 0.0035, 1.55); gF = 1.15; gH = -0.15; gA = -0.50 + 0.12 * s; }
  if (uView > 1.5) { gO = vec3(-0.5 + 0.12 * d, 0.012, 2.15); gF = 0.66; gH = -0.43; gA = 0.14 + 0.2 * s; }
  if (uView > 2.5) { gO = vec3(0.3 * d, 4.75, -1.6); gF = 1.05; gH = 0.10; gA = 0.12 * s + 0.03 * d; }
}
vec3 ray(vec2 p) { vec3 r = normalize(vec3(p.x, p.y - gH, gF)); r.xz = rot(gA) * r.xz; return r; }
vec3 toP(vec3 w) { vec3 r = w - gO; r.xz = r.xz * rot(gA); return vec3(r.x / r.z * gF, r.y / r.z * gF + gH, r.z); }
vec2 inBuf(vec2 p) { float lo = uView > 2.5 ? -0.56 : gH + 0.002; return vec2(p.x / 1.95 + 0.5, (p.y - lo) / (0.62 - lo)); }   // where the low-resolution sky holds this spot of the picture
// The strike: 1 at the hit, a held second with two weaker strokes in it, then a long fall.
float strike() { float a = sA, b = sK > 0.9 ? a : a * 2.6; return a > 30.0 ? 0.0 : sK * (exp(-a * 7.0) + 0.62 * smoothstep(1.35, 0.7, b) * (0.86 + 0.14 * cos(a * 17.0)) + 0.16 * exp(-a * 0.9)); }
// Party colours: three of these four at a time, another three every 32 beats. Neighbouring numbers never give the same one.
vec3 neon(float i) { i = mod(i, 4.0); return i < 0.5 ? vec3(0.30, 0.035, 1.0) : i < 1.5 ? vec3(1.0, 0.025, 0.42) : i < 2.5 ? vec3(0.015, 0.24, 1.0) : vec3(0.20, 0.90, 0.03); }
float sect() { return floor(uBeat / 32.0) + floor(uNight * 5.0); }
vec3 kickCol(float n) { return neon(mod(n + floor(n / 8.0), 3.0) + sect()); }
vec3 snareAt(vec4 s, float u) { float x = (s.y - 2.5) * 1.15, d = s.z; vec3 a = uView > 2.5 ? vec3(x, 3.5, 4.0) : vec3(x, 1.50, C.z - 1.6), b = a + vec3(d * 3.0, 0.05, uView > 2.5 ? 1.0 : 0.35); return mix(a, b, u); }   // the thin bolt of the snare, along the foot of the cloud

vec3 jag(float s, float sd, int n) { vec3 v = vec3(0.0); float f = 3.0, a = 1.0; for (int i = 0; i < n; i++) { float x = s * f, k = floor(x); v += a * (mix(hash3(k + sd), hash3(k + 1.0 + sd), x - k) - 0.5); f *= 2.13; a *= 0.56; sd += 37.7; } return v; }
void ends(float t, float sd, out vec3 a, out vec3 b) {       // where lightning tree t starts and where it wants to go
  vec3 h = hash3(sd + t * 7.0) - 0.5, k = hash3(sd + t * 11.0 + 3.0) - 0.5;
  a = vec3(C.x + 0.9 * h.x, 2.0, C.z - 1.1 + 0.4 * h.y); b = vec3(a.x + 0.9 * k.x, 0.0, C.z - 1.35 + 0.4 * h.z);
  a.x += gS1.w; b.x += gS1.w;
  if (t > 0.5) { a = vec3(C.x + 0.6 * gS1.w + 0.8 * h.x, 1.95, C.z - 1.0); b = vec3((mod(t, 2.0) < 0.5 ? -1.0 : 1.0) * (t < 2.5 ? 4.4 : 2.0) + h.x, 2.15 + 0.3 * h.y, (t < 2.5 ? 2.9 : 1.2) + 0.8 * h.z); }
  if (uView > 2.5) { if (t < 0.5) { a = vec3(0.3 * h.x, 4.1, C.z); b = vec3(1.6 * k.x, 7.4, C.z); } else { a.y = 3.9; a.z = C.z - 0.4; b.y = 3.3; b.x *= 0.95; } }   // from above it climbs out of the tower towards the stars
}
vec3 trunk(float t, float sd, float s, int n) { vec3 a, b; ends(t, sd, a, b); float L = length(b - a); return mix(a, b, s) + jag(s, sd + t * 91.0, n) * vec3(1.0, 0.45, 1.0) * L * 0.17 * smoothstep(0.0, 0.1, s) * (t < 0.5 ? smoothstep(1.04, 0.85, s) : 1.0); }
void main() {
  float T = 1.0; cam(); if (vE.y > 1.5) T = mix(1.0, 0.04 + 0.000244 * texture(uSim, clamp(inBuf((gl_FragCoord.xy / uRes - 0.5) * vec2(uRes.x / uRes.y, 1.0)), 0.01, 0.99)).a, smoothstep(1.62, 2.0, vE.y) * 0.85);   // high up it is half inside the cloud
  oCol = vec4(vK.rgb * vK.a * exp(-vE.x * vE.x * 4.5) * T, 0.0);
}
