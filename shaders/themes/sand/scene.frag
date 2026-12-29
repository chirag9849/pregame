// name: Sand
// views: 4
// sim: 1024 1024
// points: 1572864
// mode: points
// The black metal plate. r = its light x weight, a = weight (small, so every grain covers it). See points.frag.
in vec2 vUv; out vec4 oCol;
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
  const float WP = 0.05; vec4 s0 = st(0), s2 = st(2); vec3 ro; mat3 m; float zoom, focus; cam(s2, ro, m, zoom, focus);
  vec2 u = (vUv * 2.0 - 1.0) * vec2(uRes.x / uRes.y, 1.0) / zoom; vec3 rd = normalize(m * vec3(u, 1.0)); float L = 0.0, t = -ro.z / rd.z; bool low = uView > 0.5 && uView < 1.5, macro = uView > 1.5 && uView < 2.5, sun = uView > 2.5;
  if (t > 0.0) {
    vec2 p = ro.xy + rd.xy * t; if (sun) p = p * rot(0.05 * uTime); float r = length(p), in1 = sun ? smoothstep(1.0, 0.994, r) : smoothstep(0.0, 0.006, min(PL.x - abs(p.x), PL.y - abs(p.y)));
    vec3 f = figd(p, s0, s2); float br = noise(vec2(p.x * 14.0, p.y * 900.0)) * 0.6 + noise(vec2(p.x * 40.0, p.y * 2300.0)) * 0.4; if (sun) br = noise(vec2(r * 700.0, 3.0)) * 0.7 + 0.3 * noise(vec2(r * 2100.0, 9.0));
    vec3 n = normalize(vec3(0.010 * f.yz * (0.15 + uBass) + vec2(0.0, (br - 0.5) * 0.10), 1.0)), v = -rd;                  // the shaking bends the sheen
    for (int i = 0; i < 2; i++) { float s = i == 0 ? -1.0 : 1.0; vec3 lp = vec3(s * 2.3, 0.5, 0.75) - vec3(p, 0), l = normalize(lp), h = normalize(l + v); float at = 1.0 / (1.0 + dot(lp, lp)), sh = pow(sat(dot(n, h)), macro ? 14.0 : 22.0);
      L += at * (0.018 + 0.55 * sh) * (0.03 + 0.05 * uLevel + 0.25 * st(3).w + 0.15 * uHold); }
    if (low) { vec3 l = normalize(vec3(0, 3.2, 0.42) - vec3(p, 0)); L += 0.30 * pow(sat(dot(n, normalize(l + v))), 240.0) * (0.03 + 0.3 * st(3).w); }
    float rim = sun ? smoothstep(0.012, 0.0, abs(r - 0.994)) : smoothstep(0.010, 0.0, min(abs(PL.x - abs(p.x)), abs(PL.y - abs(p.y)))) * step(abs(p.x), PL.x + 0.01) * step(abs(p.y), PL.y + 0.01);
    L = (L * (0.7 + 0.6 * br)) * in1 + rim * (sun ? 0.5 : 0.10) * (0.06 + 0.8 * st(3).w);
  }
  L = 0.17 * L / (0.17 + L); if (uDropAge < 1.5) L *= mix(0.15, 1.0, smoothstep(0.5, 1.5, uDropAge)); float hz = low ? exp(-abs(rd.z) * 9.0 - 1.2 * u.x * u.x) * (0.008 + 0.09 * st(3).w + 0.05 * uHold) * (1.0 - 0.9 * uQuiet) : 0.0;   // haze over the far edge
  oCol = vec4(L * WP * (1.0 - 0.985 * uQuiet), 0.0, hz, WP);
}
