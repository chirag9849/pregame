// name: Monsoon
// views: 4
// sim: 512 512
// points: 294000
// mode: triangles
in vec2 vUv; out vec4 oCol;
// ---- the same block stands in scene.frag and points.vert: rain clock, camera, lamps ----
float st(int i) { return texelFetch(uSim, ivec2(i, 0), 0).b; }
const int NJ = 26;
vec2 J(int i, int k) { return texelFetch(uSim, ivec2(16 + NJ * i + k, 0), 0).ba; }   // the dancers, worked out in sim.frag
#define HERO J(9, 20)
float flip() { return hash(uViewSeed * 1.7) < 0.5 ? -1.0 : 1.0; }   // some shots are the mirror picture
void camera(out vec3 ro, out mat3 M, out float fo) {
  float tv = st(4), in_ = 1.0 - exp(-uViewAge / 9.0), a = tv * 0.42 + uViewSeed; vec2 s = vec2(sin(a), sin(a * 0.71 + 2.0)); vec3 ta, up = vec3(0, 1, 0); fo = 1.28 + 0.012 * uKick;
  if (uView < 0.5) { ro = vec3(1.5 * s.x, 1.45 + 0.35 * s.y, -2.0 + 2.2 * in_); ta = vec3(0.4 * s.x, 3.05, 20.0); fo += 0.10 * uSlow; }
  else if (uView < 1.5) { ro = vec3(-0.6 + 0.8 * s.x, 0.20 + 0.03 * s.y, 1.3 + 0.6 * in_); ta = vec3(0.3 + 0.4 * s.x, 1.35, 12.0); fo = 1.02 + 0.012 * uKick; ro.z -= (2.6 - 1.4 * in_) * uSlow; ro.x -= 0.5 * uSlow; ta.y -= 0.75 * uSlow; fo -= 0.10 * uSlow; }
  else if (uView < 2.5) { ro = vec3(0.0, 1.5, 8.0); ta = ro + vec3(0.13 * s.x, 1.0, 0.10 * s.y); up = vec3(sin(tv * 0.10), 0.0, cos(tv * 0.10)); fo = 0.74 + 0.012 * uKick; }
  else { ro = vec3(HERO.x * 1.2 + 0.45 * s.x + 0.2 * uSlow, 1.35 + 0.16 * s.y, 1.5 + 0.6 * in_); ta = vec3(HERO.x * 0.98 + 0.12 * s.x + 0.25 * uSlow, 1.55, HERO.y); fo = 1.50 + 0.015 * uKick; }
  vec3 f = normalize(ta - ro), r = normalize(cross(up, f)); M = mat3(r, cross(f, r), f);
}
const int NL = 8; vec3 LP[NL], LD[NL], LC[NL]; float cIn, cOut, sIn, sOut;   // place, direction, colour times level
const vec3 AMBER = vec3(1.0, 0.43, 0.085), TEAL = vec3(0.02, 0.60, 0.68);
// a light plan for eight bars: golden ones and coloured ones take turns, and the new one lands on the first beat
void plan(float k, out vec3 key, out vec3 side, out vec3 w) {   // w: how much of the beat the big lamp, the two low lamps and the two high ones take
  int i = int(mod(k, 6.0)); key = AMBER; side = TEAL; w = vec3(1.0, 0.25, 0.0);
  if (i == 1) { key = vec3(0.34, 0.62, 1.0); side = vec3(0.05, 0.22, 0.95); w = vec3(0.65, 0.15, 0.55); }        // moonlight from above
  else if (i == 2) { side = vec3(1.0, 0.40, 0.10); w = vec3(0.45, 0.95, 0.0); }                                 // all gold, from two sides
  else if (i == 3) { key = vec3(1.0, 0.17, 0.36); side = vec3(0.42, 0.10, 0.98); w = vec3(1.0, 0.25, 0.15); }    // pink and violet
  else if (i == 4) { side = vec3(0.05, 0.78, 0.26); w = vec3(0.75, 0.25, 0.45); }                               // gold and green
  else if (i == 5) { key = vec3(0.10, 0.72, 0.74); side = vec3(1.0, 0.36, 0.07); w = vec3(0.60, 0.85, 0.0); }    // turquoise with golden sides
}
void lamps() {
  float fz = st(3), cr = st(2), S = uSlow, p = uTime * 0.23, bar = floor(uBeat / 4.0), w = 0.10 + 0.13 * uDrop + 0.10 * cr - 0.045 * fz;
  cOut = cos(w * 1.9); cIn = cos(w * 0.55); sOut = cos(w * 1.05); sIn = cos(w * 0.45);
  float ph = uBeat / 32.0, pf = 1.0 - smoothstep(31.0, 31.9, mod(uBeat, 32.0) + uPhase); vec3 KEY, side, W, k0, s0, w0; plan(floor(ph), KEY, side, W); plan(floor(ph) + 1.0, k0, s0, w0); KEY = mix(k0, KEY, pf); side = mix(s0, side, pf); W = mix(w0, W, pf);
  float gold = max(0.95 * smoothstep(0.10, 0.45, cr), S); KEY = mix(KEY, AMBER, gold); side = mix(mix(side, AMBER * 1.1, 0.92 * smoothstep(0.22, 0.42, cr)), TEAL, S); W = mix(W, vec3(1.0, 0.25, 0.0), gold);   // the drop is always gold
  float idle = 0.05 + 0.05 * uEnergy, sw = 0.5 + 0.5 * sin(bar * 2.4), open = max(uDrop, cr); float gSt = st(5) + 0.35 * uHold, gTo = st(6) + 0.25 * uHold, gL = st(7) + 0.2 * uHold, gR = st(8) + 0.2 * uHold, gB = st(9) + 0.25 * uHold, gX = st(10), away = st(11);   // a held note holds the lamps, the beat goes on top
  LP[0] = vec3(0.0, 3.1, 24.0); LP[1] = vec3(-6.6, 1.6, 23.0); LP[2] = vec3(6.6, 1.6, 23.0); LP[3] = vec3(-12.5, 5.6, 19.0); LP[4] = vec3(12.5, 5.6, 19.0); LP[5] = vec3(-4.6, 10.2, 21.0); LP[6] = vec3(4.6, 10.2, 21.0); LP[7] = vec3(-1.1, 4.3, 7.4);
  float a = 0.5 * sin(p) + 0.8 * sin(bar * 1.7), b = 0.5 * sin(p * 0.8 + 2.0) + 0.8 * sin(bar * 2.3 + 1.0);
  LD[0] = normalize(vec3(0.0, 1.3, 0.0) - LP[0]); LD[1] = normalize(vec3(-0.35 + 0.22 * a, 0.36, -1.0)); LD[2] = normalize(vec3(0.35 + 0.22 * b, 0.36, -1.0));
  LD[3] = normalize(vec3(1.05 + 0.25 * b, -0.10 + 0.12 * a, -1.0)); LD[4] = normalize(vec3(-1.05 + 0.25 * a, -0.10 + 0.12 * b, -1.0)); LD[5] = normalize(vec3(-0.12 + 0.35 * a, -0.62, -1.0)); LD[6] = normalize(vec3(0.12 + 0.35 * b, -0.62, -1.0)); LD[7] = vec3(0, -1, 0);
  if (uView > 1.5 && uView < 2.5) for (int i = 0; i < 7; i++) { float g = float(i) * 0.8976 + 0.3 * sin(p); LP[i] = vec3(6.2 * cos(g), i == 0 ? 11.0 : 9.5, 8.0 + 6.2 * sin(g)); if (i == 0) LP[0] = vec3(0.7, 12.0, 8.5); LD[i] = normalize(vec3(1.5 * sin(p + g), 0.0, 8.0 + 1.5 * cos(p + g)) - LP[i]); }
  float party = 1.0 - S, calmed = mix(1.0, 1.15, fz);
  float hit = max(max(gSt, 0.85 * gB), 0.5 * max(gTo, max(gL, gR))); LC[0] = KEY * (idle * 1.6 + 0.95 * W.x * hit + 0.50 * min(uFlash, 0.5));
  LC[1] = KEY * (idle + gB * (0.55 + 0.6 * sw) + W.y * gSt); LC[2] = KEY * (idle + gB * (1.15 - 0.6 * sw) + W.y * gSt);
  LC[3] = side * (idle * 1.4 + 1.0 * gL + 0.30 * gTo + 0.20 * gSt); LC[4] = side * (idle * 1.4 + 1.0 * gR + 0.30 * gTo + 0.20 * gSt);
  LC[5] = mix(side, vec3(0.75, 0.9, 1.0), 0.25) * (0.02 + 0.85 * gTo + W.z * hit + 0.7 * gX * step(0.5, hash(uStreakSeed))); LC[6] = mix(side, vec3(0.75, 0.9, 1.0), 0.25) * (0.02 + 0.85 * gTo + W.z * hit + 0.7 * gX * step(hash(uStreakSeed), 0.5));
  for (int i = 0; i < 7; i++) LC[i] = LC[i] * party * calmed * (1.0 + 0.15 * open) * (1.0 - 0.45 * uQuiet) + (i < 3 ? KEY : side) * (0.32 * cr * cr * party);
  LC[0] += KEY * (0.14 * fz + 0.25 * uHold) * party;                                     // behind the frozen beads one lamp stays on
  LC[0] += AMBER * 0.26 * away * party; LC[1] += AMBER * 0.22 * away * party; LC[2] += AMBER * 0.22 * away * party; LC[3] += side * 0.16 * away * party; LC[4] += side * 0.16 * away * party;
  LC[7] = AMBER * max(S, 0.8 * away) * (0.85 + 1.0 * max(max(gSt, gTo), max(gB, max(gL, gR))) + 0.3 * uHold) * (1.0 - 0.45 * uQuiet);
}
float cone(int i, vec3 d) { return i == 7 ? smoothstep(0.76, 0.90, dot(d, LD[7])) : i > 2 ? smoothstep(sOut, sIn, dot(d, LD[i])) : smoothstep(cOut, cIn, dot(d, LD[i])); }
// Light that reaches the eye from water in the air at p, seen along rd: strongest against the lamp.
vec3 wet(vec3 p, vec3 rd) {
  vec3 s = vec3(0);
  for (int i = 0; i < NL; i++) { if (LC[i].r + LC[i].g + LC[i].b < 0.004) continue; vec3 d = p - LP[i]; float l = length(d); d /= l; float f = dot(rd, -d), sd = i > 2 ? 1.0 : 0.0; s += LC[i] * (cone(i, d) * (1.0 + 3.6 * sd) + 0.05 - 0.02 * sd) * (0.12 + 0.30 * sd + (0.95 - 0.35 * sd) * pow(max(0.5 + 0.5 * f, 0.0), 5.0)) / (i == 7 ? 0.50 + 0.10 * l * l : 0.55 + 0.012 * l * l); }
  s += uSlow * vec3(0.004, 0.022, 0.030);
  return s / (1.0 + 0.55 * max(s.r, max(s.g, s.b)));
}
// ---- end of the block ----
float cap(vec2 p, vec2 a, vec2 b, float ra, float rb) { vec2 q = p - a, d = b - a; float h = clamp(dot(q, d) / (dot(d, d) + 1e-7), 0.0, 1.0); return length(q - d * h) - mix(ra, rb, h); }
float smin(float a, float b, float k) { float h = max(k - abs(a - b), 0.0) / k; return min(a, b) - h * h * k * 0.25; }
// ---- people: cut-outs in metres, feet at 0. xyz: distance to body, distance to umbrella, place across the umbrella
const int NF = 11;
bool woman(int i) { return i == 4 || i == 6 || i == 8 || i == 9; }
float gU, gHem;   // height on the umbrella 0..1; the skirt: 0 none, 1 cloth, 2 the woven border
vec3 person(vec2 p, int i) {
  bool fem = woman(i); if (i < 9 && hash(float(i) + 4.0) < 0.5) p.x = -p.x; gHem = 0.0; gU = 0.0;
  vec2 hip = J(i, 0), ch = J(i, 1), hd = J(i, 2), s1 = J(i, 3), s2 = J(i, 4), e1 = J(i, 5), e2 = J(i, 6), a1 = J(i, 7), a2 = J(i, 8), h1 = J(i, 9), h2 = J(i, 10), k1 = J(i, 11), k2 = J(i, 12), f1 = J(i, 13), f2 = J(i, 14), hem = J(i, 15), um = J(i, 18); float sz = fem ? 0.86 : 1.0;
  float d = smin(cap(p, h1, h2, 0.098, 0.098), cap(p, hip + vec2(0, 0.10), ch - vec2(0, 0.05), fem ? 0.084 : 0.134, fem ? 0.098 : 0.142), 0.13);
  d = smin(d, cap(p, s1 - vec2(0, 0.012), s2 - vec2(0, 0.012), 0.056 * sz, 0.056 * sz), 0.13); d = smin(d, cap(p, ch + vec2(0, 0.05), hd, fem ? 0.043 : 0.060, fem ? 0.042 : 0.056), 0.07);
  vec2 q = p - hd - vec2(0, 0.022); d = smin(d, length(q * vec2(1.20, 0.94 + 0.35 * max(-q.y, 0.0))) - (fem ? 0.108 : 0.112), 0.025);
  float l1 = smin(cap(p, h1, k1, 0.092, 0.062), cap(p, k1, f1, 0.064, 0.038), 0.05), l2 = smin(cap(p, h2, k2, 0.092, 0.062), cap(p, k2, f2, 0.064, 0.038), 0.05);
  l1 = smin(l1, cap(p, f1 - vec2(0, 0.012), f1 + vec2(-0.085, -0.020), 0.034, 0.022), 0.03); l2 = smin(l2, cap(p, f2 - vec2(0, 0.012), f2 + vec2(0.085, -0.020), 0.034, 0.022), 0.03); float lg = min(l1, l2);
  if (fem) {   // long skirt: a bell with folds that lifts when she turns, long wet hair, a scarf in the free hand
    float y = sat((hip.y + 0.08 - p.y) / 0.88), w = 0.105 + hem.y * pow(y, 0.75) + 0.07 * smoothstep(0.0, 0.35, y), fo = sin((p.x - hem.x) * 24.0 + 3.0 * hem.x) * 0.020 * y, lo = 0.105 + fo + 0.55 * max(hem.y - 0.27, 0.0);
    float s = max(abs(p.x - mix(hip.x, hem.x, y)) - w - 0.6 * fo, max(lo - p.y, p.y - hip.y - 0.08)); if (s < 0.0) gHem = p.y < lo + 0.085 && p.y > lo + 0.02 ? 2.0 : 1.0; d = smin(d, max(lg, p.y - 0.22), 0.02); d = smin(d, s * 0.8, 0.06);
    vec2 h = J(i, 17); d = smin(d, cap(p, hd + vec2(-0.01, 0.03), mix(hd, h, 0.55) + vec2(-0.02, 0.0), 0.105, 0.062), 0.03); d = smin(d, cap(p, mix(hd, h, 0.55) + vec2(-0.02, 0.0), h, 0.062, 0.016), 0.03);
    vec2 c1 = 2.0 * J(i, 23) - 0.5 * (a1 + J(i, 24)), c2 = J(i, 24), m1 = mix(mix(a1, c1, 0.33), mix(c1, c2, 0.33), 0.33), m2 = mix(mix(a1, c1, 0.7), mix(c1, c2, 0.7), 0.7); float fl = 0.012 * sin(p.y * 21.0 + 5.0 * uTime + float(i)), sc = min(cap(p, a1, m1, 0.006, 0.020), min(cap(p, m1, m2 + vec2(fl, 0), 0.020, 0.032), cap(p, m2 + vec2(fl, 0), c2 + vec2(1.5 * fl, 0), 0.032, 0.012)));
    if (sc < 0.0 && d > 0.0) gHem = 3.0; d = min(d, sc);
  } else { d = smin(d, lg, 0.05); d = smin(d, length((p - hd - vec2(-0.012, 0.085)) * vec2(1.0, 1.35)) - 0.098, 0.02);   // hair
    if (i % 2 == 1 || i == 10) { float y = sat((hip.y + 0.10 - p.y) / 0.42), w = 0.120 + 0.075 * y; d = smin(d, max(abs(p.x - mix(hip.x, 1.6 * hem.x, y)) - w, max(hip.y - 0.32 + 0.012 * sin(p.x * 30.0) - p.y, p.y - hip.y - 0.10)) * 0.9, 0.05); } }   // some wear a long loose shirt
  vec2 n1 = normalize(a1 - e1 + 1e-4), n2 = normalize(a2 - e2 + 1e-4);
  float ar1 = smin(cap(p, s1, e1, 0.052 * sz, 0.041 * sz), cap(p, e1, a1, 0.042 * sz, 0.026 * sz), 0.035), ar2 = smin(cap(p, s2, e2, 0.052 * sz, 0.041 * sz), cap(p, e2, a2, 0.042 * sz, 0.026 * sz), 0.035); bool has = i == 0 || i == 5 || i == 6 || i == 9 && uSlow < 0.4 || i == 10;
  ar1 = smin(ar1, cap(p, a1 + n1 * 0.02, a1 + n1 * 0.085, 0.030 * sz, 0.015), 0.02); ar2 = smin(ar2, cap(p, a2 + n2 * 0.01, a2 + n2 * (um.x > 0.1 ? 0.03 : 0.085), 0.032 * sz, um.x > 0.1 ? 0.03 : 0.015), 0.02); d = smin(d, min(ar1, ar2), 0.035);
  float u = 9.0, ux = 0.0, op = um.x, there = has ? 1.0 : sat(op * 4.0);
  if (there > 0.05) {   // umbrella: hinged at the hand, or tumbling through the air around its middle
    vec2 fl = J(i, 19); float an = atan(J(i, 16).x), a = an + fl.x; vec2 U = vec2(sin(a), cos(a)), o = p - a2 - vec2(0, fl.y) - vec2(sin(an), cos(an)) * 0.38; q = vec2(dot(o, vec2(U.y, -U.x)), dot(o, U) + 0.36); d = min(d, cap(q, vec2(0, -0.12), vec2(0, 0.74 * there), 0.012, 0.010));
    float W = 0.70 * mix(0.09, 1.0, op) * there, by = mix(0.14, 0.42, op), H = (0.872 - by) * there; vec2 e = q - vec2(0, by), n = e / vec2(W, H); gU = sat(q.y / 0.87); ux = clamp(n.x, -1.0, 1.0); float sc = 0.055 * op * abs(sin((asin(ux) + um.y) * 4.0));
    float n0 = length(n); u = max(n0 * (n0 - 1.0) / max(length(n / vec2(W, H)), 0.01), -e.y + sc - 0.02); ux = asin(clamp(n.x / sqrt(max(1.0 - n.y * n.y, 0.02)), -1.0, 1.0)) * 0.6366; u = min(u, cap(q, vec2(0, 0.79), vec2(0, 0.86), 0.010, 0.005) + 1.0 - there); }
  return vec3(d, u, ux);
}
vec3 dye(int i) { return i == 9 || i == 10 ? vec3(1.0, 0.10, 0.09) : i == 0 ? vec3(1.0, 0.62, 0.10) : i == 1 ? vec3(0.95, 0.12, 0.42) : i == 2 ? vec3(0.20, 0.75, 0.30) : i == 3 ? vec3(1.0, 0.33, 0.06) : i == 4 ? vec3(0.25, 0.40, 1.0) : i == 5 ? vec3(0.15, 0.75, 0.80) : i == 6 ? vec3(0.98, 0.80, 0.22) : i == 7 ? vec3(0.62, 0.22, 0.95) : vec3(0.95, 0.25, 0.55); }
float aaW;   // metres per pixel at 1 m
// Lays the people over col. gz: only those farther away than this. a receives 1 / depth of the nearest one.
void people(vec3 ro, vec3 rd, float gz, vec3 haze, inout vec3 col, inout float a) {
  if (rd.z < 0.05) return; float clk = st(0);
  for (int n = 0; n < NF; n++) {   // far to near; her partner stands just behind her
    int i = n == 9 ? 10 : n == 10 ? 9 : n; vec2 w = J(i, 20); if (w.y < gz + 0.05 || w.y < ro.z + 0.3) continue; float size = i == 3 || i == 7 || i == 1 ? 1.02 : i == 10 ? 1.05 : woman(i) ? 0.96 : 1.0;
    float t = (w.y - ro.z) / rd.z; vec3 h = ro + rd * t; vec2 p = (h.xy - vec2(w.x, 0.0)) / size; if (abs(p.x) > 1.4 || p.y < -0.05 || p.y > max(2.25, J(i, 8).y + J(i, 19).y + 1.35)) continue;
    vec3 s = person(p, i); float cloth = gHem, hu = gU;
    float e = aaW * t * 0.8, body = smoothstep(e, -e, s.x), um = smoothstep(e, -e, s.y);
    vec3 cl = LC[3] + LC[5] * 0.6 + LC[1] * 0.4 + LC[7] * 0.5, cr = LC[4] + LC[6] * 0.6 + LC[2] * 0.4 + LC[7] * 0.2, back = LC[0] + 0.4 * (LC[1] + LC[2]) + LC[7], edge = mix(cl, cr, smoothstep(-0.3, 0.3, p.x)) * 0.8 + back * 0.8; edge /= 1.0 + 0.35 * lum(edge);
    // drops that burst on cloth, hair and shoulders: a thin bright fringe on everything that looks up
    float sd = min(s.x, s.y); if (sd > 0.0 && sd < 0.35) { float f = noise(vec2(p.x * 34.0 + float(i), p.y * 26.0 + clk * 2.2)) * noise(vec2(p.x * 80.0, p.y * 60.0 + clk * 5.0)); float sky = s.y < s.x ? 1.0 : smoothstep(0.9, 1.6, p.y) * 0.45; col += edge * sky * (exp(-sd * 38.0) * (0.30 + 1.3 * f) + 0.09 * exp(-sd * 9.0)) * (0.35 + 0.65 * uEnergy) * (1.0 - 0.55 * uSlow) * smoothstep(0.35, 0.2, sd); }
    vec2 nn = vec2(dFdx(s.x), dFdy(s.x)); nn /= length(nn) + 1e-6; float rim = smoothstep(0.016 + e, 0.0, -s.x) * (0.12 + 0.88 * sat(nn.y * 0.8 + 0.25)) * (0.5 + noise(p * 14.0 + float(i))), air = sat((w.y - 2.0) * 0.013);
    vec3 dark = haze * air + edge * 0.80 * rim * smoothstep(0.0, 0.7, p.y);
    if (cloth > 0.5) { float fold = 0.5 + 0.5 * sin(p.x * 62.0 / (0.55 + 0.9 * sat(1.0 - p.y)) + 9.0 * J(i, 15).x); dark += dye(i) * back * (cloth > 2.5 ? 0.30 : cloth > 1.5 ? 0.34 : 0.035 + 0.075 * fold * sat(1.0 - p.y)); }   // light through wet cloth, and the woven border
    if (um > 0.0) { float rb = s.z * 2.0 + J(i, 18).y * 1.2732, r = abs(fract(rb) - 0.5), rib = smoothstep(0.455, 0.49, r), alt = mod(floor(rb), 2.0); vec3 tint = dye(i); if (i < 9) tint = mix(tint, vec3(1.0, 0.86, 0.66), 0.75 * alt); else tint *= 1.0 - 0.35 * alt; float u = smoothstep(0.2, 0.87, hu);
      vec3 cu = (back * 0.55 + 0.35 * (cl + cr)) * tint * (0.28 + 0.75 * u) * (1.0 - 0.75 * rib) + tint * 0.006 + edge * 0.9 * smoothstep(0.018 + e, 0.0, -s.y) * smoothstep(0.45, 0.65, hu); col = mix(col, cu + haze * air, um); }
    col = mix(col, dark, body); float c = max(body, um); if (c > 0.5) a = max(a, 1.0 / t);
  }
}
// ---- far away: night, a low skyline with lit windows, the lamps and their halos. soft: how much a wet floor pulls the light into long vertical streaks
vec3 far(vec3 ro, vec3 rd, float soft) {
  float y = rd.y / max(rd.z, 0.2), x = rd.x / max(rd.z, 0.2); vec3 mean = (LC[0] + LC[1] + LC[2] + LC[3] + LC[4]) * 0.2;
  vec3 c = vec3(0.0012, 0.0030, 0.0058) * (1.0 + 2.0 * exp(-abs(y) * 5.0)) + uSlow * (0.6 + 1.5 * max(st(9), st(6))) * vec3(0.001, 0.012, 0.017) * exp(-abs(y - 0.05) * 4.0) + mean * (0.030 * exp(-abs(y) * 7.0) + 0.010);
  float b = floor(x * 13.0), hb = 0.035 + 0.13 * hash(b + 5.0) * hash(b + 9.0) + 0.05 * hash(floor(x * 4.0)), in_ = smoothstep(0.002 + soft * 0.03, 0.0, y - hb); c = mix(c, c * 0.22, in_);
  vec2 g = vec2(x * 95.0, y * 95.0), gi = floor(g), gf = fract(g) - 0.5; float on = step(0.90, hash(gi + 3.0)) * step(y, hb - 0.008) * step(0.004, y); c += on * smoothstep(0.42, 0.1, length(gf)) * mix(AMBER, vec3(0.3, 0.7, 0.75), step(0.75, hash(gi + 8.0))) * (0.05 + 0.10 * hash(gi)) * (1.0 - soft * 0.7);
  if (uDropAge < 0.7 && uGentle < 0.5 && uSlow < 0.4 && y > 0.0) {   // one bolt far away, only inside the light of the drop
    float sd = floor(uBeat / 8.0), x0 = (hash(sd + 1.0) < 0.5 ? -1.0 : 1.0) * (0.25 + 0.35 * hash(sd + 2.0)), w = x - x0 - 0.16 * (noise(vec2(y * 9.0, sd)) - 0.5) - 0.05 * (noise(vec2(y * 37.0, sd + 5.0)) - 0.5) - 0.3 * (y - 0.3) * (hash(sd + 3.0) - 0.5), w2 = w - (0.45 - y) * 0.45 - 0.05 * (noise(vec2(y * 31.0, sd + 9.0)) - 0.5);
    float bolt = 0.0012 / (abs(w) + 0.0012) * smoothstep(0.02, 0.06, y) + 0.5 * step(y, 0.45) * step(0.2, y) * 0.0008 / (abs(w2) + 0.0008); c += vec3(0.62, 0.74, 1.0) * (1.0 - in_) * exp(-uDropAge * 5.5) * (7.0 * bolt * bolt + 0.35 * bolt + 0.10 * exp(-abs(w) * 3.0)); }
  for (int i = 0; i < NL; i++) {
    vec3 L = LP[i] - ro; float l = length(L); L /= l; if (LC[i].r + LC[i].g + LC[i].b < 0.004 || dot(rd, L) < 0.2) continue;
    float at = i == 7 ? 0.35 : 0.25 + 0.75 * smoothstep(0.80, 0.995, dot(LD[i], -L)); vec2 v = vec2(rd.x - L.x * rd.z / L.z, rd.y - L.y); v = i == 7 ? (rd - L).xy : v;
    float s = (i == 0 ? 0.62 : i == 7 ? 0.10 : 0.34) / l, q = v.x * v.x * (1.0 + soft * 0.5) + v.y * v.y / (1.0 + soft * 60.0);
    c += LC[i] * at * (mix(16.0, 3.4, soft) * exp(-pow(q / (s * s), 1.5)) + (i == 7 ? 0.013 : 0.0065) / (q + 0.004) * mix(0.30, 0.22, soft));
    if (soft < 0.01) c += mix(LC[i], vec3(lum(LC[i])), 0.5) * at * 8.0 * exp(-q / (s * s * 0.35));
  }
  return c;
}
float sheets(vec3 p, float clk) { return 0.30 + 1.35 * noise(vec3(p.x * 0.55 + 0.05 * p.y + uTime * 0.12, p.y * 0.16 + clk * 0.055, p.z * 0.42)); }
vec3 air(vec3 ro, vec3 rd, float t1, int n, float j) {
  vec3 s = vec3(0); float clk = st(0), dt = t1 / float(n), mist = 0.6 + 0.8 * uEnergy + 1.5 * st(2);
  for (int i = 0; i < n; i++) { vec3 p = ro + rd * dt * (float(i) + j); s += wet(p, rd) * (sheets(p, clk) + mist * exp(-max(p.y, 0.0) * 2.4)); }
  return s * dt * 0.0105 / (1.0 + 2.2 * st(2) + 0.5 * uDrop);
}
// Rain too far away to be drawn drop by drop: three hanging sheets of it.
vec3 distant(vec3 ro, vec3 rd, float t1) {
  vec3 s = vec3(0); float clk = st(0), sp = sat(st(1) / 8.0);
  for (int k = 0; k < 3; k++) { float z = 10.0 + 5.0 * float(k), t = (z - ro.z) / rd.z; if (rd.z < 0.1 || t > t1) continue; vec3 p = ro + rd * t; float w = 9.0 - 1.5 * float(k), x = (p.x + p.y * 0.05) * w, c = floor(x), h = hash(c + 31.0 * float(k)), y = (p.y + clk * (0.9 + 0.2 * h)) / 0.9 + h * 7.0, r = floor(y), g = hash(vec2(c, r + 57.0 * float(k)));
    float ln = mix(0.05, 0.42, sp), sy = abs(fract(y) - 0.5) / ln, sx = (fract(x) - 0.3 - 0.4 * hash(g * 91.0)) / mix(0.13, 0.09, sp); s += wet(p, rd) * step(0.45 - 0.25 * uDrop, g) * exp(-sx * sx) * smoothstep(1.0, 0.2, sy) * g; }
  return s * mix(0.45, 0.20, sp) / (1.0 + 1.6 * st(2) + 0.5 * uDrop);
}
vec2 grad(vec2 p) { vec2 u = p / 6.0; float e = 1.5 / 512.0; vec2 a = fract(u); return vec2(texture(uSim, fract(a + vec2(e, 0))).r - texture(uSim, fract(a - vec2(e, 0))).r, texture(uSim, fract(a + vec2(0, e))).r - texture(uSim, fract(a - vec2(0, e))).r); }
vec3 ground(vec3 ro, vec3 rd, float t, float j) {
  vec3 p = ro + rd * t; float near = 1.0 / (1.0 + 0.10 * t * t * 0.3), pud = smoothstep(0.40, 0.56, fbm(p.xz * 0.42 + 3.0)); if (uView > 0.5 && uView < 1.5) pud = max(pud, 0.85); float S = max(uSlow, st(11)); pud = max(pud, 0.80 * S);
  vec2 g = grad(p.xz) * 0.20 + grad(rot(0.8) * p.xz * 0.63 + 1.7) * 0.12; g *= near;
  vec2 m = vec2(noise(p.xz * 17.0), noise(p.xz * 17.0 + 40.0)) - 0.5 + 0.6 * (vec2(noise(p.xz * 43.0), noise(p.xz * 43.0 + 9.0)) - 0.5); m *= mix(0.085, 0.010, pud) / (1.0 + 0.05 * t);
  vec3 n = normalize(vec3(-g.x - m.x, 1.0, -g.y - m.y)), r = reflect(rd, n); r.y = abs(r.y) + 0.002; float f = mix(0.10, 1.0, pow(1.0 - max(dot(-rd, n), 0.0), 3.5)), a = 0.0, soft = mix(0.95, 0.35, pud);
  vec3 c = far(p, r, soft), hz = air(p, r, 22.0, 4, j); c += hz; people(p, r, p.z, hz, c, a);
  vec3 dif = vec3(0); for (int i = 0; i < NL; i++) { vec3 d = p - LP[i]; float l = length(d); d /= l; dif += LC[i] * (cone(i, d) + 0.04) * max(-d.y, 0.0) / (i == 7 ? 0.60 + 0.04 * l * l : 1.0 + 0.004 * l * l) * (0.4 + pow(max(dot(r, -d), 0.0), 24.0)); }
  // the street lamp stands close by: its light lies on the water as one long broken streak that runs towards us
  if (S > 0.01 && p.z < LP[7].z) { float k = (LP[7].z - p.z) / max(r.z, 0.15), x = p.x + r.x * k - LP[7].x + 5.0 * (g.x + m.x) * (1.0 + k), y = p.y + r.y * k - LP[7].y; c += LC[7] * (3.2 * exp(-x * x * 9.0) + 0.40 * exp(-x * x * 0.9)) * exp(-y * y * 0.075) * smoothstep(0.0, 2.2, LP[7].z - p.z); }
  return c * f * mix(0.62, 0.95, pud) + dif * mix(0.05 + 0.10 * noise(p.xz * 60.0), 0.03, S) * mix(1.0, 0.35, pud);
}
// An umbrella seen from below: u on its cloth (1 = the rim), k pixels to cloth
void brolly(vec2 u, float k, vec3 L, vec3 col, vec3 cream, float show, inout vec3 c, inout float a) {
  float r = length(u); if (r > 1.25 || show < 0.01) return; float clk = st(0), an = atan(u.y, u.x) / 6.2832 * 8.0, rb = abs(fract(an) - 0.5), R = 0.93 - 0.07 * cos((fract(an) - 0.5) * 6.2832), alt = 0.75 * mod(floor(an + 8.0), 2.0), e = 2.0 / uRes.y * k, in_ = smoothstep(e * 2.0, -e, r - R) * show;
    float rib = smoothstep(0.012 / max(r, 0.05), 0.004 / max(r, 0.05), abs(rb - 0.5) * 0.785 * 1.0), fold = 0.75 + 0.25 * cos(rb * 6.2832); vec3 cu = L * mix(col, cream, alt) * (0.16 + 0.55 * exp(-2.2 * r * r)) * fold;
    vec2 g = u * 9.0; float dr = 0.0; for (int y = 0; y < 2; y++) { vec2 gg = rot(float(y) * 0.7) * g * (1.0 + 0.5 * float(y)) + float(y) * 5.0, id = floor(gg); float h = hash(id + 7.0), tt = clk * 0.16 + h * 13.0, n = floor(tt); vec2 o = gg - id - 0.25 - 0.5 * hash2(id + n); float ag = fract(tt), dd = length(o); dr += exp(-pow((dd - 0.42 * ag) * 14.0, 2.0)) * (1.0 - ag) * step(0.35, hash(id + n * 3.1)) + 0.9 * exp(-dd * dd * 160.0) * (1.0 - ag); }
    cu += L * (0.55 * col + 0.45) * dr * 0.45; cu = mix(cu, L * col * 0.02, rib * 0.9); cu = mix(cu, vec3(0.0), smoothstep(0.045, 0.035, r)); float sh = smoothstep(0.022, 0.014, abs(dot(u - 0.0, normalize(vec2(0.55, 1.0))))) * step(0.0, dot(u, vec2(-1.0, 0.55))); cu = mix(cu, L * 0.03, sh);
    c = mix(c, cu, in_); c += L * (0.5 + 0.5 * col) * 0.6 * exp(-abs(r - R) * 38.0) * (0.3 + 1.6 * noise(vec2(an * 9.0, clk * 1.5))) * show; if (in_ > 0.5) a = 1.0;
}
// ---- straight up: lamps in a ring over the rain, seen from under an umbrella. The drop tears the umbrella away.
vec3 above(vec3 ro, vec3 rd, float j, inout float a) {
  vec3 c = vec3(0.002, 0.005, 0.010); vec2 q = rd.xz / max(rd.y, 0.05); c += (LC[0] + LC[3] + LC[4]) * 0.012 * fbm(q * 1.4 + uTime * 0.02) ;
  for (int i = 0; i < NL; i++) { vec3 L = LP[i] - ro; float l = length(L); L /= l; float v = max(1.0 - dot(rd, L), 0.0) * 2.0, s = (i == 7 ? 0.10 : i == 0 ? 0.42 : 0.26) / l, at = 0.3 + 0.7 * smoothstep(0.7, 1.0, dot(LD[i], -L)); if (i == 7) L = L; c += mix(LC[i], vec3(lum(LC[i])), 0.35 * exp(-v / (s * s))) * at * (18.0 * exp(-v / (s * s)) + 0.0065 / (v + 0.004) * 0.35); }
  c += air(ro, rd, 13.0, 10, j) * 1.4;
  float gone = smoothstep(0.0, 1.1, uDropAge) * smoothstep(9.0, 7.0, uDropAge), k = 1.12 + 5.0 * gone + 0.35 * st(3); vec2 u = q * k / 0.82 - vec2(0.52, -0.14) * (1.0 + 0.5 * st(3)) - gone * vec2(3.2, 1.6); u = rot(0.12 * uTime * (1.0 - uSlow * 0.6) + 5.0 * gone) * u;
  vec3 L = LC[0] + 0.35 * (LC[1] + LC[2] + LC[3] + LC[4]) + LC[7] * 0.6; float ring = J(1, 18).x;
  if (ring > 0.02) for (int n = 0; n < 7; n++) {   // everybody's umbrellas: a slow wheel overhead that opens and shuts with them, and flies up with them
    float g = 0.19635 * uBeatPhase + 0.8976 * float(n), up = 1.0 + 0.75 * J(5, 19).y * (0.7 + 0.6 * hash(float(n) + 0.4)); vec2 w = (q * up - 1.12 * vec2(cos(g), sin(g))) / (0.44 * ring); brolly(rot(0.7854 * uBeatPhase + float(n)) * w, up / (0.44 * ring), L, dye(n), vec3(1.0, 0.86, 0.66), 1.0, c, a); }
  brolly(u, k, L, vec3(1.0, 0.07, 0.05), vec3(0.6, 0.03, 0.03), step(gone, 0.98), c, a);
  return c;
}
void main() {
  vec3 ro; mat3 M; float fo; camera(ro, M, fo); lamps(); aaW = 1.0 / uRes.y / fo;
  vec2 uv = vec2(flip() < 0.0 ? 1.0 - vUv.x : vUv.x, vUv.y), p = (uv - 0.5) * vec2(uRes.x / uRes.y, 1.0); vec3 rd = normalize(M * vec3(p, fo)); float j = fract(52.9829189 * fract(dot(gl_FragCoord.xy, vec2(0.06711056, 0.00583715))) + uSeed), a = 0.0; vec3 c;
  if (uView > 1.5 && uView < 2.5) { c = above(ro, rd, j, a); oCol = vec4(c, a); return; }
  float t1 = rd.y < -0.0005 ? min(-ro.y / rd.y, 60.0) : 60.0; bool floor_ = t1 < 59.0;
  c = floor_ ? ground(ro, rd, t1, j) : far(ro, rd, 0.0);
  if (floor_) c = mix(c, far(ro, normalize(vec3(rd.x, 0.0, rd.z)), 0.0), smoothstep(14.0, 58.0, t1));   // the far ground melts into the rain
  // the people in front of the big lamp cut its glow into dark shafts: look along the line to the lamp in the last picture
  vec3 q = (LP[0] - ro) * M; vec2 l2 = q.xy / q.z * fo * vec2(uRes.y / uRes.x, 1.0) + 0.5, v = l2 - uv; float sh = 0.0; for (int i = 0; i < 10; i++) sh += step(0.01, texture(uPrev, vUv + v * vec2(flip(), 1.0) * (float(i) + j) / 13.0).a); sh = 1.0 - 0.62 * sh / 10.0;
  vec3 hz = air(ro, rd, min(t1, 25.0), 12, j) * sh; c += hz; people(ro, rd, -9.0, hz, c, a);
  { float t = (LP[7].z - ro.z) / max(rd.z, 0.05); vec2 h = (ro + rd * t).xy - LP[7].xy; float d = min(cap(h, vec2(-1.0, -4.3), vec2(-1.0, 0.1), 0.055, 0.035), min(cap(h, vec2(-1.0, 0.1), vec2(-0.75, 0.32), 0.03, 0.03), cap(h, vec2(-0.75, 0.32), vec2(0.0, 0.20), 0.03, 0.03))); d = min(d, max(length((h - vec2(0, 0.03)) * vec2(1.0, 1.3)) - 0.24, 0.05 - h.y)); float m = smoothstep(0.01, -0.01, d); c = mix(c, (LC[7] + 0.4 * LC[0]) * 0.07 * smoothstep(0.03, 0.0, -d), m); if (m > 0.5) a = max(a, 1.0 / t); }
  c += distant(ro, rd, min(t1, a > 0.0 ? 1.0 / a : 99.0));
  oCol = vec4(c, a);
}
