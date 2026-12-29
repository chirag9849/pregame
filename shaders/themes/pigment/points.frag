in vec4 vCol; in float vKind; in float vSeed; out vec4 oCol;
void main() {
  vec2 q = gl_PointCoord * 2.0 - 1.0; float r = dot(q, q); if (r > 1.0 || vCol.a <= 0.0) discard;
  if (vKind > 0.5) {   // a cloud: thick, lumpy, lit from the upper left
    vec2 k = q * 1.6 + vSeed; float n = 0.5 * noise(k) + 0.28 * noise(k * 2.1) + 0.16 * noise(k * 4.3), m = 0.5 * noise(k + 0.18) + 0.28 * noise(k * 2.1 + 0.38)+ 0.08, d = smoothstep(0.30, 0.85, n + 0.45 * (1.0 - r) - 0.1) * (1.0 - r) * (1.0 - r);
    oCol = vec4(vCol.rgb * d * clamp(0.7 + 5.0 * (n - m) - 0.4 * dot(q, vec2(0.6, 0.6)), 0.1, 2.2), 0.0);
  } else oCol = vec4(vCol.rgb * (1.0 - r) * (1.0 - r), 0.0);
}
