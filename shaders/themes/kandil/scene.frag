// name: Kandil courtyard
// views: 4
// sim: 24 1
// points: 19000
// mode: points
// The courtyard of an old haveli at night: arches, a pool, paper lanterns on cords at all depths, a curtain of marigold strings. rgb = light, alpha = distance in metres (final.frag focuses with it).
in vec2 vUv; out vec4 oCol;
const float W = 8.0, ZB = 22.0, DZ = 1.5, CW = 2.1, CH = 1.9;
vec4 sCam, sFwd, sRight, sUp, sCur, sMove, sHero, sGlow; float gL[8]; vec3 warm = vec3(1.0, 0.40, 0.11); float pxA, sCur2, gS[8], sKick, sSpark, sSn, sWash, gRoll = 0.0, sTurn, sAnchor; mat2 cR = mat2(1.0); vec2 cC;
void load() { sCam = texelFetch(uSim, ivec2(0, 0), 0); sFwd = texelFetch(uSim, ivec2(1, 0), 0); sRight = texelFetch(uSim, ivec2(2, 0), 0); sUp = texelFetch(uSim, ivec2(3, 0), 0); sCur = texelFetch(uSim, ivec2(4, 0), 0); sMove = texelFetch(uSim, ivec2(5, 0), 0); sHero = texelFetch(uSim, ivec2(6, 0), 0); sGlow = texelFetch(uSim, ivec2(7, 0), 0); for (int i = 0; i < 8; i++) gL[i] = texelFetch(uSim, ivec2(8 + i, 0), 0).x; for (int i = 0; i < 8; i++) gL[i] *= 1.15 / (1.0 + 0.30 * gL[i]); sGlow.x *= 1.1 / (1.0 + 0.7 * sGlow.x);
  for (int i = 0; i < 7; i++) { vec4 q = texelFetch(uSim, ivec2(8 + i, 0), 0); gS[i] = q.w * exp(-1.2 * q.z) * sin(q.z * 5.2); } vec4 q = texelFetch(uSim, ivec2(16, 0), 0); sWash = q.x; sSpark = q.w; q = texelFetch(uSim, ivec2(20, 0), 0); sSn = q.w; sAnchor = q.z;
  float b = sat((q.x - 4.0) / 32.0); sTurn = b > 0.0 && b < 1.0 ? 2.0 * PI * mix(b, smoothstep(0.0, 1.0, b), 0.8) : 0.0; cR = rot(sTurn); cC = vec2(0.0, min(sAnchor + 7.0, 14.0)); }   // after a drop: one round of the carousel in eight bars
vec3 paper(float h) { return h < 0.42 ? vec3(1.0, 0.34, 0.055) : h < 0.68 ? vec3(1.0, 0.50, 0.13) : h < 0.86 ? vec3(1.0, 0.13, 0.16) : h < 0.95 ? vec3(1.0, 0.16, 0.42) : vec3(0.05, 0.62, 0.50); }

// ---- lanterns ----------------------------------------------------------------------------------------------------
struct Lan { vec3 c; float r, l, turn, kind; vec3 tint; float x, off; bool on; };
Lan lantern(float k, float i, float j, float off, float up, vec2 hc, bool moving) {           // the lantern in one box of the air: layer, column, row
  Lan a; vec3 h = hash3(k * 71.0 + i * 13.0 + j * 5.3 + 400.0); float y0 = (j + 0.5) * CH + off, low = 2.5 + 1.3 * hc.y + 0.9 * exp(-pow((i + 0.5) * 0.5, 2.0));
  a.on = y0 > low && y0 < 10.4 && h.x < 0.86; a.r = 0.32 + 0.17 * h.y; a.kind = fract(h.z * 7.31) ; a.tint = paper(h.z); a.l = 0.0; a.off = off; a.x = (i + 0.5) * CW + (hc.x - 0.5) * 0.5; a.c = vec3(a.x, y0 + up, k * DZ + (hc.y - 0.5) * 0.6); a.turn = 0.0; if (!a.on) return a;
  vec3 w = a.c; if (moving && sTurn > 0.0) w.xz = (w.xz - cC) * cR + cC;            // where it really is while the carousel turns
  a.r *= smoothstep(7.4, 6.2, abs(w.x)) * smoothstep(ZB - 0.2, ZB - 1.5, w.z); if (a.r < 0.03) { a.on = false; return a; }
  float far = w.z - sAnchor; int g = w.x < -2.1 ? (far > 10.0 ? 1 : 0) : w.x > 2.1 ? (far > 10.0 ? 3 : 2) : far > 10.5 ? 4 : y0 > 6.3 ? 5 : 6;
  float len = (12.0 - min(y0, 11.0)) * 0.22, push = gS[g] * (0.14 + 0.12 * len) * (0.8 + 0.4 * h.x); a.c.x += (0.03 + 0.03 * uEnergy) * len * sin(sMove.z * 1.3 + hc.x * 40.0 + y0 * 0.12) + push;
  a.turn = h.y * 6.28 + sMove.w * (h.x > 0.4 ? 1.0 : -1.0) * (0.6 + 0.8 * h.z) + 5.0 * push;
  float front = uDropAge < 4.0 ? smoothstep(-2.0, 1.0, 34.0 * uDropAge + 4.0 - (w.z - sCam.z)) : 1.0;
  a.l = (0.03 + 0.04 * (1.0 - uDrums) + gL[g] * (0.75 + 0.5 * h.y)) * front; if (a.r < 0.40 && hash(h.y * 91.0 + sSn * 1.7) > 0.62) a.l += 1.3 * sSpark; return a;
}
// How the burning flame shows through paper: hot in front of the flame, deep and saturated towards the rim.
vec3 lit(vec3 tint, float l, float b) { tint *= mix(vec3(1.0, 0.52, 0.40), vec3(1.0), sat(l * 2.2)); vec3 deep = tint * tint * vec3(0.95, 0.75, 0.75), hot = mix(tint, vec3(1.0, 0.68, 0.30), 0.55); return l * (deep * 0.42 + tint * 1.0 * b + hot * 3.2 * b * b * b); }
float starEdge(vec2 p, float n, float ri, out float fold) { float q = PI / n, a = mod(atan(p.x, p.y) + q, 2.0 * q) - q; fold = a; a = abs(a); vec2 v = length(p) * vec2(cos(a), sin(a)), w = ri * vec2(cos(q), sin(q)), e = w - vec2(1, 0), m = vec2(e.y, -e.x); return dot(v, m) / m.x; }
// One lantern hit by the ray o + s d, o relative to its middle. rgb is already multiplied by its cover a. t: distance.
vec4 body(vec3 o, vec3 d, Lan a, float fine, inout float t) {
  float s0 = -dot(o, d); vec3 q = o + d * s0; float m2 = dot(q, q), R = a.r; if (m2 > R * R * 1.05) return vec4(0.0);
  float px = pxA * (t + 0.2) / R; float b = exp(-2.6 * m2 / (R * R)), turn = a.kind < 0.45 ? 0.75 * sin(a.turn) : a.turn; mat2 M = rot(turn); o /= R; o.xz = M * o.xz; vec3 e = d; e.xz = M * e.xz; s0 /= R;
  vec4 r = vec4(0.0); vec3 c; float rib = 1.0, cov = 0.0, sh = s0;
  if (a.kind < 0.45) {                                                            // star: two flat pyramids on a star outline, joined at the rim
    if (gRoll != 0.0) { mat2 Z = rot(gRoll); o.xy = Z * o.xy; e.xy = Z * e.xy; } const float H = 0.40; int nf = px > 0.03 ? 5 : 8, nb = px > 0.03 ? 2 : 4; float n = a.kind < 0.33 ? 5.0 : 8.0, ri = n < 6.0 ? 0.46 : 0.60, half_ = sqrt(max(1.05 - m2 / (R * R), 0.0)), ez = abs(e.z) < 1e-3 ? 1e-3 : e.z, u0 = (-H - o.z) / ez, u1 = (H - o.z) / ez;
    float a0 = max(min(u0, u1), s0 - half_), a1 = min(max(u0, u1), s0 + half_); if (a1 <= a0) return r; float sm = clamp(-o.z / ez, a0, a1), st = (sm - a0) / float(nf - 1), s = a0, f = 1.0, pf = 1.0, best = 9.0, fo = 0.0; sh = a0;
    for (int i = 0; i < nf + nb; i++) { if (i == nf) { st = (a1 - sm) / float(nb); s = sm + st; } vec3 p = o + e * s; f = abs(p.z) - H * (1.0 - starEdge(p.xy, n, ri, fo)); if (f < best) { best = f; sh = s; } if (f < 0.0) { sh = i > 0 ? s - st * f / (f - pf) : s; best = 0.0; break; } pf = f; s += st; }
    cov = clamp(1.3 - best / (px * 1.2 + 1e-4), 0.0, 1.0); if (cov <= 0.0) return r;
    vec3 p = o + e * sh; float g = starEdge(p.xy, n, ri, fo), rr = length(p.xy), w = max(px, 0.012), ed = min(abs(fo), PI / n - abs(fo)) * rr;
    rib = 0.35 + 0.65 * smoothstep(w * 0.6, w * 1.8, ed); rib *= 0.45 + 0.55 * smoothstep(1.0, 0.955 - w, g); rib *= fo > 0.0 ? 1.08 : 0.66;
    if (fine > 0.0) { float ring = abs(fract(g * 4.0 + 0.15) - 0.5); vec2 h = vec2(fract(g * 9.0) - 0.5, (fract(fo * n / PI * 3.5 * max(rr, 0.2) + 0.5) - 0.5) * 0.9); float hole = smoothstep(0.30, 0.20, length(h)) * step(0.22, g) * step(g, 0.88); rib *= mix(1.0, 0.70 + 1.5 * hole, fine) * (0.86 + 0.28 * noise(p.xy * 26.0)); rib *= 1.0 - 0.35 * fine * smoothstep(0.06, 0.02, ring); }
    c = lit(fine > 0.0 && fract(g * 2.0 + 0.1) > 0.62 ? mix(a.tint, vec3(1.0, 0.48, 0.11), 0.55) : a.tint, a.l, b * (1.0 - 0.45 * g)) * rib;
  } else if (a.kind < 0.72) {                                                     // drum: a barrel of paper over hoops, open below
    vec3 k = vec3(1.0 / 0.78, 1.0 / 1.25, 1.0 / 0.78), O = o * k, D = e * k; float A = dot(D, D), B = dot(O, D), C = dot(O, O) - 1.0, q2 = B * B - A * C; const float hh = 0.68;
    float cap = (o.y + e.y * s0 < 0.0 || e.y > 0.0 ? -hh : hh), sc = (cap - o.y) / (abs(e.y) < 1e-3 ? 1e-3 : e.y); vec3 pc = o + e * sc; float capR = 0.78 * sqrt(1.0 - hh * hh / 1.5625);
    if (q2 > 0.0) { q2 = sqrt(q2); sh = (-B - q2) / A; vec3 p = o + e * sh; float w = max(px, 0.02);
      if (abs(p.y) < hh) { cov = clamp(q2 / (px * 2.5 + 1e-3), 0.0, 1.0); float an = atan(p.x, p.z) / 6.2832 * 12.0, v = abs(p.y) / hh; rib = 0.55 + 0.45 * smoothstep(w, w * 2.5, abs(fract(an) - 0.5) * 0.41); rib *= 0.30 + 0.70 * smoothstep(1.0, 0.90, v); rib *= 0.6 + 0.4 * smoothstep(0.02, 0.05, abs(v - 0.62));
        vec2 z = vec2((fract(an + 0.5) - 0.5) * 0.41, p.y); float dia = abs(z.x) * 1.4 + abs(z.y); rib *= 1.0 + 0.9 * smoothstep(0.17, 0.13, dia) - 0.4 * smoothstep(0.03, 0.0, abs(dia - 0.22)); c = lit(v > 0.62 ? mix(a.tint, vec3(1.0, 0.46, 0.10), 0.6) : a.tint, a.l, b) * rib; }
      else if (dot(pc.xz, pc.xz) < capR * capR && sc > 0.0) { cov = 1.0; sh = sc; float rr = length(pc.xz) / capR; c = (cap < 0.0 ? a.l * vec3(1.0, 0.62, 0.26) * (0.5 + 3.0 * exp(-5.0 * rr * rr)) : a.tint * a.l * 0.05) * smoothstep(1.0, 0.92, rr); } }
    if (cov <= 0.0) return r;
  } else {                                                                        // the many-sided one: a cube with its corners cut, squares and triangles of two papers
    float n = -1e5, f = 1e5, id = 0.0; vec3 N = vec3(0.0); const float g = 0.5774;
    for (int i = 0; i < 7; i++) { vec3 m = i == 0 ? vec3(1, 0, 0) : i == 1 ? vec3(0, 1, 0) : i == 2 ? vec3(0, 0, 1) : i == 3 ? vec3(g, g, g) : i == 4 ? vec3(-g, g, g) : i == 5 ? vec3(g, -g, g) : vec3(g, g, -g); float w = i < 3 ? 0.70 : 0.808, x = dot(e, m), y = dot(o, m); x = abs(x) < 1e-4 ? 1e-4 : x; float u = (-w - y) / x, v = (w - y) / x, lo = min(u, v); if (lo > n) { n = lo; N = m; id = float(i); } f = min(f, max(u, v)); }
    if (n > f) return r; cov = clamp((f - n) / (px * 3.0), 0.0, 1.0); sh = n; vec3 p = o + e * n; float ed = 9.0; for (int i = 0; i < 7; i++) if (i != int(id)) { vec3 m = i == 0 ? vec3(1, 0, 0) : i == 1 ? vec3(0, 1, 0) : i == 2 ? vec3(0, 0, 1) : i == 3 ? vec3(g, g, g) : i == 4 ? vec3(-g, g, g) : i == 5 ? vec3(g, -g, g) : vec3(g, g, -g); ed = min(ed, (i < 3 ? 0.70 : 0.808) - abs(dot(p, m))); }
    rib = 0.22 + 0.78 * smoothstep(max(px, 0.02), max(px, 0.02) * 2.2 + 0.02, ed); rib *= 1.0 - 0.45 * smoothstep(0.03, 0.0, abs(ed - 0.17)); c = lit(id > 2.5 ? mix(a.tint, vec3(1.0, 0.44, 0.10), 0.85) : a.tint, a.l, b * (0.75 + 0.4 * abs(dot(e, N)))) * rib;
  }
  t += (sh - s0) * R; return vec4((c + a.tint * vec3(0.006, 0.003, 0.003)) * cov, cov);
}
// Paper ribbons under a lantern. p: from its middle, in the plane of the layer
vec4 tail(vec2 p, Lan a, float px) {
  float top = -(a.kind < 0.33 ? 0.36 : a.kind < 0.45 ? 0.55 : 0.66) * a.r, len = 0.25 + 0.9 * a.r, y = (top - p.y) / len; if (y < 0.0 || y > 1.0 || abs(p.x) > a.r * 0.8) return vec4(0.0);
  float x = p.x + 0.05 * y * sin(sMove.z * 2.0 + p.y * 7.0 + a.turn), w = a.r * 0.40 * (1.0 - 0.20 * y), u = (x / w * 0.5 + 0.5) * 6.0, n = floor(u); if (n < 0.0 || n > 5.0) return vec4(0.0);
  float s = px / w * 3.0, e = abs(fract(u) - 0.5 + 0.10 * sin(y * 9.0 + n * 2.0)), c = smoothstep(0.36 + s, 0.36 - s, e) * smoothstep(1.0, 0.985, y + 0.22 * hash(n + a.turn)), l = a.l * (0.75 * exp(-y * 3.2) + 0.03);
  return vec4(mix(a.tint, vec3(1.0, 0.44, 0.10), mod(n, 2.0) * 0.6) * mix(vec3(1.0, 0.5, 0.4), vec3(1.0), sat(l * 3.0)) * l, 0.95 - 0.25 * y) * c;
}
// All lanterns along a ray, front to back, between t0 and t1: walks from box to box, so the whole field may turn. Returns light and cover; zt: distance of the first thing met
vec4 lanterns(vec3 o, vec3 d, float t0, float t1, inout vec4 r, inout float zt, bool full) {
  if (sTurn > 0.0) { o.xz = cR * (o.xz - cC) + cC; d.xz = cR * d.xz; } vec2 D = d.xz; D += vec2(lessThan(abs(D), vec2(1e-4))) * 2e-4; float ih = 1.0 / dot(D, D), il = sqrt(ih); vec2 side = vec2(D.y, -D.x) * il, sc = vec2(CW, DZ), P = (o.xz + D * t0) / sc + vec2(0.0, 0.5), cell = floor(P), sg = sign(D), dl = abs(sc / D), tm = (cell + max(sg, 0.0) - P) * sc / D + t0; float te = t0;
  for (int n = 0; n < 30; n++) {
    if (te > t1 + 0.8 || r.a > 0.985) break; vec2 c = cell; if (tm.x < tm.y) { te = tm.x; tm.x += dl.x; cell.x += sg.x; } else { te = tm.y; tm.y += dl.y; cell.y += sg.y; }
    if (sTurn == 0.0 && (c.x < -3.0 || c.x > 2.0)) continue; vec2 hc = hash2(vec2(c.x + 37.0, c.y * 1.7 + 11.0)), ct = vec2((c.x + 0.5) * CW + (hc.x - 0.5) * 0.5, c.y * DZ + (hc.y - 0.5) * 0.6), v2 = ct - o.xz;
    float t = dot(v2, D) * ih; if (t < t0 || t > t1 || abs(dot(v2, side)) > 0.95) continue; float y = o.y + d.y * t; if (y > 26.0 && d.y > 0.0) break;
    float up = sMove.x * (0.7 + 0.7 * hc.y), off = (hc.x - 0.5) * CH * 1.2, j = floor((y - up - off) / CH); Lan a = lantern(c.y, c.x, j, off, up, hc, true); float px = pxA * t, tt = t, fog = exp(-t * 0.018); vec2 e = vec2(dot(o.xz - a.c.xz, side), y - a.c.y);
    if (a.on) {
      vec3 v = o - a.c; float near = full ? smoothstep(1.4, 3.0, length(v) + 1.3 * abs(e.x)) : 1.0; vec4 s = body(v, d, a, 0.0, tt); if (full) { vec4 q = tail(e, a, px); s += q * (1.0 - s.a); s *= near; }      // a lantern that comes too close dissolves, sooner in the middle of the picture
      if (s.a > 0.0) { if (zt > 90.0 && s.a > 0.4) zt = -dot(v, d); r.rgb += (1.0 - r.a) * s.rgb * fog; r.a += (1.0 - r.a) * s.a; }
      float w = 1.0 - sat(dot(e, e) / 0.60); r.rgb += (1.0 - r.a) * a.tint * vec3(1.0, 0.8, 0.8) * a.l * w * w * 0.20 * near * a.r * a.r / (dot(e, e) + 0.07) * fog;       // warm air round it
    }
    if (full && sMove.x < 0.4 && y > 3.6 && y < 10.6 && t < 14.0) { float w = 0.006, x = dot(o.xz - mix(ct, a.c.xz, sat((10.6 - y) / max(10.6 - a.c.y, 0.5))), side), l = smoothstep(w + px, w - px * 0.5, abs(x)) * min(1.0, w * 2.0 / px); r.rgb += (1.0 - r.a) * warm * 0.02 * l * (0.2 + 2.0 * a.l); r.a += (1.0 - r.a) * l * 0.8; }
  }
  return r;
}
// ---- the house ---------------------------------------------------------------------------------------------------
float arch(vec2 p, float w, float ys, float lob) { p.y -= ys; float x = abs(p.x); if (p.y < 0.0) return x - w; float a = atan(x, p.y), g = 1.0 - a / 1.5708; return length(p) - w * (1.0 + 0.42 * g * g * g) - lob * w * (abs(cos(a * 5.0)) - 0.0) * 0.16; }
// Outline of the opening at (u, y): below 0 = hole
float hole(vec2 q, out vec2 l, out float up) { up = step(4.75, q.y); float bay = up > 0.5 ? 1.6 : 3.2; l = vec2(mod(q.x + bay * 0.5, bay) - bay * 0.5, q.y - 4.95 * up); return up > 0.5 ? max(arch(l, 0.52, 1.75, 1.0), 0.95 - l.y) : arch(l, 1.12, 1.95, 1.0); }
float relief(vec2 q) { vec2 l; float up, d = hole(q, l, up), h = 0.0; h += 0.06 * smoothstep(0.24, 0.20, d) - 0.035 * smoothstep(0.17, 0.14, d) + 0.03 * smoothstep(0.07, 0.04, d);
  float y = q.y; h += 0.20 * smoothstep(4.20, 4.26, y) * smoothstep(4.62, 4.56, y) + 0.05 * smoothstep(4.05, 4.08, y) * step(y, 4.26) + 0.22 * smoothstep(8.25, 8.32, y) * smoothstep(8.75, 8.70, y); float bay = up > 0.5 ? 1.6 : 3.2, w = bay * 0.5 - abs(l.x);
  h += 0.10 * smoothstep(0.17, 0.13, w) * step(d, 9.0) * smoothstep(0.0, 0.05, d); if (y > 8.8) h += 0.05 * smoothstep(0.02, -0.02, length(vec2(mod(q.x, 0.4) - 0.2, y - 9.0)) - 0.12); return h; }
float skyline(float u) { float m = abs(mod(u, 0.8) - 0.4); return 9.2 + 0.45 * smoothstep(0.32, 0.02, m) * (1.0 + 0.25 * smoothstep(0.16, 0.0, m)); }
vec3 sky(vec3 d) { float y = sat(d.y * 1.2 + 0.05); vec3 c = mix(vec3(0.030, 0.010, 0.030), vec3(0.0035, 0.0030, 0.014), sqrt(y)); vec2 g = d.xy / max(d.z, 0.1) * 38.0, i = floor(g); vec2 h = hash2(i + 9.0); float s = smoothstep(0.10, 0.0, length(g - i - 0.2 - 0.6 * h)) * step(0.80, h.x); return c + s * vec3(0.5, 0.6, 0.9) * 0.35 * h.y; }
// Light that the nearest lanterns throw on a point of the wall
vec3 throwLight(vec3 p, vec3 n) {                                                 // the four nearest, faded over each other so no edge shows
  vec3 s = vec3(0.0); bool sideWall = abs(n.x) > 0.5; float u = sideWall ? p.z / DZ : p.x / CW - 0.5, u0 = floor(u);
  for (int b = 0; b < 4; b++) { float m = u0 + float(b & 1), i = sideWall ? (p.x > 0.0 ? 2.0 : -3.0) : m, k = sideWall ? m : floor((ZB - 1.0) / DZ); if (i < -3.0 || i > 2.0) continue;
    vec2 hc = hash2(vec2(i + 37.0, k * 1.7 + 11.0)); float up = sMove.x * (0.7 + 0.7 * hc.y), off = (hc.x - 0.5) * CH * 1.2, f = (p.y - up - off) / CH - 0.5, j = floor(f) + float(b >> 1), w = (1.0 - abs(u - m)) * (1.0 - abs(f - j)); if (w <= 0.0) continue;
    Lan a = lantern(k, i, j, off, up, hc, false); if (!a.on) continue; vec3 v = a.c - p; float q = dot(v, v); s += w * a.tint * a.l * (0.35 + max(dot(v, n), 0.0) / sqrt(q)) * a.r * 5.5 / (1.0 + q); }
  return s;
}
// Star shaped patches of light that turn over the walls on the drop
float castStar(vec3 p) { if (sGlow.w < 0.01) return 0.0; vec3 d = normalize(p - vec3(0.0, 5.0, sCam.z + 9.0)); float el = asin(d.y) / 0.16, j = floor(el), n = floor(38.0 * cos((j + 0.5) * 0.16)), az = (atan(d.x, d.z) / 6.2832 + sMove.w * 0.035 * (mod(j, 2.0) > 0.5 ? 1.0 : -0.7)) * n; vec2 q = vec2(fract(az) - 0.5, el - j - 0.5) * 2.3; float f; q = rot(sMove.w * 0.5) * q; float s = starEdge(q, 5.0, 0.46, f); return smoothstep(1.0, 0.86, s) * (0.55 + 0.45 * smoothstep(0.45, 0.55, s)) * sGlow.w; }
vec3 house(vec3 o, vec3 d, out float t, bool full) {
  float tx = d.x > 0.0 ? (W - o.x) / d.x : d.x < 0.0 ? (-W - o.x) / d.x : 1e5, tz = (ZB - o.z) / d.z; bool back = tz < tx; t = min(tx, tz); vec3 p = o + d * t, n = back ? vec3(0, 0, -1) : vec3(-sign(d.x), 0, 0); vec2 q = back ? p.xy : vec2(p.z - 1.0, p.y);
  if (p.y > skyline(q.x)) { t = 99.0; return sky(d); }
  vec2 l; float up, h = hole(q, l, up), dep = back ? d.z : abs(d.x); vec2 dir = (back ? d.xy : vec2(d.z, d.y)) / dep; vec3 stone = vec3(0.62, 0.42, 0.30) * (0.72 + 0.5 * fbm(q * 1.7)), c; float bay = up > 0.5 ? 1.6 : 3.2, room = floor(q.x / bay + 0.5), rm = hash(vec2(room, up * 5.0 + (back ? 9.0 : d.x > 0.0 ? 3.0 : 1.0)));
  float inside = (0.40 + 1.1 * sGlow.x + 0.35 * sWash) * (0.35 + 0.9 * rm) * (up > 0.5 ? 0.6 : 1.0) * (1.0 - 0.75 * uBuild) * (uDropAge < 4.0 ? smoothstep(-2.0, 2.0, 34.0 * uDropAge - t) : 1.0); vec3 ic = rm > 0.82 ? vec3(1.0, 0.16, 0.20) : vec3(1.0, 0.33, 0.065);
  float fw = pxA * t / dep, open = smoothstep(fw, -fw, h); c = vec3(0.0);
  if (open > 0.0) {                                                               // through the arch: its thick edge, then the lit room behind
    float jam = 0.0, z = 0.0; for (int i = 1; i <= 4; i++) { z = float(i) * 0.14; vec2 l2; float u2, h2 = hole(q + dir * z, l2, u2); if (h2 > 0.0 || u2 != up) { jam = 1.0; break; } }
    vec2 lr = l + dir * 1.3 - vec2(0.0, up > 0.5 ? 1.7 : 2.35); float g = exp(-dot(lr, lr) * 1.1); vec2 w = l + dir * 2.4;
    if (jam > 0.5) c = stone * ic * inside * (0.20 + 0.55 * z); else { vec2 l3 = vec2(w.x, w.y); c = ic * inside * (0.04 + 0.50 * g) * (0.75 + 0.25 * smoothstep(0.0, 0.1, abs(arch(l3, bay * 0.2, bay * 0.45, 0.0)))) + vec3(1.0, 0.55, 0.20) * inside * (4.0 * smoothstep(0.085, 0.03, length(lr * vec2(1.0, 0.75))) + 0.5 * exp(-dot(lr, lr) * 14.0)); c *= smoothstep(-0.2, 0.6, l.y); }
  }
  if (open < 1.0) {
    vec3 N = n; float r0 = 0.0; if (full) { float e = max(0.012, fw * 0.7); r0 = relief(q); float a = (relief(q + vec2(e, 0)) - r0) / e, b = (relief(q + vec2(0, e)) - r0) / e; N = normalize(n - (back ? vec3(a, b, 0) : vec3(0, b, a)) * 0.8); }
    vec3 E = throwLight(p, n) * (0.45 + 0.75 * sat(dot(N, normalize(n + vec3(0.0, 0.9, 0.0)))) + 0.7 * sat(dot(N, normalize(n * 0.4 + vec3(0.0, -1.0, -0.5))))); 
    E += warm * (0.030 + 0.11 * sGlow.x) * (0.4 + 0.6 * sat(dot(N, normalize(n + vec3(0, 0.8, 0))))) * smoothstep(-3.0, 5.0, p.y) + vec3(0.006, 0.006, 0.018) * sat(N.y + 0.4) + warm * castStar(p) * (0.08 + 0.60 * sGlow.x);
    float rail = up * step(l.y, 0.95) * step(0.0, l.y); if (rail > 0.5) { vec2 j = fract(vec2(l.x + 0.8, l.y) * 5.0) - 0.5; float cut = smoothstep(0.30, 0.24, length(j)) * step(0.12, l.y) * step(l.y, 0.82) * step(abs(l.x), 0.62); E *= 1.0 - 0.85 * cut; c = mix(c, ic * inside * 0.10, cut); }
    float ao = 0.55 + 0.45 * smoothstep(0.0, 0.5, abs(p.y - 4.1)); if (p.y < 4.2 && p.y > 3.6) E *= ao;
    c = mix(stone * E + ic * inside * 0.10 * exp(-max(h, 0.0) * 5.0), c, open);
  }
  float f = exp(-t * 0.022); return c * f + warm * vec3(1.0, 0.7, 0.8) * 0.020 * (0.15 + sGlow.x) * (1.0 - f);
}
// ---- marigold strings --------------------------------------------------------------------------------------------
vec4 flowers(vec2 p, float px) {                                                  // p: on the plane of the curtain, seen from the height of the eye. No two flowers alike: size, tilt, colour, ruffles
  float X = uView > 1.5 && uView < 2.5 ? 9.0 : 3.4; const float SP = 0.185, BY = 0.118; float s = sign(p.x), x = abs(p.x), up = smoothstep(-0.9, 0.9, p.y), o = mix(sCur.z, sCur.x, up);
  float e = max(o, 0.0) * sCur2 * (1.0 - 0.24 * smoothstep(0.0, 1.0, p.y) - 0.10 * smoothstep(-0.3, -1.1, p.y)) + 0.012 * sin(p.y * 3.0 + sMove.z * 1.4) + 0.03 * uKick * sin(p.y * 2.0 + 1.0); e = min(e, X - 0.45); if (x < e - 0.1) return vec4(0.0);
  float k = (X - e) / X, u = (x - e) / k, best = -9.0, L = 0.10 + 0.55 * sGlow.x + 0.35 * sWash * (0.4 + 0.6 * up), B = 0.10 + 1.1 * sGlow.x; vec4 F = vec4(0.0); vec3 G = vec3(0.0);
  for (int a = -2; a <= 2; a++) { float n = floor(u / SP) + float(a); if (n < 0.0) continue; float h = hash(vec2(n + 3.0, s * 7.0 + 11.0)), xs = e + (n + 0.5) * SP * k + 0.02 * sin(sMove.z * (1.0 + h) + h * 40.0 - p.y * 0.8), dx = (x - xs) * s; if (abs(dx) > 0.13) continue; float ho = h * 5.0, j = floor(p.y / BY + ho), lay = (hash(n + 20.0) - 0.5) * 0.12;
    for (int b = -1; b <= 1; b++) { float m = j + float(b); vec2 hb = hash2(vec2(n * 3.1 + m * 1.7 + s * 5.0, m * 1.3 + n * 7.9)); float br = 0.054 + 0.052 * hb.x, sq = 0.66 + 0.34 * fract(hb.y * 7.3); vec2 q = vec2(dx + 0.050 * (hb.y - 0.5), p.y - (m + 0.5 - ho) * BY - 0.045 * (fract(hb.x * 9.1) - 0.5)), w = rot(hb.y * 6.28) * q; w.y /= sq;
      float d2 = dot(w, w); if (d2 > br * br) continue; float dep = sqrt(br * br - d2) + lay + 0.05 * hb.y; if (dep < best) continue; best = dep; F = vec4(w / br, q / br); G = vec3(hb, br); } }
  float edge = smoothstep(e - 0.01, e + 0.03, x) * 0.93; vec3 dark = vec3(0.020, 0.005, 0.002) * (0.4 * L + 0.2); if (best < -8.0) return vec4(dark * edge, edge);
  float rr = length(F.xy), an = atan(F.y, F.x) + G.x * 30.0, wv = sin(an * 5.0 + G.y * 9.0), ra = rr * (1.0 + 0.07 * wv + 0.05 * sin(an * 13.0)), ring = floor(ra * 4.5), fr = fract(ra * 4.5), pet = abs(sin(an * (2.5 + ring * 1.5) + ring * 1.9 + G.y * 6.0)), fine = smoothstep(0.012, 0.004, px);
  float tex = mix(0.55, (0.15 + 0.85 * sqrt(pet)) * (0.18 + 0.82 * smoothstep(0.0, 0.55, fr)) * 1.25, fine) * (0.35 + 0.65 * smoothstep(1.0, 0.55, rr)) * (1.0 - 0.45 * smoothstep(0.22, 0.0, rr)); float c = fract(G.x * 13.7 + G.y * 3.1);
  vec3 col = c < 0.58 ? mix(vec3(1.0, 0.10, 0.003), vec3(1.0, 0.17, 0.004), G.y) : c < 0.87 ? vec3(1.0, 0.30, 0.007) : vec3(0.50, 0.008, 0.006); col *= 0.55 + 0.75 * G.x;
  vec3 N = normalize(vec3(F.zw + 0.25 * vec2(cos(G.y * 20.0), sin(G.y * 20.0)), sqrt(max(1.0 - rr * rr, 0.02)))); float key = sat(dot(N, normalize(vec3(-s * 0.5, 0.75, 0.55)))), rim = pow(1.0 - N.z, 2.0), sh = 0.45 + 0.55 * smoothstep(-0.06, 0.12, best);
  vec3 f = col * tex * sh * (key * L * 2.0 + rim * B * 0.8 + 0.16 * L); float cov = smoothstep(1.02, 0.93 - 1.5 * px / G.z, ra); return vec4(mix(dark * edge, f, cov), mix(edge, 1.0, cov));
}
float pow2(float x) { return x * x; }
// ---- little clay lamps on the water ------------------------------------------------------------------------------
void diyas(vec3 o, vec3 d, float wall, inout vec3 c) {                             // each stands upright on the water; below the water line the same picture upside down
  for (int i = 0; i < 16; i++) { float f = float(i); vec2 h = hash2(vec2(f * 3.7 + 1.0, 8.0)); float z = 4.2 + f * 0.95 + 0.25 * sin(uTime * 0.11 + f), t = (z - o.z) / d.z; if (t < 1.4 || t > wall) continue; float x = (h.x - 0.5) * 8.6 + 0.3 * sin(uTime * 0.09 + f * 2.0);
    vec2 q = (o.xy + d.xy * t - vec2(x, 0.0)) / 0.17; if (abs(q.x) > 3.0 || abs(q.y) > 3.0) continue; float m = 1.0; if (q.y < 0.0) { m = 0.6; q.y = -q.y; q.x += 0.12 * sin(q.y * 9.0 + uTime * 2.5 + f) * min(q.y, 1.0); } float w = pxA * t / 0.17 + 0.03, fl = 0.85 + 0.15 * sin(uTime * (7.0 + 3.0 * h.y) + f * 5.0) + 0.5 * sWash * step(0.5, h.y);
    float bowl = smoothstep(w, -w, abs(q.x) - 0.50 - 0.50 * sqrt(sat(q.y / 0.42))) * smoothstep(0.42 + w, 0.42 - w, q.y); c = mix(c, vec3(0.42, 0.10, 0.03) * (0.10 + 0.7 * smoothstep(0.15, 0.42, q.y)) * fl * m, bowl);
    vec2 g = q - vec2(0.03 * sin(uTime * 5.0 + f), 0.80); g.x /= 0.17 * (1.0 - 0.75 * sat(g.y / 0.45 + 0.1)); g.y /= 0.42; float a = dot(g, g); c += m * fl * (vec3(1.0, 0.50, 0.14) * 4.5 * smoothstep(1.0, 0.2, a) + warm * 0.11 * pow2(sat(1.0 - length(q - vec2(0.0, 0.7)) / 3.0)) / (0.12 + dot(q - vec2(0.0, 0.7), q - vec2(0.0, 0.7)))); }
}
void main() {
  load(); sCur2 = uView < 0.5 ? 1.95 : uView < 1.5 ? 1.75 : uView < 2.5 ? 7.4 : 2.05; vec2 uv = (vUv * 2.0 - 1.0) * vec2(uRes.x / uRes.y, 1.0) * sCam.w; pxA = 2.0 * sCam.w / uRes.y; vec3 o = sCam.xyz, d = normalize(sFwd.xyz + sRight.xyz * uv.x + sUp.xyz * uv.y);
  vec4 r = vec4(0.0); float zt = 99.0, th; bool wide = sHero.w < 0.01;
  if (!wide) {                                                                    // the big lantern in front of the lens
    Lan a; a.c = sHero.xyz; a.tint = hash(uViewSeed * 3.3) > 0.5 ? vec3(1.0, 0.42, 0.09) : vec3(1.0, 0.12, 0.15); a.kind = hash(uViewSeed * 5.1) > 0.4 ? 0.40 : 0.2; a.turn = 0.45 * sin(sMove.w * 0.9) - 0.25 * sign(sHero.x - sCam.x); vec4 big = texelFetch(uSim, ivec2(19, 0), 0); gRoll = big.x * PI / (a.kind < 0.33 ? 5.0 : 8.0); a.r = sHero.w * (1.0 + 0.13 * big.z); a.l = 0.12 + 0.85 * big.z + 0.35 * uHold + 0.12 * sin(uTime * 0.7) * (1.0 - uDrums); a.l /= 1.0 + 0.45 * uDrop * a.l; a.off = 0.0; a.x = a.c.x; a.on = true;
    a.c.x += 0.012 * sin(sMove.z * 1.1); float t = dot(a.c - o, d), t0 = t; vec4 s = body(o - a.c, d, a, 1.0, t); gRoll = 0.0; vec3 p = o + d * ((a.c.z - o.z) / d.z); vec4 q = tail(p.xy - a.c.xy, a, pxA * 1.5); s += q * (1.0 - s.a);
    vec2 w = p.xy - a.c.xy; r = s; if (s.a > 0.4) zt = t; r.rgb += (1.0 - s.a) * a.tint * a.l * 0.020 / (0.10 + dot(w, w)); if (abs(w.x) < 0.004 && w.y > a.r * 0.9) r = vec4(warm * 0.02 * a.l, 1.0);
  }
  float tc = sUp.w / d.z; vec3 pc = o + d * tc;
  if (r.a < 0.99) { if (tc > 2.0 && wide) lanterns(o, d, 0.7, tc, r, zt, true); vec4 f = flowers(pc.xy - vec2(o.x, uView > 1.5 && uView < 2.5 ? o.y + 1.6 : o.y), pxA * tc); if (f.a > 0.0) { if (zt > 90.0 && f.a > 0.4) zt = tc; r += (1.0 - r.a) * f; } }
  float tf = d.y < -1e-4 ? -o.y / d.y : 1e5; vec3 bg = r.a < 0.985 ? house(o, d, th, true) : vec3(0.0); float tEnd = min(th, tf), tw = th;
  if (r.a < 0.985) lanterns(o, d, tc, tEnd, r, zt, true);
  if (r.a < 0.985 && tf < th) {                                                   // floor: polished stone round a still pool
    vec3 p = o + d * tf; bool pool = abs(p.x) < 5.3 && p.z > 2.6; float edge = min(5.3 - abs(p.x), p.z - 2.6); vec2 g = p.xz * 0.9; float w1 = noise(p.xz * vec2(1.3, 2.6) + uTime * 0.25), rip = 0.5 + 0.8 * uKick;
    vec3 n = pool ? vec3((noise(p.xz * vec2(2.0, 5.0) + vec2(uTime * 0.3, -uTime * 0.5)) - 0.5) * 0.030 * rip, 1.0, (w1 - 0.5) * 0.05 * rip) : vec3((noise(p.xz * 9.0) - 0.5) * 0.05, 1.0, (noise(p.xz * vec2(5.0, 9.0) + 40.0) - 0.5) * 0.16); n = normalize(n);
    vec3 e = reflect(d, n); e.y = abs(e.y) * (pool ? 1.9 : 1.0); e = normalize(e); float h2; vec3 c = house(p, e, h2, false); vec4 m = vec4(0.0); float dummy = 0.0, keep = pxA; pxA *= 3.0; if (e.z > 0.15) lanterns(p, e, 0.2, h2, m, dummy, false); pxA = keep; c = m.rgb + c * (1.0 - m.a); float F = 0.04 + 0.96 * pow(1.0 - sat(-d.y), 5.0);
    float tile = pool ? 1.0 : smoothstep(0.0, 0.03 + pxA * tf, min(abs(fract(g.x) - 0.5), abs(fract(g.y) - 0.5))); c *= pool ? 0.62 + 0.38 * F : (0.10 + 0.55 * F) * (0.6 + 0.4 * tile) ; vec3 E = warm * (0.012 + 0.16 * sGlow.x); if (!pool) c += vec3(0.30, 0.19, 0.13) * (0.6 + 0.6 * fbm(p.xz * 2.0)) * tile * (E + warm * castStar(p) * 0.8);
    if (abs(edge) < 0.16) c = vec3(0.5, 0.36, 0.26) * (E * 1.3) * smoothstep(0.16, 0.13, abs(edge)) + c * 0.3;
    vec2 q = p.xz / 0.16, id = floor(q); vec2 h = hash2(id + 71.0); float a = h.x * 40.0, dens = pool ? 0.07 : 0.30 + 0.35 * smoothstep(1.5, 0.0, abs(edge)); vec2 l = rot(a) * (q - id - 0.35 - 0.3 * h); float pet = smoothstep(0.24, 0.17, length(l * vec2(1.0, 1.8))) * step(fract(h.y * 7.3), dens); pet *= smoothstep(14.0, 5.0, tf);
    c = mix(c, vec3(1.0, 0.27 + 0.3 * step(0.7, h.y), 0.02) * (0.02 + 0.55 * sGlow.x) * 0.6, pet); float f = exp(-tf * 0.02); bg = c * f; th = tf;
  }
  if (r.a < 0.985 && d.y < 0.03) diyas(o, d, tw, bg);
  if (zt > 90.0) zt = min(th, 99.0); r.rgb += (1.0 - r.a) * bg; oCol = vec4(max(r.rgb, 0.0), zt);
}
