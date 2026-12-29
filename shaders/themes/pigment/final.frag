// Finish: lens blur, glow, and a film curve that keeps the hue, so strong light makes the pigment brighter, never grey. Black stays black, also in a white-out.
in vec2 vUv; out vec4 oCol;
void main() {
  vec2 p = vUv - 0.5, asp = vec2(uRes.y / uRes.x, 1.0); float r2 = dot(p, p) * 2.0;
  vec4 m = texture(uTex, vUv); vec3 c = m.rgb;
  if (m.a > 0.02) { vec4 s = vec4(c, 1.0); float t = 6.2832 * hash(gl_FragCoord.xy);
    for (int i = 0; i < 24; i++) { float f = float(i) + 0.5, a = f * 2.39996 + t; vec4 q = texture(uTex, vUv + vec2(cos(a), sin(a)) * sqrt(f / 24.0) * 0.014 * min(m.a, 1.0) * asp); float w = 0.15 + q.a; s += vec4(min(q.rgb, 6.0), 1.0) * w; } c = s.rgb / s.a; }
  c = c * 0.95 + texture(uBloom, vUv).rgb * 0.13; c *= 1.0 - 0.45 * smoothstep(0.2, 1.05, r2); c *= 1.0 + 1.2 * texelFetch(uSim, ivec2(412, 1500), 0).z;
  // on every beat a pool of lamp light bursts on one part of the picture, somewhere new each time (never in a slow song or a pause)
  vec2 bq = p * vec2(uRes.x / uRes.y, 1.0) * 2.0 - (hash2(vec2(uBeat, 21.0)) - 0.5) * vec2(1.4, 0.6);
  c *= 1.0 + 1.1 * texelFetch(uSim, ivec2(416, 1500), 0).x * (1.0 - uSlow) * (1.0 - uQuiet) * exp(-dot(bq, bq) * 1.1);
  float k = max(max(c.r, c.g), max(c.b, 1e-5)), y = k * (2.51 * k + 0.03) / (k * (2.43 * k + 0.59) + 0.14); vec3 h = c / k; h = mix(h, vec3(1.0), 0.30 * smoothstep(2.0, 10.0, k));
  c = pow(clamp(h * min(y, 1.0), 0.0, 1.0), vec3(0.4545));
  float l = lum(c); c = mix(c, mix(min(vec3(uTintR, uTintG, uTintB) * l * 1.45, 1.0), vec3(1.0), 0.82 * smoothstep(0.5, 1.0, l)), uTint);
  float g = hash(gl_FragCoord.xy + 317.0 * uSeed) + hash(gl_FragCoord.yx + 171.0 * uSeed + 57.0) - 1.0;
  oCol = vec4(clamp(c + g * (0.020 * sqrt(l) * (1.1 - l) + 1.0 / 255.0), 0.0, 1.0), 1.0);
}
