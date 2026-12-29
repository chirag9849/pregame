// The rig itself: 7 rows of 4 steel frames on motors. One column per frame (0..27), column 31 = the operator.
// Lines: 0 place xyz + angle   1 roll, fan, lamp level, red   2 place at the start of the move   3 roll and fan at the start   4 cos and sin of angle and roll
// Line 3 also holds the time since the last kick on this frame and how hard it was. Column 30 = the band: line 0 frame of this kick, kicks so far, last kick age, snares so far
// line 1 colour of the song, last snare age   line 2 white of the drop, build (smooth), number of the colour, block of beats it belongs to
// Operator, line 0: formation, progress of the move, its length in s, beat it began   line 1: kind of section, age of the last drop, seed, sum of all lamps
out vec4 oCol;
const float H = 2.5;                       // half a frame, metres
const float DEG = 0.0174533;
vec4 at(int x, int y) { return texelFetch(uSim, ivec2(x, y), 0); }

// Two frames in a chain from (x0, y0) outwards, right-hand side; the left side is its mirror.
vec3 chain(float x0, float y0, float a1, float a2, bool inner) {
  a1 *= DEG; a2 *= DEG; vec2 d1 = vec2(cos(a1), sin(a1)), d2 = vec2(cos(a2), sin(a2)), p = vec2(x0, y0);
  return inner ? vec3(p + d1 * H, a1) : vec3(p + d1 * (2.0 * H + 0.12) + d2 * (H + 0.12), a2);
}
void pose(float form, int i, int s, float seed, out vec4 A, out vec2 B) {
  bool inner = s == 1 || s == 2; float side = s < 2 ? -1.0 : 1.0, r = float(i), alt = mod(r, 2.0) * 2.0 - 1.0, z = 1.0 + 3.0 * r, spin = 0.0; vec3 c; B = vec2(0.0, 0.05);
  if (form < 0.5) { c = chain(0.1, 7.6 + 0.35 * r, 0.0, 0.0, inner); B.x = 0.42; }                                                        // flat ceiling
  else if (form < 1.5) { c = chain(0.1, 5.6 + 0.45 * r, 20.0, 34.0, inner); B = vec2(0.42, 0.10); }                                     // wings up
  else if (form < 2.5) { c = chain(0.1, 7.2 - 1.6 * alt * 0.5 + 0.2 * r, 24.0 * alt, -24.0 * alt, inner); B.x = 0.46; }                   // trellis
  else if (form < 3.5) { c = inner ? vec3(4.0, 3.1, -90.0 * DEG) : vec3(7.4, 4.6, -90.0 * DEG); B.x = 0.45; B.y = 0.0; z += inner ? 0.0 : 1.5; }   // avenue of columns
  else if (form < 4.5) { c = chain(0.1, i == 2 ? 3.9 : 9.2 + 0.2 * r, i == 2 ? 0.0 : -5.0, i == 2 ? 14.0 : -12.0, inner); B.x = 0.30; }   // one row comes down alone
  else if (form < 5.5) { c = chain(0.1, 9.0 + 0.12 * r, -9.0, -26.0, inner); B = vec2(0.36, 0.09); }                                    // bow, for slow songs
  else if (form < 6.5) {                                                                                                      // the press: a square tunnel that sinks and narrows
    float k = uBuild; c = chain(0.1 - 1.5 * k, 6.4 - 1.5 * k - 0.10 * r * k, 0.0, -90.0, inner); B.y = 0.0;
    if (i == 2 && inner) { c = s == 1 ? vec3(0.0, mix(6.4, 3.15, k), 0.0) : vec3(2.6, 11.5, 0.0); if (s == 1) side = 1.0; B.x = 0.30; z = mix(2.5, 8.2, min(k * 1.3, 1.0)); }   // the red bar
  }
  else if (form < 7.5) { c = chain(0.02, 11.6, -37.0, -76.0, inner); B.x = 0.10; B.y = 0.03; }                                // cathedral
  else if (form < 8.5) { c = chain(0.1, 2.5 + 1.5 * r + 0.10 * r * r, 0.0, 0.0, inner); B.x = 1.05; B.y = 0.05; }                           // stair of light
  else { c = chain(0.0, 9.4, -45.0, -135.0, inner); spin = 9.0 * DEG * (r - 3.0); B.x = 0.25; }                               // turning diamonds
  c.x *= side; c.z *= side;
  if (spin != 0.0) { vec2 q = c.xy - vec2(0.0, 5.7); float k = cos(spin), l = sin(spin); c.xy = vec2(0.0, 5.7) + vec2(k * q.x - l * q.y, l * q.x + k * q.y); c.z += spin; }
  A = vec4(c.xy, z + (side < 0.0 && form > 5.5 && form < 6.5 && inner && i != 2 ? 0.45 : 0.0), c.z);
}

// A frame struck by a kick: it drops a hand and swings back on its cables.
float dip(vec4 K) { return -0.95 * K.w * exp(-3.0 * K.z) * sin(7.0 * K.z); }
float swing(vec4 K, int s) { return (s < 2 ? 0.10 : -0.10) * K.w * exp(-2.3 * K.z) * sin(6.0 * K.z); }
vec3 song(float n) { return n < 0.5 ? vec3(0.03, 0.15, 1.30) : n < 1.5 ? vec3(0.95, 0.03, 0.42) : n < 2.5 ? vec3(0.0, 0.50, 0.46) : vec3(0.34, 0.05, 1.20); }

void main() {
  int x = int(gl_FragCoord.x), y = int(gl_FragCoord.y); vec4 G = at(31, 0), M = at(31, 1); oCol = vec4(0.0);
  float spb = 60.0 / (uBpm < 40.0 ? 120.0 : uBpm);
  if (x == 31) {
    if (y > 1) return;
    float kind = uBuild > 0.12 ? 2.0 : uDrums > 0.5 && uDropAge < 34.0 && uSlow < 0.5 ? 3.0 : uDrums > 0.5 && uSlow < 0.5 ? 1.0 : 0.0;
    bool first = G.z == 0.0, bar = uBeat != floor(G.w + 0.5) && mod(uBeat, 4.0) < 0.5, drop = uDropAge < M.y - 0.05 && uDropAge < 0.5 && uGentle < 0.6;
    float since = mod(uBeat - G.w + 4096.0, 4096.0), age = G.y * G.z, len = kind > 2.5 ? 8.0 : kind > 0.5 ? 8.0 : 32.0, seed = M.z;
    bool turn = kind != M.x && kind != 2.0 && !(M.x == 2.0 && kind == 1.0 && uBuild > 0.05) && (bar || uBeatAge > 1.3 * spb) && age > 1.5, go = false; float f = G.x, dur = G.z;
    if (first) { f = uDrums > 0.5 ? 0.0 : 4.0; dur = 4.0; G.y = 9.0; go = false; kind = 0.0; }
    else if (drop) { go = true; f = 7.0; dur = 0.55; }
    else if (kind == 2.0 && G.x != 6.0) { go = true; f = 6.0; dur = 4.0 * spb; }
    else if (uQuiet < 0.5 && kind != 2.0 && (turn || bar && since >= (G.x == 7.0 && kind == 3.0 ? 16.0 : len) - 0.5 && age > G.z + 0.3 || kind == 0.0 && age > 22.0)) {
      go = true; seed = fract(seed * 7.13 + 0.377 + 0.01 * uBeatAge); float h = hash(seed * 91.7 + uBeat);
      f = kind == 3.0 ? 7.0 + floor(h * 3.0) : kind == 1.0 ? floor(h * 4.0) : h < 0.3 ? 4.0 : h < 0.6 ? 5.0 : h < 0.8 ? 1.0 : 0.0;
      if (kind == 3.0 && h > 0.93) f = 3.0; if (f == G.x) f = kind == 3.0 ? 7.0 + mod(f - 6.0, 3.0) : kind == 1.0 ? mod(f + 1.0, 4.0) : f == 4.0 ? 5.0 : 4.0;
      dur = kind == 0.0 ? 8.0 * spb : 4.0 * spb; if (kind == 0.0) dur = max(dur, 5.0);
    }
    if (y == 0) oCol = vec4(f, go ? 0.0 : G.y + uDt / max(dur, 0.1), dur, go ? uBeat : G.w);
    else { float sum = 0.0; for (int k = 0; k < 28; k++) sum += at(k, 1).z; oCol = vec4(turn || go || first ? kind : M.x, uDropAge, seed, sum / 28.0); }
    return;
  }
  if (x == 30) {
    vec4 K = at(30, 0), C = at(30, 1), W = at(30, 2); bool first = G.z == 0.0;
    if (y == 0) { bool hit = uKickAge < K.z - 0.005 && K.z > 0.18;   // the next frame: other side, two or three rows away, among the five rows nearest to the camera
      if (hit) { float h = hash(K.y * 3.7 + M.z * 31.0), near = uView > 2.5 ? 2.0 : 0.0, row = near + mod(floor(K.x / 4.0) - near + 7.0 + floor(h * 2.0), 5.0), out_ = step(0.55, fract(h * 17.0)); K.x = row * 4.0 + (mod(K.x, 4.0) < 1.5 ? 2.0 + out_ : 1.0 - out_); K.y = mod(K.y + 1.0, 4096.0); }
      oCol = vec4(K.x, K.y, uKickAge, mod(K.w + (uSnareAge < C.w - 0.005 ? 1.0 : 0.0), 4096.0)); }
    else if (y == 1) oCol = vec4(first ? song(W.z) : mix(C.rgb, song(W.z), 1.0 - exp(-0.5 * uDt)), uSnareAge);
    else if (y == 2) { float b = floor(uBeat / 384.0), n = first ? floor(hash(uViewSeed) * 4.0) : b != W.w ? mod(W.z + 1.0 + floor(hash(b + M.z) * 3.0), 4.0) : W.z; oCol = vec4(max(uWhite, W.x * exp(-1.1 * uDt)), uDropAge < 0.5 ? 0.0 : mix(W.y, uBuild, 1.0 - exp(-4.0 * uDt)), n, b); }
    return;
  }
  if (x > 27) return;
  int i = x / 4, s = x - 4 * i; float r = float(i); bool inner = s == 1 || s == 2; vec4 A0 = at(x, 0), B0 = at(x, 1);
  if (y == 4) { oCol = vec4(cos(A0.w), sin(A0.w), cos(B0.x), sin(B0.x)); return; }
  float live = (1.0 - uQuiet) * (1.0 - smoothstep(0.1, 0.4, uBuild)), nod = 0.26 * sin(uBeatPhase * PI * 0.125 + r * 0.55) * (1.0 - uSlow) * uDrums + (0.12 * uSlow + 0.45 * uHold) * sin(uTime * 0.55 - r * 0.8); nod *= live * (G.x == 8.0 ? 0.5 : 1.0);
  vec4 K = at(x, 3); bool struck = at(30, 0).z < K.z && at(30, 0).z < 0.1 && int(at(30, 0).x + 0.5) == x; float tilt = 0.30 * K.w * exp(-2.0 * K.z) * sin(5.0 * K.z);
  if (y == 2) { oCol = G.y <= 0.0 ? A0 - vec4(0.0, dip(K), 0.0, swing(K, s)) : at(x, 2); return; }
  if (y == 3) { oCol = vec4(G.y <= 0.0 ? vec2(B0.x - nod - tilt, B0.y) : K.xy, struck ? 0.0 : K.z + uDt, struck ? (1.0 - 0.75 * uSlow) * (1.0 - uQuiet) * (1.0 - smoothstep(0.1, 0.3, uBuild)) * (1.0 - 0.5 * uGentle) : K.w); return; }
  vec4 A, F = G.y <= 0.0 ? A0 : at(x, 2); vec2 B, FB = G.y <= 0.0 ? B0.xy : at(x, 3).xy; pose(G.x, i, s, M.z, A, B);
  // Motors: slow start, slow stop. The rows leave one after the other and the last one lands on the bar line; then the steel rocks a little on its cables.
  float lag = 0.38 * (fract(M.z * 3.7) < 0.5 ? r : 6.0 - r) / 6.0; if (G.x == 7.0 && G.z < 1.0) lag = 0.3 * r / 6.0;
  float p = sat((G.y - lag) / 0.62), e = p * p * p * (p * (6.0 * p - 15.0) + 10.0), after = max(G.y - lag - 0.62, 0.0) * G.z, rock = G.y > lag + 0.62 ? exp(-2.6 * after) * sin(8.5 * after) : 0.0;
  vec4 D = A - F; if (F.z < 0.5) { D = vec4(0.0); F = A; FB = B; }
  vec4 now = F + D * e; now.w += clamp(D.w, -1.0, 1.0) * 0.05 * rock + clamp(D.y, -3.0, 3.0) * 0.006 * rock * (s < 2 ? 1.0 : -1.0); now.y += clamp(D.y, -5.0, 5.0) * 0.035 * rock;
  now.y += dip(K); now.w += swing(K, s); if (y == 0) { oCol = now; return; }
  if (y != 1) return;
  vec2 b = mix(FB, B, e); float roll = b.x + nod + tilt;
  // Who is lit: his lamp groups, each on its own part of the rig. The row of the beat carries the stage group and walks through the depth.
  float step_ = floor(uBeat), row = abs(mod(step_ + floor(M.z * 7.0), 12.0) - 6.0), side = s == 0 ? uLeft : s == 3 ? uRight : uTop, on = abs(r - row) < 0.5 ? 1.0 : abs(r - row) < 1.5 ? 0.35 : 0.12;
  float par = mod(r + step_, 2.0) < 0.5 ? 1.0 : 0.22, full = smoothstep(0.2, 0.7, uDrop) * exp(-0.25 * max(uDropAge - 2.0, 0.0));
  float I = max(max(uStage * mix(on, 1.0, 0.6 * full), side * mix(par, 1.0, full)), max(uBack * smoothstep(3.5, 5.5, r), uStreak * step(0.72, hash(vec2(float(x), uStreakSeed * 13.7)))));
  I = max(I, uDropAge < 8.0 ? 0.95 * uDrop * exp(-0.30 * uDropAge) : 0.0);
  I = max(I, 1.6 * K.w * exp(-4.0 * K.z) * step(0.001, K.w));   // the frame of this kick
  float idle = (0.24 + 0.24 * uEnergy) * (1.0 - 0.85 * uQuiet) + 0.22 * (0.5 + 0.5 * sin(uTime * 0.45 - r * 0.9 + (inner ? 0.0 : 1.2))) * max(uSlow, 1.0 - uDrums) * (1.0 - uQuiet) * smoothstep(0.02, 0.2, uLevel) + 0.38 * uHold;
  if (M.x == 3.0) idle = max(idle, 0.24 * uDrums);
  if (G.x == 4.0) { idle *= i == 2 ? 2.0 : 0.85; if (i == 2) I = max(I, 0.60 * (1.0 - uQuiet) * smoothstep(0.02, 0.2, uLevel)); }
  I = max(I, idle);
  // The build: lamp after lamp dies, back to front, until one red bar is left, pumping.
  float k = uBuild; bool bar = i == 2 && s == 1; float die = smoothstep(0.30, 0.36, k - 0.05 * (6.0 - r) * 1.0 + (inner ? 0.0 : 0.08)); I *= 1.0 - (bar ? 0.0 : die);
  float red = bar ? smoothstep(0.15, 0.35, k) : 0.0; red = uDropAge < 0.6 ? 0.0 : max(red, B0.w - uDt * 1.5);
  if (bar) I = max(I, red * (0.75 + 0.75 * max(uFlash, uKick * 0.5)));
  float fall = exp(-uDt * mix(6.5, 2.2, uSlow)); I = max(I, B0.z * fall);
  oCol = vec4(roll, b.y, min(I, 1.6), red);
}
