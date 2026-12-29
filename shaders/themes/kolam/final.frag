// The common finish with two changes: colour survives in the bright thread (the film curve runs on the brightest channel), and the white-out of a drop lifts the light but never the black.
in vec2 vUv; out vec4 oCol;
float film(float x) { return x * (2.51 * x + 0.03) / (x * (2.43 * x + 0.59) + 0.14); }
void main() {
  vec2 p = vUv - 0.5, asp = vec2(uRes.y / uRes.x, 1.0); vec4 m = texture(uTex, vUv); vec3 c = m.rgb;
  if (m.a > 0.02) { vec4 s = vec4(c, 1.0); float t = 6.2832 * hash(gl_FragCoord.xy + 91.0 * uSeed);
    for (int i = 0; i < 20; i++) { float f = float(i) + 0.5, a = f * 2.39996 + t * 0.15; s += vec4(texture(uTex, vUv + vec2(cos(a), sin(a)) * sqrt(f / 20.0) * 0.014 * min(m.a, 1.0) * asp).rgb, 1.0); } c = s.rgb / s.a; }
  vec3 b = texture(uBloom, vUv).rgb; c = c * 0.92 + b * 0.15 + max(b - c, 0.0) * 0.12; c *= 1.0 - 0.30 * smoothstep(0.2, 1.05, dot(p, p) * 2.0); c *= 1.0 + 0.35 * uWhite;
  float k = max(max(c.r, c.g), max(c.b, 1e-5)); vec3 h = c * film(k) / k; h = mix(h, vec3(film(k)), 0.32 * smoothstep(1.5, 8.0, k)); c = mix(vec3(film(c.r), film(c.g), film(c.b)), h, 0.7);
  c = pow(clamp(c, 0.0, 1.0), vec3(0.4545));
  float y = lum(c); c = mix(c, mix(min(vec3(uTintR, uTintG, uTintB) * y * 1.45, 1.0), vec3(1.0), 0.82 * smoothstep(0.5, 1.0, y)), uTint);
  float g = hash(gl_FragCoord.xy + 317.0 * uSeed) + hash(gl_FragCoord.yx + 171.0 * uSeed + 57.0) - 1.0; oCol = vec4(clamp(c + g * (0.022 * sqrt(y) * (1.1 - y) + 1.2 / 255.0), 0.0, 1.0), 1.0);
}
