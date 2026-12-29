// Finish: light shafts that fan out from the light behind the wall through every open joint (alpha of the scene = how much of that light is seen), glow, film curve, grain.
in vec2 vUv; out vec4 oCol;
void main() {
  vec2 p = vUv - 0.5; float r2 = dot(p, p) * 2.0; vec3 c = texture(uTex, vUv).rgb, b = texture(uBloom, vUv).rgb;
  int R = (int(uView + 0.5) & 3) * 5; vec4 X = texelFetch(uSim, ivec2(62, R), 0); vec2 sun = 0.5 + 0.5 * mix(X.xy, vec2(0.0, 0.75), 2.9 / 48.9) * 1.0 / vec2(uRes.x / uRes.y, 1.0), d = (sun - vUv) * 0.80 / 40.0; float j = hash(gl_FragCoord.xy + 57.0 * uSeed), a = 0.0, w = 1.0, ws = 0.0; vec2 q = vUv + d * j;
  for (int i = 0; i < 40; i++) { a += texture(uTex, q).a * w; ws += w; w *= 0.965; q += d; }
  a /= ws; float hz = 0.65 + 0.7 * noise(vec3(vUv * vec2(5.0, 3.0) + vec2(0.05, -0.03) * uTime, uTime * 0.1));
  float open = X.z;
  c = c * 0.94 + b * mix(0.18, 0.09, open) + mix(vec3(1.0, 0.80, 0.56), vec3(1.0, 0.60, 0.30), uSlow) * a * hz * mix(0.85, 0.48 * (0.10 + 0.88 * smoothstep(0.26, 0.50, vUv.y)), open);
  c *= 1.0 - 0.30 * smoothstep(0.3, 1.05, r2);
  c = c * (2.51 * c + 0.03) / (c * (2.43 * c + 0.59) + 0.14);
  c = pow(clamp(c, 0.0, 1.0), vec3(0.4545));
  c = mix(c, vec3(1.0, 0.985, 0.96) * smoothstep(0.22, 0.72, c), 0.6 * texelFetch(uSim, ivec2(63, (int(uView + 0.5) & 3) * 5 + 2), 0).y);   // white-out: what is lit goes white, all that is dark stays black
  float y = lum(c); c = mix(c, mix(min(vec3(uTintR, uTintG, uTintB) * y * 1.45, 1.0), vec3(1.0), 0.82 * smoothstep(0.5, 1.0, y)), uTint);
  float g = hash(gl_FragCoord.xy + 317.0 * uSeed) + hash(gl_FragCoord.yx + 171.0 * uSeed + 57.0) - 1.0;
  oCol = vec4(clamp(c + g * (0.025 * sqrt(y) * (1.1 - y) + 1.2 / 255.0), 0.0, 1.0), 1.0);
}
