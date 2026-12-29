// name: Pigment tide
// views: 4
// sim: 1280 1620
// points: 36000
// mode: points
// Views: 0 the whole box in the wall, 1 low over the swell, 2 very close on the folds, 3 from the corner of the frame, looking along the wall
in vec2 vUv; out vec4 oCol;
const vec2 AT = vec2(1280.0, 1620.0), DOM = vec2(3.84, 2.16), BOX = vec2(1.50, 0.80);
vec4 tile(vec2 t, float y) { return texture(uSim, (vec2(0, y) + clamp(t, vec2(0.5), vec2(1279.5, 719.5))) / AT); }
vec4 soft(vec2 p, float y) {
  vec2 t = (p / DOM + 0.5) * vec2(1280, 720) - 0.5, i = floor(t), f = t - i, a = (1.0 - f) * (1.0 - f) * (1.0 - f) / 6.0, d = f * f * f / 6.0, b = (4.0 - 6.0 * f * f + 3.0 * f * f * f) / 6.0, c = 1.0 - a - b - d;
  vec2 g0 = a + b, g1 = c + d, h0 = i - 0.5 + b / g0, h1 = i + 1.5 + d / g1;
  return g0.y * (g0.x * tile(vec2(h0.x, h0.y), y) + g1.x * tile(vec2(h1.x, h0.y), y)) + g1.y * (g0.x * tile(vec2(h0.x, h1.y), y) + g1.x * tile(vec2(h1.x, h1.y), y));
}
vec4 mem(int i) { return texelFetch(uSim, ivec2(400 + i, 1500), 0); }
float edge(vec2 p) { vec2 q = abs(p) - BOX; return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0); }
float hgt(vec2 p) { return any(greaterThan(abs(p), DOM * 0.5)) ? 0.0 : tile((p / DOM + 0.5) * vec2(1280, 720), 720.0).x; }
float ggx(vec3 n, vec3 v, vec3 l, float r) { vec3 h = normalize(l + v); float nh = max(dot(n, h), 0.0), a = r * r * r * r, d = nh * nh * (a - 1.0) + 1.0; return a / (3.1416 * d * d) * max(dot(n, l), 0.0) * (0.04 + 0.96 * pow(1.0 - max(dot(v, h), 0.0), 5.0)) / max(4.0 * mix(max(dot(n, v), 0.0), 1.0, 0.2), 0.2); }
// a long tube lamp seen in the gloss
float tube(vec3 r, vec3 l, vec3 across) { return smoothstep(0.11, 0.03, abs(dot(r, across))) * smoothstep(0.25, 0.75, dot(r, l)); }
void main() {
  vec2 s = (vUv - 0.5) * vec2(uRes.x / uRes.y, 1.0) * 2.0; float a = uViewAge, sd = uViewSeed, side = hash(sd) < 0.5 ? -1.0 : 1.0; vec4 m0 = mem(0), m1 = mem(1);
  float drift = sin(uTime * 0.07), push = 0.02 * exp(-uKickAge * 7.0) * uKick, back = smoothstep(0.0, 0.8, max(max(m0.x, m0.y), 0.45 * m1.w));   // back: in a drop view 1 rises and pulls away, so the whole crown is seen
  vec3 ro, ta, up = vec3(0, 1, 0); float fov;
  if (uView < 0.5) { ro = vec3(0.55 * sin(uTime * 0.05 + 0.8), 0.20 * drift, 3.55 - 0.25 * m0.z); ta = vec3(0.04 * drift, 0, -0.1); fov = 0.262; }
  else if (uView < 1.5) { ro = mix(vec3(-1.32 * side, -0.35 + 0.5 * hash(sd + 3.0) + 0.05 * drift, 0.46 + 0.05 * drift), vec3(-2.25 * side, -0.55, 1.95), back); ta = mix(vec3(0.35 * side, 0.10 * drift, -0.42), vec3(0.05 * side, 0.0, 0.15), back); up = vec3(0, 0, 1); fov = mix(0.50, 0.44, back); }
  else if (uView < 2.5) { vec2 c = (hash2(vec2(sd, 4.0)) - 0.5) * vec2(1.5, 0.6); c += 0.05 * vec2(a * 0.15, sin(a * 0.1)); ro = vec3(c + vec2(-0.30 * side, -0.42), 0.75 + 0.85 * m0.x + 0.4 * m0.z); ta = vec3(c, -0.32); fov = 0.36; }
  else { ro = vec3(1.95 * side, -1.05, 1.05 + 0.1 * drift); ta = vec3(0.50 * side, -0.02, -0.12); up = normalize(vec3(0.12 * side, 1, 0.25)); fov = 0.40; }
  ro.z -= push * (uView > 0.5 && uView < 2.5 ? -0.5 : 1.0);
  vec3 f = normalize(ta - ro), rt = normalize(cross(f, up)), u = cross(rt, f), rd = normalize(f + fov * (s.x * rt + s.y * u));
  float top = min(0.40 + 1.2 * max(m0.z, m0.x) + 0.5 * m1.w, 1.5), t = ro.z > top ? (ro.z - top) / max(-rd.z, 1e-3) : 0.0, t0 = t; bool hit = false; vec3 q = ro;
  for (int i = 0; i < 84; i++) { q = ro + rd * t; float dz = q.z - hgt(q.xy); if (dz < 0.0) { hit = true; break; } if (t > 7.0 || q.z > top && rd.z > 0.0) break; t0 = t; t += max(dz * 0.46, 0.0024 + 0.0018 * t); }
  vec3 col = vec3(0.0); float coc = 0.0;
  // lamps: always a little light from the left, the rest is played by the music
  float quiet = 1.0 - 0.7 * uQuiet, kl, kr, kt, glow = 0.30 * mem(12).y + 0.26 * m1.w + 0.06 * uBass;
  vec3 Ll = normalize(vec3(-0.86, 0.50, 0.62)), Lr = normalize(vec3(0.93, 0.36, 0.55)), Cl = vec3(1.0, 0.93, 0.84), Cr = vec3(0.72, 0.84, 1.0);
  if (hit) {
    for (int i = 0; i < 6; i++) { float m = 0.5 * (t0 + t); q = ro + rd * m; if (q.z < hgt(q.xy)) t = m; else t0 = m; }
    q = ro + rd * t; vec2 p = q.xy; float d = edge(p); vec4 rel = soft(p, 720.0), m2 = mem(2);
    // every lamp lights its own part of the sea: a pool where the kick lands, the left, the right, from above
    vec4 lp = mem(11);
    kl = (0.62 - 0.34 * uDrums * uEnergy + 0.5 * m1.w + 0.9 * m0.x + 5.0 * lp.x * (0.25 + 0.85 * exp(-dot(p - m2.xy, p - m2.xy) * 2.2)) + 3.0 * lp.y * smoothstep(0.7, -1.3, p.x)) * quiet; kr = (0.06 + 0.5 * m0.x + 3.0 * lp.z * smoothstep(-0.7, 1.3, p.x) + 0.6 * lp.x) * quiet; kt = (0.10 + 2.0 * lp.w * smoothstep(-0.7, 0.8, p.y)) * quiet; float crown = mix(1.0, 0.07 + 1.4 * smoothstep(-0.08, 0.32, q.z), m1.w); kl *= crown; kr *= crown; kt *= crown; kl = 4.0 * (1.0 - exp(-kl / 4.0));   // a held note: the light stays on the one fold that rises
     kr = 3.5 * (1.0 - exp(-kr / 3.5));
    vec3 n; float gloss = 1.0; vec3 al, em = vec3(0.0);
    vec2 pin = clamp(p, -BOX + 0.012, BOX - 0.012); float hin = hgt(pin);
    if (m0.y < 0.4 && abs(d + 0.008) < 0.012 && q.z < 0.03 && q.z > hin + 0.02) {              // inner wall of the box
      vec2 o = BOX - abs(p); n = o.x < o.y ? vec3(-sign(p.x), 0, 0) : vec3(0, -sign(p.y), 0); al = vec3(0.010); gloss = 0.06; rel.yzw = vec3(smoothstep(-0.9, 0.0, q.z));
    } else {
      float e = 0.0042; vec2 lo = d < 0.0 && m0.y < 0.4 ? -BOX + 0.004 : vec2(-9.0), hi = -lo;
      n = normalize(vec3(soft(clamp(p - vec2(e, 0), lo, hi), 720.0).x - soft(clamp(p + vec2(e, 0), lo, hi), 720.0).x, soft(clamp(p - vec2(0, e), lo, hi), 720.0).x - soft(clamp(p + vec2(0, e), lo, hi), 720.0).x, 2.0 * e));
      vec4 c = soft(p, 0.0), w = max(vec4(c.xyz, 1.0 - c.x - c.y - c.z), 0.0); w = w * w * w; w /= dot(w, vec4(1.0)); float tn = smoothstep(0.2, 0.8, 0.5 + 0.5 * sin(c.w * 34.0));
      al = w.x * mix(mem(4).rgb, mem(7).rgb, tn) + w.y * mix(mem(5).rgb, mem(8).rgb, tn) + w.z * mix(mem(6).rgb, mem(9).rgb, tn) + w.w * vec3(0.004, 0.004, 0.006); gloss = 1.0 - 0.65 * w.w;
      if (any(greaterThan(abs(p), DOM * 0.5 - 0.006))) { rel = vec4(0, 1, 1, 1); n = vec3(0, 0, 1); }
      if (d > 0.0 && rel.x < 0.052 && rel.x < 0.012 + step(d, 0.045)) { al = d < 0.045 ? vec3(0.06) : vec3(0.0045) * (0.8 + 0.4 * noise(p * 60.0)); gloss = d < 0.045 ? 0.5 : 0.0; }
      else em = al * glow * smoothstep(-0.45, 0.25, rel.x) * (0.3 + 0.7 * rel.w);
    }
    vec3 v = -rd, r = reflect(rd, n); float fr = 0.04 + 0.30 * pow(1.0 - max(dot(n, v), 0.0), 4.0), wl = max((dot(n, Ll) + 0.12) / 1.12, 0.0), wr = max((dot(n, Lr) + 0.12) / 1.12, 0.0);
    vec3 deep = al * al * 0.6;                                          // light inside the paint keeps its shadows coloured
    col = kl * Cl * (mix(deep, al, rel.y) * wl * mix(0.10, 1.0, rel.y)) + kr * Cr * (mix(deep, al, rel.z) * wr * mix(0.08, 1.0, rel.z)) + kt * al * max(n.y * 0.7 + 0.35 * n.z, 0.0) * rel.w * rel.w + (0.10 * quiet) * al * rel.w;
    col += (1.0 + 1.6 * uQuiet) * gloss * rel.w * (kl * Cl * rel.y * (1.1 * ggx(n, v, Ll, 0.30) + 6.0 * fr * tube(r, Ll, normalize(vec3(0.45, 0.80, 0.0)))) + kr * Cr * rel.z * (0.9 * ggx(n, v, Lr, 0.32) + 4.5 * fr * tube(r, Lr, normalize(vec3(-0.35, 0.9, 0.0)))));
    col += em * crown;
    float foc = uView < 0.5 ? 3.6 : length(ta - ro); if (uView > 0.5) coc = sat(abs(t - foc) / foc * (uView < 1.5 ? 0.9 : 1.3) - 0.18);
    col *= exp(-0.10 * max(t - 2.0, 0.0) * step(0.5, uView));
  }
  oCol = vec4(col, coc * (1.0 - 0.85 * exp(-0.6 * uDropAge)));   // sharp while powder hangs in front
}
