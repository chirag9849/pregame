// Finish: glow only near the strong strokes, so the wall between them stays really black. Film curve, a little grain, the colour key and the white-out as in the shared finish.
in vec2 vUv; out vec4 oCol;
void main() {
  vec2 p = vUv - 0.5; vec3 c = texture(uTex, vUv).rgb, b = texture(uBloom, vUv).rgb; float m = max(b.r, max(b.g, b.b)); b *= smoothstep(0.04, 1.1, m);
  c = c * 0.95 + b * 0.17; c *= 1.0 - 0.25 * smoothstep(0.3, 1.05, dot(p, p) * 2.0);
  c = c * (2.51 * c + 0.03) / (c * (2.43 * c + 0.59) + 0.14); c = pow(clamp(c, 0.0, 1.0), vec3(0.4545));
  c = mix(c, vec3(0.93, 0.98, 1.0) * smoothstep(0.25, 0.8, max(c.r, max(c.g, c.b))), 0.22 * uWhite);   // white-out: the strokes turn white, the wall stays black
  float y = lum(c); c = mix(c, mix(min(vec3(uTintR, uTintG, uTintB) * y * 1.45, 1.0), vec3(1.0), 0.82 * smoothstep(0.5, 1.0, y)), uTint);
  float g = hash(gl_FragCoord.xy + 317.0 * uSeed) + hash(gl_FragCoord.yx + 171.0 * uSeed + 57.0) - 1.0; oCol = vec4(clamp(c + g * (0.012 * sqrt(y) * (1.1 - y) + 0.6 / 255.0), 0.0, 1.0), 1.0);
}
