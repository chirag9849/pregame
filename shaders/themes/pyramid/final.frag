// Neon finish: colours stay pure when they get bright and black stays black, also in a white-out (that one makes the lamps burn instead of fogging the picture).
in vec2 vUv; out vec4 oCol;
void main() {
  vec2 p = vUv - 0.5; float r2 = dot(p, p) * 2.0; vec3 c = texture(uTex, vUv).rgb, b = texture(uBloom, vUv).rgb;
  c = c * 0.95 + b * 0.11 + max(b - c, 0.0) * 0.05; c *= (1.0 - 0.35 * smoothstep(0.2, 1.05, r2)) * (1.0 + 0.2 * uWhite);
  float m = max(max(c.r, c.g), max(c.b, 1e-5)), k = m * (2.51 * m + 0.03) / (m * (2.43 * m + 0.59) + 0.14);
  c = c / m * k; c = mix(c, vec3(k), smoothstep(0.9, 7.0, m) * 0.8);
  c = pow(sat(c), vec3(0.4545));
  float y = lum(c); c = mix(c, mix(min(vec3(uTintR, uTintG, uTintB) * y * 1.45, 1.0), vec3(1.0), 0.82 * smoothstep(0.5, 1.0, y)), uTint);
  float g = hash(gl_FragCoord.xy + 317.0 * uSeed) + hash(gl_FragCoord.yx + 171.0 * uSeed + 57.0) - 1.0;
  oCol = vec4(sat(c + g * (0.02 * sqrt(y) * (1.1 - y) + 1.2 / 255.0)), 1.0);
}
