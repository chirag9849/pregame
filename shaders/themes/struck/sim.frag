// The first row is memory, the rest is the sky, marched at low resolution: r and b = light of the lamps inside the cloud, kicks take turns so each keeps its own colour while it dies,
// g = light of the lightning, a = two numbers in one: how much one sees through the cloud (whole part / 4095) and its own faint shape (the fraction).
in vec2 vUv; out vec4 oCol;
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
float n3(vec3 p) { vec3 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); vec2 e = vec2(0.0, 1.0); float a = i.x + i.y * 57.0 + i.z * 113.0;
  vec4 h = fract(sin(vec4(a, a + 1.0, a + 57.0, a + 58.0) * 0.1031) * 43758.5453), g = fract(sin(vec4(a, a + 1.0, a + 57.0, a + 58.0) * 0.1031 + 11.6503) * 43758.5453);
  vec4 m = mix(h, g, f.z); vec2 q = mix(m.xz, m.yw, f.x); return mix(q.x, q.y, f.y); }
float s0(vec3 p, float r) { return (p.y - 2.45 - 0.35 * sin(p.x * 0.8 + 2.0) * sin(p.z * 0.6) - 1.9 * exp(-r * r * 0.55)) * 0.8; }   // seen from above: a floor of cloud with the tower in the middle
float gS;                                          // rough distance to the cloud, km
float cloud(vec3 p, int oct) {
  vec3 q = p - C; float r = length(q.xz), y = p.y, a = atan(q.z, q.x);
  float R = 1.15 + 1.0 * smoothstep(1.5, 2.5, y) + 0.5 * smoothstep(2.4, 3.0, y) + 5.0 * pow(max(y - 3.0, 0.0), 1.5);   // the turning tower: narrow foot, wide shoulders, then the roof
  float st = y * 2.6 + a / 6.2832 * 2.0 - uTime * 0.012; st = fract(st); R += 0.42 * (smoothstep(0.0, 0.25, st) - st) * smoothstep(4.0, 2.6, y);   // terraces winding round it
  if (uView > 2.5) { gS = s0(p, r); if (gS > 0.75) return 0.0; }
  float cell = max((r - R) * 0.8, 1.62 + 0.10 * r - y), roof = 2.75 + 0.25 * sin(p.x * 0.7 + 1.0) * sin(p.z * 0.5) + 0.02 * r * r * smoothstep(9.0, 3.0, r) - y;
  float s = uView > 2.5 ? gS : min(cell, roof); gS = s; if (s > 0.75) return 0.0;
  float w = 0.05 * uTime * 0.35; vec3 u = q; u.xz = rot(0.05 * uTime * 0.25 + (uView > 2.5 ? 0.13 : 0.35) * r) * u.xz; u.y *= 1.35;
  float am = 1.0, sum = 0.0, nn = 0.0; vec3 v = u * 1.15 + 20.0; v.y -= w;
  for (int i = 0; i < oct; i++) { float n = n3(v); n = i < 3 ? abs(2.0 * n - 1.0) : n; nn += am * n; sum += am; am *= 0.52; v = v * 2.17 + vec3(3.1, 1.7, 5.3); }
  s += (0.40 - nn / sum) * 1.5; return smoothstep(0.0, 0.22, -s);
}
// Row 0, pixel 0: (growth of the leaders, seed of the lightning, calm). 1: (age of the last big strike, -, its size, its place). 2: (beats since the drop, last beat, place number, last uDropAge).
// 3: kicks (count, place in the storm, age before). 4: snares (count, place, direction, age before).
void state() {
  vec4 o = texelFetch(uSim, ivec2(0, 0), 0), s1 = texelFetch(uSim, ivec2(1, 0), 0), s2 = texelFetch(uSim, ivec2(2, 0), 0), k = texelFetch(uSim, ivec2(3, 0), 0), n = texelFetch(uSim, ivec2(4, 0), 0);
  float g = o.x, sd = o.y, calm = o.z, spb = 60.0 / (uBpm > 40.0 ? uBpm : 120.0); vec3 h = hash3(floor(uTime * 60.0) + 1000.0 * uSeed);
  bool drop = uDropAge < 1.0 && uDropAge < s2.w - 0.01, more = false;
  s1.x = min(s1.x + uDt, 99.0); if (uBeat != s2.y) { s2.x += 1.0; s2.y = uBeat; }
  if (drop) { s1 = vec4(uDropAge, 0.0, 1.0, 0.0); s2.x = 0.0; s2.z = 2.0; }
  else if (uDropAge < 400.0 && (s2.x == 4.0 || s2.x == 10.0 || s2.x == 16.0 || s2.x > 20.0 && mod(s2.x, 32.0) == 0.0 && uEnergy > 0.55) && s1.x > 1.95 * spb && uFlash > 0.55 && uDrums > 0.5 && calm < 0.3 && uBuild < 0.1) {   // more forks on strong beats after the drop, each from a new place
    more = true; s2.z = mod(s2.z + 1.0 + floor(h.x * 3.99), 5.0); s1 = vec4(0.0, 0.0, 0.72, (s2.z - 2.0) * 0.75 + 0.3 * (h.y - 0.5)); }
  s2.w = uDropAge;
  if (uKickAge < k.z - 0.02) { k.x = mod(k.x + 1.0, 4096.0); k.y = mod(k.y + 2.0 + floor(h.z * 2.99), 7.0); } k.z = uKickAge;
  if (uSnareAge < n.w - 0.02) { n.x = mod(n.x + 1.0, 4096.0); n.y = mod(n.y + 1.0 + floor(h.x * 4.99), 6.0); n.z = n.y < 1.5 ? 1.0 : n.y > 3.5 ? -1.0 : h.y < 0.5 ? 1.0 : -1.0; } n.w = uSnareAge;
  if (uDropAge < 1.0) g = 1.0;
  else if (uBuild > 0.03) { if (g < 0.02 || uDropAge < 6.0 && g > uBuild + 0.2) { g = 0.02; sd = 0.0; } g += max(uBuild - g, 0.0) * (1.0 - exp(-uDt * (1.5 + 14.0 * exp(-uPhase * 6.0)))); }   // it jumps on the beat and waits between
  else if (uQuiet < 0.5) g = max(g - uDt * 0.3, 0.0);
  if (sd == 0.0 || more) sd = 1.0 + floor(500.0 * hash(uTime + uSeed));
  float want = max(uSlow, max(uGentle, 1.0 - uDrums) * (1.0 - smoothstep(0.02, 0.2, uBuild)) * step(3.0, uDropAge));
  calm = o.y == 0.0 ? want : calm + (want - calm) * (1.0 - exp(-uDt * (want > calm ? 0.8 : 2.5)));
  float x = gl_FragCoord.x; oCol = x < 1.0 ? vec4(g, sd, calm, 0.0) : x < 2.0 ? s1 : x < 3.0 ? s2 : x < 4.0 ? k : n;
}
void main() {
  if (gl_FragCoord.y < 1.0) { state(); return; }
  cam(); vec4 st = texelFetch(uSim, ivec2(0, 0), 0); vec2 uv = vUv; vec3 ro = gO, rd;
  float lo = uView > 2.5 ? -0.56 : gH + 0.002; rd = ray(vec2((uv.x - 0.5) * 1.95, lo + uv.y * (0.62 - lo)));
  // the lamps: six places in the storm, each beat in another spot of its own region
  float b = floor(uBeat), sd = st.y; vec3 j = hash3(b + 3.0) - 0.5, j2 = hash3(b * 1.7 + 40.0) - 0.5; vec3 L[7]; float I[7];
  L[0] = C + vec3(1.2 * j.x, 2.1 + 0.4 * j.y, -1.8 + 0.4 * j.z); I[0] = 4.0 * uStage;
  L[1] = C + vec3(2.4 * j2.x, 3.0, -2.0 + 1.5 * j2.z);           I[1] = 4.0 * uTop;
  L[2] = C + vec3(-2.7 + 1.2 * j.y, 2.7 + 0.3 * j.x, -0.9 + 1.6 * j2.y); I[2] = 4.5 * uLeft;
  L[3] = C + vec3(2.7 + 1.2 * j2.y, 2.7 + 0.3 * j2.x, -0.9 + 1.6 * j.y); I[3] = 4.5 * uRight;
  L[4] = C + vec3(3.0 * j2.x, 2.2, 2.6);                          I[4] = 9.0 * uBack;
  vec3 h = hash3(uStreakSeed * 31.0 + 5.0) - 0.5; L[5] = C + vec3(8.0 * h.x, 2.7, -1.5 + 5.0 * h.z); I[5] = 3.0 * uStreak;
  if (uView > 2.5) { L[0] = C + vec3(1.0 * j.x, 3.2, -0.9); L[1] = vec3(5.0 * j2.x, 2.6, 2.2 + 2.0 * j2.z); L[2] = vec3(-3.2 + 1.6 * j.y, 2.6, 3.6 + 3.0 * j2.y); L[3] = vec3(3.2 + 1.6 * j2.y, 2.6, 3.6 + 3.0 * j.y); L[4] = vec3(7.0 * j2.x, 2.8, 7.0); L[5] = vec3(8.0 * h.x, 2.6, 4.5 + 6.0 * h.z); for (int k = 0; k < 6; k++) I[k] *= 2.4; I[4] *= 0.6; }
  bool party = st.z < 0.5; float P = 1.0 - st.z, ch = 0.0, base = 0.0; vec4 kk = texelFetch(uSim, ivec2(3, 0), 0), sn = texelFetch(uSim, ivec2(4, 0), 0);
  if (party) {                                     // each kick lights another part of the storm from inside; the snare's bolt carries its own light
    float s = kk.y, x = (s - 3.0) * 1.05, hit = max(uFlash, 0.85 * uKick * exp(-uKickAge * 5.0)), w = abs(2.0 * st.z - 1.0); vec3 q = hash3(kk.x + 3.0) - 0.5; ch = mod(kk.x, 2.0);
    L[0] = uView > 2.5 ? vec3(x * 1.1 + 0.6 * q.x, 2.75, 3.9 + 3.0 * q.z) : C + vec3(x + 0.5 * q.x, 2.45 + 0.7 * q.y, -sqrt(max(3.4 - x * x, 0.35)) + 0.3 * q.z); I[0] = (uView > 2.5 ? 8.0 : uView > 0.5 && uView < 1.5 ? 9.0 : 6.5) * hit * w;
    if (uView > 2.5 && abs(x) < 1.2) L[0] = C + vec3(0.6 * x, 3.3, -0.9);
    x = (mod(s + 3.0, 7.0) - 3.0) * 1.05; L[1] = uView > 2.5 ? vec3(x * 1.6, 2.7, 6.0) : C + vec3(x, 2.9, -0.8); I[1] = 2.2 * max(max(uStage, uTop), max(uLeft, uRight)) * w; I[2] = I[3] = 0.0; I[4] = 6.0 * uBack * w;
    L[5] = snareAt(sn, sat(uSnareAge * 6.0)) + vec3(0.0, uView > 2.5 ? -0.5 : 0.45, 0.2); I[5] = 0.5 * exp(-uSnareAge * 7.0) * w * uDrums;
    base = P * (0.35 + 0.65 * uEnergy);
  }
  L[6] = C + vec3(1.3 * sin(uTime * 0.11), uView > 2.5 ? 3.0 : 2.3, -1.7); I[6] = 1.3 * base;   // while drums play the storm never goes dark; steady, so no flash
  if (!party) for (int k = 0; k < 6; k++) I[k] *= (1.0 - 0.6 * st.z) * abs(2.0 * st.z - 1.0);      // slow songs: a swell behind the cloud, never a burst
  float E = strike(), lead = st.x * (0.25 + 0.75 * uFlash) * (1.0 - step(sA, 6.0)) * 0.35;
  vec3 S1 = trunk(0.0, sd, 0.12, 3) + vec3(0.0, 0.0, -0.1), S2 = trunk(0.0, sd, 0.55, 3);
  // march
  float dt0 = fract(52.9829189 * fract(dot(gl_FragCoord.xy, vec2(0.06711056, 0.00583715))) + 0.618034 * floor(uTime * 60.0)), t = 0.3, T = 1.0; vec3 a = vec3(0.0);
  if (uView < 2.5) t = max(t, 1.35 / max(rd.y, 0.02) * 0.55);
  cloud(ro + rd * t, 0); t += dt0 * 0.10;
  for (int i = 0; i < 64; i++) {
    vec3 p = ro + rd * t; if (t > (uView > 2.5 ? 60.0 : 17.0) || T < 0.02 || p.y > 5.6 || p.y < 1.1 && uView > 2.5) break;
    float d = cloud(p, 5), far = 0.09 + (uView > 2.5 ? 0.034 : 0.018) * t, stp = max(gS - 0.55, far * (d > 0.01 ? 0.45 : 0.9)); 
    if (d > 0.005) {
      vec3 dir = vec3(0.0, -0.15, 0.0); float lit = 0.0, bol = 0.0, bas = 0.0;
      for (int k = 0; k < 7; k++) { vec3 l = L[k] - p; float q = dot(l, l), e = I[k] * (uView > 2.5 ? exp(-sqrt(q) * 0.75) / (0.30 + q) : exp(-sqrt(q) * 1.25) / (0.10 + q)); if (k == 6) bas = e; else if (k == 5 && party) bol = e; else lit += e; dir += l * e / (0.3 + sqrt(q)); }
      vec3 l1 = S1 - p, l2 = S2 - p; float q1 = dot(l1, l1), q2 = dot(l2, l2), s1 = exp(-sqrt(q1) * 0.8) / (0.25 + q1), s2 = 0.8 * exp(-sqrt(q2) * 0.45) / (0.6 + q2), str = (s1 + s2) * (E * 0.55 + lead) + 0.005 * E;
      dir += (l1 * s1 + l2 * s2) * (E * 3.0 + lead);
      float wr = length(p.xz - C.xz) - 2.6 * sA; lit += 0.9 * sK * exp(-wr * wr * 2.0 - sA * 0.7) * smoothstep(0.1, 0.5, sA) * step(sA, 9.0);   // after the strike a wave of light runs out through the cloud
      float d2 = cloud(p + normalize(dir) * 0.20, 3), up = cloud(p + vec3(-0.16, 0.13, -0.08), 3), rel = 0.06 + 0.94 * pow(clamp(0.5 + 1.0 * (d - d2), 0.0, 1.0), 1.6);
      float al = 1.0 - exp(-d * stp * 7.0); a += T * al * vec3(lit * rel, (str + bol) * rel, clamp(0.35 + 1.1 * (d - up), 0.03, 1.0) * exp(-t * (uView > 2.5 ? 0.09 : 0.05)) + bas * rel); T *= 1.0 - al;
    }
    t += stp;
  }
  vec4 was = texelFetch(uSim, ivec2(gl_FragCoord.xy), 0); vec3 now = vec3(ch < 0.5 ? a.x : 0.0, a.y, ch < 0.5 ? 0.0 : a.x), old = was.rgb; vec2 sh = vec2(floor(was.a) / 4095.0, fract(was.a) * 2.0), sn2 = vec2(T, min(a.z, 1.99));
  if (uViewAge >= 0.12) { float em = party ? 1.0 - exp(-uDt * 4.5) : 0.13; now = mix(old, now, mix(vec3(em, 0.3, em), vec3(0.75), step(old, now))); sn2 = mix(sh, sn2, 0.12); }   // shape settles over some frames, light comes at once and dies like an ember
  oCol = vec4(now, floor(sat(sn2.x) * 4095.0 + 0.5) + clamp(sn2.y * 0.5, 0.0, 0.995));
}
