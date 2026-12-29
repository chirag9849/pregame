// name: Shadow puppets
// views: 4
// sim: 2304 1536
// A leather shadow play. sim.frag cuts and poses the puppets; here they are pressed on a lit cloth (a product of coloured shadows) or, when the cloth is torn away, carried round a flame on three rings.
in vec2 vUv; out vec4 oCol;
const vec3 LAMP = vec3(1.0, 0.44, 0.115); const float R3 = 9.0, FLOORY = -3.25;
vec3 WARM, FIRE, HOT;   // light on the cloth, its dark edge, its bright middle: lamp, deep red, blue night, green dawn, one after the other every 32 beats
void mood() {
  const vec3 W[4] = vec3[4](LAMP, vec3(1.0, 0.13, 0.055), vec3(0.20, 0.42, 1.0), vec3(0.42, 0.80, 0.26)), E[4] = vec3[4](vec3(1.0, 0.30, 0.045), vec3(0.75, 0.03, 0.03), vec3(0.07, 0.12, 0.80), vec3(0.06, 0.42, 0.26)), H[4] = vec3[4](vec3(1.0, 0.62, 0.24), vec3(1.0, 0.42, 0.16), vec3(0.72, 0.80, 1.0), vec3(1.0, 0.85, 0.42));
  int k = int(mod(floor(uBeat / 32.0), 4.0)), j = (k + 3) % 4; float t = smoothstep(0.0, 3.0, mod(uBeat, 32.0) + uBeatAge * max(uBpm, 60.0) / 60.0); WARM = mix(W[j], W[k], t); FIRE = mix(E[j], E[k], t); HOT = mix(H[j], H[k], t);
}
vec3 dye(float h) { h = fract(h) * 4.0; return h < 1.0 ? vec3(1.0, 0.09, 0.04) : h < 2.0 ? vec3(1.0, 0.58, 0.10) : h < 3.0 ? vec3(0.10, 0.28, 1.0) : vec3(0.08, 0.80, 0.24); }
vec4 S0, S1, S2, S3; float HALO = 1.0, clk, lamp, flick, party, asp, spin; int V;
float ves(vec2 p, float a, float b) { float R = (a * a + b * b) / (2.0 * b), k = R - b; return max(length(p - vec2(0.0, k)) - R, length(p + vec2(0.0, k)) - R); }
float cap(vec2 p, vec2 a, vec2 b, float ra, float rb) { vec2 e = b - a, q = p - a; float h = sat(dot(q, e) / dot(e, e)); return length(q - e * h) - mix(ra, rb, h); }
// one puppet from the sheet. foot = size of a screen pixel in puppet units
vec4 cell(int ch, vec2 q, float foot) {
  vec2 c = clamp(q, -1.235, 1.235); float o = length(q - c); vec2 b = c / 2.5 + 0.5, k = V == 1 ? vec2(float(ch), 0.0) * 240.0 + vec2(0.0, 1296.0) : vec2(float(ch % 3), float(ch / 3)) * 768.0; float s = V == 1 ? 240.0 : 768.0; vec2 sz = vec2(2304.0, 1536.0); vec4 t;
  float f = clamp(foot / 2.5 * s, 0.0, 6.0) * 0.27; if (f > 0.30) { t = 0.25 * (texture(uSim, (k + b * s + vec2(f, 0.4 * f)) / sz) + texture(uSim, (k + b * s + vec2(-0.4 * f, f)) / sz) + texture(uSim, (k + b * s + vec2(-f, -0.4 * f)) / sz) + texture(uSim, (k + b * s + vec2(0.4 * f, -f)) / sz)); } else t = texture(uSim, (k + b * s) / sz);
  if (o > 0.0) { t.rgb = vec3(1.0); t.a = max(t.a, 0.0) + o; } return t;
}
// what a puppet lets through: pressed on the cloth sharp and coloured, lifted off it soft and grey
vec3 through(int ch, vec2 q, float lift, float foot) {
  if (max(abs(q.x), abs(q.y)) > 1.3 + 0.3 * lift) return vec3(1.0); vec4 t = cell(ch, q, foot); float w = 0.012 + 0.20 * lift; vec3 tint = mix(vec3(1.0), min(t.rgb, 1.0), 0.35 * (1.0 - lift));
  vec3 soft = mix(vec3(1.0), vec3(0.20, 0.17, 0.16) * (0.5 + 0.5 * tint), smoothstep(w, -w * 0.55 - 0.004, t.a) * (1.0 - 0.35 * lift)); return mix(t.rgb, soft, smoothstep(0.10, 0.55, lift));
}
struct Slot { vec2 at; float sz, fx, lift, on; int ch; };
// where puppet i stands (worked out in sim.frag), in cloth units: height 1, middle 0
Slot slot(int i) { vec4 a = texelFetch(uSim, ivec2(4 + 2 * i, 0), 0), b = texelFetch(uSim, ivec2(5 + 2 * i, 0), 0); return Slot(a.xy, a.z, a.w, b.x, b.y, int(b.z + 0.5)); }
vec2 flameAt() { return vec2(0.05 * sin(uTime * 0.31) + 0.012 * sin(uTime * 2.3), -0.10 + 0.03 * sin(uTime * 0.23)); }
vec3 castShadow(vec2 p, vec2 F, float foot) {
  vec3 T = vec3(1.0); for (int i = 12; i >= 0; i--) { if (i < 12 && S0.x <= float(i)) continue; Slot s = slot(i); if (s.on < 0.004) continue; vec2 at = F + (s.at - F) * (1.0 + 0.30 * s.lift), q = (p - at) / s.sz; q.x /= s.fx; if (max(abs(q.x), abs(q.y)) < 1.7) { vec3 c = through(s.ch, q, s.lift, foot / s.sz); T = mix(T, vec3(1.0), 0.88 * s.on * smoothstep(0.55, 0.15, s.lift) * smoothstep(0.012, -0.012, cell(s.ch, q, 0.0).a)); T *= mix(vec3(1.0), c, s.on); } }
  return min(T, 3.0);
}
// leaves that fall in slow songs
vec3 leaves(vec2 p, float n) { vec3 T = vec3(1.0); for (float i = 0.0; i < n; i++) { float t = clk * 0.055 * (0.7 + 0.6 * hash(i + 2.0)) + hash(i + 5.0), c = floor(t); t = fract(t); vec2 h = hash2(vec2(i, c)); vec2 a = vec2((h.x - 0.5) * 1.1 + 0.09 * sin(t * 13.0 + i), 0.36 - 0.80 * t), q = rot(1.2 * sin(t * 13.0 + i + 1.2)) * (p - a); if (dot(q, q) > 0.004) continue; float d = ves(q, 0.030, 0.012); vec3 l = h.y < 0.5 ? vec3(0.85, 0.20, 0.02) : vec3(0.15, 0.42, 0.05); T *= mix(vec3(1.0), abs(q.y) < 0.0012 ? vec3(2.2) : l, smoothstep(0.0015, 0.0, d) * smoothstep(0.0, 0.05, t) * smoothstep(1.0, 0.93, t)); } return T; }
// cut leather along the top and the bottom of the cloth
vec3 border(vec2 p) {
  vec3 T = vec3(1.0); float y = p.y + 0.5, px = 1.1 / uRes.y; if (y < 0.075) { float k = fract(p.x / 0.074) - 0.5, x = k * 0.074, id = mod(floor(p.x / 0.074), 2.0), top = 0.060 + 0.007 * sqrt(max(1.0 - 4.0 * k * k, 0.0)), d = y - top; vec3 c = vec3(0.20, 0.010, 0.012);
      float a = ves(vec2(y - 0.030, x), 0.022, 0.016); c = mix(c, vec3(1.0, 0.55, 0.08), smoothstep(px, -px, a)); c = mix(c, id < 0.5 ? vec3(0.03, 0.34, 0.07) : vec3(0.75, 0.03, 0.015), smoothstep(px, -px, a + 0.005)); c = mix(c, vec3(3.0), smoothstep(px, -px, length(vec2(x, y - 0.030)) - 0.0036)); float z = abs(x) - 0.037; c = mix(c, vec3(3.0), smoothstep(px, -px, min(length(vec2(z, y - 0.046)), length(vec2(z, y - 0.014))) - 0.0032));
      c = mix(c, vec3(3.0), smoothstep(px, -px, length(vec2((fract(p.x / 0.0123) - 0.5) * 0.0123, y - 0.0555)) - 0.0024)); T = mix(T, c, smoothstep(px, -px, d)); }
  y = 0.5 - p.y; if (y < 0.14) { float sag = 0.012 * sin(p.x * 7.0) + 0.006 * sin(clk * 0.7 + p.x * 3.0); y -= sag; for (int j = 0; j < 2; j++) { float w = 0.052, u = p.x / w + 0.5 * float(j), k = (fract(u) - 0.5) * w, id = floor(u), L = j == 0 ? 0.034 : 0.043; k += 0.10 * (y - 0.03) * sin(clk * 0.9 + id * 1.7) * 0.6; float d = ves(vec2(y - 0.030 - L * 0.75, k), L, 0.0155); vec3 c = mod(id, 3.0) < 1.0 && j == 0 ? vec3(0.95, 0.30, 0.03) : vec3(0.04, 0.34, 0.06); c *= 0.8 + 0.4 * noise(vec2(u * 9.0, y * 90.0)); c = mix(c, vec3(0.01), smoothstep(px, -px, abs(d) - 0.0018)); c = mix(c, vec3(2.4), smoothstep(px, -px, abs(k) - 0.0011) * step(d, -0.004)); T = mix(T, c, smoothstep(px, -px, d)); }
    T = mix(T, vec3(0.16, 0.008, 0.01), smoothstep(px, -px, y - 0.026)); T = mix(T, vec3(3.0), smoothstep(px, -px, length(vec2((fract(p.x / 0.026) - 0.5) * 0.026, y - 0.016)) - 0.0040)); }
  return T;
}
float weave(vec2 p, float z) { return (0.90 + 0.10 * noise(p * vec2(520.0, 70.0) * z) + 0.10 * noise(p * vec2(70.0, 520.0) * z)) * (0.90 + 0.20 * fbm(p * 3.0 + 7.0)); }
float folds(vec2 p) { float a = p.x * 5.0 + 0.7 * p.y + 0.25 * sin(clk * 0.3), n = noise(vec2(a, p.y * 0.8 + 3.0)), k = noise(vec2(a * 3.1 + 9.0, p.y * 1.5)); return 1.0 + 0.30 * (n - 0.5) + 0.13 * (k - 0.5) - 0.20 * smoothstep(0.06, 0.0, abs(n - 0.5)) * smoothstep(0.1, 0.5, abs(p.y)); }
vec3 clothLight(vec2 p, vec2 F) { vec2 d = (p - F) * vec2(0.80, 1.0); float r2 = dot(d, d), near = S0.w; float hot = exp(-r2 * mix(16.0, 9.0, near)), wide = exp(-r2 * mix(4.0, 2.8, near)); float seam = 1.0 - 0.25 * smoothstep(0.0022, 0.0, abs(abs(p.x) - 0.615 - 0.004 * sin(p.y * 9.0)));
  float side = mix(uLeft, uRight, smoothstep(-0.3, 0.3, p.x)) * smoothstep(0.25, 0.8, abs(p.x)); return (mix(FIRE, WARM, 0.35 + 0.65 * wide) * wide * (0.34 + 0.95 * lamp + 0.45 * near) + HOT * hot * (0.22 + 0.75 * lamp) + FIRE * side * 0.22 + FIRE * 0.012) * flick * seam; }
// a flame, foot at 0, height 1
vec3 flame(vec2 p) { float y = p.y; p.x += (noise(vec2(y * 2.2 - uTime * 2.6, 3.0)) - 0.5) * 0.30 * sat(y) ; float w = 0.21 * sqrt(sat(y * 5.0 + 0.12)) * pow(sat(1.04 - y), 0.75), d = abs(p.x) - w, e = max(d, max(y - 1.04, -y - 0.03)); float b = smoothstep(0.04, -0.10, e), core = smoothstep(0.0, -0.13, e) * smoothstep(1.0, 0.3, y);
  vec3 c = mix(vec3(1.0, 0.25, 0.03), vec3(1.0, 0.72, 0.30), core) * b * (1.6 + 3.2 * core); c = mix(c, vec3(0.05, 0.14, 0.6), b * smoothstep(0.16, 0.0, y) * 0.7); vec2 g = p - vec2(0.0, 0.42); return c + HALO * LAMP * 0.20 / (0.18 + dot(g, g) * 2.6) * smoothstep(3.2, 0.0, length(g)); }
// ---- the carousel: three rings of puppets round the flame
vec4 ring(int k, vec3 P, float foot) {
  float R = k == 0 ? 2.05 : 3.0, N = k == 0 ? 6.0 : 9.0, sz = k == 0 ? 0.96 : 0.92, yc = k == 0 ? -0.05 : k == 1 ? 2.02 : -2.06, dirn = k == 0 ? 1.0 : -1.0, st = 6.28318 / N, a = atan(P.x, P.z) + dirn * spin * (k == 0 ? 1.0 : 0.72), i = floor(a / st + 0.5), id = mod(i, N);
  vec2 q = vec2(-dirn * (a - i * st) * R, P.y - yc - 0.10 * sin(id * 2.4 + clk) - 0.13 * exp(-uBeatAge * 6.0) * (mod(id + uBeat, 2.0) * 2.0 - 1.0)) / sz; q = rot(0.16 * sin(id * 1.7 + clk * 0.9)) * q; if (max(abs(q.x), abs(q.y)) > 1.6) return vec4(1.0, 1.0, 1.0, 9.0); return cell(int(mod(id * (k == 0 ? 1.0 : 2.0) + float(k), 5.0)), q, foot / sz);
}
const float YF = -0.35;
// light that reaches the room from the flame, through the rings
vec3 room(vec3 P, float foot) {
  vec3 T = mix(LAMP, WARM, 0.6) * 0.42; float rho = length(P.xz), el = (P.y - YF) / rho; for (int k = 0; k < 3; k++) { float R = k == 0 ? 2.05 : 3.0; vec4 t = ring(k, vec3(P.x / rho * R, YF + el * R, P.z / rho * R), 0.002); T = mix(T, min(t.rgb, 1.4) * vec3(1.0, 0.85, 0.75) * 1.5, smoothstep(0.012, -0.06, t.a)); }   // stained glass on the walls
  vec2 g = vec2((atan(P.x, P.z) - spin * 0.8) * 9.0 / PI * 2.0, el * 6.0), i = floor(g), h = hash2(i + 7.0); vec2 f = g - i - 0.25 - 0.5 * h; float dots = smoothstep(0.03 + 0.12 * h.y * h.y, 0.0, length(f)) * step(0.45, h.x);    // punched-hole light, sweeping like a mirror ball
  float l2 = rho * rho + (P.y - YF) * (P.y - YF); return (T + dots * mix(HOT, dye(h.y * 7.0), 0.75) * 9.0 * (0.3 + lamp)) * 16.0 / (6.0 + l2);
}
vec3 carousel(vec3 ro, vec3 rd, float px, vec2 sp) {
  vec3 col = vec3(0.0), Tr = vec3(1.0); float E = (0.54 + 0.80 * lamp + 0.35 * exp(-uDropAge * 2.0)) * flick, a = dot(rd.xz, rd.xz), b = dot(ro.xz, rd.xz), c0 = dot(ro.xz, ro.xz); float tF = -b / a; vec3 Fc = vec3(0.0, YF, 0.0), fd = ro + rd * tF;
  float ts[7]; int ks[7]; float d1 = sqrt(max(b * b - a * (c0 - 4.2025), 0.0)), d2 = sqrt(max(b * b - a * (c0 - 9.0), 0.0)); bool h1 = b * b > a * (c0 - 4.2025), h2 = b * b > a * (c0 - 9.0);
  ts[0] = h2 ? (-b - d2) / a : -1.0; ks[0] = 3; ts[1] = h1 ? (-b - d1) / a : -1.0; ks[1] = 0; ts[2] = tF; ks[2] = 9; ts[3] = h1 ? (-b + d1) / a : -1.0; ks[3] = 0; ts[4] = h2 ? (-b + d2) / a : -1.0; ks[4] = 3;
  for (int i = 0; i < 5; i++) { float t = ts[i]; if (t < 0.12) continue; vec3 P = ro + rd * t; if (ks[i] == 9) { vec2 fp = vec2(dot(fd - Fc, normalize(cross(vec3(0, 1, 0), rd))), fd.y - Fc.y + 0.45) / (0.85 + 0.25 * lamp + 0.45 * exp(-uDropAge * 1.6)); col += Tr * flame(fp) * (0.40 + 0.5 * lamp); continue; }
    float gz = abs(dot(rd.xz, P.xz)) / length(P.xz); vec4 s = ring(ks[i] == 0 ? 0 : P.y > 0.0 ? 1 : 2, P, px * t / max(gz, 0.2)); float w = max(px * t / 0.65, 0.004) + 0.03 * smoothstep(1.2, 0.3, t), cov = smoothstep(w, -w, s.a + 0.010) * smoothstep(0.06, 0.24, gz), hole = sat((min(s.r, min(s.g, s.b)) - 1.15) * 0.7) * cov, tow = pow(max(dot(rd, normalize(Fc - P)), 0.0), 3.0);
    col += Tr * (cov * (1.0 - hole) * pow(min(s.rgb, 1.3), vec3(1.25)) * vec3(1.0, 0.82, 0.72) * (0.95 + 1.25 * tow) + hole * vec3(1.0, 0.70, 0.34) * (1.0 + 3.0 * tow)) * E; Tr *= 1.0 - cov * (1.0 - 0.6 * hole); }
  float tw = (-b + sqrt(max(b * b - a * (c0 - R3 * R3), 0.0))) / a, tf = rd.y < 0.0 ? (FLOORY - ro.y) / rd.y : 1e5, tc = rd.y > 0.0 ? (7.0 - ro.y) / rd.y : 1e5; float t = min(tw, min(tf, tc)); vec3 P = ro + rd * t; vec3 L = room(P, px * t); float nl = t == tw ? 0.55 : 0.55 * abs(P.y - YF) / length(P - Fc) + 0.05; vec2 m = t == tw ? vec2(atan(P.x, P.z) * R3, P.y) : P.xz;
  col += Tr * L * nl * (0.75 + 0.5 * fbm(m * 1.3)) * E * 0.85;
  float r = length(sp), an = atan(sp.y, sp.x); vec2 u = vec2(cos(an + spin * 0.5), sin(an + spin * 0.5)); float ray = pow(noise(u * 9.0 + 5.0) * 0.6 + noise(u * 23.0 + 9.0) * 0.4, 3.0); col += mix(FIRE, WARM, 0.5) * ray * exp(-r * 3.0) * 0.42 * E;       // light pouring through the gaps
  return col;
}
mat3 look(vec3 ro, vec3 at) { vec3 f = normalize(at - ro), r = normalize(cross(vec3(0, 1, 0), f)); return mat3(r, cross(f, r), f); }
// leather seen from the side of the lamp
vec3 lit(vec4 s, vec2 q) { return min(s.rgb, 1.2) * 0.62 + vec3(1.0, 0.6, 0.3) * 0.045 * noise(q * 60.0); }
// the cloth rips from bottom to top: > 0 inside the gap. sh = how far the cloth here has slid, edge = the burning rim
float tear(vec2 p, float open, out float sh, out float edge) { float line = 0.10 * (noise(vec2(p.y * 3.0, 4.0)) - 0.5) + 0.05 * (noise(vec2(p.y * 14.0, 8.0)) - 0.5) + 0.012 * (noise(vec2(p.y * 90.0, 2.0)) - 0.5), g = open * open * (1.25 + 0.5 * p.y) + 0.04 * sat(open * 8.0), gap = g - abs(p.x - line); sh = (p.x < line ? -1.0 : 1.0) * g * 0.9; edge = exp(-max(-gap, 0.0) * 40.0) * sat(open * 6.0); return open > 0.0 ? gap : -1.0; }
vec3 whirl(vec2 p, float px, float drift) {
  float w = 0.10 * sin(uViewSeed * 6.3 + drift * 0.12); vec3 ro, at; float fo = 1.30; vec2 off = vec2(0.0);
  if (V == 0) { ro = vec3(6.9 * sin(w), 0.5 + 0.25 * sin(drift * 0.2), -6.9 * cos(w)); at = vec3(0.0, -0.05, 0.0); } else if (V == 1) { ro = vec3(1.0, 0.3, -5.2); at = vec3(-0.6, 0.0, 0.0); fo = 1.0; } else if (V == 2) { ro = vec3(0.80, 0.10, 1.75); at = vec3(-0.35 + 0.2 * sin(drift * 0.3), 0.55, -2.5); fo = 0.80; } else { ro = vec3(0.8 * sin(drift * 0.15), -2.45, -4.4); at = vec3(0.0, 1.35, 0.0); fo = 0.78; }
  mat3 M = look(ro, at); vec3 rd = M * normalize(vec3(p, fo)); vec3 fc = (vec3(0.0, YF + 0.3, 0.0) - ro) * M; return carousel(ro, rd, px / fo, p - fc.xy / fc.z * fo);
}
void main() {
  S0 = texelFetch(uSim, ivec2(0), 0); S1 = texelFetch(uSim, ivec2(1, 0), 0); S2 = texelFetch(uSim, ivec2(2, 0), 0); S3 = texelFetch(uSim, ivec2(3, 0), 0); V = int(uView + 0.5); clk = S1.w; spin = S1.y; asp = uRes.x / uRes.y; party = S3.z; vec2 p = (vUv - 0.5) * vec2(asp, 1.0); float px = 1.0 / uRes.y;
  lamp = min(max(S2.x, 0.8 * S2.y) + 0.15 * S2.z, 1.2) + 0.30 * S3.w + 0.10 * uSlow; flick = 0.90 + 0.13 * noise(vec2(uTime * 5.0, 1.0)) + 0.09 * noise(vec2(uTime * 13.0, 5.0)); flick *= mix(1.0, 0.62, uQuiet); float open = smoothstep(0.0, 1.0, S0.y), drift = uViewAge; vec3 col = vec3(0.0); mood(); vec2 F = flameAt();
  if (V == 0) {
    float sh, edge, gap = tear(p, open, sh, edge); vec2 c = F + (p - F) * (1.0 - 0.13 * S0.w); if (open > 0.0) c.x -= sh;
    if (gap < 0.0) { vec3 T = castShadow(c, F, px) * border(c); if (S1.z > 0.02) T *= mix(vec3(1.0), leaves(c, 14.0), S1.z); vec3 h = clothLight(p, F) * weave(c, 1.0) * folds(c); col = h * T + LAMP * edge * 1.6; } else col = whirl(p, px, drift);
  } else if (V == 1) {
    float sh1, edge, gap = tear(p, open, sh1, edge); vec2 o = p; if (open > 0.0) p.x -= sh1; vec4 s = texture(uSim, vec2(vUv.x, max(vUv.y * 0.84375, 0.003))); vec4 sh = texture(uSim, vec2(vUv.x - 0.012, max(vUv.y * 0.84375 + 0.018, 0.003))); vec3 T = s.rgb; vec2 F2 = vec2(0.40, 0.12) + 0.04 * vec2(sin(uTime * 0.7), cos(uTime * 0.5)); float r2 = dot(o - F2, o - F2);
    vec3 bg = (mix(FIRE, WARM, exp(-r2 * 2.0)) * exp(-r2 * 1.7) * (0.36 + 0.95 * lamp) + HOT * exp(-r2 * 11.0) * (0.20 + 0.6 * lamp) + FIRE * 0.02) * flick * weave(p, 0.42) * folds(p * 0.6 + 2.0);
    for (int i = 0; i < 3; i++) { float f = float(i), x = (f - 1.0) * 0.95 + 0.25 * sin(clk * 0.3 + f * 2.0); if (S0.x > f + 2.0) bg *= mix(vec3(1.0), through(int(mod(f + 1.0, 4.0)), (p - vec2(x, 0.02)) / (0.55 + 0.2 * S0.w) * vec2(f > 1.0 ? -1.0 : 1.0, 1.0), 0.75, 0.001), 0.75); }
    bg *= mix(1.0, 0.55, smoothstep(0.10, -0.10, sh.a) * smoothstep(-0.02, 0.03, s.a)); float cov = smoothstep(0.002, -0.002, s.a + 0.004), hole = sat((min(s.r, min(s.g, s.b)) - 1.15) * 0.7) * cov; if (gap < 0.0) col = bg * T + LAMP * edge * 1.6 * (1.0 - cov);
    else { col = cov < 1.0 ? whirl(o, px, drift) : vec3(0.0); col = mix(col, min(s.rgb, 1.3) * vec3(1.0, 0.72, 0.42) * (0.36 + 0.85 * lamp + 0.4 * exp(-uDropAge * 2.0)) * (0.55 + 0.75 * exp(-r2 * 1.5)), cov * (1.0 - hole)); col = mix(col, HOT * (0.8 + 2.4 * lamp), hole); }   // the cloth rips behind the face
  } else if (V == 2) {
    if (open < 1.0) {
      float yaw = 0.36 + 0.05 * sin(drift * 0.15), fo = 1.0; vec3 rd = normalize(vec3(p, fo)); rd.xz = rot(yaw) * rd.xz; vec3 ro = vec3(-1.55, -0.15, 0.0), Fp = vec3(-1.32, -0.92, 1.75); float zc = 4.3, H = 4.3, t = (zc - ro.z) / rd.z; vec3 P = ro + rd * t; vec2 c = P.xy / H; 
      vec3 d = P - Fp; float I = (0.34 + 1.05 * lamp + 0.3 * S0.w) * flick, l2 = dot(d, d); vec3 LEA = mix(WARM, LAMP, 0.6), cl = WARM * I * 4.2 / (1.6 + l2 * 0.75) * weave(c, 1.6) * folds(c * vec2(1.0, 1.0)); float ins = max(abs(c.x) - 0.90, abs(c.y) - 0.49); vec2 ap = Fp.xy / H, sc = ap + (c - ap) * 0.90; cl *= mix(vec3(1.0), castShadow(sc, ap, px * 2.0), 0.80) ; cl *= smoothstep(0.0, -0.004, ins); if (ins > 0.0 && ins < 0.05) cl = vec3(0.10, 0.030, 0.010) * I * (0.6 + 0.8 * noise(c * vec2(8.0, 90.0))); col = cl;
      for (int i = 12; i >= 0; i--) { if (i < 12 && (i > 8 || S0.x <= float(i))) continue; Slot s = slot(i); if (s.on < 0.004) continue; float zp = zc - 0.25 - 1.5 * s.lift, tp = (zp - ro.z) / rd.z; vec2 w = (ro + rd * tp).xy / H, q = (w - s.at) / s.sz; float k = s.sz; q.x /= s.fx; if (abs(q.x) > 1.4 || abs(q.y) > 3.0) continue; vec2 dl = (w * H - Fp.xy); float il = I * 5.0 / (1.2 + dot(dl, dl) * 0.8 + (zp - Fp.z) * (zp - Fp.z));
        if (s.ch != 5) for (int j = 0; j < 2; j++) { vec2 g = j == 0 ? vec2(0.02, 0.1) : vec2(0.50, 0.05); float rod = cap(q, g, vec2(g.x * 0.6, -2.4), 0.016, 0.020); col = mix(col, vec3(0.34, 0.13, 0.04) * il * s.on * (0.6 + 0.6 * smoothstep(0.016, -0.016, q.x - g.x)), smoothstep(0.006, -0.006, rod)); }
        vec4 u = cell(s.ch, q, px * tp / H / k); float b = 0.006 + 0.05 * s.lift, cov = smoothstep(b, -b, u.a + 0.008) * s.on, hole = sat((min(u.r, min(u.g, u.b)) - 1.15) * 0.7); col = mix(col, lit(u, q) * LEA * vec3(1.0, 1.25, 1.7) * il, cov * (1.0 - hole)); }
      for (int i = 0; i < 3; i++) { float f = float(i); vec2 b = vec2(-0.62 + 0.66 * f + 0.02 * sin(clk * 0.8 + f * 2.0), -0.43 + 0.03 * sin(f * 5.0) + 0.012 * S3.z * exp(-uBeatAge * 5.0)), q = (p - b) / 0.95; float d = min(length(q * vec2(1.12, 0.95)) - 0.066, length((q - vec2(0.0, -0.20)) * vec2(0.62, 1.0)) - 0.115); d = min(d, cap(q, vec2(0.12, -0.13), vec2(0.17, 0.02), 0.026, 0.016)); col = mix(col, vec3(0.004, 0.002, 0.001) + FIRE * 0.22 * I * smoothstep(-0.014, 0.0, d) * smoothstep(-0.05, 0.05, (-0.42 - b.x) * sign(q.x) * 0.3 + 0.02), smoothstep(0.004, -0.004, d)); }   // the players, dark, below the cloth
      vec3 f3 = Fp - ro; f3.xz = rot(-yaw) * f3.xz; vec2 fs = f3.xy / f3.z * fo; vec2 fp = (p - fs) / 0.30; col += flame(fp) * (0.55 + 0.75 * lamp) * flick; float bowl = max(length((p - fs + vec2(0.0, -0.02)) * vec2(1.0, 1.25)) - 0.095, (p.y - fs.y) - 0.0); col = mix(col, vec3(0.50, 0.20, 0.04) * I * (0.15 + 1.6 * exp(-40.0 * abs(p.y - fs.y + 0.008)) + 0.5 * pow(noise(vec2(p.x * 26.0, 2.0)), 3.0)), smoothstep(0.003, -0.003, bowl));
      if (open > 0.0) { vec2 b = p - fs - vec2(0.10, 0.22); float an = atan(b.y, b.x), r = open * 2.75 - 0.03 - length(b) - (0.05 + 0.25 * open) * (noise(vec2(cos(an), sin(an)) * 3.0 + 4.0) + 0.35 * noise(p * 34.0)); col *= smoothstep(0.0, -0.10, r); col += (vec3(1.0, 0.33, 0.05) * exp(-abs(r) * 55.0) * 3.0 + vec3(1.0, 0.75, 0.35) * exp(-abs(r) * 220.0) * 3.0) * sat(open * 12.0); if (r > 0.0) col += whirl(p, px, drift); }   // the flame jumps up and burns a hole through the cloth, from here outwards
    } else col = whirl(p, px, drift);
  } else {
    vec2 o = p; float bk = floor(p.y * 11.0), lin = 0.022 * (mod(bk, 2.0) * 2.0 - 1.0) + 0.05 * (hash(bk) - 0.5), gw = open * open * (1.25 + 0.5 * p.y) + 0.035 * sat(open * 8.0), gap = open > 0.0 ? gw - abs(p.x - lin) : -1.0; if (open > 0.0) p.x -= (p.x < lin ? -1.0 : 1.0) * gw * 0.95;   // the wall breaks open along its joints
    if (gap < 0.0) {
      vec3 ro = vec3(0.0, -1.15, 0.0), rd = normalize(vec3(p, 0.92)); float pitch = 0.31 + 0.03 * sin(drift * 0.2); rd.yz = vec2(rd.y * cos(pitch) + rd.z * sin(pitch), rd.z * cos(pitch) - rd.y * sin(pitch)); rd.xz = rot(0.10 * sin(drift * 0.11 + uViewSeed * 6.0)) * rd.xz; vec3 Fp = vec3(0.12 + 0.10 * sin(uTime * 0.6), -1.60 + 0.02 * sin(uTime * 1.7), 1.45); float zw = 6.2, t = zw / rd.z; vec3 P = ro + rd * t; float I = (0.34 + 1.05 * lamp + 0.35 * S0.w) * flick, H = 0.95, g0 = -1.72;
      vec3 d = P - Fp; float l2 = dot(d, d); vec2 br = P.xy / vec2(1.5, 0.75); br.x += 0.5 * mod(floor(br.y), 2.0); vec2 bf = abs(fract(br) - 0.5); float joint = smoothstep(0.5, 0.47, bf.x) * smoothstep(0.5, 0.455, bf.y), st = hash(floor(br)); float tex1 = (0.62 + 0.55 * fbm(P.xy * 2.3) + 0.25 * noise(P.xy * 19.0)) * (0.55 + 0.45 * joint) * (0.8 + 0.35 * st);
      vec3 T = vec3(1.0); for (int i = 5; i >= 0; i--) { if (i == 2 || S0.x <= float(i)) continue; Slot s = slot(i); float zp = 2.04 - 0.16 * min(s.lift, 1.0) - 0.08 * S0.w - 0.05 * float(i % 3), k = (zp - Fp.z) / (zw - Fp.z); vec2 w = Fp.xy + (P.xy - Fp.xy) * k, q = (w - vec2(s.at.x * H, g0 + (s.at.y + 0.44) * H)) / (s.sz * H); q.x /= s.fx; if (max(abs(q.x), abs(q.y)) > 1.35) continue; vec4 u = cell(s.ch, q, 0.01); float m = smoothstep(0.022, -0.014, u.a) * s.on, h = 0.25 * min(u.r, min(u.g, u.b)); if (m <= 0.0) continue; for (int j = 0; j < 4; j++) { vec4 n = cell(s.ch, q + 0.0062 * vec2(j < 2 ? -1.0 : 1.0, j % 2 == 0 ? -1.0 : 1.0), 0.0); h += 0.19 * min(n.r, min(n.g, n.b)); }
        T = mix(T, min(u.rgb, 1.0) * u.rgb * 0.07 + smoothstep(0.75, 1.9, h) * dye(hash(floor(length(q - vec2(0.0, 0.24)) * 6.0) + float(s.ch) * 9.0)) * 3.2, m); }   // black shadow, each punched hole throws a drop of dyed light
      vec3 LEA = mix(WARM, LAMP, 0.6); col = mix(WARM, HOT, 0.55 * exp(-l2 * 0.03)) * I * tex1 * T * 62.0 / (4.0 + l2 * 1.9); if (open > 0.0) col += LAMP * exp(gap * 26.0) * 3.0 * sat(open * 6.0);
      for (int i = 5; i >= 0; i--) { if (i == 2 || S0.x <= float(i)) continue; Slot s = slot(i); float zp = 2.04 - 0.16 * min(s.lift, 1.0) - 0.08 * S0.w - 0.05 * float(i % 3), tp = zp / rd.z; vec2 w = (ro + rd * tp).xy, q = (w - vec2(s.at.x * H, g0 + (s.at.y + 0.44) * H)) / (s.sz * H); q.x /= s.fx; if (max(abs(q.x), abs(q.y)) > 1.3) continue; vec4 u = cell(s.ch, q, px * tp / (s.sz * H)); vec2 dl = w - Fp.xy; float cov = smoothstep(0.008, -0.008, u.a + 0.010) * s.on, hole = sat((min(u.r, min(u.g, u.b)) - 1.15) * 0.7), il = I * 1.5 / (0.9 + dot(dl, dl) * 1.3); col = mix(col, lit(u, q) * LEA * vec3(1.0, 1.25, 1.7) * il, cov * (1.0 - hole)); }
      vec3 f3 = Fp - ro; f3.yz = vec2(f3.y * cos(pitch) - f3.z * sin(pitch), f3.z * cos(pitch) + f3.y * sin(pitch)); vec2 fs = f3.xy / f3.z * 0.92; HALO = 0.3; col += flame((p - fs) / 0.20) * (0.5 + 0.7 * lamp) * flick;
    } else col = whirl(o, px, drift);
  }
  oCol = vec4(max(col, 0.0), 0.0);
}
