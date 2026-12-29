// The default finish plus shafts: bright things smear away from the eye, as in thick haze.
in vec2 vUv; out vec4 oCol;
vec4 S(int x, int y) { return texelFetch(uSim, ivec2(x, y + 16), 0); }
void main() {
  vec2 p = vUv - 0.5; float r2 = dot(p, p) * 2.0, open = S(4, 8).y, eye = S(4, 8).x; vec4 m = texture(uTex, vUv); float dark = 1.0 - 0.9 * m.a; vec3 c = m.rgb, b = texture(uBloom, vUv).rgb * dark;   // the crowd stays black in front of the light
  vec4 R = S(0, 9); vec3 q = vec3(0.0, 9.6, 18.0) - R.xyz; float z = dot(q, S(1, 9).xyz); vec2 o = 0.5 + vec2(dot(q, S(2, 9).xyz) * uRes.y / uRes.x, dot(q, S(3, 9).xyz)) / max(z, 0.1) * R.w;
  float amt = max(open * (0.35 + 0.65 * uFlash), 0.35 * eye);
  if (amt > 0.01) { vec3 s = vec3(0); float w = 1.0, ws = 0.0, j = hash(gl_FragCoord.xy + 53.0 * uSeed); for (int i = 0; i < 24; i++) { vec3 t = texture(uBloom, mix(vUv, o, (float(i) + 0.35 * j) / 24.0 * 0.7)).rgb; s += w * min(max(t - 0.5, 0.0), 3.0); ws += w; w *= 0.93; } c += s / ws * 0.13 * amt * dark; }
  c = c * 0.92 + b * 0.16 + max(b - c, 0.0) * 0.08;
  c *= 1.0 - 0.45 * smoothstep(0.2, 1.05, r2);
  c = c * (2.51 * c + 0.03) / (c * (2.43 * c + 0.59) + 0.14);          // film curve
  c = pow(clamp(c, 0.0, 1.0), vec3(0.4545));
  c = mix(c, vec3(1.0, 0.985, 0.96) * pow(clamp(c, 0.0, 1.0), vec3(0.8)), 0.14 * uWhite * dark);
  float y = lum(c); c = mix(c, mix(min(vec3(uTintR, uTintG, uTintB) * y * 1.45, 1.0), vec3(1.0), 0.82 * smoothstep(0.5, 1.0, y)), uTint);
  float g = hash(gl_FragCoord.xy + 317.0 * uSeed) + hash(gl_FragCoord.yx + 171.0 * uSeed + 57.0) - 1.0;
  oCol = vec4(clamp(c + g * (0.025 * sqrt(y) * (1.1 - y) + 1.2 / 255.0), 0.0, 1.0), 1.0);
}
