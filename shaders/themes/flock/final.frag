// The default finish without its lens blur: here the alpha of the picture is the shadow of the birds, not a blur.
in vec2 vUv; out vec4 oCol;
void main() {
  vec2 p = vUv - 0.5; float r2 = dot(p, p) * 2.0; vec3 c = texture(uTex, vUv).rgb, b = min(texture(uBloom, vUv).rgb, 1.6); c = c * 0.96 + (b * 0.10 + max(b - c, 0.0) * 0.05) * (1.0 - 0.6 * uDrop);
  c *= 1.0 - 0.45 * smoothstep(0.2, 1.05, r2); c = max(c - 0.0025, 0.0) * (1.0 + 0.8 * uWhite * exp(-uDropAge * 2.0));     // white-out: more light, but the birds stay black
  c = c * (2.51 * c + 0.03) / (c * (2.43 * c + 0.59) + 0.14);
  c = pow(clamp(c, 0.0, 1.0), vec3(0.4545));
  float y = lum(c); c = mix(c, mix(min(vec3(uTintR, uTintG, uTintB) * y * 1.45, 1.0), vec3(1.0), 0.82 * smoothstep(0.5, 1.0, y)), uTint);
  float g = hash(gl_FragCoord.xy + 317.0 * uSeed) + hash(gl_FragCoord.yx + 171.0 * uSeed + 57.0) - 1.0;
  oCol = vec4(clamp(c + g * (0.025 * sqrt(y) * (1.1 - y) + 1.2 / 255.0), 0.0, 1.0), 1.0);
}
