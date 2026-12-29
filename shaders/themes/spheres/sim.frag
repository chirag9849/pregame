// The winches. Texels 0..55 x 0..29: one glass sphere each: r = height above the floor, g = speed, b = light in it, a = 0 first colour .. 1 second colour.
// Row 36 holds what all share: 0 (spacing of the wires, clock in beats, form, age of the form) 1 (eye, lens) 2 (looking, horizon) 3 (to the right, aperture)
// 4 (light of the whole thing, its mean height) 5 (the part struck by the last beat: middle, strength, beams) 6 (its radius, -, -, focus) 7, 8 the two colours 9 (height of the inner camera, how far it stands back, which drop form, age of the drop) 10 (how near the build has come, calm) 11 (beats counted, age of the last, slope of the net ahead, stands under the middle)
in vec2 vUv; out vec4 oCol;
const ivec2 N = ivec2(56, 30); const float HC = 13.0;
vec4 G(int i) { return texelFetch(uSim, ivec2(i, 36), 0); }
const int RING = 13, PLANE = 0, WAVE = 1, TILT = 2, DOME = 3, HELIX = 4, HEART = 5, BIRD = 6, MOUNT = 7, BALL = 8, SLOWW = 9, DROP0 = 10;
float beatLen() { return uBpm > 40.0 ? clamp(60.0 / uBpm, 0.3, 1.0) : 0.5; }
int form0() {
  if (uQuiet > 0.5) return PLANE;
  if (uDropAge < 32.0 * beatLen() && (uDrums > 0.5 || uDropAge < 3.0) && uBuild < 0.5) return DROP0 + int(G(9).z);
  if (uBuild > 0.14) return BALL;
  if (uSlow > 0.5) return SLOWW;
  float n = floor(uBeat / 16.0);
  if (uDrums < 0.5) return int[3](WAVE, TILT, DOME)[int(mod(n, 3.0))];
  float k = floor(n / 7.0); return int[7](HELIX, BIRD, WAVE, HEART, MOUNT, DOME, TILT)[int(mod(n * (1.0 + mod(k, 5.0)) + k * 2.0, 7.0))];
}
// a helix reads only from the front: from below it (and the heart) becomes a ring, from the side and from inside a wave
int form() { int f = form0(); bool below = uView > 0.5 && uView < 1.5; return below && (f == HELIX || f == HEART) ? RING : f == HELIX && uView > 0.5 ? WAVE : f; }
float pitch(int f) { return f == HEART ? 0.36 : f == HELIX || f == RING ? 0.5 : f == BALL ? mix(0.40, 0.25, smoothstep(0.2, 0.75, uBuild)) : f >= DROP0 && f < RING ? 0.56 : 0.5; }
// where the sphere in column c should hang, how much it belongs to the form, how bright it is inside it, its own colour
vec4 aim(int f, ivec2 c, vec2 w, float T) {
  vec2 n = (vec2(c) + 0.5) / vec2(N) * 2.0 - 1.0; float h = hash(vec2(c) + 3.0), r = length(w), th = atan(w.y, w.x); int k3 = (c.x + c.y) % 3; bool odd = ((c.x + c.y) & 1) == 1;
  vec4 up = vec4(11.75 + 0.35 * sin(w.x * 0.5 + w.y * 0.8 + T * 0.1), 0.0, 1.0, 0.0);      // not needed: it waits under the ceiling
  if (f == PLANE) return vec4(4.6 + 0.16 * sin(uTime * 0.7 + r * 0.12), 1.0, 0.8, 0.0);
  if (f == WAVE) { float s = sin(0.40 * w.x - 0.62 * T + 0.16 * w.y); return vec4(5.2 + 2.2 * s + 0.7 * sin(0.33 * w.y + 0.17 * w.x + 0.4 * T), 1.0, 0.35 + 0.9 * smoothstep(-0.6, 1.0, s), 0.0); }
  if (f == SLOWW) { float s = sin(0.24 * w.x - 0.42 * T + 0.10 * w.y); return vec4(5.6 + 2.9 * s, 1.0, 0.40 + 1.0 * smoothstep(-0.7, 1.0, s), 0.15 * n.y + 0.15); }
  if (f == TILT) { float a = T * 0.16, s = dot(w, vec2(cos(a), sin(a) * 1.4)); return vec4(5.7 + 0.34 * s, 1.0, 0.35 + 0.9 * smoothstep(-9.0, 9.0, s), 0.0); }
  if (f == DOME) { float R = 7.5 + 0.35 * sin(T * 0.39); if (r > R) return up; return vec4(1.0 + 8.6 * sqrt(1.0 - r * r / (R * R)), 1.0, 0.45 + 0.55 * smoothstep(0.2, 1.0, 0.5 + 0.5 * cos(3.0 * th - T * 0.3)) , 0.0); }
  if (f == HELIX) {
    float R = 4.1, p = 0.42 * w.x - 0.06 * T, co = cos(p), si = sin(p), z = w.y / R; bool rung = c.x % 5 == 0;
    if (rung && abs(z) < abs(co)) return vec4(6.1 + z / co * R * si, 1.0, 0.6, 0.5);
    bool first = abs(z - co) < abs(z + co); float d = R * min(abs(z - co), abs(z + co)); if (d > 1.35) return up;
    return vec4(6.1 + (first ? 1.0 : -1.0) * R * si + 0.4 * (h - 0.5), 1.0, 1.25 - 0.5 * d, first ? 0.0 : 1.0);
  }
  if (f == RING) { float e = r - 5.4, a = T * 0.12; if (abs(e) > 1.75) return up; return vec4(5.9 + 0.55 * dot(w, vec2(cos(a), sin(a))) + (odd ? 1.0 : -1.0) * sqrt(1.75 * 1.75 - e * e) * 0.8, 1.0, 0.7 + 0.5 * cos(th - T * 0.4), smoothstep(-0.2, 0.2, sin(2.0 * th + T * 0.2))); }
  if (f == BALL) {                               // half of them are its skin, half fill it
    float R = mix(4.0, 3.4, smoothstep(0.25, 0.9, uBuild)); if (r >= R) return up; float y = sqrt(R * R - r * r); bool in2 = (c.y & 1) == 0; float t = in2 ? fract(float(c.x) * 0.618 + float(c.y) * 0.387) * 2.0 - 1.0 : (c.x & 1) == 1 ? 1.0 : -1.0;
    return vec4(6.0 + y * t, 1.0, 1.0, 0.0);
  }
  if (f == HEART) {                              // the same outline in every row, so it reads from the front; at its steep sides the rows share out the height
    float a = 0.30 * sin(T * 0.08), s = 2.12 * (1.0 + 0.09 * uKick * exp(-uKickAge * 5.0) + 0.015 * sin(T * PI)); vec2 q = rot(a) * w; float x = abs(q.x) / s; if (x >= 1.98 || abs(q.y) > 3.3) return up;
    float hi = sqrt(max(1.0 - (x - 1.0) * (x - 1.0), 0.0)), lo = acos(clamp(1.0 - x, -1.0, 1.0)) - PI, t = k3 == 0 ? 1.0 : 0.0, u = fract(float(c.y) * 0.618 + float(c.x) * 0.35); bool in2 = k3 == 2 && (c.y & 1) == 0; if (x > 1.72 || in2) t = u; else if (k3 == 2) t = 1.0;
    return vec4(7.5 + s * mix(lo, hi, t), 1.0, in2 && x < 1.72 ? 0.22 : 1.3, 0.0);
  }
  if (f == BIRD) {
    float s = abs(w.x) / 13.2, z = w.y, fl = sin(T * PI * 0.5 - 1.5 * s); float mid = -1.2 + 5.0 * s * s, ch = 2.9 * pow(max(1.0 - s, 0.0), 0.55) * (0.75 + 0.5 * s);
    bool wing = abs(z - mid) < ch, body = abs(w.x) < 1.3 * (1.0 - pow(abs(z) / 7.2, 2.0)), tail = z > 3.0 && abs(w.x) < 0.45 * (z - 2.0); if (!(wing || body || tail)) return up;
    return vec4(6.0 + (0.5 + 3.3 * fl) * pow(s, 1.25) * 1.45 + 0.35 * fl * -1.0 + (body ? 0.35 : 0.0), 1.0, wing ? 0.5 + 0.8 * smoothstep(0.35, 1.0, abs(z - mid) / max(ch, 0.1)) + 0.5 * s : 1.0, wing && z > mid + 0.35 * ch ? 0.8 : 0.0);
  }
  if (f == MOUNT) { float b = 0.03 + 0.72 * pow(abs(n.x), 1.15), v = spec(b, abs(n.y) * 1.1 + 0.02); v = pow(sat(v), 0.95) * (1.0 - 0.45 * n.y * n.y) * (1.0 - 0.3 * abs(n.x)); v = min(0.8 * v + (0.20 + 0.22 * uBass) * exp(-7.0 * n.x * n.x - 4.0 * n.y * n.y), 1.0); return vec4(1.1 + 9.6 * v, 1.0, 0.25 + 1.3 * v, smoothstep(0.45, 0.9, v) * 0.9); }
  int k = f - DROP0; float s;
  if (k == 0) { float R = 9.6; if (r > R) return vec4(6.2 + 0.5 * sin(3.0 * th - T * 0.8 + r), 1.0, 0.8, 1.0); s = 0.5 + 0.5 * cos(3.0 * th - 0.62 * T + 0.42 * r); return vec4(6.2 + (odd ? 1.0 : -1.0) * 5.3 * sqrt(1.0 - r * r / (R * R)) * (0.30 + 0.70 * s), 1.0, 0.4 + 0.9 * s, odd ? 0.0 : 0.9); }
  if (k == 1) { s = sin(2.0 * th - 0.55 * T + 0.28 * r); return vec4(6.2 + 5.0 * pow(min(r / 10.0, 1.0), 0.75) * s, 1.0, 0.45 + 0.8 * abs(s), smoothstep(-0.3, 0.3, s)); }
  s = sin(3.0 * th - 0.8 * T + 0.7 * r); return vec4(1.0 + 9.2 * pow(min(r / 13.0, 1.0), 0.65) + 1.1 * s, 1.0, 0.45 + 0.7 * smoothstep(-0.5, 1.0, s), smoothstep(4.0, 11.0, r));
}
// The beat: a large part of the net lights up at once and drops a hand's width, eases back, and hangs still until the next one. It goes side, middle, side, middle, as seen by the camera.
float beatAge() { return uBpm > 40.0 ? uBeatAge : uKickAge; }
bool struck() { return beatAge() < G(11).y && uQuiet < 0.5; }
float count() { return mod(G(11).x + (struck() ? 1.0 : 0.0), 1024.0); }
vec2 place(int f, float P) {
  float n = count(), h = hash(n * 0.37 + 4.0), side = mod(n, 2.0) > 0.5 ? 0.0 : hash(floor(n * 0.5) * 0.61 + 9.0) < 0.5 ? -1.0 : 1.0; vec2 R = normalize(G(3).xz + vec2(1e-4, 0.0)), D = vec2(-R.y, R.x), c = vec2(0.0);
  bool in2 = uView > 1.5 && uView < 2.5, small = f == BALL || f == HEART; float a = uView < 0.5 ? 6.5 + 2.5 * h : uView < 1.5 ? 5.0 : in2 ? 3.4 : 6.5; if (small) a = 2.4; else if (f == RING || f == DOME) a = min(a, 5.0);
  if (in2 && G(9).y < 0.5) c = G(1).xz + normalize(G(2).xz + vec2(1e-4, 0.0)) * 5.5;
  vec2 o = c + R * (side == 0.0 ? 2.0 * (h - 0.5) : side * a) + D * (small ? 0.0 : 3.0 * (hash(n * 0.73 + 1.0) - 0.5)); vec2 e = 0.42 * P * vec2(N); return clamp(o, -e, e);
}
float reach(int f) { return f == BALL || f == HEART ? 2.6 : uView > 1.5 && uView < 2.5 ? 4.2 : 5.5; }
float zone(vec2 w, vec2 o, float R) { float d = length(w - o) / R; d *= d; return exp(-d * d); }
float force(int f) { return mix(0.45, 1.0, uDrums) * mix(1.0, 0.32, uSlow) * (1.0 - uQuiet) * (1.0 - uHold) * (f == BALL ? 0.7 : 1.0) * (f >= DROP0 && f < RING ? smoothstep(0.95, 1.4, uDropAge) : 1.0); }
float sink(float age) { return -0.40 * min((age + 0.0167) / 0.033, 1.0) * (1.0 - smoothstep(0.08, 0.34, age)); }
vec3 pal(float k, int j) {
  int i = int(mod(k * 2.0 + floor(k / 5.0), 5.0));
  vec3 a[5] = vec3[5](vec3(0.20, 0.55, 1.0), vec3(1.0, 0.50, 0.14), vec3(0.14, 0.95, 0.75), vec3(0.42, 0.24, 1.0), vec3(1.0, 0.07, 0.16)), b[5] = vec3[5](vec3(1.0, 0.06, 0.12), vec3(0.10, 0.45, 1.0), vec3(1.0, 0.16, 0.62), vec3(1.0, 0.50, 0.12), vec3(1.0, 0.72, 0.30));
  return j == 0 ? a[i] : b[i];
}
void main() {
  ivec2 q = ivec2(gl_FragCoord.xy); vec4 o = texelFetch(uSim, q, 0), g0 = G(0); float dt = min(uDt, 0.04); bool first = g0.x < 0.01; int f = form(); float P = first ? 0.5 : g0.x, T = g0.y; oCol = vec4(0.0);
  if (q.x < N.x && q.y < N.y) {
    vec2 w = (vec2(q) + 0.5 - 0.5 * vec2(N)) * P, n = w / (0.5 * P * vec2(N)); vec4 a = aim(f, q, w, T); if (first) { oCol = vec4(a.x, 0.0, 0.05, 0.0); return; }
    vec4 k = G(5), s = G(6); float age = beatAge(), str = force(f), Z = zone(w, place(f, P), reach(f));
    float y = o.r - k.z * zone(w, k.xy, s.x) * sink(G(11).y), v = o.g, h = hash(vec2(q)), r = length(w), da = uDropAge; bool drop = f >= DROP0 && f < RING;
    // motors: heavy, so they need time to start and to stop; the drop cuts them loose, catches them a hand above the floor and shoots them up from the middle outwards
    float om = f == MOUNT ? 13.0 : f == HEART ? 9.0 : f == BALL ? 7.0 : f == SLOWW || f == PLANE ? 1.6 : f == HELIX ? 5.0 : uDrums > 0.5 ? 3.6 : 2.2, ze = 1.0, vm = f == MOUNT || f == HEART ? 16.0 : f == BALL ? 14.0 : 6.5; if (g0.w > 3.0 && f != MOUNT && f != HEART) om *= 1.6;
    if (f != int(g0.z) && uViewAge < 0.06 && !drop && f != BALL && int(g0.z) != BALL) { oCol = vec4(a.x, 0.0, o.b, a.w); return; }      // a new form on a cut: it already hangs there
    float up0 = 0.22 + 0.012 * r;
    if (drop && da < up0) { v -= 420.0 * dt; y += v * dt; float fl = 0.22 + 0.10 * h; if (y < fl) { y = fl; v = 0.0; } }
    else {
      if (drop && da < 4.0) { om = mix(11.0, 4.0, smoothstep(1.0, 4.0, da)); ze = 0.52; vm = 60.0; }
      float stop = 1.0 - 0.96 * uHold * (1.0 - uSlow * 0.5);
      v += (om * om * (a.x - y) * stop - 2.0 * ze * om * v) * dt; v = clamp(v, -vm, vm); y += v * dt;
    }
    if (y < 0.2) { y = 0.2; v = max(v, 0.0); }
    float hi = smoothstep(4.0, 9.0, y), L = 0.62 * uStage + 0.85 * uTop * hi + 0.85 * uLeft * smoothstep(0.25, -0.6, n.x) + 0.85 * uRight * smoothstep(-0.25, 0.6, n.x) + 0.75 * uBack * smoothstep(-0.3, 0.7, n.y) + 1.5 * uStreak * step(0.86, hash(vec2(floor(float(q.x) / 2.0), uStreakSeed * 31.0)));
    float idle = (0.42 + 0.30 * G(10).y) * mix(1.0, 0.40, uQuiet), mem = mix(0.05, a.z, a.y);
    if (drop) L = mix(1.3, L, smoothstep(0.7, 1.5, da));      // the burst itself is the flash: no strobe on top of it
    float K = str * zone(w, place(f, P), reach(f) * (1.0 + 0.8 * min(age, 0.4))) * exp(-7.0 * max(age - 0.03, 0.0)), rest = mix(1.0, mix(0.68, 1.0, exp(-5.0 * age)), str);      // the struck part, and the rest, which sinks a little until the next beat
    L = (idle + L * mix(0.38, 0.9, max(G(10).y * (1.0 - uDrums), exp(-da * 1.2)))) * rest + 7.0 * K + 2.0 * uHold * (0.5 + 0.5 * uFlash);
    if (f == BALL) L += uBuild * (1.9 + 3.0 * pow(hash(vec2(q) + floor(uTime * 24.0) * 7.0), 6.0));      // it trembles with light: single spheres, never all of them
    if (drop) L *= (1.0 + 0.8 * uDrop * exp(-da * 0.25)) * (1.0 - 0.95 * step(da, 0.25) * smoothstep(10.3, 11.0, y));   // those still under the ceiling stay dark, so one sees the ball burst
    L *= mem; o.b = max(L, o.b * exp(-dt / mix(0.13, 0.5, max(uSlow, uCalm * 0.6)))) ;
    float cg = max(a.w, str * Z * exp(-4.0 * uSnareAge));      // with a snare on it the struck part answers in the second colour
    o.a = cg > o.a ? mix(o.a, cg, 1.0 - exp(-dt / 0.03)) : mix(o.a, cg, 1.0 - exp(-dt / 0.35));
    oCol = vec4(max(y + str * Z * sink(age), 0.2), v, o.b, o.a); return;
  }
  if (q.y != 36) return; vec4 e = G(1), k9 = G(9); float sd = hash(uViewSeed), sg = sd < 0.5 ? -1.0 : 1.0, hh = hash(uViewSeed + 5.0), tm = uTime;
  vec3 E, D; float F, hz, ap = 0.0, fo = 20.0, y9 = k9.x, zo = G(10).x; vec4 kc = G(11); float mid = 1.0 - 0.85 * kc.w;
  if (uView < 0.5) { E = vec3(3.5 * sin(tm * 0.05), 1.75, -27.0 + 1.5 * sin(tm * 0.031)); D = -E; D.y = 0.0; F = mix(1.36, 2.85, zo); hz = mix(-0.13, -0.40, zo); }
  else if (uView < 1.5) { E = vec3(1.1 * sin(tm * 0.06) * mid, 0.3, 0.9 * cos(tm * 0.05) * mid); D = normalize(vec3(0.10 * sin(tm * 0.043) * mid, 1.0, 0.10 * cos(tm * 0.037) * mid)); F = 0.62 + 0.24 * zo; hz = 0.0; }
  else if (uView < 2.5) { float x = sg * (-9.5 + 4.0 * hh + min(uViewAge * mix(0.75, 0.35, uSlow), 9.0)); E = vec3(mix(x, -sg * (mix(8.6, 6.4, zo) + 0.4 * sin(tm * 0.13)), k9.y), y9, 0.0); D = vec3(sg, 0.05 + 0.04 * sin(tm * 0.11) + kc.z * (1.0 - k9.y), 0.34 * sin(tm * 0.07 + 6.0 * sd) * (1.0 - 0.8 * k9.y)); F = 0.80; hz = 0.0; ap = 0.075; fo = 4.5; }
  else { E = vec3(sg * (20.0 + sin(tm * 0.04)), 0.55, -13.5); D = vec3(-E.x + sg * 1.5, 0.0, 13.5); F = mix(1.22, 2.70, zo); hz = mix(-0.33, -0.58, zo); }
  D = normalize(D);
  if (q.x == 0) { float to = pitch(f), pp = first || f != int(g0.z) && uViewAge < 0.06 && f != BALL && f != DROP0 && int(g0.z) != BALL && (f < DROP0 || f == RING) ? to : P + (to - P) * (1.0 - exp(-dt / (f >= DROP0 && f < RING && uDropAge < 2.0 ? 0.16 : f == BALL ? 0.6 : 1.1))); float rate = mix(1.0, f == BIRD ? 0.6 : 0.4, uDrums * (1.0 - uBuild) * (1.0 - uSlow)) * (uBpm > 40.0 ? uBpm / 60.0 : 1.3) * (1.0 - uHold) * mix(1.0, 0.55, max(uSlow, uCalm)) * mix(1.0, 0.0, uQuiet) * (1.0 + 0.8 * uBuild); oCol = vec4(pp, mod(T + dt * rate, 20000.0), float(f), float(f) == g0.z ? g0.w + dt : 0.0); }
  if (q.x == 1) oCol = vec4(E, F);
  if (q.x == 2) oCol = vec4(D, hz);
  if (q.x == 3) { vec3 R = normalize(cross(vec3(0.0, 1.0, 0.0), D)); if (uView > 0.5 && uView < 1.5) { float a = tm * 0.035 * sg + 6.0 * sd; R = normalize(cross(vec3(cos(a), 0.0, sin(a)), D)); } oCol = vec4(R, ap); }
  if (q.x == 4) { vec3 c = vec3(0.0); float m = 0.0, n = 0.0; for (int i = 0; i < 14; i++) for (int j = 0; j < 6; j++) { vec4 s = texelFetch(uSim, ivec2(i * 4 + 1 + j % 3, j * 5 + 2), 0); c += s.b * mix(G(7).rgb, G(8).rgb, s.a); m += s.b * s.r; n += s.b; } oCol = vec4(c / 84.0, n > 0.01 ? m / n : 5.0); }
  if (q.x == 10) { float zt = f == BALL ? smoothstep(0.1, 0.8, uBuild) : 0.0, c = max(max(uSlow, uCalm * 0.7), 1.0 - uDrums); oCol = vec4(uDropAge < 0.1 && uViewAge < 0.1 ? 0.0 : mix(o.x, zt, 1.0 - exp(-dt / 0.5)), mix(o.y, c, 1.0 - exp(-dt / 0.8)), 0.0, 0.0); }
  if (q.x == 11) {      // and where the net goes further ahead, so the inner camera looks along it; the camera below stands under the middle of a round form
    float s = 1e-3, m = 0.0, to = f == BALL || f == RING || f == DOME ? 1.0 : 0.0; bool cut = uViewAge < 0.05 || first; for (int i = 6; i < 16; i++) { int c = int(E.x / P + 28.0) + int(sg) * i; if (c < 0 || c > 55) continue; float y = texelFetch(uSim, ivec2(c, 11 + (i * 3) % 8), 0).r, w = smoothstep(11.0, 10.0, y); m += w * (y - y9); s += w; }
    m = clamp(0.8 * m / (s * 11.0 * P), -0.45, 0.45); oCol = vec4(count(), beatAge(), cut ? m : mix(kc.z, m, 1.0 - exp(-dt / 0.9)), cut ? to : mix(kc.w, to, 1.0 - exp(-dt / 0.8)));
  }
  if (q.x == 5) { oCol = vec4(place(f, P), force(f), o.w); float b = f >= DROP0 && f < RING && uDropAge > 0.26 ? 0.30 + 0.9 * uFlash : 0.0; oCol.w = max(b, o.w * exp(-dt / 0.16)); }
  if (q.x == 6) { oCol = vec4(reach(f)); oCol.w = fo; }
  if (q.x == 7 || q.x == 8) { float n = floor(uBeat / 64.0); vec3 c = pal(n, q.x - 7); if (f == HEART && q.x == 7) c = vec3(1.0, 0.07, 0.14); c = mix(c, q.x == 7 ? vec3(1.0, 0.50, 0.17) : vec3(1.0, 0.26, 0.07), uSlow); oCol = vec4(first ? c : mix(o.rgb, c, 1.0 - exp(-dt / (uDropAge < 1.0 ? 0.05 : 0.7))), 1.0); }
  if (q.x == 9) {     // the inner camera keeps to the height of the spheres around it, and stays outside a small form, looking at it
    float s = 0.0, m = 0.0, to = f == BALL || f == HEART || f == DOME ? 1.0 : 0.0; bool cut = uViewAge < 0.05 || first; for (int i = -3; i <= 4; i++) { float y = texelFetch(uSim, ivec2(clamp(int(E.x / P + 28.0) + int(sg) * i, 0, 55), 14 + (i & 1)), 0).r, w = smoothstep(11.0, 10.0, y) + 1e-3; m += w * y; s += w; }
    m = f == BALL || s < 0.5 ? 5.9 : clamp(m / s - 0.15, 0.5, 9.0); oCol = vec4(cut ? m : mix(y9, m, 1.0 - exp(-dt / 0.9)), cut ? to : mix(k9.y, to, 1.0 - exp(-dt / (f == BALL ? 0.5 : 1.5))), uDropAge < k9.w - 0.5 && uDropAge < 1.0 ? mod(o.z + 1.0, 3.0) : o.z, uDropAge);
  }
}
