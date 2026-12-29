// name: Flock
// views: 4
// sim: 512 512
// points: 131072
// mode: points
// A hundred and thirty thousand birds in front of one low sun. The birds are drawn after this file, into alpha (how much light they take away);
// here the alpha of the last picture (uPrev.a) darkens the sky, throws shadows through the haze and lies on the water.
in vec2 vUv; out vec4 oCol;
vec2 S; float R, St; vec3 cDisc, cGlow, cSky; float L, flood, asp;

vec3 pick(float k, vec3 a, vec3 b, vec3 c, vec3 d, vec3 e) { return k < 0.5 ? a : k < 1.5 ? b : k < 2.5 ? c : k < 3.5 ? d : e; }
void palette() {   // burning sunset, violet dusk, green dawn, red moon and, rarely, the blue moon; sim.frag remembers which and changes it with the song and on every drop
  vec4 s = texelFetch(uSim, ivec2(0), 0); vec3 A[3]; vec3 B[3];
  for (int i = 0; i < 2; i++) {
    float k = i == 0 ? s.x : s.y; vec3 d = pick(k, vec3(1.0, 0.56, 0.20), vec3(1.0, 0.66, 0.52), vec3(1.0, 0.94, 0.52), vec3(1.0, 0.24, 0.07), vec3(0.80, 0.91, 1.0)),
      g = pick(k, vec3(1.35, 0.42, 0.05), vec3(0.78, 0.21, 0.48), vec3(0.34, 0.56, 0.17), vec3(0.95, 0.075, 0.025), vec3(0.17, 0.36, 0.72)), b = pick(k, vec3(0.140, 0.050, 0.034), vec3(0.066, 0.034, 0.150), vec3(0.008, 0.070, 0.074), vec3(0.085, 0.016, 0.040), vec3(0.012, 0.035, 0.11));
    if (i == 0) { A[0] = d; A[1] = g; A[2] = b; } else { B[0] = d; B[1] = g; B[2] = b; }
  }
  cDisc = mix(mix(A[0], B[0], s.z), vec3(1.0, 0.93, 0.80), 0.45 * uDrop); cGlow = mix(A[1], B[1], s.z); cSky = mix(A[2], B[2], s.z);
}
// the light that stands behind a tear in the flock
float gap(vec2 q, vec4 g) { vec2 n = normalize(vec2(1.0, 1.1 * hash(g.x * 91.7) - 0.55)), c = q - g.xy; float d = dot(c, n), al = dot(c, vec2(-n.y, n.x)), e = fract(g.w) * smoothstep(0.0, 0.05, g.z) * smoothstep(0.62, 0.12, g.z) * exp(-d * d * 38.0 - al * al * 7.0), a = 0.0; if (e < 0.01) return 0.0;
  for (int i = 0; i < 16; i++) { float o = (float(i) - 7.5 + 0.8 * (hash(gl_FragCoord.xy + 11.0 * uSeed) - 0.5)) / 7.5; a += min(texture(uPrev, (q + n * 0.26 * o + vec2(-n.y, n.x) * 0.05 * sin(float(i) * 2.4)) / vec2(asp, 1.0) + 0.5).a, 1.0) * (1.0 - 0.7 * abs(o)) / 10.0; } return e * smoothstep(0.0, 0.55, a); }     // only where birds stand on its sides
// light in the haze that reaches this pixel past the birds
float shafts(vec2 uv) {
  vec2 s = vec2(S.x / asp, S.y) + 0.5, st = (s - uv) / 22.0, p = uv + st * hash(gl_FragCoord.xy + 13.0 * uSeed); float a = 0.0;
  for (int i = 0; i < 22; i++) { a += exp(-1.3 * texture(uPrev, p).a); p += st; } return a / 22.0;
}
vec3 sky(vec2 q, float sh) {
  vec2 d = q - S; float r = length(d), e = length(d * vec2(0.62, 1.0)); vec3 c = vec3(0.0);
  float up = uView < 0.5 ? max(q.y + 0.262, 0.0) : uView > 2.5 ? 0.6 * max(q.y + 0.40, 0.0) : r;      // height above the horizon; straight up there is none
  float dusk = exp(-up * 5.0) * exp(-d.x * d.x * 1.3), lamp = 0.21 * (1.0 - 0.85 * uQuiet) + 0.30 * uDrop + L * (0.85 - 0.50 * uBuild);
  c += cGlow * lamp * (0.50 * dusk + 0.45 * exp(-max(e - R, 0.0) * 5.0) + 0.85 * exp(-max(r - R, 0.0) * 16.0)) * mix(0.16, 1.0, sh * sh);
  c += cGlow * 0.35 * (uLeft * smoothstep(0.0, -0.9, d.x) + uRight * smoothstep(0.0, 0.9, d.x)) * exp(-up * 3.0) * sh;
  c += cSky * (0.42 * (1.0 - 0.7 * uQuiet) + 0.5 * L * (1.0 - 0.6 * uBuild)) * (0.45 + 0.8 * exp(-up * 1.6)) * mix(0.5, 1.0, sh); c += mix(cGlow, cDisc, 0.18) * flood * (0.22 + 1.1 * exp(-r * 1.9)) * mix(0.35, 1.0, sh);
  vec2 ang = d / max(r, 0.001) * 5.0; c += mix(cGlow, cDisc, 0.45) * gap(q, texelFetch(uSim, ivec2(1, 0), 0)) * (0.10 + 1.3 * L + 0.45 * St) * (1.0 - uBuild) * (1.0 - uQuiet) * smoothstep(0.4, 1.0, uDropAge);
  if (uView > 0.5 && uView < 1.5) c *= 1.7;
  float ring = r - R * 1.01, eat = uBuild * uBuild * smoothstep(0.35, 0.9, uBuild);                        // the eclipse at the end of a build: only the corona is left
  c += cDisc * eat * (0.45 + 1.6 * L + 0.4 * St) * (exp(-abs(ring) * 70.0) + 0.35 * exp(-max(ring, 0.0) * 11.0) * (0.35 + 1.1 * noise(vec3(ang + 20.0, r * 2.0 - uTime * 0.7))));
  // thin high cloud, drawn out by the wind and lit from below
  vec2 u = uView > 0.5 && uView < 1.5 ? q * 2.2 + 0.02 * uTime : vec2(q.x * 1.1 + 0.012 * uTime, q.y * 6.5) + 3.0; float n = fbm(u + vec2(0.0, 0.7 * noise(u * 0.9 + 9.0))), m = smoothstep(0.42, 0.78, n);
  c *= 1.0 + 1.1 * m * exp(-r * 1.2) - 0.55 * smoothstep(0.50, 0.30, n);
  return c;
}
vec3 disc(vec2 q) {
  vec2 d = q - S; d.x += 0.0014 * (noise(vec2(q.y * 90.0, uTime * 1.5)) - 0.5) * smoothstep(0.15, -0.2, q.y); float r = length(d) / R, on = smoothstep(1.006, 0.992, r), y = d.y / R;
  vec3 c = mix(cGlow * 0.9, cDisc, smoothstep(-1.1, 0.5, y)) * (1.0 - 0.28 * r * r); float n = 0.65 * noise(vec2(q.x * 1.6 + 0.02 * uTime, q.y * 26.0)) + 0.3 * noise(vec2(q.x * 4.0, q.y * 60.0)); c *= 1.0 - 0.45 * smoothstep(0.45, 0.68, n) * smoothstep(0.5, -0.8, y);
  return c * on * (0.75 * (1.0 - 0.80 * uQuiet) + 0.8 * St + 2.3 * L * (1.0 - 0.4 * uDrop) + 0.8 * flood);
}
float box1(float x, float a, float b, float e) { return smoothstep(a - e, a + e, x) * smoothstep(b + e, b - e, x); }
// skyline: height of the roofs at x
float roofs(float x, float cell, float lo, float hi, float seed) {
  float i = floor(x / cell), f = fract(x / cell), h = hash(i + seed), k = hash(i * 1.7 + seed + 9.0), y = lo + (hi - lo) * h * h * mix(0.35, 1.0, exp(-pow(x * 1.3 - 0.35, 2.0) * 2.0));
  if (f < 0.10 * k) y *= 0.55; if (k > 0.55 && f > 0.25 && f < 0.7) y += 0.012 + 0.02 * k; if (k > 0.8 && abs(f - 0.5) < 0.02 / (cell * 25.0)) y += 0.06; if (k < 0.2) y += 0.03 * max(0.0, 0.5 - abs(f - 0.5)); return y;
}
void main() {
  asp = uRes.x / uRes.y; vec2 q = (vUv - 0.5) * vec2(asp, 1.0); palette(); L = uFlash * texelFetch(uSim, ivec2(3, 0), 0).x * (1.0 - 0.85 * smoothstep(0.5, 0.85, uBuild)) * mix(0.45, 1.0, smoothstep(0.5, 4.0, uDropAge)); flood = 0.75 * exp(-uDropAge * 0.9) * (1.0 - uQuiet);     // the drop: one flood of light, then movement
  S = vec2(0.10, -0.075); R = 0.240; if (uView > 2.5) { S = vec2(0.0, 0.015); R = 0.300; } else if (uView > 1.5) { S = vec2(-0.16, 0.05); R = 0.212; } else if (uView > 0.5) { S = vec2(0.05, 0.02); R = 0.150; }
  St = uStage * mix(texelFetch(uSim, ivec2(3, 0), 0).x * 0.4, 1.0, smoothstep(1.5, 4.0, uDropAge)); R *= 1.0 + 0.10 * uDrop * uKick; L += 0.05 * (1.0 - uQuiet) + 0.25 * uHold; vec4 pr = texture(uPrev, vUv); float hor = -0.262, T = exp(-pr.a); vec3 c;
  if (uView < 0.5 && q.y < hor) {   // the lake: the last picture upside down, pulled into long streaks
    float dz = 1.0 / (hor - q.y + 0.004), y = 2.0 * hor - q.y; vec2 w = vec2(q.x * dz * 0.35, dz * 0.5); float n = noise(w * vec2(3.0, 9.0) + vec2(0.1, 0.9) * uTime) - 0.5, n2 = noise(w * vec2(9.0, 30.0) + vec2(-0.2, 1.6) * uTime) - 0.5; c = vec3(0.0);
    float j = hash(gl_FragCoord.xy + 7.0 * uSeed), sp = 0.02 + 0.9 * (hor - q.y); for (int i = 0; i < 7; i++) { float f = (float(i) + j) / 7.0; vec2 s = vec2(q.x + 0.05 * n * sp * 3.0 + 0.012 * n2, hor + (y - hor) * (0.7 + 0.8 * f) + 0.10 * (n + 0.6 * n2) * sp * 2.0); s.y = max(s.y, hor + 0.003); c += min(texture(uPrev, vec2(s.x / asp, s.y) + 0.5).rgb, 3.0); }
    c *= mix(1.0, 0.45, smoothstep(0.0, 0.24, hor - q.y)) / 7.0 * (0.75 + 1.1 * n) * smoothstep(0.0, 0.05, uViewAge); oCol = vec4(c, 0.0); return;
  }
  float sh = shafts(vUv); vec3 air = sky(q, sh); c = air + disc(q);
  c = c * T + air * 0.030 * (1.0 - 0.8 * uDrop) * (1.0 - T);
  if (uView < 0.5) {
    float hill = hor + 0.012 + 0.030 * fbm(vec2(q.x * 3.0 + 4.0, 1.0)) * smoothstep(-0.1, 0.8, abs(q.x - 0.1)) + 0.010 * fbm(vec2(q.x * 60.0, 3.0)); c = mix(c, min(air, 0.6) * 0.03, smoothstep(hill + 0.0012, hill - 0.0012, q.y));
    float wx = q.x + 0.62, k = 0.0; for (int i = 0; i < 4; i++) { float n = float(i), x = q.x - S.x, y = S.y + 0.062 + 0.062 * n + 0.10 * (x - 0.15) * (x - 0.15) * (1.0 + 0.12 * n); k = max(k, smoothstep(0.0022, 0.0008, abs(q.y - y))); }
    c *= 1.0 - 0.85 * k * uQuiet;
  } else if (uView > 0.5 && uView < 1.5) {   // straight up between towers: each is a box around us, seen up to its roof
    vec2 o = q - vec2(0.05, 0.02); o = rot(0.35 + 0.05 * sin(uViewSeed)) * o; float hit = 9.0, lit = 0.0;
    for (int i = 0; i < 12; i++) {
      float n = float(i); vec2 g = vec2(mod(n, 4.0) - 1.5, floor(n / 4.0) - 1.0); if (abs(g.y) < 0.5 && abs(g.x) < 1.0) continue; vec2 m = g * vec2(1.05, 1.25) + 0.25 * (hash2(vec2(n, 3.0)) - 0.5), hs = vec2(0.42, 0.46) - 0.10 * hash2(vec2(n, 8.0)); float H = 1.2 + 1.7 * hash(n + 20.0);
      vec2 iv = 1.0 / (abs(o) + 1e-5) * sign(o + 1e-6), t0 = (m - hs) * iv, t1 = (m + hs) * iv, a = min(t0, t1), b = max(t0, t1); float ta = max(a.x, a.y), tb = min(b.x, b.y);
      if (ta < tb && ta > 0.0 && ta < H && ta < hit) { hit = ta; vec2 P = o * ta; float u = a.x > a.y ? P.y : P.x; vec2 gr = vec2(u * 46.0, ta * 34.0), id = floor(gr), f = fract(gr); float on = step(0.88, hash(id + n * 17.0)) * (0.3 + 0.7 * hash(id * 1.3 + n)) * box1(f.x, 0.2, 0.8, 0.06) * box1(f.y, 0.25, 0.8, 0.06); float edge = ta / H; lit = on * (0.10 + 0.25 * uStage) + 0.0; c = min(air, 0.7) * (0.02 + 0.20 * edge * edge * edge * (1.0 - 0.7 * uDrop)) * (a.x > a.y ? 1.0 : 0.55) + vec3(1.0, 0.55, 0.22) * lit * 0.5; }
    }
  } else if (uView > 2.5) {
    for (int i = 0; i < 3; i++) { float n = float(i), y = -0.5 + roofs(q.x + 0.013 * n * uTime * 0.05 + 7.0 * n, 0.030 + 0.022 * n, 0.10 - 0.03 * n, 0.34 - 0.08 * n, 31.0 * n + 2.0), in_ = smoothstep(0.0012, -0.0012, q.y - y);
      vec3 wall = min(air, 0.55) * (0.15 - 0.072 * n) * (0.4 + 0.6 * smoothstep(-0.5, y, q.y)); vec2 gr = vec2(q.x + 7.0 * n, q.y) * vec2(150.0, 95.0), f = fract(gr); wall += vec3(1.0, 0.6, 0.25) * 0.35 * n * 0.5 * step(0.955, hash(floor(gr) + n)) * box1(f.x, 0.2, 0.7, 0.1) * box1(f.y, 0.2, 0.7, 0.1); c = mix(c, wall, in_); }
  }
  oCol = vec4(max(c, 0.0), 0.0);
}
