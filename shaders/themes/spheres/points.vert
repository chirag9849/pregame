// Beams between neighbouring spheres, only after a drop: 56 x 30 wires, two beams each, once in the air and once in the floor.
out float vS; flat out vec3 vC;
const ivec2 N = ivec2(56, 30);
vec4 G(int i) { return texelFetch(uSim, ivec2(i, 36), 0); }
void main() {
  gl_Position = vec4(2.0, 2.0, 2.0, 1.0); vS = 0.0; vC = vec3(0.0); float on = G(5).w; if (on < 0.02) return;
  int s = gl_VertexID / 6, k = gl_VertexID % 6; bool mir = s >= 3360; s %= 3360; bool dz = s >= 1680; s %= 1680; ivec2 c = ivec2(s % 56, s / 56), e = c + (dz ? ivec2(0, 1) : ivec2(1, 0)); if (e.x >= N.x || e.y >= N.y) return;
  vec4 A = texelFetch(uSim, c, 0), B = texelFetch(uSim, e, 0), g = G(1), f = G(2); float P = G(0).x; vec3 a = vec3((float(c.x) + 0.5 - 28.0) * P, A.r, (float(c.y) + 0.5 - 15.0) * P), b = vec3((float(e.x) + 0.5 - 28.0) * P, B.r, (float(e.y) + 0.5 - 15.0) * P);
  float L = length(a - b); if (L > 5.0) return; if (mir) { a.y = -a.y; b.y = -b.y; }
  vec3 X = G(3).xyz, U = cross(f.xyz, X); a -= g.xyz; b -= g.xyz; vec3 u = vec3(dot(a, X), dot(a, U), dot(a, f.xyz)), v = vec3(dot(b, X), dot(b, U), dot(b, f.xyz)); if (min(u.z, v.z) < 0.7) return;
  if (mir && uView > 0.5 && uView < 1.5) return;
  vec2 p = u.xy / u.z * g.w, q = v.xy / v.z * g.w, m = normalize(q - p + 1e-6), w = vec2(-m.y, m.x); bool far = k == 1 || k == 2 || k == 4; float sd = k == 2 || k == 4 || k == 5 ? 1.0 : -1.0, z = far ? v.z : u.z, wd = max(0.012 / z * g.w, 1.3 / 1080.0);
  vec2 r = (far ? q : p) + w * sd * wd * 1.6 + vec2(0.0, f.w); vS = sd * 1.6; vec3 cA = G(7).rgb, cB = G(8).rgb; vC = mix(cA, cB, smoothstep(0.25, 0.75, 0.5 * (A.a + B.a))) * on * (0.25 + 0.5 * (A.b + B.b)) * 0.45 * min(1.0, 0.012 / z * g.w * 1080.0 / 1.3) * smoothstep(5.0, 1.0, L) * (mir ? 0.25 : 1.0) * smoothstep(0.7, 2.0, z);
  gl_Position = vec4(r.x * 2.0 * uRes.y / uRes.x, r.y * 2.0, 0.0, 1.0);
}
