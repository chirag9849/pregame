// Turns weights, shadows and glow into the picture, then the default finish (film curve, colour key, white-out, grain).
in vec2 vUv; out vec4 oCol;
void main() {
  vec2 p = vUv - 0.5; vec4 m = texture(uTex, vUv); vec3 b = texture(uBloom, vUv).rgb; b.b = b.b / (1.0 + 0.8 * b.b); float q = sat(0.05 / max(m.a, 0.05)), y = m.r / max(m.a, 0.05);
  y *= mix(1.0, exp(-0.9 * m.g), q) * mix(1.0, exp(-0.35 * b.g), q);
  float warm = max(max(uSlow, smoothstep(0.3, 0.8, uGentle)), 1.0 - uDrums), ember = smoothstep(0.02, 0.35, uDropAge) * (1.0 - smoothstep(9.0, 15.0, uDropAge)) * (1.0 - uSlow);          // gold when calm, pale in the groove, one strong ember red at the drop
  vec3 sand = mix(mix(vec3(1.0, 0.90, 0.74), vec3(1.0, 0.48, 0.17) * 1.2, warm), vec3(1.0, 0.085, 0.012) * 2.2, ember), air = sand;
  vec3 c = y * sand * 1.15 + b.b * air * 0.42;
  c *= 1.0 - 0.45 * smoothstep(0.2, 1.05, dot(p, p) * 2.0);
  c = c * (2.51 * c + 0.03) / (c * (2.43 * c + 0.59) + 0.14); c = pow(clamp(c, 0.0, 1.0), vec3(0.4545));
  c = mix(c, vec3(1.0, 0.985, 0.96) * pow(clamp(c, 0.0, 1.0), vec3(0.45)), 0.8 * uWhite * smoothstep(0.10, 0.35, lum(c)));
  float l = lum(c); c = mix(c, mix(min(vec3(uTintR, uTintG, uTintB) * l * 1.45, 1.0), vec3(1.0), 0.82 * smoothstep(0.5, 1.0, l)), uTint);
  float g = hash(gl_FragCoord.xy + 317.0 * uSeed) + hash(gl_FragCoord.yx + 171.0 * uSeed + 57.0) - 1.0; oCol = vec4(clamp(c + g * (0.025 * sqrt(l) * (1.1 - l) + 1.2 / 255.0), 0.0, 1.0), 1.0);
}
