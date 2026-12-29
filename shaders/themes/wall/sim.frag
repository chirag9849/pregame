// The blocks of all four walls: x = block, y = wall * 5 + row. Rows: 0 way moved, 1 speed, 2 turn (axis * angle), 3 turning speed, 4 the turn as a quaternion.
// x = 63: row 0 = light behind (smooth), how far the cracks have grown; row 1 = lamps front, left, right, top; row 2 = streak, white-out, back, flash; row 3 = the flash limiter (seconds since the last whole flash, lamps last frame, an extra beat's light, which part of the hall gets it); row 4 = colour of the hall, last drop age, started. The lamps cool down like real ones instead of going out in three frames.
// x = 62: row 0 = where the viewer's head is (x, y), how much of the party behind is lit, how the last drop opened the wall; rows 1 and 2 = the two colours of the hall, 2.a = the pulse of the beat; row 3 = the light plan (0 one great white light at the far end, 1 that light coloured and low, the moving heads lead), a number drawn for every drop, 1 in the frame after a drop (the blocks start then, when they can read how).
in vec2 vUv; out vec4 oCol;
vec3 hueOf(float i) { return i < 0.5 ? vec3(0.05, 0.20, 1.0) : i < 1.5 ? vec3(1.0, 0.05, 0.26) : i < 2.5 ? vec3(0.02, 0.55, 0.60) : i < 3.5 ? vec3(0.36, 0.07, 1.0) : i < 4.5 ? vec3(1.0, 0.06, 0.025) : vec3(1.0, 0.36, 0.05); }
vec3 mateOf(float i) { return i < 0.5 ? vec3(1.0, 0.06, 0.40) : i < 1.5 ? vec3(1.0, 0.42, 0.08) : i < 2.5 ? vec3(0.42, 0.10, 1.0) : i < 3.5 ? vec3(0.04, 0.55, 0.85) : i < 4.5 ? vec3(1.0, 0.45, 0.10) : vec3(0.85, 0.06, 0.30); }
vec4 S(int x, int y) { return texelFetch(uSim, ivec2(x, y), 0); }
int count(int L) { return L == 0 ? 24 : L == 1 ? 49 : L == 2 ? 35 : 18; }
ivec2 cell(int L, int i) { int c = L == 0 ? 6 : L == 3 ? 18 : 7; return ivec2(i % c, i / c); }
vec2 home(int L, ivec2 g) {
  vec2 c = vec2(g);
  if (L == 0) return (c - vec2(2.5, 1.5)) * vec2(0.59259, 0.5);
  if (L == 1) return vec2((c.x - ((g.y & 1) == 1 ? 3.0 : 2.5)) * 0.59259, (c.y - 3.0) * 0.285714);
  if (L == 2) return vec2((c.x - 3.0) * 0.534, (c.y - ((g.x & 1) == 1 ? 2.0 : 1.5)) * 0.6166);
  return vec2((c.x - 8.5) * 0.197531, 0.0);
}
// How the wall opens in these eight bars: 0 shut, 1 a hole, 2 sliding doors, 3 a stair, 4 a wide slot (ribs: a blind).
float opening(int L) { float s = floor((uBeat + uPhase + 0.4) / 32.0) + float(L); return mod(s, 2.0) < 0.5 ? 0.0 : 1.0 + mod(floor(s * 0.5) + float(L) * 2.0, 4.0); }
void main() {
  ivec2 px = ivec2(gl_FragCoord.xy); int L = px.y / 5, k = px.y - L * 5, i = px.x; oCol = vec4(0);
  if (L > 3) return;
  float dt = min(uDt, 0.033);
  if (i == 63) {
    // at most three whole flashes a second: a rise less than 0.34 s after the last one does not reach the lamps, it lights one part of the hall instead
    vec4 a0 = S(63, L * 5 + 1), b0 = S(63, L * 5 + 2), m0 = S(63, L * 5 + 3), h0 = S(63, L * 5 + 4), an = vec4(uStage, uLeft, uRight, uTop), bn = vec4(uStreak, uWhite, uBack, uFlash);
    float raw = dot(an, vec4(1.0, 1.37, 1.71, 1.19)) + dot(bn, vec4(0.83, 1.53, 1.07, 0.0)), since = m0.x + dt, part = m0.z * exp(-dt / 0.13), idx = m0.w;
    bool rise = abs(raw - m0.y) > 0.04 && (any(greaterThan(an, a0 + 0.06)) || any(greaterThan(bn.xyz, b0.xyz + 0.06)));
    if (uDropAge < dt * 1.5) since = 0.0; else if (rise && since > 0.34) since = 0.0; else if (rise && since > 0.09) { if (part < 0.35) idx = mod(idx + 1.0 + floor(3.0 * hash(uSeed + 0.7)), 5.0); part = 1.0; }
    float cool = exp(-dt / mix(0.13, 0.35, uSlow)); bool pass = since < 0.09; vec4 a1 = max(pass ? an : min(an, a0 + dt * 1.2), a0 * cool), b1 = max(pass ? bn : min(bn, b0 + dt * 1.2), b0 * vec4(cool, exp(-dt / 0.09), cool, cool));
    // slow songs: the lamps swell and sink, they never flash
    #define SWELL(T, O) O + ((T) * 0.50 - O) * (1.0 - exp(-dt * mix(vec4(1.3), vec4(6.0), step(O, (T) * 0.50))))
    a1 = mix(a1, SWELL(an, a0), uSlow); b1 = mix(b1, SWELL(bn, b0), uSlow);
    if (k == 1) oCol = a1; if (k == 2) oCol = b1; if (k == 3) oCol = vec4(since, raw, part, idx);
    if (k == 4) { float hue = h0.z < 0.5 ? floor(6.0 * hash(uSeed + 0.3)) : h0.x; float sec = floor(uBeat / 32.0); if (uDropAge < h0.y - 0.02 || (sec != h0.w && uDropAge > 8.0)) hue = mod(hue + 1.0 + floor(5.0 * hash(uSeed + 0.9)), 6.0); oCol = vec4(hue, uDropAge, 1, sec); }
    vec4 g = S(63, L * 5); if (k == 0) {
      float want = 0.12 + 0.30 * uSlow + 0.22 * uDrums * (1.0 - uSlow) + (0.60 + 0.55 * uDrums) * b1.z + (0.25 + 0.45 * uDrums) * a1.x + 0.30 * uDrums * max(max(a1.y, a1.z), a1.w) + 0.95 * smoothstep(0.10, 0.75, uBuild) + 0.9 * uHold + 0.12 * uLevel + 0.40 * uEnergy * uDrums; want *= 1.0 - 0.9 * uQuiet;
      g.x += (want - g.x) * (1.0 - exp(-dt * (want > g.x ? 26.0 : 5.0)));
      g.y = max(g.y - dt / 9.0, 0.0); g.y = max(g.y, (uDropAge < 3.0 ? 1.0 : uBuild) * (1.0 - uSlow)); oCol = vec4(g.xy, 0, 1); }
    return; }
  if (i == 62) {
    vec4 h = S(63, L * 5 + 4), e = S(62, L * 5); bool hit = uDropAge < h.y - 0.02;
    if (k == 0) {   // the head sways a little: the wall stays nailed to the picture while everything behind it shifts, that is what makes it deep
      vec2 q = vec2(0.30 * sin(uTime * 0.17 + uViewSeed * 6.0), 0.09 * sin(uTime * 0.13 + uViewSeed * 9.0)); e.xy = uViewAge < dt * 2.0 ? q : e.xy + (q - e.xy) * (1.0 - exp(-dt * 2.0));
      if (hit) e.w = uSlow > 0.5 ? 4.0 : hash(uSeed + 2.3 * float(L)) < 0.20 && e.w != 3.0 && (L == 0 || L == 2) ? 3.0 : mod(min(e.w, 2.0) + 1.0 + floor(1.99 * hash(uSeed + 1.7 * float(L))), 3.0);
      float op = opening(L) > 0.5 && uDrums > 0.5 ? 1.0 : 0.55 * uDrums, want = uDropAge < 15.0 ? 1.0 : op; want = mix(want, uDropAge < 24.0 ? 0.75 : 0.35, uSlow); want *= (1.0 - 0.75 * uBuild) * (1.0 - 0.8 * uQuiet);
      e.z = uDropAge < dt * 2.0 ? 1.0 : e.z + (want - e.z) * (1.0 - exp(-dt * 1.4)); oCol = e; }
    else if (k < 3) { vec3 c = k == 1 ? hueOf(h.x) : mateOf(h.x); c = mix(c, k == 1 ? vec3(1.0, 0.30, 0.10) : vec3(0.75, 0.16, 0.20), 0.85 * uSlow); vec4 o = S(62, L * 5 + k); oCol = vec4(hit || S(62, L * 5 + 1).w < 0.5 ? c : mix(o.rgb, c, 1.0 - exp(-dt * 1.2)), 1);
      if (k == 2) oCol.w = max(o.w * exp(-dt / 0.13), uBeatAge < dt * 1.5 ? max(uDrums, min(uBuild * 2.0, 1.0)) * (1.0 - uSlow) : 0.0); }   // a small pulse on every beat, for the ribs and niches only, far below a flash
    else if (k == 3) { vec4 o = S(62, L * 5 + 3); float v = o.x, want = uDropAge < 7.0 || uSlow > 0.5 ? 0.0 : mod(floor(uBeat / 32.0) + float(L), 3.0) < 1.5 ? 1.0 : 0.0; oCol = vec4(hit ? 0.0 : v + (want - v) * (1.0 - exp(-dt * 1.0)), hit ? hash(uSeed + 5.1 + float(L)) : o.y, hit ? 1.0 : 0.0, 1); }
    return; }
  if (i >= count(L)) return;
  int o = L * 5; vec3 P = S(i, o).xyz, V = S(i, o + 1).xyz, R = S(i, o + 2).xyz, W = S(i, o + 3).xyz;
  ivec2 g = cell(L, i); vec2 c = home(L, g); float r = length(c * vec2(0.75, 1.0));
  float fi = float(i), id = fi + 64.0 * float(L), h1 = hash(id + 0.31), h2 = hash(id * 1.7 + 9.1), h3 = hash(id * 2.3 + 4.7), sg = c.x > 0.01 ? 1.0 : c.x < -0.01 ? -1.0 : ((g.y & 1) == 1 ? 1.0 : -1.0);
  float edge = smoothstep(1.75, 1.0, abs(c.x)) * smoothstep(1.0, 0.5, abs(c.y) * (L == 3 ? 0.0 : 1.0));   // blocks at the rim of the wall hardly come out
  float dep = L == 1 ? 0.14 : L == 3 ? 0.035 : 0.16, how = S(62, o).w, st = S(i, o).w, age = uDropAge, bu = smoothstep(0.10, 0.75, uBuild), kickA = exp(-uKickAge * 5.0) * uDrums;
  vec4 dr = S(62, o + 3); bool hit = dr.z > 0.5, gates = how > 1.5 && how < 2.5 || how > 3.5, blown = how < 1.5;
  bool stays = blown && length((c - vec2(0.7 * (dr.y - 0.5), 0.3 * (fract(dr.y * 7.0) - 0.5))) * vec2(0.62, 1.0)) > (L == 3 ? 0.80 : 0.78) + 0.24 * hash(id * 1.3 + 50.0 * dr.y);   // a ragged rim of the wall is left standing
  vec2 dir = c / max(length(c), 0.05); if (length(c) < 0.05) dir = vec2(sg, 0.3);
  vec3 tp = vec3(0), tr = vec3(0); float w = 15.0, wr = 13.0, wz = 15.0, slam = 1.0; bool fixedBy = false;
  // st: 0 = part of the wall, -1 = away since the drop, above 0 = on the way home (seconds)
  if (hit) {
    if (length(P) > 0.7) { P = vec3(0); R = vec3(0); } st = -1.0; V = vec3(0); W = vec3(0);
    if (!stays && how < 0.5) { V = vec3(dir * (1.3 + 2.6 * h1) + c * 1.2, -4.5 - 6.5 * h2 + 2.0 * r); V.y += 1.0; W = (vec3(h1, h2, h3) - 0.5) * 9.0 + vec3(-c.y, c.x, 0) * 4.0; }        // blown out into the room
    else if (!stays && blown) { V = vec3(dir * (0.8 + 1.9 * h1), 8.0 + 9.0 * h2 - 3.0 * r); V.y += 2.6; W = (vec3(h1, h2, h3) - 0.5) * 8.0 + vec3(c.y, -c.x, 0) * 4.0; }                // blown into the hall
    else if (how > 2.5 && how < 3.5) { V = vec3(dir * (1.0 + 2.5 * h1), 13.0 + 13.0 * h2 - 4.0 * r); W = (vec3(h1, h2, h3) - 0.5) * 16.0 + vec3(-c.y, c.x, 0) * 5.0; }
    if (L == 3) W *= vec3(0.25, 1.0, 0.12);
  }
  float back = how > 3.5 ? 24.0 : gates ? 15.0 : 12.0 + 6.0 * h2;
  if (st < 0.0 && (age > back || (uBuild > 0.25 && age > 3.0 + h1))) { st = 1e-4; if (blown && !stays) { P = vec3(dir * 2.2 - c, 0.9 + 1.6 * h1); R = (vec3(h1, h2, h3) - 0.5) * vec3(L == 3 ? 0.2 : 2.0, 2.0, 1.0); V = W = vec3(0); } }
  if (gates && st != 0.0) {   // both halves of the wall swing back on their outer edges like two great gates
    float f = how > 3.5 ? 1.05 * smoothstep(0.0, 7.0, age) : age < 0.42 ? 1.42 * pow(age / 0.42, 2.0) : 1.42 - 0.16 * exp(-5.0 * (age - 0.42)) * abs(sin(9.0 * (age - 0.42))) - 0.025 * kickA * sin(uKickAge * 38.0);
    if (st > 0.0) { st += dt; float T = how > 3.5 ? 7.0 : 2.6, u = min(st / T, 1.0); f = (how > 3.5 ? 1.05 : 1.42) * (1.0 - mix(u * u, smoothstep(0.0, 1.0, u), how > 3.5 ? 1.0 : 0.4)); if (u >= 1.0) { st = 0.0; f = 0.0; V.z = how > 3.5 ? 0.0 : 0.5 * h1; } }
    f *= sg; float d = c.x - sg * 1.7778; P = vec3(sg * 1.7778 + d * cos(f) + dep * sin(f) - c.x, 0, -d * sin(f) + dep * cos(f) - dep); R = vec3(0, f, 0); fixedBy = true;
    if (st != 0.0) V = W = vec3(0);
  } else if (st < 0.0 && stays) {   // knocked loose, shaking on the kick
    tp = vec3(dir * 0.01, 0.01 + 0.06 * h2 * edge); tr = (vec3(h2, h3, h1) - 0.5) * vec3(L == 3 ? 0.02 : 0.20, 0.20, L == 3 ? 0.03 : 0.16) * (0.25 + 0.75 * edge);
  } else if (st < 0.0 && blown) {   // falling: nothing holds it but its weight
    V.y -= 7.5 * dt; P += V * dt; R += W * dt; W *= exp(-dt * 0.4); fixedBy = true; if (P.y < -6.0 || P.z < -5.0) { P = vec3(0, -40, 0); V = vec3(0); }
  } else if (st < 0.0) {   // rare: big slabs hang in the hall and lift on the kick
    float a = atan(c.y + 0.01, c.x) + (h1 - 0.5) * 0.9, z = 1.6 + 15.0 * h3; vec2 e = vec2(cos(a) * (2.0 + 0.9 * h2), 0.35 + sin(a) * (1.35 + 0.6 * h1));
    e *= 1.0 + 0.05 * z; e.x = clamp(e.x, -2.7, 2.7); e.y = clamp(e.y, -0.45, 2.6); if (abs(e.x) < 1.3 && e.y < 0.9) e.y = 1.3 + h2;
    if (L == 3) { e.x = sg * (0.95 + 1.6 * h2); e.y = 0.35 + 0.5 * h1; }   // the ribs stay upright and hang left and right like great slabs
    tp = vec3(e * (1.0 + 0.07 * kickA) - c, z + 0.4 * sin(uTime * 0.4 + 6.0 * h1) + 0.35 * kickA);
    tr = vec3(sin(uTime * 0.23 + 6.3 * h1), sin(uTime * 0.31 + 6.3 * h2) * 1.3, 0.8 * sin(uTime * 0.19 + 6.3 * h3)) * (L == 3 ? vec3(0.22, 0.9, 0.18) : vec3(0.95)); w = wz = 1.7; wr = 1.2;
  } else if (st > 0.0) {   // home again, one by one: it floats up to its place, waits, and is pushed in with a thud
    float s0 = st, s1 = st + dt * (1.0 + 0.7 * uBuild), z = 0.42; st = s1;
    if (s0 < 1.7) { float a = 1.0 - smoothstep(0.0, 1.7, s0), q = (1.0 - smoothstep(0.0, 1.7, s1)) / max(a, 1e-4); vec3 to = vec3(0, 0, z); P = to + (P - to) * q; R *= q; }
    else { float u0 = sat((s0 - 1.85) / 0.24), u1 = sat((s1 - 1.85) / 0.24); P = vec3(0, 0, z) * (1.0 - u1 * u1); R = vec3(0); if (u1 >= 1.0) { st = 0.0; V = vec3(0, 0, 0.35); W = vec3(0); } }
    if (st > 0.0) V = W = vec3(0); fixedBy = true;
  } else {
    // The wall moves in steps that END on the beat: a slab starts slowly, gathers speed and stops dead as the kick lands.
    float bps = uBpm / 60.0, ld = clamp(0.21 * bps, 0.1, 0.48), x = uBeat + uPhase + (uBpm > 1.0 ? ld : 0.0), b = mod(floor(x), 4096.0), f1 = fract(x) / ld, f0 = max(f1 - dt * bps / ld, 0.0);
    if (uBpm > 1.0 && f1 < 1.0) slam = (1.0 - f1 * f1) / max(1.0 - f0 * f0, 1e-3);
    float sec = floor(b / 32.0) * 1.37 + float(L) * 3.1, amp = uDrums * (0.72 + 0.43 * uEnergy) * (1.0 - uSlow), n = float(g.x + g.y), q32 = mod(b, 32.0), op = opening(L); if (uDrums < 0.5 || uSlow > 0.5 || uBuild > 0.3) op = 0.0;
    int m = int(mod(floor(b / 8.0) + floor(5.0 * hash(sec)), 5.0));
    float hb = floor((b + mod(fi, 2.0)) * 0.5), s1 = hash(id * 3.1 + mod(hb, 8.0) * 17.3 + sec * 5.7), s2 = hash(id * 5.3 + mod(hb, 8.0) * 7.9 + sec), side = s2 > 0.5 ? 1.0 : -1.0, few = L == 0 ? 0.40 : L == 1 ? 0.22 : 0.30, per = L == 0 ? 3.0 : L == 1 ? 6.0 : 4.0;   // about eight blocks move on every kick
    vec3 a = vec3(0), t = vec3(0); float ax = abs(c.x), row = float(g.y), lane = 0.40 + 0.36 * floor(3.0 * h2); bool mine = false;
    if (op > 0.5) {
      // every second eight bars the wall opens in one of four ways, a step at a time, and shuts again in the last bar
      float qs = 99.0; vec3 e1 = vec3(0, 0, lane), e2 = e1, t2 = vec3(0);
      if (op < 1.5) { float rr = length(c * vec2(L == 3 ? 0.55 : 0.85, 1.0)); if (rr < 0.90) { qs = 4.0 * floor(max(rr - 0.16, 0.0) / 0.22); e2.xy = dir * (L == 3 ? vec2(1.45, 0) : vec2(1.55, 1.25)) - c; if (L == 3) e2.y = 0.0; } }   // a round hole that grows
      else if (op < 2.5) { if (ax < 1.0) { qs = 4.0 * floor(ax / 0.45) + (L == 3 ? 0.0 : mod(row, 2.0)); e2.x = sg * (1.42 + 0.25 * h1) - c.x; } }        // two sliding doors
      else if (op < 3.5) { float up = L == 3 ? 9.0 - abs(float(g.x) - 8.5) : row; qs = L == 3 ? up : 2.0 * up; e1 = e2 = vec3(0, 0, up * (L == 0 ? 0.42 : L == 3 ? 0.16 : 0.30)); if (L != 3) e2.y = -0.86 + up * (L == 0 ? 0.11 : L == 1 ? 0.06 : 0.09) - c.y; if (up < 0.5) e1 = e2 = vec3(0); }   // a stair that climbs into the light
      else if (L != 3) { float ay = abs(c.y); if (ay < 0.60) { qs = 4.0 * floor(ay / 0.28) + mod(float(g.x), 2.0); e2.y = (c.y < -0.01 ? -1.0 : 1.0) * (1.22 + 0.25 * h1) - c.y; } }   // a wide slot: the rows part, up and down
      else { qs = 2.0 * floor(ax / 0.6); e1 = e2 = vec3(0, 0, 0.10); t2 = vec3(0, (1.22 + 0.22 * (mod(b, 2.0) - 0.5)) * (hash(sec + 0.2) > 0.5 ? 1.0 : -1.0), 0); }     // the ribs turn like a blind
      float on = q32 - qs; if (on >= 0.0 && q32 < 31.0) { mine = true; bool halfStep = on < 1.0 || q32 > 29.5; a = halfStep ? e1 : e2; t = halfStep ? t2 * 0.35 : t2; }
      if (!mine && (op < 2.5 || op > 3.5) && s1 < 0.25) a.z = 0.10 + 0.12 * h1;
    } else if (L == 3) {
      // the ribs ripple: one wave runs along the wall, a quarter further on every beat, from the left, the right or the middle
      float x3 = float(g.x) - 8.5, d3 = hash(sec + 0.4) > 0.5 ? 1.0 : -1.0, ph = (m == 2 || m == 4 ? abs(x3) * 0.62 : x3 * d3 * 0.42) - b * PI * 0.5, up = pow(max(cos(ph), 0.0), 2.0);
      a.z = 0.62 * up - 0.10 * edge * (1.0 - up); t.y = (m == 3 ? 1.15 : 0.62) * sin(ph) * (m == 2 || m == 4 ? sg : d3);
    } else {
      if (m == 0) { if (s1 < few) a.z = 0.45 + 0.45 * hash(id + hb); else if (s1 > 0.88) a.z = -0.20 * edge; }                       // single blocks
      else if (m == 1) { float q = float(g.x) - mod(b, 4.0) * 2.0 + 0.5; if (abs(q) < (L == 1 ? 0.6 : 1.0)) a.z = 0.45 + 0.35 * float(g.y & 1); else if (s1 > 0.92) a.z = -0.12 * edge; }   // a pair of columns
      else if (m == 2) { a.z = mod(n + b, per) < 1.0 ? 0.55 : -0.09 * edge; }                                 // every second one
      else if (m == 3) { float q = r - 0.33 * mod(b, 4.0) - 0.1; a.z = 0.62 * exp(-q * q * 18.0); t.xy = vec2(c.y, -c.x) * 0.8 * exp(-q * q * 18.0); }   // a ring runs outwards
      else { if (s1 < few) { t = s2 < 0.4 ? vec3(0.75 * sign(s2 - 0.2), 0, 0) : vec3(0, 0.8 * side, 0); a.z = 0.26; } }     // some turn like doors
    }
    if (!mine) { a *= amp; t *= min(amp * 1.1, 1.0); } tp = a; tr = t;
    // no drums, slow songs: the wall is almost shut and breathes; one slow swell wanders over it and lets the warm light through, and once a minute it opens like an eye
    float calm = 1.0 - uDrums * (1.0 - uSlow); vec2 wc = vec2(1.15 * sin(uTime * 0.11 + 1.3 * float(L)), 0.45 * sin(uTime * 0.17 + 2.0)); float eye = uSlow * smoothstep(0.1, 0.9, sin(uTime * 0.10 + 1.7 * float(L))), wv = exp(-dot(c - wc, c - wc) * mix(1.9, 1.2, eye)), br = 0.5 + 0.5 * sin(uTime * 0.42 + c.x * 1.3 - c.y * 0.9);
    tp += calm * vec3((c - wc) * (0.085 + 0.05 * uSlow + 0.42 * eye) * wv, (0.05 + 0.10 * uLevel + 0.75 * eye) * wv * (0.4 + h1) + 0.012 * br); tr += calm * wv * vec3(L == 3 ? 0.0 : -(c.y - wc.y) * 0.30, (c.x - wc.x) * (L == 3 ? 0.9 : 0.34), 0);
    w = mix(w, 1.6, calm); wr = mix(wr, 1.6, calm); slam = mix(slam, 1.0, step(0.5, calm));
    // the build: something on the other side leans on the wall and then hits it, every beat in another place, harder and harder
    float bg = exp(-r * r * 1.1); tp *= 1.0 - bu; tr *= 1.0 - bu;
    vec2 bw = (vec2(hash(uBeat * 1.31 + 0.2), hash(uBeat * 2.17 + 0.6)) - 0.5) * vec2(2.0, 0.9); float near = exp(-dot(c - bw, c - bw) * (L == 3 ? 5.0 : 4.0)), blow = near * exp(-uBeatAge * 5.0) * uBuild;
    tp += bu * vec3(c * 0.13 * (0.3 + bg), -0.30 * bg * edge); tr += bu * vec3(L == 3 ? 0.0 : c.y, -c.x, 0) * (0.42 * bg + 0.05) * (L == 3 ? 2.0 : 1.0);
    float lean = min(uBuild * 2.5, 1.0); w = mix(w, 9.0, lean); wr = mix(wr, 9.0, lean);
    if (uBeatAge < dt * 1.5) { V.z -= 5.0 * near * uBuild * edge; W += vec3(L == 3 ? 0.0 : (c.y - bw.y), -(c.x - bw.x), h1 - 0.5) * vec3(7.0, 7.0, 1.5) * near * uBuild; }
    tr += (hash3(id * 7.0 + floor(uTime * 15.0)) - 0.5) * 0.035 * bu * bu * (L == 3 ? 0.4 : 1.0);
    // a long note parts the wall
    if (op < 0.5) { tp.x += sg * 0.13 * uHold * (1.0 - 0.75 * uSlow) * (L == 3 ? 1.0 : 0.8); tr.y += L == 3 ? sg * 0.7 * uHold * exp(-abs(c.x) * 2.0) : 0.0; }
    w = mix(w, 0.8, uQuiet); wr = mix(wr, 0.8, uQuiet); wz = w;
    if (f1 < 1.0 && slam < 1.0) { vec3 p1 = tp + (P - tp) * slam, r1 = tr + (R - tr) * slam; if (f1 + dt * bps / ld >= 1.0) { V = (tp - P) * 1.2; W = (tr - R) * 1.2; p1 = tp; r1 = tr; } else V = W = vec3(0); P = p1; R = r1; fixedBy = true; }
  }
  if (uKickAge < dt * 1.5 && !(st < 0.0 && !stays)) { V.z += (0.10 + 0.30 * h1) * uDrums * (1.0 - uSlow); W += (vec3(h2, h3, h1) - 0.5) * 0.9 * uDrums * (1.0 - uSlow) * (L == 3 ? 0.3 : 1.0); }   // every kick runs through the wall
  vec3 ww = vec3(w, w, wz);
  if (!fixedBy) for (int s = 0; s < 2; s++) { float d = dt * 0.5; V += ((tp - P) * ww * ww - 1.75 * ww * V) * d; P += V * d; W += ((tr - R) * wr * wr - 1.7 * wr * W) * d; R += W * d; }
  float an = length(R); vec4 Q = an < 1e-4 ? vec4(R * 0.5, 1.0) : vec4(R / an * sin(an * 0.5), cos(an * 0.5));
  oCol = k == 0 ? vec4(P, st) : k == 1 ? vec4(V, 0) : k == 2 ? vec4(R, 0) : k == 3 ? vec4(W, 0) : Q;
}
