// The lens: everything away from the focus becomes a soft disc, near things spread over what is behind them. Then glow, film curve, grain as in theme_final.frag.
in vec2 vUv; out vec4 oCol;
float foc, ap; float coc(float z) { return min(abs(1.0 / max(z, 0.3) - 1.0 / foc) * ap, 34.0) * uRes.y / 1080.0; }
void main() {
  float white = texelFetch(uSim, ivec2(16, 0), 0).z;
  foc = texelFetch(uSim, ivec2(1, 0), 0).w; ap = texelFetch(uSim, ivec2(2, 0), 0).w; vec2 p = vUv - 0.5, tx = 1.0 / uRes; float r2 = dot(p, p) * 2.0, k = uRes.y / 1080.0; vec4 m = texture(uTex, vUv); vec3 c = m.rgb; float own = coc(m.a);
  float tw = 6.2832 * fract(52.9829189 * fract(dot(gl_FragCoord.xy, vec2(0.06711056, 0.00583715))));
  if (uRes.y > 200.0) {
    if (own > 0.8) { vec4 s = vec4(c, 1.0) * 0.6; for (int i = 0; i < 22; i++) { float f = float(i) + 0.5, a = f * 2.39996 + tw, r = sqrt(f / 22.0) * own; vec4 q = texture(uTex, vUv + vec2(cos(a), sin(a)) * r * tx); float w = coc(q.a) > r * 0.8 || q.a > m.a - 0.3 ? 1.0 : 0.0; if (q.a > m.a + 0.5 && coc(q.a) < r) w = 0.15; s += vec4(min(q.rgb, 12.0), 1.0) * w; } c = s.rgb / s.a; }
    vec4 n = vec4(0.0); const float N = 32.0; float R = 34.0 * k; for (int i = 0; i < 32; i++) { float f = float(i) + 0.5, a = f * 2.39996 + tw, r = sqrt(f / N) * R; vec4 q = texture(uTex, vUv + vec2(cos(a), sin(a)) * r * tx); if (q.a > foc || q.a > m.a - 0.35) continue; float cs = coc(q.a); if (cs < r || cs < 1.5) continue; n += vec4(min(q.rgb, 12.0), 1.0) * (R * R / N) / (cs * cs); }
    if (n.a > 0.0) c = mix(c, n.rgb / n.a, min(n.a * 1.1, 1.0));
  }
  vec3 b = texture(uBloom, vUv).rgb; c = c * 0.94 + b * 0.20;
  c *= 1.0 - 0.45 * smoothstep(0.2, 1.05, r2); c *= 1.15 * (1.0 - 0.30 * uDrop) * (1.0 + 0.9 * white); float hi = max(c.r, max(c.g, c.b)) + 1e-5, hm = hi * (2.51 * hi + 0.03) / (hi * (2.43 * hi + 0.59) + 0.14); vec3 keep = c / hi * hm;       // half the film curve on the strongest colour only, so paper stays coloured when it is bright
  c = c * (2.51 * c + 0.03) / (c * (2.43 * c + 0.59) + 0.14); c = mix(c, keep, 0.62); c = pow(clamp(c, 0.0, 1.0), vec3(0.4545)); c = mix(c, c * c * (3.0 - 2.0 * c), 0.45);
  c = mix(c, vec3(1.0, 0.985, 0.96) * pow(clamp(c + 0.02, 0.0, 1.0), vec3(0.45)), 0.22 * white * white);
  float y = lum(c); c = mix(c, mix(min(vec3(uTintR, uTintG, uTintB) * y * 1.45, 1.0), vec3(1.0), 0.82 * smoothstep(0.5, 1.0, y)), uTint);
  float g = hash(gl_FragCoord.xy + 317.0 * uSeed) + hash(gl_FragCoord.yx + 171.0 * uSeed + 57.0) - 1.0; oCol = vec4(clamp(c + g * (0.025 * sqrt(y) * (1.1 - y) + 1.2 / 255.0), 0.0, 1.0), 1.0);
}
