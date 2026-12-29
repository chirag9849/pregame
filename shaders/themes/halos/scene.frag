// name: Mirror halos
// views: 4
// sim: 48 86
in vec2 vUv; out vec4 oCol;
const int N = 24; const vec3 C = vec3(0.0, 9.6, 18.0); const float DR = 1.12, RR = 7.6;
vec4 S(int x, int y) { return texelFetch(uSim, ivec2(x, y), 0); }
vec4 G(int x, int y) { return texelFetch(uSim, ivec2(x, y + 16), 0); }   // places and shapes: one frame old, the same the tiles were made from
int low(uint b) { return int(floatBitsToUint(float(b)) >> 23) - 127; }   // which bit
vec3 cA, cB, cD, cE, Rc, Rn, Ru, Rv, Ax; float px, ringI, eye, open, fl, crowd, view; vec2 lit;

// light of one beam in haze along the view ray
float beam(vec3 ro, vec3 rd, float tm, vec3 a, vec3 b, float s0, bool fine) {
  vec3 u = b - a, r = ro - a; float L = length(u); u /= L; float bd = dot(rd, u), rr = dot(rd, r), ur = dot(u, r), den = max(1.0 - bd * bd, 1e-4);
  float s = clamp(ur + bd * (bd * ur - rr) / den, 0.0, L), t = clamp(bd * s - rr, 0.0, tm); s = clamp(ur + bd * t, 0.0, L); vec3 q = r + rd * t - u * s; float d2 = dot(q, q);
  if (d2 > 1.0) return 0.0; float w = 0.036 + 0.0014 * (s0 + s), ww = max(min(w, 0.010 + 0.0046 * t), 1.1 * t * px), g = exp(-d2 / (ww * ww)) * w / ww + mix(0.034, 0.008, open) * w / (d2 + 0.03) * smoothstep(1.0, 0.0, d2) * smoothstep(1.0, 12.0, t);
  float ph = mix(0.34, 0.10, open) + 1.6 * pow(0.5 - 0.5 * bd, 5.0), hz = fine ? 0.55 + 0.9 * noise(vec2(s * 0.55 - uTime * 0.35, a.x * 3.0 + d2)) : 1.0; return g * ph * hz * min(1.0 / sqrt(den), 5.0) * exp(-0.022 * (s0 + s)) * smoothstep(1.0, 14.0, t);
}
// a glowing circle: nearest approach of the ray (distance, depth), cp = the place on the circle
vec2 circle(vec3 ro, vec3 rd, vec3 c, vec3 n, float R, out vec3 cp) {
  vec3 q = ro - c; float dn = dot(rd, n), oz = dot(q, n), h = -oz / (abs(dn) < 1e-3 ? 1e-3 : dn); vec2 best = vec2(1e3); cp = c; vec3 op = q - n * oz, dp = rd - n * dn;
  float A = max(dot(dp, dp), 1e-5), B = dot(op, dp), D = B * B - A * (dot(op, op) - R * R), sq = sqrt(max(D, 0.0));
  vec3 e = c + R * normalize(op + dp * (abs(dn) < 1e-3 ? -B / A : h) + 1e-5); float t = dot(e - ro, rd); if (t > 0.05) { best = vec2(length(ro + rd * t - e), t); cp = e; }
  for (int k = 0; k < 2; k++) { t = (-B + (k == 0 ? -sq : sq)) / A; if (t < 0.05) continue; e = c + R * normalize(op + dp * t + 1e-5); float d = length(ro + rd * t - e); if (d < best.x) { best = vec2(d, t); cp = e; } }   // seen edge on
  return best;
}
float people(vec3 ro, vec3 rd, float tm) {
  float cov = 0.0; if (abs(rd.z) < 0.02) return 0.0;
  for (int r = 0; r < 6; r++) {
    float fr = float(r), z = 1.0 + 2.6 * fr + 0.5 * fr * fr, t = (z - ro.z) / rd.z; if (t < 0.2) continue; float y0 = ro.y + rd.y * t, m = 0.85 * abs(rd.y / rd.z); if (y0 > 2.0 + m || y0 < -m) continue; float id0 = floor((ro.x + rd.x * t) / 1.05 + 0.37 * fr);
    for (int k = -1; k < 2; k++) { float id = id0 + float(k), h = hash(vec2(id, fr + 2.0)), g = hash(vec2(id + 7.0, fr));
    if (h < 0.35 + 0.5 * smoothstep(0.35, 0.65, noise(vec2(id * 0.45, fr * 1.7)))) continue; t = (z + 1.6 * (g - 0.5) - ro.z) / rd.z; if (t < 0.5 || t > tm) continue; vec3 p = ro + rd * t; if (p.y > 2.4 || abs(p.x) > 8.0) continue;
    float H = 1.56 + 0.3 * g, up = open * step(0.6, hash(id * 3.0 + fr));
    vec2 q = vec2(p.x - (id + 0.5 - 0.37 * fr) * 1.05 - 0.22 * (h - 0.7) - 0.02 * sin(uBeatPhase * PI * 0.5 + h * 40.0) * p.y * (1.0 - uSlow), p.y / H * 1.7); if (abs(q.x) > 0.5) continue; q.x *= g > 0.5 ? 1.0 : -1.0;
    float d = length((q - vec2(0.02, 1.57)) * vec2(1.2, 0.95)) - 0.108;                                                                               // head
    d = min(d, max(abs(q.x) - 0.045, abs(q.y - 1.43) - 0.06)); float sh = 0.215 - 0.10 * smoothstep(1.32, 1.44, q.y) - 0.075 * smoothstep(1.25, 1.0, q.y) + 0.03 * smoothstep(1.0, 0.85, q.y);
    d = min(d, max(abs(q.x) - sh, abs(q.y - 1.12) - 0.32)); d = min(d, max(abs(abs(q.x) - 0.085) - 0.072 + 0.03 * (0.8 - q.y), q.y - 0.84));           // body, legs
    vec2 ha = mix(vec2(0.05, -0.99), vec2(0.18, 0.98), up), v = q - vec2(0.2, 1.33); float s = clamp(dot(v, ha), 0.0, 0.58); d = min(d, length(v - ha * s) - 0.047); v = vec2(-q.x, q.y) - vec2(0.2, 1.33); s = clamp(dot(v, vec2(0.05, -0.99)), 0.0, 0.56); d = min(d, length(v - vec2(0.05, -0.99) * s) - 0.047);
    cov = max(cov, smoothstep(1.0, -1.0, d / (t * px))); }
  }
  return cov;
}
// the hall: nave, square pillars, gallery, girders. mat 0 concrete 1 floor 2 window
float hall(vec3 ro, vec3 rd, out vec3 n, out float mat) {
  float t = 1e4; mat = 0.0; n = vec3(0, 0, -1);
  if (rd.y < -1e-4) { t = -ro.y / rd.y; n = vec3(0, 1, 0); mat = 1.0; }
  if (rd.y > 1e-4) { float a = (18.4 - ro.y) / rd.y, z = mod(ro.z + rd.z * a, 7.0), side = rd.z > 0.0 ? (7.0 - z) / rd.z : (z - 1.0) / max(-rd.z, 1e-4); if (z < 1.0) { t = a; n = vec3(0, -1, 0); } else if (side * rd.y < 1.6) { t = a + side; n = vec3(0, 0, -sign(rd.z)); } else { t = (20.0 - ro.y) / rd.y; n = vec3(0, -1, 0); } }
  float e = rd.z > 0.0 ? (62.0 - ro.z) / rd.z : (-10.0 - ro.z) / min(rd.z, -1e-4); if (e < t) { t = e; n = vec3(0, 0, -sign(rd.z)); mat = 0.0; vec3 p = ro + rd * t; if (rd.z > 0.0 && p.y > 3.0 && p.y < 16.0 && abs(p.x) < 8.0 && abs(mod(p.x + 2.0, 4.0) - 2.0) < 1.25) mat = 2.0; }
  if (abs(rd.x) > 1e-4) {
    float s = sign(rd.x), a = (s * 10.5 - ro.x) / rd.x; if (a < t && a > 0.0) {
      vec3 p = ro + rd * a, sx = vec3(-s, 0, 0); float z = mod(p.z, 7.0), side = rd.z > 0.0 ? (7.0 - z) / rd.z : (z - 1.5) / max(-rd.z, 1e-4), ax = abs(rd.x);
      if (p.y > 7.3 && p.y < 8.4) { t = a; n = sx; mat = 0.0; } else if (z < 1.5) { t = a; n = sx; mat = 0.0; }
      else { float o = a + 5.0 / ax, ty = p.y < 7.3 ? (rd.y > 0.0 ? (7.3 - p.y) / rd.y : 1e4) : (rd.y < 0.0 ? (8.4 - p.y) / rd.y : 1e4);
        if (side * ax < 1.5 && a + side < t) { t = a + side; n = vec3(0, 0, -sign(rd.z)); mat = 0.0; } else if (ty * ax < 5.0 && a + ty < t) { t = a + ty; n = vec3(0, -sign(rd.y), 0); mat = 0.0; }
        else if (o < t) { t = o; n = sx; mat = 0.0; vec3 w = ro + rd * o; float wz = mod(w.z, 7.0); if (w.y > 10.0 && w.y < 17.0 && wz > 2.6 && wz < 5.9) mat = 2.0; } } } }
  return t;
}
vec3 trace(vec3 ro, vec3 rd, vec2 sc) {
  vec3 col = vec3(0), att = vec3(1); const uint ALL = 0xFFFFFFu; bool wetb = false; ivec2 tl = clamp(ivec2(floor(vec2(sc.x * 9.0 / 16.0 + 0.5, sc.y + 0.5) * vec2(48, 27))), ivec2(0), ivec2(47, 26)); uvec4 M = uvec4(texelFetch(uSim, tl + ivec2(0, 32), 0));
  for (int b = 0; b < 2; b++) {
    vec3 n; float mat, tm = hall(ro, rd, n, mat); int id = -1; float mark = 0.0;
    for (uint q0 = M.w; q0 != 0u; q0 &= q0 - 1u) { int k = low(q0 & (~q0 + 1u)); vec3 p = G(k, 0).xyz, m = G(k, 2).xyz; float dn = dot(rd, m), h = dot(p - ro, m) / (abs(dn) < 1e-4 ? 1e-4 : dn); if (h > 0.02 && h < tm) { vec3 q = ro + rd * h - p; float r2 = dot(q, q); if (r2 < DR * DR) { tm = h; id = k; n = dn < 0.0 ? m : -m; mark = r2 / (DR * DR); } } }
    // the halo's flat steel band
    { float dn = dot(rd, Rn), h = dot(Rc - ro, Rn) / (abs(dn) < 1e-4 ? 1e-4 : dn); if (h > 0.02 && h < tm) { float r = length(ro + rd * h - Rc); if (r > RR && r < RR + 0.55) { tm = h; id = 100; n = vec3(r - RR); } } }
    if (b == 0 || wetb) { float c = people(ro, rd, tm); att *= 1.0 - c; if (b == 0) crowd = c; }
    if (att.r + att.g + att.b < 0.01) break;
    // beams and rims in front of whatever was hit
    vec2 bs = vec2(0); bool fine = b == 0; float flare = 0.0;
    for (uint q0 = M.x | M.y | M.z; q0 != 0u; q0 &= q0 - 1u) {
      uint bit = q0 & (~q0 + 1u); int k = low(bit); float I = S(k, 4).w; if (I < 0.006) continue; vec3 L = G(k, 4).xyz, a = G(k, 5).xyz; vec4 c = G(k, 6); float g = 0.0, s0 = length(a - L);
      if ((M.x & bit) != 0u) { g += beam(ro, rd, tm, L, a, 0.0, fine); vec3 q = L - ro; float t = dot(q, rd); if (t > 0.0 && t < tm + 0.5) { float d2 = dot(q, q) - t * t; g += 0.02 / (d2 + 0.01) * exp(-d2 * 2.0) * smoothstep(1.0, 0.3, d2); } }
      if ((M.y & bit) != 0u && c.w > -1.5) g += beam(ro, rd, tm, a, c.xyz, s0, fine);
      if ((M.z & bit) != 0u && c.w > -1.5) { vec4 d = G(k, 7); if (d.w > -1.5) g += 0.8 * (1.0 - 0.9 * open) * beam(ro, rd, tm, c.xyz, d.xyz, s0 + length(c.xyz - a), fine); }
      vec3 q = G(k, 10).xyz - ro; float t = dot(q, rd); if (t > 0.0 && t < tm + 0.6) { float d2 = dot(q, q) - t * t; g += 0.016 / (d2 + 0.02) * exp(-d2 * 3.0) * smoothstep(1.0, 0.3, d2); }   // the spot where it ends
      bs[k % 2] += I * g;
    }
    for (uint q0 = M.w; q0 != 0u; q0 &= q0 - 1u) {
      int k = low(q0 & (~q0 + 1u)); vec3 m = G(k, 2).xyz, p = G(k, 0).xyz, q = p - ro; float rim = S(k, 2).w, z = S(k, 3).w, t = dot(q, rd), d2 = dot(q, q) - t * t; if (d2 > 3.2 || t < -1.2) continue;
      if (z > 0.01 && t < tm + 1.2) flare += z * (0.35 / (d2 + 0.25)) * smoothstep(3.2, 0.5, d2) * smoothstep(0.5, 4.0, t);
      vec3 cp; vec2 h = circle(ro, rd, p, m, DR + 0.03, cp); if (h.y > tm + 0.06) continue; float w = 0.045, ww = max(w, 0.9 * h.y * px), e = exp(-h.x * h.x / (ww * ww)) * w / ww + 0.006 / (h.x * h.x + 0.05) * smoothstep(3.2, 1.2, d2);
      vec3 v = cp - p; float arc = 0.35 + 0.65 * pow(0.5 + 0.5 * sin(atan(v.y, v.x + v.z * 0.7) + uBeatPhase * PI * 0.5 + float(k) * 0.8), 3.0); col += att * cA * (3.2 * (rim + z) * arc * e);
    }
    bs = 1.0 - exp(-bs * 0.62); col += att * (4.6 * (cD * bs.x + cE * bs.y) + 1.6 * (bs.x * bs.x * bs.x + bs.y * bs.y * bs.y) + mix(vec3(1.0), cA, 0.25) * flare);
    { vec3 cp; vec2 h = circle(ro, rd, Rc, Rn, RR, cp); if (h.y < tm + 0.3) { vec3 v = cp - Rc; float an = atan(dot(v, Rv), dot(v, Ru)), lamp = 0.55 + 0.45 * cos(an * 72.0), chase = 0.30 + 0.70 * pow(0.5 + 0.5 * cos(an - uBeatPhase * PI * 0.5), 2.0 + 4.0 * (1.0 - eye)); chase = mix(chase, 1.0, max(open, uHold)); float w = 0.085, ww = max(w, h.y * px);
        col += att * cA * ringI * chase * (6.0 * mix(lamp, 0.55, sat(ww * 9.0 - 0.8)) * exp(-h.x * h.x / (ww * ww)) * w / ww + mix(1.0, 0.5, open) * (0.055 / (h.x * h.x + 0.12) + 0.028 / (h.x + 0.5))); } }
    // the curtain of light that falls from the halo (long notes) or shoots through it at us (drop)
    float cur = (0.30 * uHold + 0.10 * (1.0 - uQuiet)) * (1.0 - open) + 0.07 * open * (0.25 + 0.75 * fl);
    if (cur > 0.01) { vec3 q = ro - Rc, ax = Rn; float kz = 0.06 * open, oz = dot(q, ax), dz = dot(rd, ax); vec3 op = q - ax * oz, dp = rd - ax * dz; float A = dot(dp, dp) - kz * kz * dz * dz, B = dot(op, dp) - kz * dz * (RR + kz * oz), D = dot(op, op) - (RR + kz * oz) * (RR + kz * oz), disc = B * B - A * D;
      if (disc > 0.0) for (int k = 0; k < 2; k++) { float t = (-B + (k == 0 ? -1.0 : 1.0) * sqrt(disc)) / A, z = oz + dz * t; if (t < 0.1 || t > tm || z < 0.0) continue; vec3 v = op + dp * t; float an = atan(dot(v, Rv), dot(v, Ru)); vec3 nn = normalize(v);
        float st = 0.25 + 0.75 * pow(0.5 + 0.5 * cos(an * 36.0 + open * z * 0.35), 6.0), sm = noise(vec2(an * 5.0 + uTime * 0.1, z * 0.25 - uTime * (0.3 + 3.0 * open))); col += att * mix(cA, cB, 0.35 * open) * cur * st * (0.2 + 1.2 * sm * sm) * min(0.35 / (abs(dot(rd, nn)) + 0.05), 2.0) * exp(-z * 0.07) * smoothstep(0.0, 1.5, t); } }
    // the lamp behind the eye
    if (b == 0 && open > 0.01) { vec3 q = C - Ax * 7.0 - ro; float t = dot(q, rd), d2 = dot(q, q) - t * t; if (tm > t || (id < 0 && t > 0.0)) { float I = open * (0.25 + 0.75 * fl); col += att * mix(cB, vec3(1), 0.5) * I * (16.0 * exp(-d2 * 1.8) + 0.25 / (d2 + 0.3)); } else col += att * cB * open * fl * 0.03 / (d2 * 0.06 + 0.5); }
    // the pillar of light through the pupil, seen from the side
    if (view > 1.5 && open > 0.01) { vec3 a = C - Ax * 7.0, r = ro - a; float bd = dot(rd, Ax), den = max(1.0 - bd * bd, 1e-3), t = clamp((bd * dot(Ax, r) - dot(rd, r)) / den, 0.0, tm), s = dot(Ax, r) + bd * t; if (s > 0.0) { vec3 q = r + rd * t - Ax * s; float w = 0.22 + 0.028 * s, d2 = dot(q, q) / (w * w); col += att * mix(cB, vec3(1), 0.4) * open * (0.15 + 0.85 * fl) * 0.9 * exp(-d2 * 1.6) * min(1.0 / sqrt(den), 2.5) * (0.6 + 0.6 * noise(vec2(s * 0.5 - uTime * 3.0, 2.0))) / (1.0 + 0.05 * s); } }
    // haze: air lit by the halo and by the far end
    { vec3 q = Rc - ro; float t = clamp(dot(q, rd), 0.0, tm), d = length(ro + rd * t - Rc); col += att * cA * ringI * mix(0.075, 0.010, open) / (1.0 + 0.02 * d * d) * smoothstep(0.0, 20.0, tm); }
    // low mist behind the first rows, lit by the ring and by whatever beams are on
    if (fine) { float te = min(tm, (9.6 - ro.x * sign(rd.x)) / max(abs(rd.x), 1e-3)), ky = 0.55, dy = ky * rd.y, h0 = exp(-ky * ro.y), sum = abs(dy) < 1e-3 ? h0 * te : h0 * (1.0 - exp(-dy * te)) / dy;   // thickness along the ray, thinner with height
      if (sum > 0.05) { vec3 q = ro + rd * te * mix(0.5, 0.85, smoothstep(0.03, -0.10, rd.y)); float n1 = noise(q.xz * vec2(0.22, 0.30) + vec2(uTime * 0.12, 0.0)), n2 = noise(q.xz * 0.75 - vec2(uTime * 0.2, 3.0)), x = smoothstep(-7.0, 7.0, q.x + 5.0 * (n2 - 0.5));
        col += att * (1.0 - exp(-sum * 0.13)) * smoothstep(0.0, 14.0, q.z) * (0.25 + 1.5 * n1 * n1 + 0.5 * n1 * n2) * mix(1.0, 0.25, open) * (cA * ringI * 0.14 + (cD * lit.x * (1.0 - x) + cE * lit.y * x) * 0.75); } }
    { float z = ro.z + rd.z * tm; vec2 e = ro.xy + rd.xy * (62.0 - ro.z) / max(rd.z, 0.05) - vec2(0.0, 8.0); col += att * cB * (0.020 + mix(0.16, 0.05, open) * uBack) * smoothstep(20.0, 62.0, z) * exp(-dot(e, e) * 0.006); }
    vec3 p = ro + rd * tm;
    if (id == 100) { col += att * (cA * ringI * mix(1.0, 0.4, open) * (0.05 + 0.25 * exp(-n.x * 9.0)) + 0.004); break; }
    if (id >= 0) { float z = S(id, 3).w; col += att * (0.004 + 0.02 * cA * S(id, 2).w * mark * mark + z * (3.0 - 2.0 * mark) + (id % 2 == 0 ? cD : cE) * max(S(id, 4).w - 0.2, 0.0) * (1.0 - 0.75 * mark)); if (b > 0) { col += att * (cA * ringI * 0.05 + (cD * lit.x + cE * lit.y) * 0.05); break; } M = uvec4(ALL, ALL, 0u, ALL); att *= vec3(0.80, 0.84, 0.88); ro = p + n * 0.01; rd = reflect(rd, n); continue; }   // a lit mirror fills with the colour of its beam
    if (mat > 1.5) { vec2 g = n.x != 0.0 ? p.zy : p.xy; float mu = smoothstep(0.03, 0.09, abs(fract(g.x * 1.2) - 0.5)) * smoothstep(0.03, 0.09, abs(fract(g.y * 0.8) - 0.5)); col += att * cB * mu * (n.x != 0.0 ? 0.018 : 0.10 + mix(0.9, 0.35, open) * uBack); break; }
    // light on concrete
    vec3 v = p - Rc; v -= Rn * dot(v, Rn); vec3 near = Rc + RR * normalize(v + 1e-4) - p; float dd = dot(near, near); vec3 E = cA * ringI * 1.5 * (0.35 + 0.65 * max(dot(n, near) / sqrt(dd), 0.0)) / (1.0 + 0.055 * dd);
    if (b > 0) E += (cD * lit.x + cE * lit.y) * 0.2; else for (int k = 0; k < N; k++) { vec4 q = G(k, 10); if (q.w < 0.006) continue; vec3 r = q.xyz - p; float d2 = dot(r, r); E += (k % 2 == 0 ? cD : cE) * q.w * (4.5 * exp(-d2 * 5.0) + 0.60 / (1.0 + 1.2 * d2)); }
    vec2 g = abs(n.y) > 0.5 ? p.xz : abs(n.x) > 0.5 ? p.zy : p.xy; float tx = b == 0 ? 0.40 + 0.55 * noise(g * vec2(0.9, 0.5)) + 0.25 * noise(g * 3.1) : 0.8; if (b == 0 && mat < 0.5) tx *= 0.75 + 0.25 * smoothstep(0.0, 0.04, abs(fract(g.y * 0.5) - 0.5));
    col += att * E * mix(0.30, 0.055, open) * tx;
    if (mat < 0.5 || b > 0) break;
    float wet = smoothstep(0.22, 0.60, 0.65 * noise(p.xz * 0.23 + 4.0) + 0.35 * noise(p.xz * 0.6 + 9.0)), fr = 0.04 + 0.96 * pow(1.0 - sat(-rd.y), 5.0); vec2 rp = (vec2(noise(p.xz * 5.0), noise(p.xz * 5.0 + 40.0)) - 0.5) * mix(0.022, 0.005, wet);
    att *= mix(0.22, 0.85, wet) * mix(0.50, 1.0, fr); M = uvec4(texelFetch(uSim, tl + ivec2(0, 59), 0)); wetb = true; n = normalize(vec3(rp.x, 1.0, rp.y)); ro = p + vec3(0, 0.01, 0); rd = reflect(rd, n); rd.y = max(rd.y, 0.002);
  }
  return col;
}
void main() {
  vec4 R = G(0, 9); if (R.w < 0.01) { oCol = vec4(0); return; } px = 1.0 / (uRes.y * R.w); vec2 p = (vUv - 0.5) * vec2(uRes.x / uRes.y, 1.0); vec4 w = G(1, 9); vec3 u = G(2, 9).xyz, v = G(3, 9).xyz;
  cA = S(5, 8).rgb; cD = S(6, 8).rgb; cE = S(11, 8).rgb; cB = mix(vec3(0.66, 0.85, 1.0), 0.5 * (cD + cE), 0.35); lit = S(10, 8).xy; Rc = G(0, 8).xyz; Rn = G(1, 8).xyz; Ru = normalize(cross(Rn, vec3(0.31, 0.2, 0.93))); Rv = cross(Rn, Ru); vec4 g = S(4, 8); eye = g.x; open = g.y; Ax = G(7, 8).xyz; fl = S(7, 8).w; view = w.w; crowd = 0.0;
  ringI = (0.22 + 0.55 * max(uStage, 0.7 * uBack) + 0.5 * uHold + 0.25 * eye + 0.8 * open * fl) * mix(1.0, 0.18, uQuiet);
  vec3 c = trace(R.xyz, normalize(w.xyz * R.w + u * p.x + v * p.y), p); oCol = vec4(min(c, vec3(14.0)), crowd);   // alpha: the crowd, which the glow must not wash out
}
