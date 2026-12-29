// The motors. Everything that hangs in the hall is a damped spring here, and every light beam is really bounced: lamp, disc, disc, wall.
// rows: 0 disc place  1 its speed  2 disc normal (w rim light)  3 its speed  4 lamp place (w beam light)  5 6 7 where the beam lands (w disc it hit, -1 room, -2 unused)
//       8 halo and shared state  9 camera (w of the second: the view)  10 last landing point of every beam and its light
//       16..25 the same rows one frame ago: the picture is drawn from these, so that it agrees with the tiles
//       32..58 tiles: which beam pieces (r g b) and mirrors (a) can touch a 40 pixel tile, one bit each  59..85 the same for the wet floor
//       more in w: row 1 number of the kick that last turned this disc, row 3 snare flare
in vec2 vUv; out vec4 oCol;
const int N = 24; const vec3 C = vec3(0.0, 9.6, 18.0); const float DR = 1.12;
vec4 S(int x, int y) { return texelFetch(uSim, ivec2(x, y), 0); }
float clk() { return uBeatPhase + 0.12 * uTime; }

void camera(out vec3 ro, out vec3 at, out float f, out float roll) {
  float s = uViewSeed * 6.283, a = min(uViewAge, 40.0), side = uViewSeed > 0.5 ? 1.0 : -1.0; roll = 0.0;
  if (uView < 0.5) { ro = vec3(1.1 * sin(uTime * 0.05), 2.3 + 0.4 * sin(uTime * 0.037), -6.5 + 0.03 * a); at = vec3(0.0, 8.4, 18.0); f = 1.12; }                                        // on the floor, looking down the nave
  else if (uView < 1.5) { float w = s + 0.035 * uTime; ro = vec3(2.2 * cos(w), 1.3, 17.0 + 2.2 * sin(w)); at = vec3(0.0, 12.0, 18.0); f = 0.52; roll = 0.03 * uTime + s; }                // flat on the back under the halo
  else if (uView < 2.5) { ro = vec3(side * (9.0 - 0.03 * a), 9.0 + 0.5 * sin(uTime * 0.06), 7.6 + 0.05 * a); at = vec3(-side * 0.4, 8.8, 17.0); f = 0.66; roll = side * 0.05; }        // among the mirrors
  else { ro = vec3(side * (7.0 - 0.04 * a), 16.6, 1.5); at = vec3(-side * 0.3, 8.4, 18.5); f = 0.92; roll = -side * 0.06; }                                                               // from the crane, looking down
}
const int SEQ[16] = int[16](0, 2, 1, 3, 1, 3, 0, 2, 3, 1, 2, 0, 3, 1, 3, 2);   // which group a kick turns: 0 left 1 right 2 low 3 high, never the same twice, never left straight after right
bool kicked() { vec4 k = S(8, 8); return uKickAge < k.y - 0.001 && k.z > 0.25; }
int group(int i, vec3 u, vec3 v) { vec3 p = S(i, 0).xyz; float x = dot(p, u), y = dot(p, v); int a = 0, b = 0; for (int k = 0; k < N; k++) { vec3 q = S(k, 0).xyz; if (dot(q, u) < x) a++; if (dot(q, v) < y) b++; } return a < 7 ? 0 : a > 16 ? 1 : b < 12 ? 2 : 3; }
vec3 zone(float p, int i, float sw) {   // where the group of kick p throws its light: a fan on the floor, a wall, the far end or the roof
  vec3 Z[8] = vec3[8](vec3(0, 0, 9), vec3(-10.5, 13, 20), vec3(10.5, 13, 20), vec3(0, 13, 55), vec3(-7, 0, 21), vec3(7, 0, 21), vec3(0, 18.4, 13), vec3(0, 0, 36)); vec3 h = hash3(p * 7.3 + 1.0) - 0.5;
  return Z[int(mod(p * 3.0 + floor(p / 8.0), 8.0))] + normalize(h * vec3(1.0, 0.5, 1.0)) * (fract(float(i) * 0.618) - 0.5) * mix(7.0, 18.0, hash(p + 5.0)) + 1.3 * vec3(sin(sw * 2.0 + p), 0.0, cos(sw * 1.6 + p));
}
bool near(vec3 rd, float k, vec3 a, vec3 b, float R) {   // can a cone (axis rd, slope k) come within R of the line a-b
  float ta = dot(a, rd), tb = dot(b, rd); if (ta < 0.0 && tb < 0.0) return false; vec3 a0 = a; if (ta < 0.0) a = mix(a, b, ta / (ta - tb)); if (tb < 0.0) b = mix(a0, b, ta / (ta - tb));
  vec3 u = b - a; float L = length(u); if (L < 1e-3) return false; u /= L; float A = dot(a, rd), B = dot(u, rd); vec3 p = a - rd * A, q = u - rd * B; float q2 = max(dot(q, q), 1e-6), s0 = -dot(p, q) / q2, m2 = max(dot(p, p) - s0 * s0 * q2, 0.0), e = q2 - k * k * B * B;
  float s = clamp(s0 + sign(B) * (e > 1e-6 ? k * abs(B) * sqrt(m2 / (q2 * e)) : 1e3), 0.0, L); return length(p + q * s) < R + k * (A + B * s) + 0.05;
}
vec4 tile(int x, int y) {
  bool wet = y >= 27; if (wet) y -= 27; vec4 R = S(0, 9); vec2 p = vec2(((float(x) + 0.5) / 48.0 - 0.5) * 16.0 / 9.0, (float(y) + 0.5) / 27.0 - 0.5); vec3 rd = normalize(S(1, 9).xyz * R.w + S(2, 9).xyz * p.x + S(3, 9).xyz * p.y);
  float k = 0.0275 / max(R.w, 0.1) + (wet ? 0.045 : 0.0); vec3 m = vec3(1.0, wet ? -1.0 : 1.0, 1.0); vec4 o = vec4(0); float bit = 1.0; if (wet && rd.y > k) return o;
  for (int i = 0; i < N; i++) {
    vec3 a = S(i, 4).xyz * m - R.xyz; vec4 b = S(i, 5), c = S(i, 6), d = S(i, 7); b.xyz = b.xyz * m - R.xyz; c.xyz = c.xyz * m - R.xyz; d.xyz = d.xyz * m - R.xyz;
    if (near(rd, k, a, b.xyz, 1.0)) o.x += bit; if (c.w > -1.5 && near(rd, k, b.xyz, c.xyz, 1.0)) o.y += bit; if (c.w > -1.5 && d.w > -1.5 && near(rd, k, c.xyz, d.xyz, 1.0)) o.z += bit;
    vec3 q = S(i, 0).xyz * m - R.xyz; float t = dot(q, rd); if (t > -1.8 && length(q - rd * t) < 1.8 + k * max(t, 0.0)) o.w += bit; bit *= 2.0;
  }
  return o;
}
vec3 formation(int k, int i, float c) {
  float fi = float(i);
  if (k == 0) { float x = float(i % 6) - 2.5, z = float(i / 6) - 1.5; return vec3(x * 2.75, 1.3 * sin(x * 0.9 + z * 0.8 + c * 0.35), z * 3.3); }
  if (k == 1) { bool q = i < 8; float a = q ? fi / 8.0 * 2.0 * PI : (fi - 8.0) / 16.0 * 2.0 * PI; a += (q ? 0.04 : -0.025) * c; float r = q ? 3.1 : 6.6; return vec3(r * cos(a), 1.1 * sin(2.0 * a + 0.3 * c), r * sin(a)); }
  if (k == 2) { float j = float(i / 2), d = i % 2 == 0 ? -1.0 : 1.0; return vec3(d * (0.9 + 0.62 * j), -2.4 + 0.52 * j + 0.3 * sin(c * 0.4 - j * 0.5), -5.0 + 1.05 * j); }
  if (k == 3) { float a = fi / 24.0 * 4.0 * PI + 0.06 * c; return vec3(5.2 * cos(a), (fi / 23.0 - 0.5) * 10.0, 5.2 * sin(a)); }
  float x = float(i % 8) - 3.5, y = float(i / 8) - 1.0; return vec3(x * 2.35, y * 2.9 + 0.35 * sin(x + 0.4 * c), 0.22 * x * x - 2.0);
}
vec3 lampPos(int i) { float d = i % 2 == 0 ? -1.0 : 1.0; int j = i / 2; return j % 2 == 0 ? vec3(d * 7.6, 0.35, -2.0 + 1.55 * float(j)) : vec3(d * 10.2, 8.8, -3.0 + 1.6 * float(j)); }
void eyeBasis(vec3 ax, out vec3 u, out vec3 v) { u = normalize(cross(abs(ax.y) > 0.95 ? vec3(0, 0, 1) : vec3(0, 1, 0), ax)); v = cross(ax, u); }
vec3 bounce(vec3 ro, vec3 rd, int skip, out int id) {
  vec3 t3 = (mix(vec3(-10.5, 0.0, -10.0), vec3(10.5, 18.4, 62.0), step(0.0, rd)) - ro) / (rd + vec3(equal(rd, vec3(0))) * 1e-5); float t = min(t3.x, min(t3.y, t3.z)); id = -1;
  for (int k = 0; k < N; k++) { if (k == skip) continue; vec3 p = S(k, 0).xyz, n = S(k, 2).xyz; float dn = dot(rd, n), h = dot(p - ro, n) / (abs(dn) < 1e-4 ? 1e-4 : dn); if (h > 0.05 && h < t) { vec3 q = ro + rd * h - p; if (dot(q, q) < DR * DR) { t = h; id = k; } } }
  if (id < 0) { // on through the gaps between pillars and girders to the wall behind
    vec3 b = ro + rd * t; float z = mod(b.z, 7.0); if (abs(b.x) > 10.4 && z > 1.5 && (b.y < 7.3 || b.y > 8.4)) { vec2 yl = b.y < 7.3 ? vec2(0.0, 7.3) : vec2(8.4, 18.4); float e = rd.y > 0.0 ? (yl.y - b.y) / max(rd.y, 1e-4) : (yl.x - b.y) / min(rd.y, -1e-4); t += min(5.0 / max(abs(rd.x), 1e-3), max(e, 0.0)); }
    else if (b.y > 18.3 && z > 1.0) t += min(1.6 / max(rd.y, 1e-3), 6.0); }
  return ro + rd * t;
}
void main() {
  int i = int(gl_FragCoord.x), y = int(gl_FragCoord.y); oCol = vec4(0); if (y >= 32) { oCol = tile(i, y - 32); return; } if (i >= N) return;
  if (y >= 16) { oCol = y < 26 ? S(i, y - 16) : vec4(0); return; }
  if (y == 10) { vec4 q = S(i, 5); if (q.w > -0.5) { q = S(i, 6); if (q.w > -0.5) q = S(i, 7); } oCol = vec4(q.xyz, S(i, 4).w); return; }
  float dt = clamp(uDt, 0.001, 0.04), c = clk(), fi = float(i); bool fresh = S(0, 8).w < 0.5, cut = fresh || uViewAge < dt * 1.5;
  vec3 ro, at; float f, roll; camera(ro, at, f, roll); float fl = S(7, 8).w;
  vec4 g = S(4, 8); float eye = g.x, open = g.y, ang = g.z;
  float calm = max(uSlow, uCalm);
  vec3 cw = normalize(at - ro), cu = normalize(cross(vec3(0, 1, 0), cw)), cv = cross(cw, cu); cu = cu * cos(roll) + cv * sin(roll); cv = cross(cw, cu);
  bool kk = kicked(); float K = S(8, 8).x + (kk ? 1.0 : 0.0); bool sn = uSnareAge < S(8, 8).w - 0.001 && S(9, 8).y > 0.30; float Q = S(9, 8).x + (sn ? 1.0 : 0.0);
  float amp = max(max(uStage, uTop), max(max(uLeft, uRight), 0.8 * uBack)), drv = uDrums * (1.0 - uQuiet) * mix(1.0, 0.6, calm);
  if (y == 9) {
    vec3 w = cw, u = cu, v = cv;
    oCol = i == 0 ? vec4(ro, f) : i == 1 ? vec4(w, uView) : i == 2 ? vec4(u, 0) : i == 3 ? vec4(v, 0) : vec4(0); return;
  }
  vec3 ax = normalize(ro - C), eu, ev; float far = length(ro - C); if (uView > 1.5) { ax = normalize(mix(ax, normalize(vec3(0.0, 1.0, -7.0) - C), uView > 2.5 ? 0.8 : 1.0)); far = 26.0; }   // two views see the eye from the side
  eyeBasis(ax, eu, ev);
  if (y == 8) {
    vec3 rc = C + vec3(0.0, 2.6 + 1.2 * sin(c * 0.11), 0.0); float q = floor(c / 8.0), az = 6.283 * hash(q + 3.0), tl = mix(0.22, 0.75, hash(q + 9.0)) * mix(1.0, 0.6, calm);
    vec3 rn = normalize(vec3(sin(tl) * cos(az), -cos(tl), -abs(sin(tl) * sin(az)) - 0.25)); float e = smoothstep(0.05, 0.9, eye); rc = mix(rc, C + ax * 2.2 * open, e); rn = normalize(mix(rn, ax, e));
    float w = mix(mix(1.5, 0.9, calm), 4.0, e); vec3 P = S(0, 8).xyz, V = S(2, 8).xyz, n = S(1, 8).xyz, nv = S(3, 8).xyz; if (cut) { P = rc; V = vec3(0); n = rn; nv = vec3(0); }
    V += dt * (w * w * (rc - P) - 2.0 * w * V); P += dt * V; nv += dt * (w * w * (rn - n) - 2.0 * w * nv); n = normalize(n + dt * nv);
    if (i == 0) oCol = vec4(P, 1); if (i == 1) oCol = vec4(n, 0); if (i == 2) oCol = vec4(V, 0); if (i == 3) oCol = vec4(nv, 0);
    if (i == 4) { // eye: how far everything has lined up. open: the light is through
      float hit = uDropAge < 15.0 ? 1.0 : 0.0, want = max(smoothstep(0.12, 0.60, uBuild), hit * (1.0 - smoothstep(7.5, 9.5, uDropAge)));
      eye += (want - eye) * (1.0 - exp(-dt * (want > eye ? 2.2 : 1.1))); if (uDropAge < 0.1) eye = 1.0;
      float o = uDropAge < 9.0 ? 1.0 - 0.55 * smoothstep(2.0, 9.0, uDropAge) : 0.0; open += (o - open) * (1.0 - exp(-dt * (o > open ? 25.0 : 1.5)));
      ang += dt * (0.10 + 0.5 * uBuild * eye + 0.30 * open * (0.6 + 0.8 * uKick)); oCol = vec4(eye, open, mod(ang, 2.0 * PI), 1); }
    if (i == 7) oCol = vec4(ax, max(uFlash, S(7, 8).w * exp(-dt * (uDropAge < 2.0 ? 3.0 : 6.0))));   // w: the flash, slow to fall, so a fast strobe does not blink the whole picture
    if (i == 8) oCol = vec4(mod(K, 4096.0), uKickAge, kk ? 0.0 : S(8, 8).z + dt, uSnareAge);
    if (i == 9) oCol = vec4(mod(Q, 4096.0), sn ? 0.0 : S(9, 8).y + dt, 0, 0);
    if (i == 10) { vec2 e = vec2(0); for (int k = 0; k < N; k++) e[k % 2] += S(k, 4).w / 12.0; oCol = vec4(e, 0, 0); }   // how much light of each colour is in the hall
    if (i == 5 || i == 6 || i == 11) { // the rings stay amber; the beams take two colours at a time, new ones every 32 beats; white for a moment when the drop opens
      vec3 A = vec3(1.0, 0.36, 0.085); int q = int(mod(floor(uBeat / 32.0) * 5.0, 6.0));
      vec3 B = q == 0 ? vec3(0.04, 0.62, 1.0) : q == 1 ? vec3(0.04, 1.0, 0.36) : q == 2 ? vec3(0.09, 0.27, 1.0) : q == 3 ? vec3(1.0, 0.05, 0.07) : q == 4 ? vec3(0.02, 0.95, 0.70) : vec3(0.52, 0.15, 1.0);
      vec3 D = q == 0 ? vec3(1.0, 0.07, 0.48) : q == 1 ? vec3(0.50, 0.17, 1.0) : q == 2 ? vec3(1.0, 0.16, 0.50) : q == 3 ? vec3(0.32, 0.76, 1.0) : q == 4 ? vec3(1.0, 0.09, 0.32) : vec3(0.03, 0.90, 0.75);
      vec3 t = i == 5 ? A : i == 6 ? B : D; if (i != 5) { t = mix(t, vec3(lum(t) + 0.2), 0.25 * calm); if (uDropAge < 0.15) t = mix(t, vec3(1.0), 0.5); }
      vec3 o2 = S(i, 8).rgb; oCol = vec4(fresh ? t : mix(o2, t, 1.0 - exp(-dt * (uDropAge < 3.0 ? 9.0 : 1.2))), 1); }
    return;
  }
  // where this disc wants to be
  bool in8 = i < 8; float ea = (in8 ? fi / 8.0 : (fi - 7.5) / 16.0) * 2.0 * PI + (in8 ? ang : -ang * 0.6), er = (in8 ? 3.05 : 5.75) * (1.0 + 0.10 * open * uKick + 0.10 * open);
  vec3 radial = eu * cos(ea) + ev * sin(ea), ep = C + radial * er;
  int k = int(floor(hash(floor((c - 0.12 * fi) / 32.0) + 2.0) * 4.99)); vec3 fp = C + formation(k, i, c); fp.y += 1.4 * uHold * sin(fi * 0.55 - uTime * 0.9);
  vec3 want = mix(fp, ep, smoothstep(0.0, 0.7, eye));
  // and how it is tilted: a wave of slow swings; in the build they all find one focus; open, a fan round the viewer
  vec3 L = lampPos(i), P = S(i, 0).xyz, n = S(i, 2).xyz;
  float sw = c * PI / 8.0 * mix(1.0, 0.5, calm), tilt = mix(0.42, 0.26, calm) * (1.0 - uQuiet * 0.7);
  vec3 lean = normalize(vec3(0, -1, 0) + 0.55 * normalize(vec3(ro.x, 0.0, ro.z - 2.0) - vec3(C.x, 0, C.z))), wn = normalize(lean + tilt * vec3(sin(sw + 0.45 * fp.x), 0.0, 0.8 * sin(sw * 0.75 + 0.5 * fp.z + 1.0)));
  // a kick turns one group to a new place; at the drop it also gives the whole fan a new shape: star, tunnel, swirl, two rings
  bool turn = kk && (calm < 0.5 || mod(K, 4.0) < 0.5) && group(i, cu, cv) == SEQ[int(mod(K, 16.0))]; float pose = turn ? K : S(i, 1).w, mine = pose == K ? 1.0 : 0.0; int shape = int(mod(K, 4.0)); vec3 tang = cross(ax, radial);
  vec3 fan = shape == 0 ? radial * 10.0 : shape == 1 ? radial * 3.2 : shape == 2 ? radial * 5.0 + tang * 8.0 : radial * (i % 2 == 0 ? 4.0 : 13.0) - tang * 3.0;
  vec3 T = mix(C + ax * 5.0, C + ax * (far + 2.0) + fan + radial * 1.2 * sin(sw * 2.0 + fi * 1.57), open), en = normalize(normalize(T - P) + normalize(L - P)), zn = normalize(normalize(zone(pose, i, sw) - P) + normalize(L - P));
  if (dot(zn, n) < 0.0) zn = -zn; if (dot(wn, n) < -0.2 && drv < 0.5) wn = -wn; wn = normalize(mix(dot(wn, zn) < 0.0 ? -wn : wn, zn, drv)); if (dot(en, wn) < 0.0) wn = -wn;
  en = normalize(en + 0.4 * (1.0 - smoothstep(0.2, 0.75, eye)) * vec3(sin(sw * 3.0 + fi), cos(sw * 3.0 + fi * 1.7), 0.0));
  vec3 nt = normalize(mix(wn, en, smoothstep(0.1, 0.8, eye))); if (dot(nt, n) < 0.0) nt = -nt;   // a mirror has two sides: take the shorter way round
  vec3 V = S(i, 1).xyz, nv = S(i, 3).xyz;
  if (cut) { P = want; V = vec3(0); n = nt; nv = vec3(0); }
  float w = mix(mix(1.7, 0.9, calm), 5.0, eye), wr = mix(mix(3.0, 20.0, drv * (1.0 - calm)), mix(9.0, 20.0, open), eye);
  if (y < 2) { V += dt * (w * w * (want - P) - 2.0 * w * V); P += dt * V; oCol = y == 0 ? vec4(P, 1) : vec4(V, pose); return; }
  if (y < 4) {
    nv += dt * (wr * wr * (nt - n) - 1.7 * wr * nv); n = normalize(n + dt * nv); if (y == 3) { float z = S(i, 3).w * exp(-dt * 9.0); if (sn && hash(vec2(fi * 2.3, Q)) < 0.15) z = (0.5 + 0.6 * sat(amp)) * (1.0 - uQuiet) * mix(1.0, 0.3, calm); oCol = vec4(nv, z); return; }
    float r = 0.14 + 0.10 * drv * mine + 1.1 * mine * amp + 0.10 * amp + 0.35 * uHold + 0.35 * eye * (1.0 - open) + open * (0.12 + 0.75 * mine + 0.7 * fl * sat(1.0 - uDropAge));   // open: the group of this kick stands out
    r *= mix(1.0, i == 9 ? 0.8 : 0.05, uQuiet); float o = S(i, 2).w; oCol = vec4(n, fresh ? r : r > o ? mix(o, r, 0.7) : mix(o, r, 1.0 - exp(-dt * 7.0))); return;
  }
  if (y == 4) {
    float bar4 = floor(c / 8.0), sel = step(hash(vec2(fi * 3.1, bar4)), mix(0.5, 0.36, calm)), hitSel = step(hash(vec2(fi * 1.7, floor(uBeat / 2.0) + 7.0)), 0.4);
    float r = mix(0.26 * sel + 0.8 * hitSel * amp, 0.13 + 0.30 * mine + mine * amp + 0.08 * amp, drv) + 0.6 * uStreak * step(hash(vec2(fi, uStreakSeed * 17.0)), 0.2) + 0.45 * uHold * sel;
    r = mix(r, max(0.6 * r, step(fract(fi * 0.381966), uBuild * uBuild * 1.3) * (0.10 + 0.20 * uBuild + 0.3 * amp)), eye * (1.0 - open)); r = mix(r, 0.16 + mine * (0.50 + 0.80 * max(amp, fl)) + fl * mix(0.45, 0.08, sat(uDropAge)), open);
    r = mix(r, i == 9 ? 0.22 : 0.0, uQuiet); float o = S(i, 4).w; oCol = vec4(L, fresh ? r : r > o ? mix(o, r, 0.75) : mix(o, r, 1.0 - exp(-dt * 6.0))); return;
  }
  if (y < 8) {
    vec3 a = L, d = normalize(P - L); int id = -3, last = -1; vec3 b = a; oCol = vec4(0, 0, 0, -2);
    for (int s = 5; s <= y; s++) { if (id == -1) return; b = bounce(a, d, last, id); if (id >= 0) { vec3 m = S(id, 2).xyz; d = reflect(d, m); last = id; } a = b; }
    oCol = vec4(b, float(id));
  }
}
