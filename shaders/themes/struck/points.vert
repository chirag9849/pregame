// Lightning as thin ribbons. Eight trees: 0 the strike, 1..4 crawlers under the roof, 5 and 6 the short ones of the streak lamps, 7 the thin one that races along the foot of the cloud on the snare.
// A tree is a trunk (128 pieces), 16 branches (48) and 64 twigs (16): 1920 pieces, 6 corners each.
out vec2 vE; out vec4 vK;                      // across -1..1 and height, colour and strength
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
vec3 A, B; float Len, T, Sd;
vec3 tr(float s) { return mix(A, B, s) + jag(s, Sd + T * 91.0, 6) * vec3(1.0, 0.45, 1.0) * Len * 0.17 * smoothstep(0.0, 0.1, s) * (T < 0.5 ? smoothstep(1.04, 0.85, s) : 1.0); }
vec3 dirOf(float k, float spread) { vec3 o = hash3(k + Sd * 3.0 + T * 17.0) - 0.5; o.y *= 0.7; return normalize((B - A) / Len * 0.75 + normalize(o + 1e-4) * spread); }
float arr;                                     // when the growth gets here, 0..1
vec3 at(int kind, int id, float u) {
  if (kind == 0) { arr = u; return tr(u); }
  int b = kind == 1 ? id : id / 4; float k = float(b), s0 = 0.05 + 0.86 * (k + hash(k + Sd)) / 16.0, lb = Len * (0.14 + 0.36 * hash(k * 3.1 + Sd)) * (1.0 - 0.45 * s0); vec3 P = tr(s0), D = dirOf(k + 5.0, 0.72);
  float u1 = kind == 1 ? u : 0.15 + 0.75 * hash(float(id) * 1.7 + Sd); vec3 Q = P + D * lb * u1 + jag(u1, Sd + k * 13.0 + T * 7.0, 5) * vec3(1.0, 0.6, 1.0) * lb * 0.17 * smoothstep(0.0, 0.12, u1); arr = s0 + u1 * lb / Len;
  if (kind == 1) return Q; float lt = lb * (0.18 + 0.35 * hash(float(id) * 2.3 + Sd)); arr += u * lt / Len;
  return Q + dirOf(float(id) + 60.0, 0.95) * lt * u + jag(u, Sd + float(id) * 9.0 + T * 5.0, 4) * vec3(1.0, 0.6, 1.0) * lt * 0.2 * smoothstep(0.0, 0.2, u);
}
void main() {
  gl_Position = vec4(2.0, 2.0, 2.0, 1.0); vE = vec2(0.0); vK = vec4(0.0); cam(); vec4 st = texelFetch(uSim, ivec2(0, 0), 0);
  int seg = gl_VertexID / 6, c = gl_VertexID % 6, tree = seg / 1920, i = seg % 1920, kind, id, n; T = float(tree); Sd = st.y;
  if (i < 128) { kind = 0; id = 0; n = 128; } else if (i < 896) { kind = 1; id = (i - 128) / 48; i = (i - 128) % 48; n = 48; } else { kind = 2; id = (i - 896) / 16; i = (i - 896) % 16; n = 16; }
  bool up = uView > 2.5, hit = sA < 5.0; float g = hit ? 9.0 : st.x * (T < 0.5 ? 0.86 : 1.05), E = strike(), I, w = kind == 0 ? 3.2 : kind == 1 ? 1.9 : 1.2;
  vec4 sn = texelFetch(uSim, ivec2(4, 0), 0); float head = uSnareAge * 6.0;
  if (tree == 7) { I = 2.6 * uDrums * (1.0 - st.z) * (0.55 + 0.45 * uFlash) * exp(-max(uSnareAge - 0.10, 0.0) * 9.0); if (I < 0.03 || head < 0.15) return; g = head; Sd = 900.0 + sn.x * 3.0; w *= 0.62; }
  else if (tree > 4) { I = 1.6 * uStreak * (1.0 - st.z); if (I < 0.02) return; g = 9.0; Sd = floor(uStreakSeed * 97.0) + 7.0 * T; w *= 0.8; }
  ends(T, Sd, A, B);
  if (tree == 7) { A = snareAt(sn, 0.0); B = snareAt(sn, 1.0); }
  else if (tree > 4) { vec3 h = hash3(Sd + 1.0) - 0.5, k = hash3(Sd + 8.0) - 0.5; A = vec3(7.0 * h.x, 2.25, 4.0 + 5.0 * h.y);
    if (tree == 5) B = A + vec3(3.4 * sign(k.x) * (0.4 + abs(k.y)), 0.15 * k.z, -1.6 * k.y); else { if (uEnergy < 0.7 || uDropAge > 60.0 || sA < 1.7) return; A.z += 2.0; A.x *= 1.6; B = vec3(A.x + k.x, 0.0, A.z); } }
  if (up && tree > 4 && tree < 7) { A.y = 3.2; B.y = tree == 5 ? 3.3 : 5.6; }
  Len = length(B - A);
  float du = 1.0 / float(n), u0 = float(i) * du; vec3 P9 = at(kind, id, max(u0 - du, 0.0)), P2 = at(kind, id, min(u0 + 2.0 * du, 1.0)), P1 = at(kind, id, u0 + du), P0 = at(kind, id, u0); float a = arr;
  if (a > g) return;
  if (tree < 5) {
    float tip = exp(-(g - a) * 22.0), pul = 0.35 + 1.1 * uFlash + 0.6 * uKick * exp(-uKickAge * 6.0);
    I = hit ? 0.0 : (0.35 + 0.65 * st.x) * (kind == 0 ? 0.9 : 0.5) * pul + 3.0 * tip * (0.4 + 0.6 * exp(-uPhase * 3.0));
    I *= smoothstep(0.0, 0.08, st.x); if (T > 0.5) I *= 0.75;
    if (hit) { float lit = step(1.0 - sA / 0.07, a), side = sK * exp(-sA * (kind == 0 ? 2.2 : 3.4)); 
      if (T < 0.5 && kind == 0) { float bead = 0.35 + 0.65 * smoothstep(0.35, 0.7, noise(vec2(a * 34.0, Sd))); I = lit * (10.0 * E) * mix(1.0, bead, smoothstep(1.0, 1.7, sA)) * smoothstep(3.6, 1.8, sA); w = mix(3.0, 6.0, sat(E)); }
      else { I = (T < 0.5 ? 6.0 : 3.0) * side * (0.35 + 0.65 * sat(E)); w *= 1.0 + 0.8 * side; } }
  }
  if (tree == 7) I *= 0.35 + 1.4 * exp(-(g - a) * 4.0);
  if (I < 0.01) return; if (min(P0.y, P1.y) < 0.0) return; vec3 x9 = toP(P9), x0 = toP(P0), x1 = toP(P1), x2 = toP(P2); if (min(min(x0.z, x1.z), min(x9.z, x2.z)) < 0.25) return;
  bool e = c == 1 || c == 2 || c == 4; float s = c == 2 || c == 4 || c == 5 ? 1.0 : -1.0, k = kind == 0 ? 1.0 : 1.0 - 0.6 * (float(i) + (e ? 1.0 : 0.0)) * du; w *= clamp(3.4 / (e ? x1.z : x0.z), 0.6, 1.35) * k;
  vec2 m = e ? x2.xy - x0.xy : x1.xy - x9.xy; float l = length(m); m = l > 1e-5 ? m / l : vec2(0.0, 1.0);   // both pieces at a corner share this direction, so they meet without gaps
  float turn = l / max(e ? distance(x2.xy, x1.xy) + distance(x1.xy, x0.xy) : distance(x1.xy, x0.xy) + distance(x0.xy, x9.xy), 1e-5), ue = u0 + (e ? du : 0.0); I *= smoothstep(0.35, 1.0, turn) * (kind == 0 ? 1.0 : 0.25 + 0.75 * smoothstep(0.0, 0.10, ue));   // where it folds back or forks the ribbons lie on each other: dimmer there, so no bright knots
  vec2 q = (e ? x1.xy : x0.xy) + vec2(-m.y, m.x) * s * max(w, 1.2) * 2.0 / 1080.0;
  vE = vec2(s, up ? 0.0 : P0.y); vec3 col = mix(vec3(0.45, 0.55, 1.0), vec3(0.86, 0.90, 1.0), sat(I * 0.25)); if (hit && tree < 5 && sA > 1.2) col = mix(col, vec3(1.0, 0.45, 0.30), 0.55 * smoothstep(1.2, 2.2, sA));
  if (tree == 7) col = mix(kickCol(sn.x + 1.0), vec3(1.0), 0.45);
  if (kind == 0 && T > 0.5) I *= smoothstep(1.0, 0.88, ue);
  if (up && T < 0.5) { col = mix(col, vec3(0.16, 0.30, 1.0), smoothstep(4.6, 7.2, P0.y)); I *= smoothstep(4.0, 4.5, P0.y); }
  vK = vec4(col, I); gl_Position = vec4(q.x * 2.0 * uRes.y / uRes.x, q.y * 2.0, 0.0, 1.0);
}
