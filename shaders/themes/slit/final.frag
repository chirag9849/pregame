// The whole picture is drawn here and not in scene.frag, because this step always runs at the size of the projector: the lines stay sharp at every quality setting.
in vec2 vUv; out vec4 oCol;
const vec3 WHITE = vec3(1.0, 0.965, 0.90);
vec4 A, B, C, D, E, F, G; float px, wid, clk, open, build, hold, bt, lid, tint; vec3 DEEP, EDGE;   // clk steps on the kick
// step of a side (0 = kick, 1 = its answer on the snare): from, to, how far on the way
vec3 way(int side) { float k = ceil(clk) - 1.0; return side == 0 ? vec3(k, k + 1.0, clk - k) : vec3(D.z, E.x, E.y); }
// a line of half width w, seen by a pixel of half size e: exact cover, so it is sharp at any size
float line(float d, float w, float e) { return sat((min(d + e, w) - max(d - e, -w)) / (2.0 * e)); }
float ease(float x) { x = sat(x); return x * x * (3.0 - 2.0 * x); }
// Two pure colours that are each other's opposite.
void pair(float k, out vec3 a, out vec3 b) { k = mod(k, 3.0);
  if (k < 1.0) { a = vec3(0.0, 0.035, 1.0); b = vec3(1.0, 0.38, 0.0); } else if (k < 2.0) { a = vec3(0.0, 0.62, 0.20); b = vec3(1.0, 0.0, 0.36); } else { a = vec3(0.34, 0.0, 1.0); b = vec3(1.0, 0.60, 0.0); } }
// a thin pure colour right beside a white line, on the side that has no white light
float rim(float o, float w, float e) { return tint * line(o + 1.55 * w, 0.55 * w, e); }
// ---- 0: the slit ----------------------------------------------------------------------------------------------------
// The light that comes through the wall at w. e = softness, floorly = 1 on the floor.
vec2 place(int j, float n) {   // where slit j stands (0 = middle of the wall) and how much it leans, in layout n
  const vec4 X[6] = vec4[6](vec4(0.10, 0.22, 0.46, 0.80), vec4(0.40, 0.46, 0.52, 0.58), vec4(0.07, 0.12, 0.66, 0.74), vec4(0.16, 0.38, 0.60, 0.82), vec4(0.05, 0.10, 0.15, 0.20), vec4(0.30, 0.62, 0.70, 0.78));
  const float T[6] = float[6](0.0, 0.16, 0.0, -0.10, 0.10, 0.0); int k = int(mod(n + 2.0 * floor(n / 6.0), 6.0)); return vec2(X[k][j], T[k]);
}
vec3 slits(vec2 w, float e, float floorly) {
  vec3 c = vec3(0.0); float block = mod(floor(A.x / 32.0), 3.0), wave = hold * 0.022 * sin(w.y * 7.0 - B.y * 2.2) * (1.0 - open);
  float b1 = ease(build * 3.0), b2 = ease(build * 3.0 - 1.0), b3 = ease(build * 3.0 - 2.0), tight = 1.0 - 0.72 * build * build;
  float stand = 1.0 - ease(lid * 1.15);
  // lying down: one sheet that sinks from the ceiling to the floor, with a slow wave in it
  if (lid > 0.01) {
    for (int j = 0; j < 2; j++) {
      float y0 = j == 0 ? 0.40 - 0.24 * (0.5 - 0.5 * cos(D.y * 0.23)) : 0.03 - 0.10 * sin(D.y * 0.19), sg = j == 0 ? 1.0 : -1.0, s = (0.018 + 0.05 * hold) * sin(w.x * 2.6 + sg * B.y * 0.55 + 2.0 * float(j)) * sin(w.x * 1.1 - sg * B.y * 0.23), dy = w.y - y0 - s;
      float reach = 1.02 * ease(lid * 1.15 - 0.15 * float(j)), len = smoothstep(reach, reach - 0.05, abs(w.x));
      c = max(c, WHITE * len * (line(dy, wid, e) * 2.1 + (1.0 - floorly) * step(dy, 0.0) * exp(dy / 0.075) * (0.05 + 0.10 * bt + 0.10 * hold)));
    }
  }
  // four slits on one side jump to a new layout on every kick; the four on the other side answer with its mirror picture on the snare
  float flip = mod(floor(clk / 16.0), 2.0) < 1.0 ? -1.0 : 1.0;
  if (stand > 0.01) for (int i = 0; i < 8; i++) {
    float f = float(i), m4 = mod(f, 4.0), sx = f < 4.0 ? -1.0 : 1.0, s2 = m4 < 2.0 ? -1.0 : 1.0, s3 = mod(f, 2.0) < 1.0 ? -1.0 : 1.0, hit = f < 4.0 ? E.z : E.w; vec3 me = way(i / 4);
    vec2 l0 = place(i % 4, me.x), l1 = place(i % 4, me.y), lx = mix(l0, l1, me.z);
    float x = mix(sx * flip * lx.x, tight * (0.40 * sx + 0.20 * b2 * s2 + 0.10 * b3 * s3), b1), lean = -sx * flip * lx.y * (1.0 - b1), th = 1.0 + 0.9 * hit, on = 1.0;
    // the drop: the wall opens into a row of slits that walks outwards and rocks, one step on every kick
    float n = m4 + fract(clk), xo = sx * (0.055 * exp(0.80 * n) - 0.02);
    x = mix(x, xo, open); lean = mix(lean, sx * 0.045 * n * cos(PI * clk), open); th = mix(th, (0.55 + 0.50 * n) * (1.0 + 0.5 * E.z), open); on = mix(1.0, smoothstep(0.0, 0.6, n), open);
    vec2 q = rot(lean) * (w - vec2(x, 0.0)); float d = q.x + wave, side = x >= 0.0 ? 1.0 : -1.0, o = d * side, up = exp(-3.0 * (w.y - 0.05) * (w.y - 0.05));
    c = max(c, WHITE * on * stand * (line(d, wid * th, e) * 2.1 + (1.0 - floorly) * step(0.0, o) * exp(-o / mix(0.10, 0.02 + 0.17 * abs(x), open)) * up * (1.0 - 0.6 * tint) * (0.02 + 0.05 * bt + 0.13 * mix(hit, bt, open) + 0.10 * hold)));
    if (tint > 0.01) c += on * stand * (EDGE * 1.8 * rim(o, wid * th, e) + (1.0 - floorly) * DEEP * tint * step(o, 0.0) * exp(o / (0.02 + 0.14 * abs(x))) * up * (0.10 + 0.22 * bt) * step(1.0, n));
    // where the line stood before it jumped
    float gh = (f < 4.0 ? G.x : G.y) * (1.0 - open) * (1.0 - b1) * stand;
    if (gh > 0.02) { q = rot(-sx * flip * l0.y) * (w - vec2(sx * flip * l0.x, 0.0)); c = max(c, vec3(0.30 * gh) * line(q.x, wid * 0.8, e)); }
  }
  return c;
}
vec3 slitRoom(vec2 p) {
  const float H = 0.25, DD = 0.45, HS = 0.36;                          // height of the eye, light behind the wall: how far, how high
  if (p.y > -H) return slits(p, px, 0.0);
  float z = H / -p.y, t = DD / (DD + 1.0 - z); vec2 w = vec2(p.x * z * t, HS - (H + HS) * t);
  return slits(w, px / (0.6 + 0.4 * z) + 0.0035 * (1.0 / t - 1.0), 1.0) * t * (0.55 + 0.45 * bt);
}
// ---- 1: the cone ----------------------------------------------------------------------------------------------------
vec2 pose(float n) { const vec2 Y[8] = vec2[8](vec2(-0.95, 0.10), vec2(-0.32, -0.14), vec2(0.42, 0.13), vec2(0.95, -0.08), vec2(0.30, 0.14), vec2(-0.45, -0.12), vec2(0.70, 0.04), vec2(-0.20, 0.15)); return Y[int(mod(n, 8.0))]; }
vec3 axis(vec2 y) { return vec3(sin(y.x) * cos(y.y), sin(y.y), -cos(y.x) * cos(y.y)); }
vec3 cone(vec2 p) {
  vec3 rd = normalize(vec3(p, 1.15)), c = vec3(0.0); float L = mix(2.9, 3.4, open), sideOf = mod(uViewSeed, 2.0) < 1.0 ? 1.0 : -1.0;
  float cyc = clk / 16.0, ph = mod(cyc, 3.0), a1 = max(ease(ph), 0.55), a0 = ease(ph - 2.0) * 0.45; if (ph >= 1.0) a1 = 1.0; a1 = max(a1, ease(build * 2.0)); a0 *= 1.0 - ease(build * 2.0); if (a1 > 0.9) a1 = mix(0.82, 1.0, ease(build * 2.0));
  // the cone snaps to a new direction on every kick; a smaller second one answers from the mirrored side on the snare
  for (int who = 0; who < 2; who++) {
  float there = who == 0 ? 1.0 : (1.0 - open) * (1.0 - ease(build * 2.0)) * 0.8; if (there < 0.01) continue;
  vec3 wy = way(who); float me = mix(wy.x, wy.y, wy.z), hit = who == 0 ? E.z : E.w, mir = who == 0 ? 1.0 : -1.0; vec2 ps = mix(pose(wy.x), pose(wy.y), wy.z) * vec2(sideOf * mir, 1.0) * (1.0 - open);
  ps.x += 0.05 * sin(B.y * 0.4) * (1.0 - open); vec3 n = axis(ps), U = normalize(cross(vec3(0, 1, 0), n)), V = cross(n, U), cen = mix(vec3(0.0, 0.0, 2.75) + n * L * 0.36, vec3(0.0, 0.0, 1.15), open), ap = cen - n * L, o = -ap;
  int N = who == 1 ? 1 : open > 0.01 ? 6 : build > 0.01 ? 2 : 1; float wk = wid * (1.0 + 0.9 * hit);
  // the ring where it stood before it jumped
  float gh = (who == 0 ? G.x : G.y) * (1.0 - open) * (1.0 - build) * there; if (gh > 0.02) { vec3 no = axis(pose(wy.x) * vec2(sideOf * mir, 1.0)), co = vec3(0.0, 0.0, 2.75) + no * L * 0.36; float tp = dot(co, no) / dot(rd, no), d = length(rd * tp - co) - (who == 0 ? 0.78 : 0.50);
    float dd = d / max(length(vec2(dFdx(d), dFdy(d))), 1e-6) * 2.0 * px; if (tp > 0.0 && abs(d) < 0.15) c = max(c, vec3(0.30 * gh) * line(dd, wid * 0.8, px)); }
  for (int i = 0; i < N; i++) {
    float f = float(i), flow = f + fract(clk), R = (who == 0 ? 0.78 : 0.50) * (1.0 - 0.35 * build) * (i == 1 ? mix(1.0, 0.55, ease(build * 2.0)) : 1.0), on = there * (i == 0 ? 1.0 : i == 1 ? max(ease(build * 2.0), open) : open);
    R = mix(R, 0.10 * exp(0.52 * flow), open); on *= mix(1.0, smoothstep(0.0, 0.7, flow), open);
    float dir = mod(f + floor(A.x) * open, 2.0) < 0.5 ? 1.0 : -1.0, turn = mir * (dir * (B.x * (0.6 + 0.3 * f) + me * mix(1.05, 0.55, open)) + f * 1.7);
    float g0 = mix(a0, 0.0, open), g1 = mix(a1, 0.70 + 0.25 * hash(f - floor(clk) + 9.0), open);
    vec3 col = WHITE;
    float wn = 1.0 + floor(4.0 * sat(uHoldLead + 0.4 * uHoldBody)), wa = 0.07 * hold;
    // the ring
    float tp = dot(cen, n) / dot(rd, n);
    if (tp > 0.0) { vec3 q = rd * tp - cen; vec2 uv = vec2(dot(q, U), dot(q, V)); float th = atan(uv.y, uv.x), r = length(uv), u = fract((th - turn) / 6.28318), Rw = R * (1.0 + wa * sin(wn * th + B.y * 1.5));
      float d = (r - Rw), m = smoothstep(0.0, 0.003, u - g0 + (g1 > 0.995 ? 1.0 : 0.0)) * (g1 > 0.995 ? 1.0 : smoothstep(0.0, 0.003, g1 - u));
      // measured in picture points, so the line is as thick everywhere, however the ring is tilted
      float dd = d / max(length(vec2(dFdx(d), dFdy(d))), 1e-6) * 2.0 * px; float wr = wk * mix(1.0, 0.6 + 0.35 * flow, open); if (abs(d) < 0.25 * R) c = max(c, on * m * (col * 2.2 * line(dd, wr, px) + EDGE * 1.8 * rim(-dd, wr, px)));
    }
    // the sheet of light between the lens and the ring
    float k = R / L, kk = k; for (int s = 0; s < 2; s++) { kk = k; float t = 0.0, aa, bb, cc, h; vec3 X; bool ok = false;
      for (int j = 0; j < (hold > 0.02 ? 3 : 1); j++) { float m = 1.0 + kk * kk, dn = dot(rd, n), on2 = dot(o, n); aa = 1.0 - m * dn * dn; bb = dot(rd, o) - m * dn * on2; cc = dot(o, o) - m * on2 * on2; h = bb * bb - aa * cc; if (h < 0.0) { ok = false; break; }
        t = (-bb + (s == 0 ? -1.0 : 1.0) * sqrt(h)) / aa; X = o + rd * t; ok = true; kk = k * (1.0 + wa * sin(wn * atan(dot(X, V), dot(X, U)) + B.y * 1.5)); }
      if (!ok || t < 0.02) continue; float hh = dot(X, n); if (hh < 0.0 || hh > L) continue;
      float u = fract((atan(dot(X, V), dot(X, U)) - turn) / 6.28318); vec3 ns = normalize(X - n * hh * (1.0 + kk * kk)); float gr = 1.0 / max(abs(dot(ns, rd)), 0.07);
      float m = g1 > 0.995 && g0 < 0.005 ? 1.0 : smoothstep(0.0, 0.002, u - g0) * smoothstep(0.0, 0.002, g1 - u), edge = g1 > 0.995 && g0 < 0.005 ? 0.0 : exp(-abs(g1 - u) * 60.0) + 0.6 * exp(-abs(u - g0) * 60.0);
      vec2 sd = normalize(vec2(dot(X, U), dot(X, V))); float sa = noise(vec3(sd * 3.0 + f, hh * 0.5 - B.y * 0.12)), sb = noise(vec3(sd * 11.0 - f, hh * 0.9 - B.y * 0.2)); float smoke = 0.12 + 2.4 * smoothstep(0.25, 0.95, sa) + 1.4 * smoothstep(0.35, 1.0, sb) * sa;
      float fall = 0.35 + 0.9 * exp(-1.4 * hh); c += col * (1.0 - 0.6 * tint) * on * m * smoke * fall * (gr * 0.016 + edge * 0.16) * (0.45 + 0.6 * bt + 1.0 * hit + 0.7 * hold) * mix(1.0, 0.75 * exp(-7.0 * max(g1 - u, 0.0)), open) * smoothstep(0.02, 0.15, t);
      c += DEEP * tint * on * m * (0.4 + 0.6 * sa) * exp(-7.0 * max(u - g0, 0.0)) * fall * (0.06 + 0.10 * bt) * smoothstep(0.02, 0.15, t);   // the other end of the sheet is deep colour
    }
  }
  vec3 av = ap / ap.z * 1.15; float ad = length(p - av.xy); if (ap.z > 0.1) c += WHITE * there * (smoothstep(0.006 + px, 0.006 - px, ad) * 1.5);   // the lens
  }
  return c;
}
// ---- 2: the fan -----------------------------------------------------------------------------------------------------
vec2 swing(float n) { const vec2 Y[8] = vec2[8](vec2(0.95, 0.0), vec2(0.22, -0.70), vec2(0.52, 0.40), vec2(0.20, 0.78), vec2(0.90, 0.05), vec2(0.35, -0.45), vec2(0.62, 0.32), vec2(0.14, -0.10)); return Y[int(mod(n, 8.0))]; }   // how wide the fan is, where it points
vec3 fan(vec2 p) {
  vec3 c = vec3(0.0); float pick = mod(uViewSeed, 3.0), span = pick < 1.0 ? 1.15 : 0.70;
  // the first fan swings and locks on every kick, the second one answers from the mirrored side on the snare
  for (int f = 0; f < 2; f++) {
    float mir = f == 0 ? 1.0 : -1.0, hit = f == 0 ? E.z : E.w, there = f == 0 ? 1.0 : max(open, 0.85 * (1.0 - ease(build * 1.5)) * (1.0 - lid));
    vec2 P = pick < 1.0 ? vec2(0.0, -0.60 * mir) : vec2((pick < 2.0 ? -0.98 : 0.98) * mir, -0.56); float mid = pick < 1.0 ? (f == 0 ? 0.0 : PI) : (pick < 2.0 ? -0.95 : 0.95) * mir;
    vec2 q = p - P; float r = length(q), a = atan(-q.x, q.y); a = mod(a - mid + PI, 2.0 * PI) - PI; int G0 = f == 0 ? 5 : 3, N = open > 0.02 ? (f == 0 ? 13 : 9) : G0;
    vec3 me = way(f); vec2 s0 = swing(me.x), s1 = mix(s0, swing(me.y), me.z); float gh = (f == 0 ? G.x : G.y) * (1.0 - open) * (1.0 - build) * there;
    if (there > 0.01) for (int i = 0; i < N; i++) {
      float s = float(i), g = i < G0 ? s / float(G0 - 1) * 2.0 - 1.0 : 0.0, still = span * (1.0 - 0.97 * ease(build)), x = mir * (s1.y + s1.x * g) * still;
      float sp = 2.0 * (span + 0.35) / float(N), xo = (mod(s + mir * (clk + B.x * 0.4), float(N)) - 0.5 * float(N) + 0.35 * mir * cos(PI * clk)) * sp; x = mix(x, xo, open);
      float on = there * (i >= G0 ? open : 1.0), da = a - x + hold * 0.02 * sin(r * 8.0 - B.y * 2.5), d = r * sin(da), dir = mod(s, 2.0) < 1.0 && open < 0.5 ? 1.0 : -1.0, w = wid * (1.0 + 0.9 * hit) * mix(0.6, 1.25, sat(r)), sg = mix(0.13, 0.45 * sp, open); if (cos(da) < 0.0) continue;
      c = max(c, WHITE * on * line(d, w, px) * (1.8 + 0.5 * hit + 0.4 * build));
      if (tint > 0.01) c = max(c, EDGE * 1.8 * on * rim(-d * dir, w, px));
      // white light on one fan; from the drop on, the light of the other fan is the deep colour
      vec3 veil = f == 0 ? WHITE * (0.010 + 0.04 * bt + 0.13 * mix(hit, 0.8 * bt, open) + 0.08 * hold) * mix(1.0, 0.33, open) * (1.0 - 0.5 * tint) : mix(WHITE * (0.010 + 0.13 * hit + 0.08 * hold), DEEP * (0.05 + 0.13 * bt), tint) * mix(1.0, 0.8, open);
      if (da * dir > 0.0) c += on * veil * exp(-da * dir / sg) / (0.35 + 1.4 * r) * smoothstep(0.0, 0.004, abs(d));
      if (gh > 0.02 && i < G0) { float dg = a - mir * (s0.y + s0.x * g) * still; if (cos(dg) > 0.0) c = max(c, vec3(0.30 * gh) * line(r * sin(dg), wid * 0.8, px)); }   // where the blade was
    }
  }
  return c;
}
// ---- 3: the colour field --------------------------------------------------------------------------------------------
// Where the two discs cross, the two opposite colours add up to white, a colour nobody sent.
vec3 field(vec2 p) {
  float b = A.x / 64.0 + uViewSeed, k = floor(b), change = ease((b - k) * 6.0); vec3 a0, b0, a1, b1; pair(k - 1.0, a0, b0); pair(k, a1, b1); a1 = mix(a0, a1, change); b1 = mix(b0, b1, change);
  float turn = 0.2 * sin(B.y * 0.043 + uViewSeed) + 0.10 * sin(B.x * 0.5), R = mix(0.455, 3.0, open) * (1.0 + 0.04 * hold * (1.0 - open)), gap = mix(0.375 + 0.045 * sin(uBeatPhase * 0.19635) - 0.13 * build - 0.035 * E.z, 2.978 - 0.018 * E.z, open), S = mix(0.27, 0.62, open);   // from the drop on the crossing is only a sliver
  vec2 q = rot(turn) * p; float d1 = length(q + vec2(gap, 0.0)) - R, d2 = length(q - vec2(gap, 0.0)) - R, i1 = sat(0.5 - d1 / (2.0 * px)), i2 = sat(0.5 - d2 / (2.0 * px));
  // two bodies lit from the place where they meet: full there, black on the far side, with a hair of light round the rim
  float g1 = exp((q.x + gap - R) / S) * (1.0 + 0.5 * open) * mix(0.35, 1.0, exp(d1 / (0.6 * S))) + 0.10 * exp(d1 / 0.02), g2 = exp((gap - R - q.x) / S) * (1.0 + 0.5 * open) * mix(0.35, 1.0, exp(d2 / (0.6 * S))) + 0.10 * exp(d2 / 0.02);
  vec3 c = a1 * i1 * g1 * (1.0 - i2) + b1 * i2 * g2 * (1.0 - i1) + WHITE * i1 * i2 * mix(0.95, 2.4, open);
  // the drop: rims of light come loose from the lens and walk outwards into the two colours, one step on every beat
  if (open > 0.01) { for (int i = 0; i < 6; i++) { float n = float(i) + fract(clk), o = 0.035 * n * n + 0.05 * n, a = open * smoothstep(0.0, 0.5, n) * (1.5 - 0.17 * n), w = wid * (0.6 + 0.35 * n);
    c = max(c, WHITE * a * max(line(d2 - o, w, px) * i1, line(d1 - o, w, px) * i2)); } }
  return c * (0.90 + 0.08 * bt + 0.25 * hold + 0.2 * build);
}
void main() {
  A = texelFetch(uSim, ivec2(0, 0), 0); B = texelFetch(uSim, ivec2(1, 0), 0); C = texelFetch(uSim, ivec2(2, 0), 0); D = texelFetch(uSim, ivec2(3, 0), 0);
  E = texelFetch(uSim, ivec2(4, 0), 0); F = texelFetch(uSim, ivec2(5, 0), 0); G = texelFetch(uSim, ivec2(6, 0), 0); tint = F.x; pair(F.y, DEEP, EDGE); DEEP *= 1.3 * DEEP; EDGE *= EDGE;   // squared: purer, so the thin edges do not turn pastel
  px = 0.5 / uRes.y; clk = A.y; open = ease(A.w); hold = C.x; build = C.y * (1.0 - open); bt = C.z; lid = C.w * (1.0 - open);
  wid = (0.0027 + 0.0008 * bt + 0.0105 * hold * (1.0 - 0.6 * open)) * (1.0 - 0.30 * build);
  vec2 p = (vUv - 0.5) * vec2(uRes.x / uRes.y, 1.0);
  vec3 c = uView < 0.5 ? slitRoom(p) : uView < 1.5 ? cone(p) : uView < 2.5 ? fan(p) : field(p);
  c *= B.z * (uView > 2.5 ? 1.0 : 0.62 + 0.38 * sat(bt * 1.3 + hold));
  // a lamp, not a film: no glow, no grain, no blur, no corner shading. Black stays 0. The only noise is one step of the 8 bits, so soft light shows no bands
  c = pow(1.0 - exp(-1.5 * c), vec3(0.4545));   // uWhite is left out on purpose: no white-out while people look towards the lamp
  float y = lum(c); c = mix(c, mix(min(vec3(uTintR, uTintG, uTintB) * y * 1.45, 1.0), vec3(1.0), 0.82 * smoothstep(0.5, 1.0, y)), uTint);
  float g = hash(gl_FragCoord.xy) + hash(gl_FragCoord.yx + 57.0) - 1.0; oCol = vec4(sat(c + g / 255.0 * smoothstep(vec3(0.004), vec3(0.02), c)), 1.0);
}
