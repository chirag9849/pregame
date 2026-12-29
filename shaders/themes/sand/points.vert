// First the grains, then their shadows on the plate, then their mirror pictures in the metal. Nearly the nearest grain wins: each writes with a weight that grows steeply with its height.
flat out vec3 vC; flat out vec4 vA; flat out vec4 vB; flat out int vK;
// The figure. s0 = (figure number, its age, pitch, 1 = drop figure), s2 = (ring phase, macro x, macro y, line width). Kept the same in every file of this look.
const vec2 PL = vec2(1.78, 1.0);
const vec3 M[10] = vec3[10](vec3(1, 3, 1), vec3(2, 4, -1), vec3(3, 5, 1), vec3(1, 5, -1), vec3(2, 6, 1), vec3(3, 5, -1), vec3(4, 6, 1), vec3(1, 7, 1), vec3(3, 7, -1), vec3(5, 7, 1));
vec4 st(int i) { return texelFetch(uSim, ivec2(1023 - i, 1023), 0); }
float fig(vec2 p, vec4 s0, vec4 s2) {
  int i = int(s0.x + 0.5) % 10;
  if (s0.w > 0.5) { float r = length(p) + 1e-4, n = float(6 + 2 * (i % 4)), k = 8.5 + 1.5 * float(i % 3); return cos(k * r - s2.x) + 0.93 * smoothstep(0.0, 0.5, r) * cos(n * atan(p.y, p.x)); }
  vec3 m = M[i]; vec2 q = (p + 1.0) * PI * 0.5; return cos(m.x * q.x) * cos(m.y * q.y) + m.z * cos(m.y * q.x) * cos(m.x * q.y);
}
vec3 figd(vec2 p, vec4 s0, vec4 s2) { float e = 0.004, f = fig(p, s0, s2); return vec3(f, (vec2(fig(p + vec2(e, 0), s0, s2), fig(p + vec2(0, e), s0, s2)) - f) / e); }
vec2 rnd(ivec2 g, int salt) {                                        // even random numbers for a grain (PCG), no combs or stripes
  uvec3 v = uvec3(uint(g.x), uint(g.y), uint(salt)) * 1664525u + 1013904223u; v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y; v ^= v >> 16u; v.x += v.y * v.z; v.y += v.z * v.x; return vec2(v.xy >> 8u) / 16777216.0;
}
// The camera: ro, right, up, forward, zoom. Kept the same in scene.frag and points.vert.
void cam(vec4 s2, out vec3 ro, out mat3 m, out float zoom, out float focus) {
  float a = min(uViewAge, 60.0), h1 = hash(uViewSeed), h2 = hash(uViewSeed + 7.0), sd = h2 < 0.5 ? -1.0 : 1.0, t = uTime; vec3 ta, up = vec3(0, 1, 0);
  if (uView < 0.5) { ta = vec3(0); ro = vec3(0.10 * sin(t * 0.07), -0.10 + 0.08 * sin(t * 0.05), 2.5 - 0.10 * (1.0 - exp(-a * 0.05))); zoom = 2.95; up = vec3(0.05 * sin(t * 0.06), 1, 0); }
  else if (uView < 1.5) { ro = vec3(sd * (0.35 + 0.2 * h1) - sd * 0.012 * a, -1.14, 0.19 + 0.05 * h1); ta = vec3(-sd * 0.05, 0.2, 0.07); zoom = 1.9; up = vec3(0, 0, 1); }
  else if (uView < 2.5) { vec2 c = s2.yz; float g = 0.8 * sd + 0.02 * a * sd; ta = vec3(c, 0.004); ro = ta + vec3(sin(g) * 0.32, -cos(g) * 0.32, 0.15 + 0.05 * h1); zoom = 1.9; up = vec3(0, 0, 1); }
  else { float g = 0.42 * sin(t * 0.11 + 6.0 * h1); ta = vec3(0, 0, 0.0); ro = vec3(sin(g) * 2.6, -0.55, cos(g) * 2.6); zoom = 2.35; }
  vec3 f = normalize(ta - ro), r = normalize(cross(f, up)); m = mat3(r, cross(r, f), f); focus = uView > 0.5 && uView < 1.5 ? 1.0 : length(ta - ro);
}
void main() {
  const int N = 524288; int k = gl_VertexID / N, i = gl_VertexID - k * N; ivec2 g = ivec2(i & 1023, i >> 10);
  gl_Position = vec4(9, 9, 9, 1); gl_PointSize = 1.0; vC = vec3(0); vA = vB = vec4(0); vK = k; if (g.y == 511 && g.x >= 1019) return;
  vec4 P = texelFetch(uSim, g, 0), s0 = st(0), s2 = st(2); bool low = uView > 0.5 && uView < 1.5, macro = uView > 1.5 && uView < 2.5, sun = uView > 2.5;
  if (k == 2 && !low && !macro) return;
  vec2 h = rnd(g, 4), h2 = rnd(g, 5); vec3 p = P.xyz;
  vec3 f = figd(P.xy, s0, s2); float gl = length(f.yz) + 0.25, d = abs(f.x) / gl; vec2 sl = sign(f.x) * f.yz / gl;                // sl = down the side of its ridge
  float pile = sat(1.0 - d / (s2.w * 1.15)), up = smoothstep(0.004, 0.05, P.z), gr = 0.00135 * (0.7 + 0.75 * h2.x), dim = 1.0;
  vec3 ro; mat3 m; float zoom, focus; cam(s2, ro, m, zoom, focus); vec2 fw = normalize(m[2].xy + 1e-5);
  bool ls = rnd(g, 3).y >= 0.5;                                                                                          // the half that the build shakes loose (see sim.frag)
  float busy = max(smoothstep(0.1, 0.35, uBuild), 1.0 - smoothstep(1.0, 2.5, uDropAge)), back = low ? smoothstep(-0.1, 0.7, p.y) : macro ? smoothstep(0.05, 0.55, dot(p.xy - s2.yz, fw)) : 0.0;     // low and close: what flies stands behind the figure as a curtain
  if (!low && !macro && ls && fract(h.x * 31.0) < 0.75 * smoothstep(0.1, 0.35, uBuild) * smoothstep(1.0, 0.8, uBuild)) return;                             // seen from above, fewer grains fly, so the figure stays readable
  if (low || macro) { if ((up > 0.2 || (ls && uBuild > 0.1 && uDropAge > 1.5)) && fract(h.x * 31.0) < 0.8 * busy * (1.0 - back)) return; p.z *= mix(0.6 + 0.4 * back, mix(0.22, macro ? 2.6 : 1.5, back), busy) + (low ? 2.6 * back * (1.0 - busy) * spec(0.05 + 0.75 * abs(P.x) / PL.x, 0.0) * step(uDropAge, 30.0) : 0.0); }
  p.z += pile * s2.w * (low ? 1.7 : macro ? 1.1 : 0.62) * (0.35 + 0.65 * sqrt(h2.y)) + gr;
  if (sun) {
    if (abs(p.x) > 1.0 || length(p.xy) > 1.0) {                                                                              // what lies outside the disc streams off its rim
      float an = 6.2832 * h.x, tt = fract(h.y + uTime * (0.05 + 0.10 * h2.x) ), sp = 0.55 + 0.45 * sin(an * 9.0 + 2.0 * sin(an * 4.0 + uTime * 0.2)); p = vec3(vec2(cos(an), sin(an)) * (1.0 + tt * tt * (0.15 + 0.9 * sp * sp) * (0.5 + 0.8 * uBass)), 0.02 + 0.3 * tt * (h2.y - 0.5)); dim = 0.55 * (1.0 - tt) * (1.0 - tt); pile = 0.0; up = 1.0; if (k == 1) return;
    }
    float tn = 0.05 * uTime; p.xy = rot(tn) * p.xy; sl = rot(tn) * sl;
  }
  float lz = 0.30, la = low || macro ? atan(fw.y, fw.x) + 1.4 * sin(0.2 * uTime) : 0.22 * uTime; vec2 side = p.xy - 2.3 * vec2(cos(la), sin(la)); float ld = length(side); side /= ld;                                                          // one low lamp that travels round the plate
  if (k == 1) { float z = p.z; p.xy += side * z / lz * 0.6; p.z = 0.0; if (z > 0.35) return; dim = 1.0 / (1.0 + 60.0 * z * z / (gr * 400.0)); if (h.y < (macro ? 0.5 : 0.35)) return; }
  if (k == 2) { p.z = -p.z; if (h.y < (low ? 0.5 : 0.75)) return; }
  vec3 q = (p - ro) * m; if (q.z < (macro ? 0.19 : low ? 0.24 + 0.21 * busy : 0.10)) return; float px = 0.5 * uRes.y * zoom / q.z, R = gr * px, asp = uRes.x / uRes.y; vec2 n = q.xy * zoom / q.z; n.x /= asp;
  float ap = low ? 0.0045 : macro ? 0.0055 : 0.0, coc = ap * abs(1.0 / focus - 1.0 / q.z) * 0.5 * uRes.y * zoom; coc = min(coc, macro ? 9.0 : 11.0); if (k == 2) coc += 2.0 + 0.10 * R; if (k == 1) coc *= 0.6;
  float R0 = max(R, k == 1 ? 1.5 : 1.15), Rb = sqrt(R0 * R0 + coc * coc), cover = min(R * R / (R0 * R0) * 1.6, 1.0) * R0 * R0 / (Rb * Rb);
  if (any(greaterThan(abs(n), vec2(1.0) + 2.0 * Rb / uRes))) return; if (cover < 0.004) return;
  // light on it
  // The steady light (st(3).w) follows the lamps slowly, so the whole picture never flashes. The beat is one ring that runs out from the middle, strongest in one wedge that steps round the plate.
  vec2 pc = macro ? (P.xy - s2.yz) * 2.5 : P.xy; vec4 s4 = st(4); float r = length(pc), s = st(3).w, ag = s4.x, fr = 0.45 + 8.0 * ag - r, wd = smoothstep(0.62, 0.72, cos(atan(pc.y, pc.x) - 1.0472 * uBeat));
  float ring = pow(min(s4.z, 1.0), 0.6) * mix(1.0, 0.45, uSlow) * exp(-mix(8.0, 5.0, uSlow) * ag) * max(fr < 0.0 ? exp(-500.0 * fr * fr) : exp(-5.0 * fr), wd * exp(-3.0 * ag));             // at once on the beat, sharp in front, then fading
  float lam = (0.05 + 1.35 * sat(0.34 - 1.0 * dot(sl, side))) * 1.9 / (0.6 + 0.45 * ld), gli = 9.0 * pow(0.5 + 0.5 * cos(6.2832 * (h2.x * 57.0 + h.x) + 3.0 * la), 90.0), L;        // the ridge side turned to the lamp, and faces that catch it for a moment
  L = (0.30 + 0.14 * uLevel + 0.40 * s + 0.40 * uHold + 3.6 * ring) * lam * (0.5 + 1.1 * h2.y) + gli * (0.22 + 0.3 * s + 0.9 * ring);
  L += up * (0.35 + 1.5 * h2.x * h2.x) * (0.10 + 0.30 * s + 1.8 * ring + 0.35 * back * busy); if (!low && !macro) L *= 1.0 - (ls ? 0.35 : 0.0) * smoothstep(0.1, 0.35, uBuild) * smoothstep(1.0, 0.8, uBuild);                                                           // what jumps rises into the low beam
  if (low || macro) L *= 1.0 - 0.45 * up * (1.0 - back) * (1.0 - busy);                                                // near the camera the jumping sand stays darker, so the frame does not fill with light
  L *= mix(1.0, 0.45, smoothstep(0.9, 2.0, length(p.xy)) * (sun ? 0.0 : 1.0)) * dim; L *= (1.0 - 0.985 * uQuiet) * (macro ? 1.5 : low ? 1.4 : 3.2); L = 4.0 * L / (4.0 + L);
  if (uDropAge < 1.6) L *= mix(mix(0.10 + 0.5 * h2.y * h2.y, 1.0, smoothstep(0.6, 1.6, uDropAge)), 1.0, smoothstep(-0.40, 0.05, length(P.xy) - 2.6 * uDropAge));           // the light runs outward with the front
  float pr = low || macro ? sat(0.75 - 0.30 * (q.z - focus) / focus) * 0.7 + 0.3 * h2.y : sat(p.z * 5.0) * 0.6 + 0.4 * h2.y, w = exp2(6.0 * sat(pr));
  if (k == 2) { w = 0.10; L *= 0.35; }
  gl_Position = vec4(n, 0.0, 1.0); gl_PointSize = 2.0 * Rb + 2.0; vC = vec3((n * 0.5 + 0.5) * uRes, Rb);
  vA = vec4(L, w, cover, coc / Rb); vB = vec4(h * 6.2832, up * dim * (macro ? 0.05 : low ? 0.12 : 1.0), -dot(side, m[0].xy));
}
