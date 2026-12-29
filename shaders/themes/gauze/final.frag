// Finish: like the default one, but black stays black when the lamps are full up, shadows keep their colour, and there is no white-out
in vec2 vUv; out vec4 oCol;
void main() {
  vec2 p = vUv - 0.5, asp = vec2(uRes.y / uRes.x, 1.0); float r2 = dot(p, p) * 2.0;
  vec4 m = texture(uTex, vUv); vec3 c = m.rgb;
  if (m.a > 0.02) { vec4 s = vec4(c, 1.0); float t = 6.2832 * hash(gl_FragCoord.xy + 91.0 * uSeed);
    for (int i = 0; i < 16; i++) { float f = float(i) + 0.5, a = f * 2.39996 + t * 0.15; s += vec4(texture(uTex, vUv + vec2(cos(a), sin(a)) * sqrt(f / 16.0) * 0.016 * min(m.a, 1.0) * asp).rgb, 1.0); } c = s.rgb / s.a; }
  vec3 b = texture(uBloom, vUv).rgb; c = c * 0.92 + b * 0.16 + max(b - c, 0.0) * 0.08;
  c *= 1.0 - 0.40 * smoothstep(0.2, 1.05, r2);
  c = c * (2.51 * c + 0.03) / (c * (2.43 * c + 0.59) + 0.14);          // film curve
  c = pow(clamp(c, 0.0, 1.0), vec3(0.4545));
  float q = lum(c); c = clamp(mix(vec3(q), c, 1.0 + 0.55 * (1.0 - q)), 0.0, 1.0) * mix(0.45, 1.0, smoothstep(0.02, 0.24, q));
  float y = lum(c); c = mix(c, mix(min(vec3(uTintR, uTintG, uTintB) * y * 1.45, 1.0), vec3(1.0), 0.82 * smoothstep(0.5, 1.0, y)), uTint);
  float g = hash(gl_FragCoord.xy + 317.0 * uSeed) + hash(gl_FragCoord.yx + 171.0 * uSeed + 57.0) - 1.0;
  oCol = vec4(clamp(c + g * (0.025 * sqrt(y) * (1.1 - y) + 1.2 / 255.0), 0.0, 1.0), 1.0);
}
