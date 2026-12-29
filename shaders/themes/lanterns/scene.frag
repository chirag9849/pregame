// name: Lantern field
// views: 4
// sim: 15 1
// points: 147457
// mode: points
in vec2 vUv; out vec4 oCol;

vec4 S(int i) { return texelFetch(uSim, ivec2(i, 0), 0); }
// The winding way of the flight (view 1), sideways from the straight line, z metres ahead.
vec3 way(float z) { float T = S(0).x; return S(3).xyz * 2.0 * (sin((z + T) * 0.085) - sin(T * 0.085) - z * 0.085 * cos(T * 0.085) * exp(-z * 0.1)) + S(4).xyz * 1.2 * (sin((z + T) * 0.06 + 1.0) - sin(T * 0.06 + 1.0)); }
// The light in the room at p: rgb. The same lines are in points.vert and scene.frag.
vec3 field(vec3 p) {
  vec4 a = S(0), m = S(8), o = S(5); vec3 d = p - o.xyz, R = S(3).xyz, F = S(2).xyz; float r = length(d), sx = dot(d, R), sz = dot(d, F);
  float wob = 3.5 * sin(p.y * 0.33 + p.z * 0.21 + uTime * 0.13) + 2.0 * sin(p.x * 0.4 - p.z * 0.17), at = mix(-46.0, 46.0, a.y) , e = (at - sx - 0.5 * sz + wob);
  vec3 cA = S(6).rgb, cB = S(7).rgb, c = mix(cA, cB, smoothstep(-1.5, 1.5, e)), cC = mix(c, cB, smoothstep(0.0, 0.2, a.y));   // cC: the other colour, without a jump when the front starts again
  float cl = noise(p * vec3(0.13, 0.17, 0.13) + vec3(0.0, -m.z * 0.7, m.z * 0.5)); cl = smoothstep(0.50, 0.82, cl);
  float party = 1.0 - uSlow, swell = uSlow * (0.5 + 0.5 * sin(uBeatPhase * PI / 8.0 - r * 0.22));
  float L = cl * (0.05 + 0.30 * m.x + 0.10 * uLevel) * (1.0 - 0.75 * uQuiet) + 0.55 * swell * (0.3 + cl);
  vec3 q = c * L; float hit = m.w * (1.0 - uSlow);
  q *= mix(1.0, 0.35 + 1.25 * m.w, (1.0 - uSlow) * uDrums * (1.0 - 0.6 * uBuild));   // between the beats the standing light sinks
  // lamp groups are places in the room
  float mid = exp(-r * r / 26.0), lamp = (1.0 - 0.65 * uBuild) * (1.0 - 0.6 * uSlow) * (1.0 - 0.88 * max(uDrop, smoothstep(9.0, 5.0, uDropAge)));   // builds, slow songs and the strobe of the drop must not flicker
  q += mix(c, vec3(1.0, 0.62, 0.30), 0.5) * mid * (uStage * lamp * 1.2 + hit * 0.9);
  q += c * smoothstep(1.5, 5.0, d.y) * uTop * lamp * 0.35;
  q += c * smoothstep(2.0, 9.0, -sx) * uLeft * lamp * 0.7 + cC * smoothstep(2.0, 9.0, sx) * uRight * lamp * 0.7;
  q += cC * smoothstep(3.0, 11.0, sz) * uBack * lamp * 0.7;
  vec3 pd = normalize(hash3(uStreakSeed + 3.0) - 0.5); q += mix(c, vec3(1.0, 0.8, 0.6), 0.4) * pow(0.5 + 0.5 * cos((dot(p, pd) - uTime * 5.0) * 0.55), 14.0) * uStreak * lamp * 1.1;
  // the shells of the kick
  float sh = 0.0; for (int i = 9; i < 14; i++) { vec4 s = S(i); float w = 0.9 + 0.06 * s.x; sh += s.y * exp(-0.05 * s.x) * exp(-(r - s.x) * (r - s.x) / (w * w)); }
  q += mix(c, vec3(1.0, 0.72, 0.45), 0.35) * sh * mix(1.7, 0.45, uSlow) * (1.0 - uQuiet);
  // a held note lights the edge of the colour front
  q += mix(cC, vec3(1.0, 0.8, 0.6), 0.35) * exp(-e * e / 9.0) * m.y * 1.5;
  q += mix(c, vec3(1.0, 0.62, 0.30), 0.4) * m.y * (0.11 + 0.32 * exp(-r * r / 160.0));   // and the whole room swells with it
  // build: light rises like water and turns white, then everything goes out from the rim to the heart
  float rise = smoothstep(0.05, 0.7, uBuild) * 15.0; q += mix(c, vec3(1.0, 0.78, 0.55), uBuild) * smoothstep(1.6, 0.0, abs(p.y - rise)) * 1.6 * step(0.03, uBuild); q = mix(q, vec3(1.0, 0.74, 0.5) * lum(q) * 1.6, 0.8 * uBuild * smoothstep(rise + 1.0, rise - 1.0, p.y));
  q *= smoothstep(-3.0, 3.0, mix(48.0, -4.0, o.w) - r);
  // drop: the fire runs out from the one lantern
  float fw = uDropAge * 34.0 - r; if (uDropAge < 6.0) { q *= smoothstep(-0.5, 0.5, fw); q += (mix(vec3(1.0, 0.70, 0.42), c, smoothstep(0.0, 6.0, fw)) * 1.6 * exp(-max(fw, 0.0) * 0.26) + c * 0.50 * exp(-uDropAge * 0.6)) * smoothstep(-0.5, 0.5, fw); }
  q *= 1.0 - 0.62 * S(14).z;   // while the spiral turns the rest stands back
  return q * mix(1.0, 0.55, uSlow);
}
// Two people hand in hand under the lights, seen from behind (wide view only): 1 where they cover what lies z metres away (-1 = the haze). gRim = the light around their edge.
float gRim = 0.0;
float seg(vec2 p, vec2 a, vec2 b, float ra, float rb) { vec2 d = b - a; float h = sat(dot(p - a, d) / dot(d, d)); return length(p - a - d * h) - mix(ra, rb, h); }
float uni(float a, float b, float k) { float h = max(k - abs(a - b), 0.0) / k; return min(a, b) - h * h * k * 0.25; }
float people(float z) {
  if (uView > 0.5) return 0.0; vec3 e = vec3(0.30, 0.0, uViewSeed * 7.0 + 11.5) - S(1).xyz, F = S(2).xyz; float d = dot(e, F); if (z > 0.0 && z < d) return 0.0;
  float f = S(1).w * 1.7; vec2 o = vec2(dot(e, S(3).xyz), dot(e, S(4).xyz)) * f / d, p = ((gl_FragCoord.xy / uRes * 2.0 - 1.0) * vec2(uRes.x / uRes.y, 1.0) - o) * d / f;
  bool wet = p.y < 0.0; if (wet) { p.y *= -1.0; p.x += (0.05 * sin(p.y * 13.0 - uTime * 1.6) + 0.02 * sin(p.y * 31.0 + uTime * 2.3)) * p.y; } if (abs(p.x) > 1.2 || p.y > 2.1) return 0.0;
  float sw = 0.012 * sin(uTime * 0.6), hy = p.y / 1.6; vec2 a = p + vec2(0.25 - (0.05 + sw) * hy * hy, 0.0), b = p - vec2(0.27 - (0.075 - sw) * hy * hy, 0.0);
  // he: loose jacket, weight on one leg
  float A = length((a - vec2(0.02, 1.655)) * vec2(1.18, 0.95)) - 0.112; A = uni(A, seg(a, vec2(0.005, 1.55), vec2(0.0, 1.45), 0.052, 0.068), 0.05);
  A = uni(A, seg(a, vec2(-0.155, 1.375), vec2(0.155, 1.385), 0.062, 0.062), 0.09); A = uni(A, seg(a, vec2(0.0, 1.32), vec2(0.0, 0.88), 0.185, 0.178), 0.06);
  A = uni(A, min(seg(a, vec2(-0.085, 0.86), vec2(-0.13, 0.46), 0.095, 0.070), seg(a, vec2(-0.13, 0.46), vec2(-0.155, 0.07), 0.070, 0.052)), 0.03);
  A = uni(A, min(seg(a, vec2(0.085, 0.86), vec2(0.075, 0.46), 0.095, 0.072), seg(a, vec2(0.075, 0.46), vec2(0.07, 0.05), 0.072, 0.054)), 0.02);
  A = min(A, min(seg(a, vec2(-0.165, 0.035), vec2(-0.21, 0.025), 0.035, 0.028), seg(a, vec2(0.075, 0.03), vec2(0.10, 0.025), 0.045, 0.034)));
  A = uni(A, min(seg(a, vec2(-0.200, 1.36), vec2(-0.250, 1.08), 0.070, 0.060), seg(a, vec2(-0.250, 1.08), vec2(-0.215, 0.82), 0.058, 0.046)), 0.02);
  A = uni(A, min(seg(a, vec2(0.200, 1.365), vec2(0.245, 1.09), 0.070, 0.056), seg(a, vec2(0.255, 1.09), vec2(0.275, 0.82), 0.050, 0.038)), 0.02);
  // she: long hair, a wide long skirt, her head towards him
  vec2 hd = rot(-0.22) * (b - vec2(-0.05, 1.495)); float B = length(hd * vec2(1.12, 0.93)) - 0.110; B = uni(B, seg(b, vec2(-0.045, 1.46), vec2(0.0, 1.03), 0.100, 0.070 + 0.012 * sin(b.y * 21.0)), 0.06);
  B = uni(B, seg(b, vec2(-0.115, 1.255), vec2(0.115, 1.25), 0.050, 0.050), 0.07); B = uni(B, seg(b, vec2(0.0, 1.20), vec2(0.0, 0.98), 0.130, 0.105), 0.07);
  float h = sat(1.0 - b.y / 1.0), hem = 0.010 + 0.010 * sin(b.x * 17.0 + 0.8 * sin(uTime * 0.7)), wd = 0.105 + 0.30 * pow(h, 0.75) + 0.05 * h * h + 0.012 * h * sin(b.y * 9.0 + uTime * 0.8);
  B = uni(B, max((abs(b.x - 0.03 * h) - wd) * 0.85, max(b.y - 1.0, hem - b.y)), 0.07);
  B = min(B, min(seg(b, vec2(-0.150, 1.24), vec2(-0.215, 1.01), 0.043, 0.034), seg(b, vec2(-0.215, 1.01), vec2(-0.245, 0.82), 0.033, 0.030)));
  B = uni(B, min(seg(b, vec2(0.150, 1.235), vec2(0.215, 1.00), 0.043, 0.034), seg(b, vec2(0.215, 1.00), vec2(0.175, 0.80), 0.033, 0.028)), 0.02);
  float w = d / f / uRes.y * 2.0, q = min(A, B); gRim = smoothstep(-0.022, 0.004, q) * smoothstep(w, -w, q) * (wet ? 0.0 : 0.05 + 0.45 * smoothstep(0.7, 1.6, p.y)); return smoothstep(w, -w, q) * (wet ? 0.8 : 1.0);
}
void main() {
  vec2 p = (vUv * 2.0 - 1.0) * vec2(uRes.x / uRes.y, 1.0); vec4 cam = S(1); vec3 rd = normalize(p.x * S(3).xyz + p.y * S(4).xyz + p.y * 0.0 + S(2).xyz * cam.w * 1.7);
  vec3 q = vec3(0.0); float j = hash(gl_FragCoord.xy + 61.0 * uSeed);
  for (int i = 0; i < 10; i++) { float t = 2.0 + (float(i) + j) * 3.4; vec3 x = cam.xyz + rd * t; float w = x.y < 0.0 ? 0.30 : 1.0; x.y = abs(x.y); q += field(x) * w * exp(-t * 0.05) * smoothstep(15.0, 9.0, x.y); }
  q *= 0.0045;
  // the wide view ends in a warm gate of light, with its path on the water
  if (uView < 0.5) { float wet = smoothstep(0.004, -0.010, rd.y), lev = (0.22 + 0.40 * S(8).x + 0.65 * S(8).w + 0.3 * uSlow + 0.5 * uDrop) * (1.0 - S(5).w) * (1.0 - 0.6 * uQuiet); vec2 g = vec2(rd.x * (1.0 + 1.2 * wet), rd.y < 0.0 ? rd.y * 0.42 : rd.y);
    g.x += wet * 0.05 * (noise(vec2(rd.x * 9.0, rd.y * 190.0 / (0.25 - rd.y) + uTime * 1.1)) - 0.5); vec3 gc = mix(mix(S(6).rgb, S(7).rgb, S(0).y), vec3(1.0, 0.42, 0.10), 0.6); float l = length(g);
    q += (gc * exp(-l * 6.5) * 0.55 + (gc + 0.25) * exp(-l * l * 160.0) * 1.1) * lev * mix(1.0, 0.45, wet); }
  // the flight: only a breath of haze far ahead, the gates are in points.vert
  if (uView > 0.5 && uView < 1.5) { vec3 g = normalize(S(2).xyz * 46.0 + way(46.0)); float l = length(rd - g); q += mix(mix(S(6).rgb, S(7).rgb, S(0).y), vec3(1.0, 0.42, 0.10), 0.6) * 0.10 * exp(-l * 5.0) * (0.20 + 0.35 * S(8).x + 0.6 * S(8).w + 0.4 * uDrop) * (1.0 - S(5).w) * (1.0 - 0.7 * uQuiet); }
  // the one lantern lights the haze around it
  vec3 o = S(5).xyz - cam.xyz; float b = length(o - rd * dot(o, rd)); q += vec3(1.0, 0.45, 0.14) * S(5).w * (0.10 * exp(-b * 0.9) + 0.02 * exp(-b * 0.25));
  float pp = people(-1.0); q *= 1.0 - pp; oCol = vec4(q + gRim * (vec3(1.0, 0.5, 0.2) * (0.10 + 0.5 * S(8).w + 0.8 * uDrop) * (1.0 - S(5).w) + vec3(1.0, 0.5, 0.17) * 0.35 * S(5).w), 0.0);
}
