// Red and green: height and speed of the water on the ground, a 6 m square that repeats. Blue: the memory of the rain, one number per texel of the bottom row
// (0 metres fallen, 1 fall speed, 2 crash of the drop, 3 how frozen, 4 camera travel, 5 to 10 the lamp groups with a short afterglow, so lit rain fades instead of blinking off, 11 how long the drums are away).
in vec2 vUv; out vec4 oCol;
float st(int i) { return texelFetch(uSim, ivec2(i, 0), 0).b; }
float H(ivec2 p) { float h = texelFetch(uSim, p & 511, 0).r; return abs(h) < 50.0 ? h : 0.0; }
// ---- the dancers: 11 people (9 the woman in front, 10 her partner in slow songs), 26 numbers each. They dance one routine: a pose for every beat, reached with a swing and held for a moment,
// so a step lands. Every joint follows with its own small delay: hands, hair, hems and scarves trail behind the body.
// 0 hip 1 chest 2 head 3 4 shoulders 5 6 elbows 7 8 hands 9 10 hip joints 11 12 knees 13 14 feet 15 hem (x, width) 16 umbrella (lean, -) 17 hair
// 18 umbrella (how open, spin) 19 umbrella thrown (tumble, height) 20 place on the ground (x, z) 21 its speed 22 where the feet stand (left, right) 23 24 scarf
const int NJ = 26;
vec2 J(int i, int k) { return texelFetch(uSim, ivec2(16 + NJ * i + k, 0), 0).ba; }
float mirr(int i) { return i < 9 && hash(float(i) + 4.0) < 0.5 ? -1.0 : 1.0; }
bool woman(int i) { return i == 4 || i == 6 || i == 8 || i == 9; }
bool owner(int i) { return i == 0 || i == 5 || i == 6 || i == 9 || i == 10; }
float gone() { return smoothstep(0.35, 0.45, uSlow); }
float swing() { float t = mod(uBeatPhase, 32.0); return smoothstep(15.0, 18.0, t) * (1.0 - smoothstep(23.0, 26.0, t)); }   // slow song: she turns out from under his umbrella into the rain and comes back
vec2 place(int i) {   // where a dancer wants to stand: a new figure every eight bars. Lower numbers always stand farther back
  float k = floor(uBeat / 32.0), n = float(i), r = floor(0.5 * (8.0 - n)), sd = i % 2 == 0 ? -1.0 : 1.0; int f = int(mod(k, 6.0)); vec2 p;
  if (i == 10) return vec2(mix(19.0, J(9, 20).x + mix(0.36, 1.02, swing()) * (1.0 - 0.0), gone()), 6.03);
  if (f == 0) { p = i == 0 ? vec2(-2.8, 15.5) : i == 1 ? vec2(7.9, 14.8) : i == 2 ? vec2(3.0, 14.0) : i == 3 ? vec2(-7.4, 13.0) : i == 4 ? vec2(-0.7, 12.2) : i == 5 ? vec2(5.5, 11.0) : i == 6 ? vec2(-4.9, 9.8) : i == 7 ? vec2(3.4, 9.0) : vec2(-3.4, 8.3); }   // all over the square
  else if (f == 1) p = i == 0 ? vec2(0.0, 13.6) : vec2(sd * (1.7 + 1.45 * r), 7.6 + 1.35 * r + (i % 2 == 0 ? 0.0 : 0.12));                       // a wedge behind her
  else if (f == 2) p = i > 4 ? vec2((n - 6.5) * 2.9, 8.6 - 0.1 * n + 0.6) : vec2((n - 2.0) * 2.9, 12.6 - 0.1 * n);                               // two lines
  else if (f == 3) { float a = 3.14159 * (r + 0.5) / 4.0; p = i == 0 ? vec2(0.3, 14.4) : vec2(sd * (1.2 + 4.4 * sin(a)), 10.8 - 3.0 * cos(a)); }     // a ring
  else if (f == 4) p = vec2(sd * (3.0 + 1.35 * mod(n * 0.5 + 0.5, 2.6)), 14.0 - 0.68 * n);                                                      // two crowds, the middle is hers
  else p = vec2((hash(k) < 0.5 ? -1.0 : 1.0) * (-6.6 + 1.45 * n), 14.2 - 0.78 * n);                                                             // one long diagonal
  if (i == 9) p = vec2(f == 0 || f == 5 ? 1.1 : f == 4 ? 0.7 : -0.3, 6.0); else p.x = mix(p.x, sd * 19.0, gone());
  if (i == 9) p.x = mix(p.x, 0.9 - 0.62 * swing(), gone());
  return p;
}
float thrown() { float q = uBpm > 1.0 ? uBpm / 60.0 : 2.1, a = (uDropAge * q - 2.0) / 4.0, b = (mod(uBeat, 64.0) + uPhase - 60.0) / 4.0; if (uSlow > 0.4 || uGentle > 0.6 || uDrums < 0.5 || st(3) > 0.2) return -1.0; return a > -0.3 && a < 1.2 ? a : uDropAge > 6.0 ? b : -1.0; }   // umbrellas in the air: after a drop, and into every 16th bar
// The routine: arms (upper and lower angle of the left, then of the right one: 0 hanging, 1.57 straight out, 3.14 straight up), w which leg carries the weight, cr how deep, kn how high the free knee
void pose(float n, int i, float drop, out vec4 A, out float w, out float cr, out float kn) {
  float bl = floor(n / 16.0), s = mod(n, 2.0) < 0.5 ? 1.0 : -1.0, c; int mv = int(mod(bl * 5.0 + floor(bl / 6.0), 6.0)); bool wav = hash(bl + 0.3) < 0.3;
  if (drop > 0.5) mv = 2; else if (wav) { n -= 2.0 * float(i % 4); s = mod(n, 2.0) < 0.5 ? 1.0 : -1.0; }                                    // some figures run through the group one after the other
  c = mod(n, 8.0); w = s; cr = 0.0; kn = 0.25; vec4 L;
  if (mv == 0) L = vec4(2.35, 2.80, 0.92, -0.85);                                                                                             // one hand high, one on the hip
  else if (mv == 1) { L = s > 0.0 ? vec4(1.20, 1.70, 1.20, 1.70) : vec4(2.72, 3.90, 2.72, 3.90); cr = s > 0.0 ? 0.9 : 0.0; A = L; }          // open, clap overhead
  else if (mv == 2) { L = vec4(2.05, 3.15, 2.50, 3.35); kn = 1.0; }                                                                           // both arms up, knees high
  else if (mv == 3) { float q = mod(c, 4.0); L = q < 0.5 ? vec4(0.40, 0.15, 0.40, 0.15) : q < 1.5 ? vec4(1.15, 1.75, 1.15, 1.75) : q < 2.5 ? vec4(2.60, 2.95, 2.60, 2.95) : vec4(1.85, 1.45, 1.85, 1.45); cr = q < 0.5 ? 1.7 : 0.0; A = L; }   // scoop up the water and throw it at the sky
  else if (mv == 4) { L = vec4(2.50, 2.50, 0.62, 0.62); w *= 1.15; }                                                                          // one long diagonal line
  else { L = mod(c, 4.0) > 2.5 ? vec4(2.40, 2.95, 0.95, -0.85) : vec4(0.95, -0.85, 0.95, -0.85); w *= 1.35; kn = 0.1; if (c > 6.5) L = L.zwxy; A = L; }   // hands on the hips, then up
  if (mv == 0 || mv == 2 || mv == 4) A = s > 0.0 ? L : L.zwxy;
  if (hash(bl + 0.7) < 0.55 && mirr(i) < 0.0) { A = A.zwxy; w = -w; }                                                                         // all to the same side, or neighbours as mirror pictures
}
vec2 joint(int i, int k, out float lag) {
  float id = float(i), S = uSlow, fz = st(3), sz = i == 3 || i == 7 || i == 1 ? 1.02 : woman(i) ? 0.96 : 1.0, m = mirr(i), q = uBpm > 1.0 ? uBpm / 60.0 : 2.0; bool fem = woman(i);
  float dance = clamp(uDrums, 0.0, 1.0) * (1.0 - smoothstep(0.3, 0.6, S)) * (1.0 - 0.9 * fz), amp = (0.62 + 0.45 * uEnergy) * dance, hop = uDrop > 0.25 && uGentle < 0.6 ? 1.0 : 0.0, b = uBeatPhase + 0.075 * min(q, 2.4) + 0.05 * (hash(id + 1.3) - 0.5);
  float n = floor(b), f = b - n, e = smoothstep(0.28, 1.0, f); e = mix(e, e * e, 0.4); vec4 A0, A1, A; float w0, w1, c0, c1, k0, k1; pose(n, i, hop, A0, w0, c0, k0); pose(n + 1.0, i, hop, A1, w1, c1, k1); A = mix(A0, A1, e);
  float sway = sin(PI * (S > 0.4 ? 0.5 * uBeatPhase : 0.28 * uTime + 0.3 * id)), w = mix(0.42 * sway, mix(w0, w1, e) * (0.75 + 0.35 * amp), dance), slowA = 0.5 + 0.5 * sin(uTime * 0.55 + id * 1.9);
  // a full turn at the end of eight counts
  float eight = floor(b / 8.0), can = fem || hash(eight + 3.0) < 0.35 ? step(0.5, dance) * step(hash(eight + 0.17), 0.62) * (1.0 - hop) : 0.0, u = clamp((mod(b, 8.0) - 5.0) / 2.3, 0.0, 1.0);
  if (i == 9 && S > 0.4) { can = 1.0; u = clamp((mod(uBeatPhase, 32.0) - 17.5) / 4.5, 0.0, 1.0); }
  float th = 6.28319 * u * u * (3.0 - 2.0 * u) * can, whirl = 4.0 * u * (1.0 - u) * can, c = cos(th), cx = mix(0.45, 1.0, abs(c));
  float land = pow(0.5 + 0.5 * cos(2.0 * PI * (f - 0.10)), 2.0), jump = hop * dance * uDrop * (owner(i) ? 0.12 : 0.26) * 4.0 * f * (1.0 - f), deep = 0.052 * amp * land + 0.055 * mix(c0, c1, e) * dance + 0.10 * fz * (1.0 - S);
  vec2 up = vec2(0, jump), hip = vec2(0.092 * w, 0.93 - deep), ch = hip + vec2(-0.070 * w, 0.385 - 0.15 * deep);
  vec2 h1 = hip + vec2(-0.078 * cx, -0.034 * w), h2 = hip + vec2(0.078 * cx, 0.034 * w), X = J(i, 20), F = J(i, 22);
  // the feet stand where they were set down, the body moves over them; only the free foot travels
  bool party = dance > 0.4; float g = party ? b : uTime * 1.9 + id * 0.37, gf = fract(g), sw = sin(PI * sat((gf - 0.35) / 0.65)); bool walk = abs(J(i, 21).x) > 0.10 || abs(0.5 * (F.x + F.y) - X.x) > 0.06 || abs(F.y - F.x) > 0.50, right = party ? w1 > 0.0 : mod(floor(g), 2.0) < 0.5; if (!party && !walk) sw = 0.0;
  float hi = 0.05 + (party ? 0.17 * mix(k0, k1, e) * amp : 0.02), s1_ = right ? 0.0 : sw, s2_ = right ? sw : 0.0; vec2 f1 = vec2(m * (F.x - X.x) / sz, 0.045 + hi * s1_), f2 = vec2(m * (F.y - X.x) / sz, 0.045 + hi * s2_);
  if (k == 22) { lag = 0.0; float st_ = 0.14 + 0.05 * dance + 0.05 * hop, go = 1.0 - exp(-min(uDt, 0.04) / 0.045), ahead = X.x + J(i, 21).x * (party ? 0.34 : 0.24), t1 = ahead - m * sz * st_ * cx, t2 = ahead + m * sz * st_ * cx; bool loose = whirl > 0.15 || jump > 0.03;
    if (s1_ > 0.02 || loose || abs(F.x - t1) > 0.50) F.x += (t1 - F.x) * go; if (s2_ > 0.02 || loose || abs(F.y - t2) > 0.50) F.y += (t2 - F.y) * go; return F; }
  float wd = fem ? 0.130 : 0.165; vec2 s1 = ch + vec2(-wd * c, 0.038 + 0.050 * w), s2 = ch + vec2(wd * c, 0.038 - 0.050 * w), hd = ch + vec2(-0.036 * w, (fem ? 0.270 : 0.262) - 0.35 * deep);
  // without drums they stand in the rain: palms slowly open, faces up
  vec4 calm = i % 3 == 0 ? vec4(0.35 + 0.75 * slowA, 0.30 + 1.35 * slowA, 0.30 + 0.70 * slowA, 0.25 + 1.40 * slowA) : i % 3 == 1 ? vec4(0.22, 0.10, 0.35 + 1.75 * slowA, 0.20 + 2.3 * slowA) : vec4(0.24 + 0.2 * slowA, 0.16 + 0.5 * slowA, 0.92, -0.85);
  if (whirl > 0.0 && dance > 0.5) A = mix(A, fem ? vec4(1.55, 1.75, 1.55, 1.75) : vec4(2.5, 3.0, 2.5, 3.0), sat(whirl * 1.6));
  A = mix(calm, A, dance); A = mix(A, vec4(0.50, 0.25, 0.50, 0.25), 0.85 * fz * (1.0 - S));                                                       // before the drop: low, waiting
  float open_ = J(i, 18).x, fly = thrown(), al = fem ? 0.255 : 0.275, hold = owner(i) ? 1.0 : sat(open_ * 3.0);
  vec2 car = vec2(0.60, 3.30); if (dance > 0.5 && hash(floor(b / 16.0) + 0.9) < 0.6) car = mix(car, vec2(2.15, 3.10), mix(step(w0, 0.0), step(w1, 0.0), e)); car = mix(car, vec2(0.45, 2.75), fz); if (fly > -0.12) car = mix(car, vec2(2.65, 3.10), smoothstep(-0.12, 0.0, fly) * smoothstep(1.2, 1.0, fly));   // the umbrella hand: at the shoulder, pumping high, throwing, catching
  if (i != 9 || S < 0.4) A.zw = mix(A.zw, car, hold);
  if (S > 0.4 && i == 9) { float o = swing(); A = mix(vec4(0.30, 0.55 + 0.1 * sway, 0.95, 2.35), vec4(1.75 + 0.25 * sway, 2.15 + 0.3 * sway, 1.50, 1.62), o); hd.x += 0.045 * (1.0 - o); }   // close to him, or out in the rain on his hand
  if (i == 10) { float o = swing(); A = mix(vec4(0.62, -0.25, 0.28, 3.45), vec4(1.38, 1.50, 0.45, 3.30), o); hd.x -= 0.035 * (1.0 - o); }
  vec2 e1 = s1 + al * vec2(-c * sin(A.x), -cos(A.x)), e2 = s2 + al * vec2(c * sin(A.z), -cos(A.z)), a1 = e1 + al * 0.88 * vec2(-c * sin(A.y), -cos(A.y)), a2 = e2 + al * 0.88 * vec2(c * sin(A.w), -cos(A.w));
  lag = 0.032; if (k == 5 || k == 6) lag = 0.045; if (k == 7 || k == 8) lag = 0.070; if (S > 0.4) lag *= 3.0;
  if (k == 0) return hip + up; if (k == 1) return ch + up; if (k == 2) return hd + up; if (k == 3) return s1 + up; if (k == 4) return s2 + up; if (k == 5) return e1 + up; if (k == 6) return e2 + up; if (k == 7) return a1 + up; if (k == 8) return a2 + up; if (k == 9) return h1 + up; if (k == 10) return h2 + up;
  if (k == 11 || k == 12) { vec2 h = k == 11 ? h1 : h2, ft = k == 11 ? f1 : f2, v = ft - h; float out_ = k == 11 ? -1.0 : 1.0, bend = sqrt(max(0.196 - 0.25 * dot(v, v), 0.0)); return 0.5 * (h + ft) + vec2(out_ * bend * 0.62 * cx, 0.10 * bend) + up; }   // two bones of 44 cm, the knee goes out and forward
  if (k == 13 || k == 14) { lag = 0.010; return (k == 13 ? f1 : f2) + up; }
  if (k == 15) { lag = 0.15; return vec2(0.4 * hip.x - 0.10 * m * J(i, 21).x, 0.20 + 0.05 * abs(w) + 0.20 * whirl + 0.25 * jump); }
  if (k == 16) { lag = 0.10; return vec2(1.05 * (hd.x - a2.x) + 0.08 * w - (i == 10 ? 0.16 * (1.0 - swing()) : 0.0) + 0.10 * m * J(i, 21).x, 0.0); }
  if (k == 17) { lag = 0.17; return hd + up + vec2(-0.05 - 0.06 * w - 0.22 * whirl - 0.06 * m * J(i, 21).x, -0.33 + 0.09 * whirl + 0.5 * jump); }
  if (k == 23) { lag = 0.13; return J(i, 7) + vec2(-0.03 - 0.10 * w - 0.22 * whirl, -0.20 + 0.16 * whirl); }
  if (k == 24) { lag = 0.24; return J(i, 23) + vec2(-0.02 - 0.13 * w - 0.24 * whirl, -0.21 + 0.14 * whirl); }
  float dt = min(uDt, 0.04);
  if (k == 18) { lag = 0.0; vec2 o = J(i, 18); bool all_ = mod(floor(uBeat / 32.0), 3.0) > 1.5 || uDrop > 0.1; float to = (owner(i) || (all_ && uDrums > 0.5)) && !(fz > 0.45 && S < 0.4) ? 1.0 : 0.0; if (S > 0.4 && i != 10) to *= i == 9 && abs(J(10, 20).x - X.x) > 1.3 ? 1.0 : i == 9 ? 0.0 : 1.0;   // for eight bars everybody opens one; all are folded before the drop and spring open on it
    o.x += (to - o.x) * (1.0 - exp(-dt / (to > o.x ? 0.055 : 0.28))); o.y = mod(o.y + dt * (0.35 + 7.0 * sat(whirl) + (fly > 0.0 && fly < 1.0 ? 5.0 : 0.0) + 3.0 * uDrop * dance), 6.2831853); return o; }
  if (k == 19) { lag = 0.0; float a = owner(i) && i != 10 && fly > 0.0 && fly < 1.0 ? fly : 0.0; return vec2(6.2831853 * smoothstep(0.05, 0.95, a) * (hash(id) < 0.5 ? -1.0 : 1.0) * step(0.001, a), (1.7 + 0.8 * hash(id + 2.0)) * 4.0 * a * (1.0 - a)); }
  vec2 V = J(i, 21), to = place(i) - X; float top = mix(1.35, 2.2, gone()) * (1.0 - 0.8 * fz);
  if (k == 21) { lag = 0.0; vec2 go = to * 1.3; float l = length(go); go *= min(1.0, top / max(l, 0.01)); return V + (go - V) * (1.0 - exp(-dt / 0.22)); }
  if (k == 20) { lag = 0.0; return X + V * dt; }
  lag = 0.0; return vec2(0.0);
}
void main() {
  ivec2 q = ivec2(gl_FragCoord.xy); vec4 o = texelFetch(uSim, q, 0); float dt = min(uDt, 0.04);
  if (!(abs(o.r) < 50.0 && abs(o.g) < 50.0)) o.rg = vec2(0.0); if (!(abs(o.b) < 1e5 && abs(o.a) < 1e5)) o.ba = vec2(0.0);   // nothing may stay broken
  float spd = st(1), t = clamp(spd / 6.0, 0.0, 1.0) * mix(1.0, 0.6, uSlow);
  // water: a wave equation whose time stops together with the rain
  float lap = H(q + ivec2(1, 0)) + H(q - ivec2(1, 0)) + H(q + ivec2(0, 1)) + H(q - ivec2(0, 1)) - 4.0 * o.r, k = min(t * dt * 60.0, 1.3);   // the wave step is unstable above 1.44, so slow frames only slow the ripples
  o.g = (o.g + 0.24 * lap * k) * (1.0 - 0.022 * k); o.r = (o.r + o.g * k) * (1.0 - 0.004 * k);
  float cs = 512.0 / 12.0; vec2 c = floor(vec2(q) / cs), h = hash2(c + fract(uSeed) * 517.0 + 3.0); vec2 d = vec2(q) - (c + 0.15 + 0.7 * h) * cs;
  float rate = (mix(2.2, 0.35, uSlow) + 4.0 * st(2) + 1.5 * uEnergy) * dt * t;
  if (hash(c + fract(uSeed) * 911.0) < rate) o.r -= mix(0.5, 1.0, h.x) * exp(-dot(d, d) / 5.0);
  if (uKickAge < dt * 0.9 && uKick > 0.1) { vec2 e = abs(vec2(q) - 512.0 * hash2(vec2(uBeat, 7.0))); e = min(e, 512.0 - e); float r = length(e); o.r -= 1.6 * uKick * exp(-r * r / 60.0); }
  if (q.y == 0 && q.x >= 16 && q.x < 16 + 11 * NJ) { int i = (q.x - 16) / NJ, k = (q.x - 16) % NJ; float lag; vec2 to = joint(i, k, lag); bool new_ = J(i, 20).y < 1.0;   // the first frame: everybody in place
    o.ba = new_ ? (k == 20 ? place(i) : k == 22 ? place(i).xx + vec2(-0.15, 0.15) : k == 21 || k == 19 ? vec2(0.0) : to) : lag > 0.0 ? o.ba + (to - o.ba) * (1.0 - exp(-dt / lag)) : to; }
  if (q.y == 0 && q.x < 13) {
    float s = o.b, frz = smoothstep(0.25, 0.72, uBuild); if (st(3) > 0.55) frz = smoothstep(0.12, 0.22, uBuild);   // once the rain hangs it hangs until the drop
    if (q.x == 0) s = mod(s + spd * dt, 4096.0);
    if (q.x == 1) { float to = mix(8.5, 3.4, uSlow) * (0.72 + 0.5 * uKick * (1.0 - uHold)) * (1.0 - 0.72 * uHold) * mix(1.0, 0.55, uCalm * (1.0 - uSlow)) * (1.0 - 0.35 * uQuiet); to = mix(to, 0.12, frz) + 9.0 * st(2); s += (to - s) * (1.0 - exp(-dt / (uDropAge < 1.5 ? 0.03 : to < s ? 0.30 : 0.7))); }
    if (q.x == 2) s = uDropAge < 0.1 ? 1.0 - 0.6 * uGentle : s * exp(-dt / 0.9);
    if (q.x == 3) s += (frz - s) * (1.0 - exp(-dt / (uDropAge < 1.5 ? 0.02 : 0.25)));
    if (q.x == 4) s = mod(s + dt * (0.22 + 0.75 * st(3) + 0.25 * uDrop) * mix(1.0, 0.5, uSlow), 6283.185);
    if (q.x == 11) { float to = (1.0 - uDrums) * (1.0 - frz) * (1.0 - uDrop); s += (to - s) * (1.0 - exp(-dt / (to > s ? 1.0 : 0.35))); }   // the drums are away: the street lamp comes on
    if (q.x == 12) s = uFlash > 0.4 ? 0.0 : uFlash > 0.1 ? 1.0 : s * exp(-dt / 0.15);   // a small hit between two beats: the lamps answer it softly, or a bar reads as four flashes a second
    if (q.x > 4 && q.x < 11) { float g = q.x == 5 ? uStage : q.x == 6 ? uTop : q.x == 7 ? uLeft : q.x == 8 ? uRight : q.x == 9 ? uBack : uStreak; g *= 1.0 - 0.45 * st(12); s = uSlow > 0.5 ? s + (g - s) * (1.0 - exp(-dt / (g > s ? 0.10 : 0.55))) : max(g, s * exp(-dt / (uDropAge > 0.4 && st(3) < 0.5 ? 0.13 : 0.30))); }
    o.b = s;
  }
  oCol = o;
}
