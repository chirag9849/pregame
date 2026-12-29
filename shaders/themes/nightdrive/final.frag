// Film finish: bloom, a red-orange halation round hot lamps, soft curve, grain. The alpha of the picture holds distance here, so there is no lens blur.
in vec2 vUv; out vec4 oCol;
vec2 glass(vec2 uv, float amt, out float shade, out float glint) {   // drops on the glass, each one a small lens with the road upside down in it
  shade = 1.0; glint = 0.0; vec2 p = (uv - 0.5) * vec2(uRes.x / uRes.y, 1.0) * 2.0;
  for (int k = 0; k < 4; k++) { float s = k == 0 ? 0.30 : k == 1 ? 0.17 : k == 2 ? 0.095 : 0.055, n = float(k); vec2 q = p / s + 7.3 * n; q.x += 0.4 * sin(floor(q.y) * 2.4 + n); vec2 id = floor(q), h = hash2(id + 31.0 * n); float T = 9.0 + 9.0 * h.x, ph = uTime / T + hash(id + n), life = fract(ph), sd = hash(id + 5.0 + n + 3.0 * mod(floor(ph), 64.0)); if (sd > 0.46 * amt) continue;
    float r = (0.10 + 0.22 * hash(id + 9.0) * h.y) * sqrt(smoothstep(0.0, 0.12, life)) * smoothstep(1.0, 0.94, life); vec2 e = fract(q) - 0.5 - (h - 0.5) * (0.9 - 2.0 * r) * vec2(1.0, 0.6) + vec2(0.0, k < 2 ? 0.30 * smoothstep(0.6, 0.98, life) - 0.12 : 0.0); e.y *= e.y > 0.0 ? 0.8 : 1.05; float d = length(e) / max(r, 0.01); if (d > 1.0) continue;
    vec2 o = e / r; shade = 1.0 - 0.7 * smoothstep(0.55, 1.0, d) * (0.5 + 0.5 * o.y); glint = exp(-dot(o - vec2(-0.3, 0.4), o - vec2(-0.3, 0.4)) * 24.0); uv = 0.5 + (uv - 0.5) * 0.45 - o * vec2(0.20, 0.30) * (1.0 - 0.25 * d * d); }
  return clamp(uv, 0.002, 0.998);
}
void main() {
  vec2 p = vUv - 0.5; float r2 = dot(p, p) * 2.0; vec2 o = 0.75 / uRes;
  vec4 st = texelFetch(uSim, ivec2(5, 2), 0); int V = int(uView + 0.5); float amt = V == 0 || V == 3 ? max(st.x, st.y) : 0.0, sd = 1.0, gl = 0.0; vec2 uv = vUv; if (amt > 0.02) uv = glass(vUv, amt, sd, gl);
  vec3 c = 0.5 * texture(uTex, uv).rgb + 0.125 * (texture(uTex, uv + o).rgb + texture(uTex, uv - o).rgb + texture(uTex, uv + vec2(o.x, -o.y)).rgb + texture(uTex, uv + vec2(-o.x, o.y)).rgb); c = c * sd + gl * vec3(0.30, 0.16, 0.07);
  vec3 b = texture(uBloom, vUv).rgb; c = c * 0.94 + b * vec3(0.20, 0.145, 0.13) + max(b - c, 0.0) * vec3(0.10, 0.055, 0.05);
  c *= 1.0 - 0.42 * smoothstep(0.2, 1.05, r2); c *= 1.0 + 0.45 * uWhite;
  c = c * (2.51 * c + 0.03) / (c * (2.43 * c + 0.59) + 0.14); c = pow(clamp(c, 0.0, 1.0), vec3(0.4545));
  float y = lum(c); c += vec3(-0.006, 0.004, 0.010) * smoothstep(0.02, 0.2, y) * (1.0 - smoothstep(0.2, 0.6, y));
  c = mix(c, mix(min(vec3(uTintR, uTintG, uTintB) * y * 1.45, 1.0), vec3(1.0), 0.82 * smoothstep(0.5, 1.0, y)), uTint);
  float g = hash(gl_FragCoord.xy + 317.0 * uSeed) + hash(gl_FragCoord.yx + 171.0 * uSeed + 57.0) - 1.0;
  oCol = vec4(clamp(c + g * (0.028 * sqrt(max(y, 0.0)) * (1.1 - y) + 1.2 / 255.0), 0.0, 1.0), 1.0);
}
