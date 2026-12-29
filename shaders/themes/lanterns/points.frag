
vec4 S(int i) { return texelFetch(uSim, ivec2(i, 0), 0); }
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
// A lantern: in focus a small frosted globe with a warm heart, a halo and a bit of its wire; out of focus a soft disc. In the water a tall glint.
in vec4 vC; in vec3 vS; out vec4 oCol;

void main() {
  vec2 q = gl_PointCoord * 2.0 - 1.0; if (vS.y > 0.5) q.x *= 2.0; float r = length(q); if (r > 1.0) discard;
  float g = smoothstep(0.36, 0.28, length(q * vec2(1.0, 0.86))), hot = exp(-dot(q + vec2(0.0, -0.05), q + vec2(0.0, -0.05)) * 26.0), halo = (1.0 - r) * (1.0 - r) * 0.16;
  float wire = smoothstep(8.0, 20.0, vS.z) * smoothstep(0.03, 0.0, abs(q.x)) * step(q.y, -0.33) * (1.0 + q.y) * 0.25;
  vec3 a = vC.rgb * (g * 0.75 + halo + wire) + (vC.rgb + 0.35 * lum(vC.rgb)) * hot * 1.5;
  vec3 b = vC.rgb * smoothstep(1.0, 0.90, r) * (0.62 + 0.5 * r * r * r);
  oCol = vec4(mix(a, b, vS.x) * (1.0 - people(vC.a)), 0.0);
}
