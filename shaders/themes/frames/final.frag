// As the default finish, with less glow in the dark parts so black stays black behind a full rig. The white-out is more light, not a white sheet.
in vec2 vUv; out vec4 oCol;
void main() {
  vec2 p = vUv - 0.5; float r2 = dot(p, p) * 2.0; vec3 c = texture(uTex, vUv).rgb, b = texture(uBloom, vUv).rgb;
  // Thin steel far away: soften only where the picture jumps between neighbours.
  vec3 n = texture(uTex, vUv + vec2(0.0, uTexel.y)).rgb, s = texture(uTex, vUv - vec2(0.0, uTexel.y)).rgb, e = texture(uTex, vUv + vec2(uTexel.x, 0.0)).rgb, w = texture(uTex, vUv - vec2(uTexel.x, 0.0)).rgb;
  float lc = lum(c), hi = max(max(lum(n), lum(s)), max(lum(e), lum(w))), lo = min(min(lum(n), lum(s)), min(lum(e), lum(w))); c = mix(c, (min(n, 4.0) + min(s, 4.0) + min(e, 4.0) + min(w, 4.0) + 2.0 * c) / 6.0, 0.8 * smoothstep(0.15, 0.7, (max(hi, lc) - min(lo, lc)) / (max(hi, lc) + 0.02)));
  c = c * 0.95 + b * 0.075; c = max(c - 0.006, 0.0) * (1.45 + 0.75 * texelFetch(uSim, ivec2(30, 2), 0).x); c *= 1.0 - 0.35 * smoothstep(0.25, 1.05, r2);
  c = c * (2.51 * c + 0.03) / (c * (2.43 * c + 0.59) + 0.14); c = pow(clamp(c, 0.0, 1.0), vec3(0.4545));
  float y = lum(c); c = mix(c, mix(min(vec3(uTintR, uTintG, uTintB) * y * 1.45, 1.0), vec3(1.0), 0.82 * smoothstep(0.5, 1.0, y)), uTint);
  float g = hash(gl_FragCoord.xy + 317.0 * uSeed) + hash(gl_FragCoord.yx + 171.0 * uSeed + 57.0) - 1.0;
  oCol = vec4(clamp(c + g * (0.022 * sqrt(y) * (1.1 - y) + 1.2 / 255.0), 0.0, 1.0), 1.0);
}
