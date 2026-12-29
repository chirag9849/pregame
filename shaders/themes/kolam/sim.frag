// The brain of the look. It invents a kolam (one closed line round a grid of dots, found by trying 512 mirror patterns and keeping the best that is a single
// loop), draws it stroke by stroke, lifts it on the drop, and holds the camera. Rows: 0 state, 1 trials, 2 steps, 3 curve keys, 4 light of every stroke,
// 8..22 which stroke passes a dot, 40..167 soft glow on the floor.
out vec4 oCol;
// ---- shared by sim, scene and points: the state table (row 0 of uSim) and the thread as a smooth curve ----
vec4 T(int x, int y) { return texelFetch(uSim, ivec2(x, y), 0); }
// thread at order o (0..N, one unit = a quarter turn round a dot): place on the dot grid, direction, over (+1) or under (-1)
void thread(float o, int N, out vec2 p, out vec2 d, out float over) {
  o = mod(o, float(N)); int i = int(o); float t = o - float(i); i = i % N; vec4 a = T(i, 3), b = T((i + 1) % N, 3); float l = length(a.xy - b.xy) * 1.15;
  vec2 u = vec2(cos(a.z), sin(a.z)) * l, v = vec2(cos(b.z), sin(b.z)) * l; float t2 = t * t, t3 = t2 * t;
  p = (2.0 * t3 - 3.0 * t2 + 1.0) * a.xy + (t3 - 2.0 * t2 + t) * u + (3.0 * t2 - 2.0 * t3) * b.xy + (t3 - t2) * v;
  d = (6.0 * t2 - 6.0 * t) * (a.xy - b.xy) + (3.0 * t2 - 4.0 * t + 1.0) * u + (3.0 * t2 - 2.0 * t) * v; over = mix(a.w, b.w, t * t * (3.0 - 2.0 * t));
}
const float WR = 3.2, PITCH = 6.7;   // radius of the drawing and distance to the next one, in metres
// the wall of kolams: square ones stand in rows, diamonds on a grid turned by an eighth, so that both close up
const float P2 = 4.95;
bool dia() { int s = int(T(0, 0).y); return s == 2 || s == 4; }
vec2 centre(vec2 id) { return dia() ? rot(-PI * 0.25) * (id * P2) : id * PITCH; }
vec2 cell(vec2 h, out float edge) { vec2 q = dia() ? rot(PI * 0.25) * h / P2 : h / PITCH, id = floor(q + 0.5); q = abs(q - id); edge = 0.5 - max(q.x, q.y); return id; }
ivec2 shp(int s) { return s == 0 ? ivec2(2, 9) : s == 1 ? ivec2(3, 4) : s == 2 ? ivec2(4, 4) : s == 3 ? ivec2(3, 5) : s == 4 ? ivec2(5, 5) : ivec2(4, 6); }
int cnt(int s) { return s == 0 ? 100 : s == 1 ? 148 : s == 2 ? 164 : s == 3 ? 180 : s == 4 ? 244 : 276; }
float ext(int s) { return s == 0 ? 2.75 : s == 1 ? 3.5 : s == 2 ? 4.5 : s == 3 ? 3.7 : s == 4 ? 5.45 : 4.75; }
bool inside(ivec2 d, ivec2 s) { d = abs(d); return max(d.x, d.y) <= s.x && d.x + d.y <= s.y; }
// what stands on the crossing k (twice its place): 0 the lines cross, 1 a mirror between the two dots, 2 a mirror along them. The left half mirrors the right and the lower half the upper.
int wall(ivec2 k, float seed) {
  k = abs(k); vec2 q = vec2(max(k.x, k.y), min(k.x, k.y)); if (hash(vec2(k) + vec2(seed * 1.37, 311.0)) < 0.3) q = vec2(k) + 57.0;
  float r = hash(q + vec2(seed, 17.0 + seed * 0.31)); int t = r < 0.66 ? 0 : r < 0.90 ? 1 : 2; return t == 1 && min(k.x, k.y) == 0 ? 0 : t;   // no wall across an axis: then the line can be one
}
int go(inout ivec2 d, inout ivec2 m, inout ivec2 h, ivec2 s, float seed) {
  ivec2 e = m.x != 0 ? ivec2(0, h.y) : ivec2(h.x, 0), n = d + e; int t = inside(n, s) ? wall(d + n, seed) : 1;
  if (t == 0) { d = n; m = -e; } else if (t == 1) { m = e; h = e.x != 0 ? ivec2(-h.x, h.y) : ivec2(h.x, -h.y); } else { d = n; m = -e; h = e.x != 0 ? ivec2(h.x, -h.y) : ivec2(-h.x, h.y); }
  return t;
}
void main() {
  ivec2 P = ivec2(gl_FragCoord.xy); vec4 old = texelFetch(uSim, P, 0); oCol = old;
  vec4 a = T(0, 0), b = T(1, 0), c = T(2, 0), e = T(3, 0), g = T(7, 0), k9 = T(9, 0), s10 = T(10, 0);   // k9: petals open, turn, its speed, its goal   s10: since the last kick and snare, snares, kicks   a: seed, shape, N, cook   b: s, goal, q, mode   c: last beat, lift, lift speed, form   e: last drop age, power, time in mode, turn   g: awake, count, seen, form before / mix
  int sh = int(a.y), N = max(int(a.z), 4), cook = int(a.w); ivec2 S = shp(sh); float Q = float(N) / 4.0;
  if (P.y == 1) {   // trials
    if (cook != 1) return; ivec2 d = ivec2(S.x, 0), m = ivec2(1, 0), h = ivec2(-1, 1), d0 = d, m0 = m, h0 = h; float seed = a.x + float(P.x); int n = 0, x = 0; int tn[280], key[280];
    for (int i = 0; i < 280; i++) {
      ivec2 h1 = h, k = 2 * d + (m.x != 0 ? ivec2(0, h.y) : ivec2(h.x, 0)); int t = go(d, m, h, S, seed); if (t == 0) x++; tn[i] = sign(h1.x * h.y - h1.y * h.x); key[i] = t == 0 ? (k.x + 40) * 100 + k.y + 40 : -1;
      n++; if (d == d0 && m == m0 && h == h0) break;
    }
    // no pattern with a crossing whose arms all bend the same way round: half drawn it would look like a religious sign
    bool ok = n == N; if (ok) for (int i = 0; i < N && ok; i++) if (key[i] >= 0) for (int j = i + 1; j < N; j++) if (key[j] == key[i]) {
      ivec2 c2 = ivec2(0), c4 = ivec2(0); for (int r = 0; r < 4; r++) { int o = r < 2 ? i : j, w = (r & 1) * 2 - 1; for (int q = 1; q <= 4; q++) { int v = tn[(o + w * q + N) % N] * w; if (v != 0) { if (v > 0) { c4.x++; if (q < 3) c2.x++; } else { c4.y++; if (q < 3) c2.y++; } break; } } }
      if (max(c2.x, c2.y) > 2 || max(c4.x, c4.y) > 3) ok = false; break; }
    oCol = vec4(ok ? 1.0 : 0.0, abs(float(x) / float(N) - 0.62), 0, 0); return;
  }
  if (P.y == 2) {   // steps of the chosen line: dot, side, heading, kind of the crossing before it
    if (cook != 3 || P.x >= N) return; ivec2 d = ivec2(S.x, 0), m = ivec2(1, 0), h = ivec2(-1, 1); int t = 1, x = 0; for (int i = 0; i < P.x; i++) { t = go(d, m, h, S, a.x); if (t == 0) x++; }
    oCol = vec4(d, float((m.x + 1) * 1000 + (m.y + 1) * 100 + (h.x + 1) * 10 + h.y + 1), float(t + (x & 1) * 4)); return;
  }
  if (P.y == 3) {   // smooth keys
    if (cook != 4 || P.x >= N) return; vec4 k = T(P.x, 2); int z = int(k.z), t = int(k.w); vec2 m = vec2(z / 1000 - 1, z / 100 % 10 - 1), h = vec2(z / 10 % 10 - 1, z % 10 - 1); float o = (t & 4) != 0 ? 1.0 : -1.0; t &= 3;
    if (P.x == 0) t = 1; vec2 p = k.xy + m * 0.5, u = h; if (t == 1) { u = m.x != 0.0 ? vec2(0, h.y) : vec2(h.x, 0); p -= m * 0.17; } else if (t == 2) { u = m.x != 0.0 ? vec2(h.x, 0) : vec2(0, h.y); p += m.x != 0.0 ? vec2(0, h.y * 0.17) : vec2(h.x * 0.17, 0); }
    oCol = vec4(p, atan(u.y, u.x), t == 0 ? o : 0.0); return;
  }
  if (P.y >= 8 && P.y < 23) {   // stroke number for (dot, quarter)
    if (cook != 3 || P.x >= 60) return; ivec2 d0 = ivec2(P.x / 4 - 7, P.y - 15); int q = P.x % 4; if (!inside(d0, S)) { oCol = vec4(-1); return; }
    ivec2 d = ivec2(S.x, 0), m = ivec2(1, 0), h = ivec2(-1, 1); oCol = vec4(-1);
    for (int i = 0; i < N; i++) { ivec2 w = m.x != 0 ? ivec2(m.x, h.y) : ivec2(h.x, m.y); if (d == d0 && (w.x > 0 ? 1 : 0) + (w.y > 0 ? 2 : 0) == q) { oCol = vec4(i, 0, 0, 0); break; } go(d, m, h, S, a.x); }
    return;
  }
  float lift = c.y, up = smoothstep(0.0, 0.6, lift);
  if (P.y == 4) {   // light of every stroke: x the thread's own colour, y the second colour
    if (P.x >= N) { oCol = vec4(0); return; } vec2 p = T(P.x, 3).xy / ext(sh); float i = float(P.x), m2 = mod(i, 2.0 * Q), k = min(m2, 2.0 * Q - m2), r = length(p), ph = atan(p.y, p.x) + e.w;
    float s = b.x, q = b.z; bool closed = b.w > 1.5; float on = closed || i < s + 1.0 || k < q + 1.0 ? 1.0 : 0.0, dist = max(i < s ? s - i : q - k, 0.0); if (closed) dist = 99.0;
    float calm = max(1.0 - uDrums, uSlow), party = 1.0 - calm, sx = cos(ph) * r;
    float w = 0.05 + (0.26 + 0.18 * up) * calm + 0.28 * uFlash + 0.55 * uStage;                                          // all of it
    w += 0.9 * uBack * smoothstep(0.62, 0.25, r); float y = 1.1 * uTop * smoothstep(0.55, 0.85, r) + 0.9 * uLeft * smoothstep(0.05, -0.4, sx) + 0.9 * uRight * smoothstep(-0.05, 0.4, sx);
    y += 1.6 * uStreak * step(0.72, hash(vec2(floor(i / 9.0), uStreakSeed * 13.7)));
    float per = uDrums > 0.5 ? Q : float(N), tail = mod(uBeatPhase * mix(3.0, 1.2, calm) - (uDrums > 0.5 ? k : i), per);   // pulses that run round the closed loop: four with drums, one alone without
    if (closed) { w += (1.9 * calm + 1.6 * uHold) * exp(-tail / (4.0 + 14.0 * uHold)); }
    else w += 0.9 * exp(-dist / 5.0) + uHold * 0.9 * exp(-dist / 30.0);
    w += 0.5 * uHold * (0.5 + 0.5 * sin(k * 0.35 - uTime * 1.6)); w += 0.20 * up * spec(clamp(0.08 + 0.8 * r, 0.0, 1.0), 0.0);
    float hd = s10.x / (uBpm > 0.0 ? clamp(60.0 / uBpm, 0.3, 0.8) : 0.5), pz = (k - hd * (closed ? Q : max(q, 1.0))) / (0.05 * Q + 1.5), pu = 2.4 * party * exp(-pz * pz) * step(hd, 1.1);   // every kick sends a colour down the whole line, there at the next beat
    if (b.w > 2.5) { float f = exp(-e.z * 0.45); w *= f; y *= f; pu *= f; } if (b.w < 0.5) w = y = pu = 0.0;
    vec3 v = vec3(vec2(w, y) / (1.0 + 0.30 * (w + y)), pu) * on * (1.0 - 0.55 * uQuiet); oCol = vec4(mix(old.xy, v.xy, v.x + v.y > old.x + old.y ? 0.85 : 1.0 - exp(-uDt * 11.0)), mix(old.z, v.z, v.z > old.z ? 0.9 : 1.0 - exp(-uDt * 17.0)), on); return;
  }
  if (P.y >= 40) {   // glow on the floor, the grid square -7.5..7.5
    if (P.x >= 128) { oCol = vec4(0); return; } vec2 q = (vec2(P) - vec2(0, 40) + 0.5) / 128.0 * 15.0 - 7.5; vec3 v = vec3(0); if (length(q) < ext(sh) * 1.4 + 3.0)
      for (int i = 0; i < N; i++) { vec4 l = T(i, 4); vec2 d = q - T(i, 3).xy; float z = 1.0 + dot(d, d) * 7.0; v += l.xyz / (z * z); }
    oCol = vec4(v, 0); return;
  }
  if (P.y != 0 || P.x > 10) return;
  // ---- state ----
  float now = uBeat, mode = b.w, dropped = e.x > uDropAge + 0.05 && uDropAge < 0.5 ? 1.0 : 0.0, tick = now != c.x ? 1.0 : 0.0; c.x = now; e.x = uDropAge; e.z += uDt;
  // at most four kicks and three snares a second count
  float pt = uDrums * (1.0 - uSlow); s10.xy += uDt; if (uKickAge < 0.1 && s10.x > 0.25) { s10.x = uKickAge; s10.w = mod(s10.w + 1.0, 4.0); if (mode > 1.5) k9.w += pt * (c.w > 0.5 && c.w < 1.5 ? 0.7854 : 0.2618); }
  if (uSnareAge < 0.1 && s10.y > 0.33) { s10.y = uSnareAge; s10.z = mod(s10.z + 1.0, 3.0); }
  float op = s10.x < 0.09 ? pt : 0.0, dt_ = min(uDt, 0.03), was = k9.y; k9.x += (op - k9.x) * (1.0 - exp(-uDt * (op > k9.x ? 28.0 : 6.5))); k9.z += (220.0 * (k9.w - k9.y) - 17.0 * k9.z) * dt_; k9.y += k9.z * dt_; if (k9.y > 60.0) k9.yw -= 50.2655;
  if (g.z < 0.5) { a = vec4(17.0 + floor(hash(uSeed + uTime) * 900.0), 2, cnt(2), 1); b = vec4(0); c = vec4(now, 0, 0, floor(3.0 * hash(uSeed * 3.1))); e = vec4(999, 0, 0, 0); g = vec4(0, 0, 1, c.w); mode = 0.0; dropped = 0.0; }
  else if (mode < 0.5) {
    if (dropped > 0.5) e.y = 1.0;
    if (cook == 2) { float best = 9.0; int at = -1; for (int i = 0; i < 512; i++) { vec4 l = T(i, 1); if (l.x > 0.5 && l.y < best) { best = l.y; at = i; } } if (at < 0) { a.x += 513.0; a.w = 1.0; } else { a.x += float(at); a.w = 3.0; } }
    else if (cook >= 5) { a.w = 9.0; mode = 1.0; e.z = 0.0; if (e.y > 0.9) { mode = 2.0; b.x = float(N); b.z = Q; } } else a.w += 1.0;
  } else if (mode < 1.5) {
    float party = uDrums * (1.0 - uSlow); g.x += (clamp(party + 2.0 * uBuild, 0.0, 1.0) - g.x) * (1.0 - exp(-uDt * 3.0)); bool four = g.x > 0.5; float lim = four ? 0.94 * Q : float(N), room = clamp((lim - b.y) / 7.0, 0.12, 1.0);
    if (four && b.x > lim) lim = b.x;
    if (uQuiet < 0.5) { if (uBpm > 0.0 && uDrums > 0.5 || uBuild > 0.15) b.y += tick * (1.0 + 2.5 * uBuild) * room * (Q > 50.0 ? 1.4 : 1.0); else b.y += uDt * 1.25 * room; }
    b.y = min(b.y, lim); b.x += (b.y - b.x) * (1.0 - exp(-uDt * mix(2.5, 9.0, uDrums))); if (four) b.z += clamp(min(b.x, Q) - b.z, 0.0, uDt * 22.0);
    bool own = !four && b.x > float(N) - 0.6 || four && e.z > 70.0 && tick > 0.5 && mod(now, 16.0) < 0.5;
    if (dropped > 0.5 || own) { mode = 2.0; e.y = dropped > 0.5 || four ? 1.0 : 0.3; e.z = 0.0; b.x = b.y = float(N); b.z = Q; c.z = 0.0; }
  } else if (mode < 2.5) {
    if (dropped > 0.5) { e.y = 1.0; e.z = 0.0; g.w = c.w; c.w = mod(c.w + 1.0, 3.0); g.y = 0.0; c.z += 2.0; }
    float k = e.y > 0.6 ? 55.0 : 0.9, z = e.y > 0.6 ? 0.42 : 1.0; c.z += (k * (1.0 - c.y) - 2.0 * z * sqrt(k) * c.z) * min(uDt, 0.03); c.y += c.z * min(uDt, 0.03);
    g.y = min(1.0, g.y + uDt * 1.6); if (e.z > 48.0 || uDrums < 0.5 && e.z > 24.0) { mode = 3.0; e.z = 0.0; }
  } else {
    c.y += (0.0 - c.y) * (1.0 - exp(-uDt * 0.8)); if (dropped > 0.5) { mode = 2.0; e.y = 1.0; e.z = 0.0; }
    if (e.z > 5.5) { mode = 0.0; e.y = 0.0; float n = hash(a.x + uSeed * 7.7); int s2 = int(n * 5.99); if (s2 == sh) s2 = (s2 + 1) % 6; a = vec4(17.0 + floor(hash(n + uTime) * 4000.0), s2, cnt(s2), 1); b = vec4(0); c.yz = vec2(0); g.w = c.w = mod(c.w + 1.0, 3.0); g.y = 1.0; e.w = 0.0; e.z = 0.0; }
  }
  b.w = mode; e.w += uDt * up * 0.16; if (abs(k9.y - was) < 2.0) e.w += (k9.y - was) * up;   // slow turn, and a jump on every kick
  // ---- camera ----
  vec4 cp = T(4, 0), ct = T(5, 0), hd = T(6, 0); float cut = uViewAge < 0.02 || cp.w == 0.0 || (dropped > 0.5) ? 1.0 : 0.0, L = smoothstep(0.0, 0.9, lift), sd = hash(uViewSeed * 0.713), an = sd * 6.2832 + (sd > 0.5 ? 1.0 : -1.0) * uTime * 0.035, sc = WR / ext(sh), W = mode < 0.5 ? 0.0 : mode > 1.5 ? 1.0 : smoothstep(0.12, 0.75, b.z / Q);   // W: the picture opens while the neighbours are drawn
  vec2 hp = vec2(0), hv; float o; float run = mode > 1.5 ? mod(uBeatPhase * mix(3.0, 1.2, max(1.0 - uDrums, uSlow)), uDrums > 0.5 ? Q : float(N)) : b.x; if (mode > 0.5) { thread(run, N, hp, hv, o); hp = rot(-e.w) * hp * sc; }
  hd.xy = cut > 0.5 ? hp : mix(hd.xy, hp, 1.0 - exp(-uDt * 1.6)); hd.zw = hp;
  vec3 p, t; float fov = 0.40, roll = 0.0; vec2 dir = vec2(cos(an), sin(an)); float in_ = 1.0 - 0.18 * uBuild;
  if (uView < 0.5) { p = vec3(dir * mix(mix(6.9, 7.8, W), 10.4, L) * in_, mix(mix(4.3, 7.0, W), 2.5, L)).xzy; t = vec3(0, mix(-0.2, 1.75, L), 0); }
  else if (uView < 1.5) { p = vec3(dir * 0.6, mix(mix(7.3, 11.5, W) * in_, 10.6, L)).xzy; t = vec3(0); fov = 0.42; }
  else if (uView < 2.5) { p = mix(vec3(hd.x + dir.x * 1.7, 0.72, hd.y + dir.y * 1.7), vec3(dir * 1.5, 0.75).xzy, L); t = mix(vec3(hd.x - dir.x * 0.35, 0.0, hd.y - dir.y * 0.35), vec3(-dir * 1.2, 2.0).xzy, L); fov = mix(0.40, 0.75, L); }
  else { p = vec3(dir * mix(5.2, 9.4, L) * in_, mix(1.25, 0.34, L)).xzy; t = vec3(0, mix(-0.1, 1.75, L), 0); fov = 0.42; }
  float f = cut > 0.5 ? 1.0 : 1.0 - exp(-uDt * (uDropAge < 1.5 && mode > 1.5 ? 8.0 : 1.5)); cp = mix(cp, vec4(p, fov), f); ct = mix(ct, vec4(t, roll), f);
  oCol = P.x == 0 ? a : P.x == 1 ? b : P.x == 2 ? c : P.x == 3 ? e : P.x == 4 ? cp : P.x == 5 ? ct : P.x == 6 ? hd : P.x == 7 ? g : P.x == 9 ? k9 : P.x == 10 ? s10 : vec4(ext(sh), hash(a.x * 0.77), 0, 0);
}
