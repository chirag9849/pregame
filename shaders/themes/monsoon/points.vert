out vec2 vQ; out vec3 vC; flat out vec3 vK;   // vK: half length over half width, bead 0..1, 1 / depth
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
vec3 cro; mat3 cM; float cfo;
vec3 proj(vec3 p) { vec3 q = (p - cro) * cM; return vec3(q.xy / max(q.z, 0.01) * cfo * 2.0 * vec2(uRes.y / uRes.x, 1.0), q.z); }
void main() {
  int id = gl_VertexID / 6, cv = gl_VertexID % 6; vec2 q = vec2(cv == 1 || cv == 2 || cv == 4 ? 1.0 : -1.0, cv == 2 || cv == 4 || cv == 5 ? 1.0 : -1.0); if (cv == 3) q = vec2(-1.0, -1.0); if (cv == 5) q = vec2(-1.0, 1.0);
  gl_Position = vec4(9.0, 9.0, 9.0, 1.0); vQ = q; vC = vec3(0); vK = vec3(1, 0, 0);
  camera(cro, cM, cfo); float n = float(id), clk = st(0), sp = st(1), cr = st(2), fz = st(3); vec3 h = hash3(n + 0.5), k = hash3(n * 1.37 + 9000.0), P, V; float R, gain, amount = 1.0; bool upv = uView > 1.5 && uView < 2.5;
  float wind = 0.05 + (uView > 2.5 ? 0.13 : 0.03 * sin(uTime * 0.13));
  if (id < 30000) {   // rain
    amount = mix(mix(0.42, 1.0, sat(uEnergy * 1.2 + uDrop + fz)), 0.38, uSlow) * 0.85; if (k.x > amount) return;
    vec3 B = upv ? vec3(9.0, 12.0, 6.5) : uView > 2.5 ? vec3(9.0, 6.5, 12.0) : vec3(26.0, 10.0, 21.0); float z = pow(h.z, 1.45);
    P.y = mod(h.y * B.y - clk * mix(0.86, 1.14, k.y), B.y); P.x = (h.x - 0.5) * B.x * (upv ? 1.0 : 0.18 + 0.82 * z) + cro.x - wind * (P.y - 2.0); P.z = upv ? cro.z + (h.z - 0.5) * B.z : cro.z + 0.35 + B.z * z; if (upv) P.y += cro.y;
    P += 0.012 * fz * uSub * sin(vec3(37.0, 41.0, 31.0) * h * 60.0 + uTime * 40.0);
    amount = 1.0 + fz * (3.5 * pow(0.5 + 0.5 * sin(6.2832 * k.x + st(4) * (3.0 + 5.0 * h.x) + 9.0 * h.y), 14.0) - 0.45); V = vec3(wind, -1.0, 0.0) * sp * mix(0.86, 1.14, k.y) * mix(0.030, 0.045, uHold); R = mix(0.0030, 0.0085, fz) * mix(0.7, 1.35, k.z); gain = (uView > 2.5 ? 0.55 + 0.25 * fz : 1.0) * mix(1.3, 5.0, fz) / (1.0 + 1.6 * cr + 0.5 * uDrop) * (0.25 + 1.9 * k.z * k.z * k.z) * amount;
  } else if (id < 40000) {   // splashes: six drops thrown up where one lands
    if (upv) return; float g = floor(n / 6.0), sd = hash(g + 0.7), per = clk * 0.30 + sd * 17.0, c = floor(per), ag = fract(per) * mix(0.30, 0.42, uSlow) / 0.6; if (sd > mix(0.35 + 0.65 * uEnergy, 0.22, uSlow) + cr) return; vec3 e = hash3(g * 3.1 + c * 17.0);
    float z = pow(e.y, 1.7) * 15.0; P = vec3(cro.x + (e.x - 0.5) * (2.0 + 2.2 * z), 0.0, cro.z + (uView > 0.5 && uView < 1.5 ? 2.0 : 1.0) + z); float an = 6.2832 * (h.x + sd), up = mix(0.9, 1.7, h.y) * (1.0 + 1.3 * cr) * mix(1.0, 0.8, uSlow); vec3 v = vec3(0.45 * cos(an), up, 0.45 * sin(an)) * (1.0 + 0.5 * k.x);
    P += v * ag - vec3(0, 4.9 * ag * ag, 0); if (P.y < 0.0) return; V = (v - vec3(0, 9.8 * ag, 0)) * 0.010 * sat(sp / 4.0); R = 0.0042 * mix(0.6, 1.4, k.y); gain = 2.6 / (1.0 + 0.8 * cr);
  } else if (uDropAge > 2.2 && !upv) {   // every kick: the feet that land throw up the water they land in
    float t = uKickAge * mix(0.7, 1.0, k.x), w = floor((n - 40000.0) / 1500.0); if (t > 0.7 || uDrums < 0.5 || uSlow > 0.5 || w > 5.5) return; vec2 g = hash2(vec2(uBeat * 1.7 + w * 5.0, 3.0)); if (g.x < 0.35 || h.z > 0.25 + 0.75 * g.y) return;
    int i = 8 - int(w); float big = (0.20 + 0.30 * g.y + 0.25 * uDrop) * (0.5 + 0.5 * uEnergy), an = 6.2832 * h.x, fing = pow(0.5 + 0.5 * cos(an * floor(5.0 + 7.0 * g.x) + 3.0 * sin(an * 2.0 + 9.0 * g.y)), 2.0), up = mix(0.8, 3.6 + 3.2 * fing, h.y * h.y) * big, o_ = mix(0.6, 3.0, k.y) * big; vec3 v = vec3(cos(an) * o_, up, sin(an) * o_); vec2 f = J(i, 22), X = J(i, 20);
    P = vec3(g.y < 0.6 ? f.x : f.y, 0.0, X.y - 0.05) + vec3(cos(an), 0.0, sin(an)) * 0.22 * sqrt(k.x) + v * t - vec3(0, 4.9 * t * t, 0); if (P.y < 0.0) return; V = (v - vec3(0, 9.8 * t, 0)) * 0.020; R = 0.0055 * mix(0.4, 1.5, k.z * k.z); gain = 2.6 * smoothstep(0.7, 0.3, t) * smoothstep(0.0, 0.07, t);
  } else {   // the crash: water thrown up all around the dancers
    float t = uDropAge * mix(0.75, 1.0, k.x); if (t > 2.2 || uGentle > 0.7 || uSlow > 0.5) return; vec3 C = upv ? vec3(0.0, 0.0, 8.0) : uView > 2.5 ? vec3(HERO.x, 0.0, 10.0) : uView > 0.5 ? vec3(0.6, 0.0, 8.0) : vec3(0.3, 0.0, 9.5);
    float an = 6.2832 * h.x, fing = pow(0.5 + 0.5 * cos(an * 17.0 + 2.0 * sin(an * 5.0)), 2.0), up = mix(1.0, 6.4 + 4.6 * fing, pow(h.y, 0.8)), out_ = mix(1.0, 4.6, k.y); vec3 v = vec3(cos(an) * out_, up, sin(an) * out_);
    P = C + vec3(cos(an) * 1.6, 0.0, sin(an)) * (0.5 + 2.4 * sqrt(h.z)) + v * t - vec3(0, 4.9 * t * t, 0); if (P.y < 0.0) return; V = (v - vec3(0, 9.8 * t, 0)) * 0.024; R = 0.0075 * mix(0.4, 1.5, k.z * k.z); gain = (uView > 2.5 ? 1.2 : uView > 0.5 ? 1.3 : 2.6) * smoothstep(2.2, 0.8, t) * smoothstep(0.0, 0.10, t);
  }
  vec3 a = proj(P + 0.5 * V), b = proj(P - 0.5 * V); if (min(a.z, b.z) < 0.18) return; lamps();
  float z = 0.5 * (a.z + b.z), px = 1.0 / uRes.y, foc = uView > 2.5 ? 4.0 : 6.5, blur = 0.0045 * abs(1.0 / z - 1.0 / foc) * cfo * 2.0, r = R / z * cfo * 2.0, w = max(r, 1.5 * px) + blur; vec2 asp = vec2(uRes.x / uRes.y, 1.0), d = (a.xy - b.xy) * asp; float l = length(d); d = l > 1e-5 ? d / l : vec2(0, 1);
  float hl = 0.5 * l + w * 1.8, hw = w * 1.8; vec2 s = 0.5 * (a.xy + b.xy) * asp + d * q.y * hl + vec2(d.y, -d.x) * q.x * hw; gl_Position = vec4(s / asp * vec2(flip(), 1.0), 0.0, 1.0);
  float near = min(r / w * 1.2, 1.0); vC = wet(P, normalize(P - cro)) * gain * near * (w * 1.2 / (w + blur)) * smoothstep(0.18, uView > 2.5 && id < 30000 ? mix(3.4, 0.8, fz) : 0.8, z); vK = vec3(hl / hw, fz * step(n, 29999.0), 1.0 / z);
}
