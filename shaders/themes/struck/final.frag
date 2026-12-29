// The default finish without lens blur. The white-out is left out on purpose: here the lightning is the white, and black sky has to stay black beside it.
in vec2 vUv; out vec4 oCol;
void main() {
  vec2 p = vUv - 0.5; float r2 = dot(p, p) * 2.0;
  vec3 c = texture(uTex, vUv).rgb;
  vec3 b = texture(uBloom, vUv).rgb; c = c * 0.92 + b * 0.16 + max(b - c, 0.0) * 0.08;
  c *= 1.0 - 0.40 * smoothstep(0.2, 1.05, r2);
  c = c * (2.51 * c + 0.03) / (c * (2.43 * c + 0.59) + 0.14);          // film curve
  c = pow(clamp(c, 0.0, 1.0), vec3(0.4545));
  float y = lum(c); c = mix(c, mix(min(vec3(uTintR, uTintG, uTintB) * y * 1.45, 1.0), vec3(1.0), 0.82 * smoothstep(0.5, 1.0, y)), uTint);
  float g = hash(gl_FragCoord.xy + 317.0 * uSeed) + hash(gl_FragCoord.yx + 171.0 * uSeed + 57.0) - 1.0;
  oCol = vec4(clamp(c + g * (0.025 * sqrt(y) * (1.1 - y) + 1.2 / 255.0), 0.0, 1.0), 1.0);
}
