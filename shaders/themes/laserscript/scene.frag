// name: Laser script
// views: 4
// sim: 64 2
// points: 76800
// mode: triangles
// The dark wall. It only holds the afterimage: what the beam drew stays as a glow in the laser colour and dies away. The strokes themselves are in points.vert.
in vec2 vUv; out vec4 oCol;
vec3 laser(float i) { i = mod(i, 6.0); return i < 0.5 ? vec3(0.0, 0.80, 1.0) : i < 1.5 ? vec3(1.0, 0.03, 0.05) : i < 2.5 ? vec3(0.06, 1.0, 0.22) : i < 3.5 ? vec3(1.0, 0.36, 0.0) : i < 4.5 ? vec3(0.13, 0.14, 1.0) : vec3(1.0, 0.02, 0.50); }
void main() {
  vec4 s1 = texelFetch(uSim, ivec2(1, 0), 0), s2 = texelFetch(uSim, ivec2(2, 0), 0), s5 = texelFetch(uSim, ivec2(5, 0), 0); float space = s2.x * step(0.5, s2.y);
  float zoom = 1.0 - space * (0.012 + 0.05 * exp(-3.0 * s5.z)) * uDt * 60.0; vec3 c = texture(uPrev, (vUv - 0.5) * zoom + 0.5).rgb;
  float y = max(c.r, max(c.g, c.b)), cap = mix(0.055, 0.018, space), life = mix(mix(0.20, 0.45, s2.z), 0.12, space);
  vec3 a = mix(laser(s1.x), c / max(y, 1e-4), space); y = max(min(y, cap) * exp(-uDt / life) - 0.006 * uDt, 0.0);
  oCol = vec4(a * y, 0.0);
}
