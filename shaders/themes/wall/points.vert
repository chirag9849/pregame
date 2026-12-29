// Dust and crumbs. The first 700 are soft clouds: a puff out of the joints when slabs slam home on the beat, a great one when the wall breaks. The rest are crumbs that fall: a few on every kick, many while something hits the wall from behind.
out float vA; out float vSoft;
void main() {
  int L = int(uView + 0.5) & 3; vec4 X = texelFetch(uSim, ivec2(62, L * 5), 0), G = texelFetch(uSim, ivec2(63, L * 5), 0); float bk = G.x;
  vec2 rows = L == 1 ? vec2(7.0, 0.285714) : L == 2 ? vec2(7.0, 0.3083) : vec2(4.0, 0.5); float i = float(gl_VertexID); vec3 p; float size, a;
  if (gl_VertexID < 700) {
    vSoft = 1.0; bool boom = uDropAge < 3.5 && uSlow < 0.5; float age = boom ? uDropAge : uBeatAge, n = boom ? 1.0 : uBeat; vec3 r = hash3(i * 3.7 + n * 17.0), q = hash3(i * 5.1 + n * 7.0);
    p = vec3((r.x - 0.5) * 3.5, (floor(r.y * (rows.x + 1.0)) - rows.x * 0.5) * rows.y, -0.03);
    if (boom) { p.y = (r.y - 0.5) * 2.0; p.xy *= 0.8 + (1.0 - exp(-age * 2.2)) * (0.5 + q.x); p.z = -(1.0 - exp(-age * 2.5)) * 1.3 * q.y; p.y -= 0.12 * age * age; size = 160.0 + 420.0 * (1.0 - exp(-age * 1.8)) * (0.4 + q.z); a = step(i, 260.0) * 0.040 * smoothstep(0.02, 0.12, age) * exp(-age * 2.0); }
    else { p.xy += (q.xy - 0.5) * vec2(0.25, 0.3) * (1.0 - exp(-age * 5.0)); p.y -= 0.10 * age; p.z -= 0.2 * age; size = 60.0 + 300.0 * (1.0 - exp(-age * 5.0)) * (0.4 + q.z); a = step(r.z, 0.07 * uDrums * (1.0 - uSlow) + 0.12 * uBuild) * 0.028 * (1.0 - 0.6 * X.z) * exp(-age * 5.0) * smoothstep(0.0, 0.03, age); }
    a *= 0.35 + bk;
  } else {
    vSoft = 0.0; float life = 1.6 + 1.6 * hash(i * 1.3), t = uTime / life + hash(i * 2.1), n = floor(t), g = fract(t) * life; vec3 r = hash3(i * 3.7 + n * 17.0), q = hash3(i * 5.1 + n * 7.0);
    p = vec3((r.x - 0.5) * 3.5, (floor(r.y * (rows.x + 1.0)) - rows.x * 0.5) * rows.y, -0.03 - 0.25 * q.x * g); p.x += (q.y - 0.5) * 0.16 * g; p.y -= 1.6 * g * g * (0.4 + q.z) + 0.05 * g;
    float much = uBuild * uBuild * 0.9 + 0.10 * uDrums * uEnergy * (1.0 - uSlow) + 0.02; much *= 1.0 - 0.8 * smoothstep(0.7, 1.0, X.z);
    size = 1.6 + 5.0 * q.z * q.z * q.z; a = step(r.z, much) * smoothstep(0.0, 0.1, g) * smoothstep(life, life * 0.6, g) * (0.25 + 2.0 * bk) * exp(-0.8 * length(p.xy)) * 0.55;
  }
  float z = p.z + 2.9; vec2 s = X.xy + (p.xy - X.xy) * 2.9 / z; gl_Position = vec4(s.x * uRes.y / uRes.x, s.y, 0, 1); gl_PointSize = size * uRes.y / 1080.0; vA = a; if (a <= 0.0003) gl_Position = vec4(9);
}
