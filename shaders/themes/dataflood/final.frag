// Hard-edged finish: little glow, no lens blur, real black. A white-out fills the lit parts and what is near them, black stays black.
in vec2 vUv; out vec4 oCol;
void main() {
  vec2 p = vUv - 0.5; vec3 c = texture(uTex, vUv).rgb, b = texture(uBloom, vUv).rgb;
  float white = texelFetch(uSim, ivec2(4, 0), 0).w;
  c = c * 0.96 + b * 0.09; c *= 1.0 + 1.5 * white; c += vec3(0.9, 0.95, 1.0) * white * 0.22 * smoothstep(0.10, 1.2, lum(b));
  c *= 1.0 - 0.30 * smoothstep(0.35, 1.1, dot(p, p) * 2.0);
  c = c * (2.51 * c + 0.03) / (c * (2.43 * c + 0.59) + 0.14);
  c = pow(clamp(c, 0.0, 1.0), vec3(0.4545));
  float y = lum(c); c = mix(c, mix(min(vec3(uTintR, uTintG, uTintB) * y * 1.45, 1.0), vec3(1.0), 0.82 * smoothstep(0.5, 1.0, y)), uTint);
  float g = hash(gl_FragCoord.xy + 317.0 * uSeed) + hash(gl_FragCoord.yx + 171.0 * uSeed + 57.0) - 1.0;
  oCol = vec4(clamp(c + g * (0.018 * sqrt(y) * (1.1 - y) + 1.0 / 255.0), 0.0, 1.0), 1.0);
}
