// The default finish with smoothed edges (the depth sits in the alpha of the picture, so no lens blur) and a white-out that turns the gold up instead of bleaching the silk.
in vec2 vUv; out vec4 oCol;
vec3 at(vec2 o) { vec3 c = texture(uTex, vUv + o / uRes).rgb; return c / (1.0 + lum(c)); }
void main() {
  vec2 p = vUv - 0.5; float r2 = dot(p, p) * 2.0; vec3 m = at(vec2(0)), nw = at(vec2(-1, 1)), ne = at(vec2(1, 1)), sw = at(vec2(-1, -1)), se = at(vec2(1, -1));
  float a = lum(nw), b = lum(ne), d = lum(sw), e = lum(se), y = lum(m), lo = min(y, min(min(a, b), min(d, e))), hi = max(y, max(max(a, b), max(d, e))); vec3 c = m;
  if (hi - lo > max(0.02, 0.12 * hi)) { vec2 g = vec2(-((a + b) - (d + e)), (a + d) - (b + e)); g = clamp(g / (min(abs(g.x), abs(g.y)) + max((a + b + d + e) * 0.03, 0.004)), -6.0, 6.0); vec3 s1 = 0.5 * (at(g * -0.1667) + at(g * 0.1667)), s2 = 0.5 * s1 + 0.25 * (at(g * -0.5) + at(g * 0.5)); float l = lum(s2); c = l < lo || l > hi ? s1 : s2; }
  c = c / max(1.0 - lum(c), 0.02);
  vec3 bl = texture(uBloom, vUv).rgb; c = c * 0.92 + bl * 0.11 + max(bl - c, 0.0) * 0.07;
  c *= 1.0 - 0.38 * smoothstep(0.2, 1.05, r2); c *= 1.0 + 0.12 * uWhite;
  c = c * (2.51 * c + 0.03) / (c * (2.43 * c + 0.59) + 0.14); c = pow(clamp(c, 0.0, 1.0), vec3(0.4545));
  float l = lum(c); c = mix(c, mix(min(vec3(uTintR, uTintG, uTintB) * l * 1.45, 1.0), vec3(1.0), 0.82 * smoothstep(0.5, 1.0, l)), uTint);
  float g = hash(gl_FragCoord.xy + 317.0 * uSeed) + hash(gl_FragCoord.yx + 171.0 * uSeed + 57.0) - 1.0;
  oCol = vec4(clamp(c + g * (0.025 * sqrt(l) * (1.1 - l) + 1.2 / 255.0), 0.0, 1.0), 1.0);
}
