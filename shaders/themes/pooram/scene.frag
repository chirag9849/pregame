// name: Umbrella festival
// views: 4
// sim: 32 9
// points: 153240
// mode: triangles
// The parasol changing of a Kerala festival at night: two rows of silk on poles, held by men on elephants with gold foreheads, over a sea of people.
in vec2 vUv; out vec4 oCol;
// ---- the same block stands in scene.frag, points.vert and sim.frag: memory, camera, where the elephants stand, the fireworks ----
float st(int i) { return texelFetch(uSim, ivec2(i, 0), 0).r; }
const int N = 9;                                                        // elephants in a row
void camera(out vec3 ro, out mat3 M, out float fo) {
  float a = st(4) * 0.5 + uViewSeed; vec2 s = vec2(sin(a), sin(a * 0.73 + 2.0)); vec3 ta; float roll = 0.0;
  if (uView < 0.5) { ro = vec3(0.7 * s.x, 3.25 + 0.3 * s.y, -1.2 + 0.5 * s.y); ta = vec3(0.4 * s.x, 6.7, 20.0); fo = 1.70 + 0.012 * uKick; }
  else if (uView < 1.5) { ro = vec3(-0.9 + 1.5 * s.x, 1.55, -0.3); ta = vec3(0.5 * s.x, 6.2 + 0.25 * s.y, 5.6); fo = 1.42 + 0.012 * uKick; roll = 0.035 * s.y; }
  else { ro = vec3(-0.9 + 0.3 * s.x, 4.55 + 0.3 * s.y, -0.7); ta = vec3(-1.0, 6.25, 14.0); fo = 1.45 + 0.012 * uKick; roll = -0.05; }
  vec3 f = normalize(ta - ro), r = normalize(cross(vec3(sin(roll), cos(roll), 0.0), f)); M = mat3(r, cross(f, r), f);
}
vec3 place(int row, int i) {                                            // feet of an elephant
  float k = float(i), s = k / 8.0, sg = row == 0 ? -1.0 : 1.0;
  if (uView < 0.5) return vec3(sg * mix(5.0, 1.75, pow(s, 0.7)), 0.0, mix(5.6, 31.0, s));
  if (uView < 1.5) return row == 0 ? vec3((k - 4.0) * 3.5, 0.0, 5.2 + 0.10 * (k - 4.0) * (k - 4.0) * 0.4) : vec3((k - 4.0) * 3.7 + 1.8, 0.0, 14.0);
  return row == 0 ? vec3(1.75 - 0.05 * k, 0.0, 4.0 + 3.3 * k) : vec3(-4.7 + 0.20 * k, 0.0, 4.9 + 3.5 * k);
}
const int NB = 8;                                                       // six bursts belong to the drop, two to the groove. xy: place in the picture (half height = 1), z: age, w: strength
vec4 burst(int j, out float size) {
  float fj = float(j), sd, age, g; size = 1.0;
  if (j < 6) { float t = uDropAge - (fj < 1.0 ? 0.0 : fj < 2.0 ? 0.16 : fj < 3.0 ? 0.30 : 0.35 + 0.62 * (fj - 2.0)), c = floor(max(t, 0.0) / 5.2); age = t < 0.0 ? -1.0 : t - c * 5.2; sd = fj * 7.3 + c * 31.0 + floor(uBeat / 512.0); g = (c > 2.5 ? 0.0 : 1.0 - 0.27 * c) * (1.0 - smoothstep(0.55, 0.85, uGentle)) * (1.0 - uQuiet); size = j < 1 ? 1.6 : 0.75 + 0.35 * hash(sd + 5.0); }
  else { float b = uBeatPhase + 8.0 * (fj - 6.0), c = floor(b / 16.0); age = (b - 16.0 * c) * 60.0 / max(uBpm, 80.0); sd = c * 3.7 + fj * 17.0; g = 0.42 * smoothstep(0.35, 0.7, uEnergy) * uDrums * (1.0 - uSlow) * (1.0 - uQuiet) * step(8.0, uDropAge) * (1.0 - 0.7 * uBuild); size = 0.62 + 0.25 * hash(sd + 2.0); }
  vec2 h = hash2(vec2(sd, fj + 2.0)); float col = j < 6 ? (fj < 1.0 ? 0.0 : (mod(fj, 2.0) < 0.5 ? 1.0 : -1.0) * (0.38 + 0.21 * fj)) : (h.x - 0.5) * 2.2; vec2 p = vec2(col + 0.30 * (h.x - 0.5), 0.60 + 0.30 * (h.y - 0.5) + (j < 1 ? 0.06 : 0.0));
  if (uView > 2.5) p = (vec2(h.x, fract(h.y + fj * 0.37)) - 0.5) * vec2(3.2, 1.7); else if (uView > 1.5) p.x -= 0.25;
  return vec4(p, age, age < 0.0 || age > 5.0 ? 0.0 : g);
}
// ---- end of the block ----
float G[21];                                                               // the numbers of the memory, read once per pixel
#define st(i) G[i]
const vec3 LAMP = vec3(1.0, 0.44, 0.12), GOLD = vec3(1.0, 0.47, 0.075), FIRE = vec3(1.0, 0.52, 0.18);
float ss(float a, float b, float x) { return smoothstep(a, b, x); }
float smin(float a, float b, float k) { float h = max(k - abs(a - b), 0.0) / k; return min(a, b) - h * h * k * 0.25; }
float cap(vec2 p, vec2 a, vec2 b, float r) { vec2 e = p - a, d = b - a; return length(e - d * sat(dot(e, d) / dot(d, d))) - r; }
// Four cloths at a time; the song moves on to another box of silk every 64 beats.
vec3 dye(float i) {
  const vec3 CR = vec3(0.86, 0.012, 0.030), SA = vec3(1.0, 0.25, 0.010), EM = vec3(0.0, 0.40, 0.13), RO = vec3(0.020, 0.075, 0.80), MA = vec3(0.86, 0.012, 0.27), TU = vec3(0.0, 0.42, 0.46), IV = vec3(0.92, 0.66, 0.36), VI = vec3(0.26, 0.025, 0.62);
  float s = floor(mod(floor(uBeat / 64.0) + floor(uNight * 3.0), 4.0)); i = mod(i, 4.0); int k = int(i + 0.5);
  if (s < 0.5) return k == 0 ? CR : k == 1 ? RO : k == 2 ? SA : IV;
  if (s < 1.5) return k == 0 ? MA : k == 1 ? SA : k == 2 ? IV : VI;
  if (s < 2.5) return k == 0 ? TU : k == 1 ? CR : k == 2 ? IV : SA;
  return k == 0 ? EM : k == 1 ? CR : k == 2 ? IV : SA;
}
vec3 second(float i) { float k = mod(i, 4.0); return k < 0.5 ? vec3(1.0, 0.46, 0.05) : k < 1.5 ? vec3(0.95, 0.72, 0.42) : vec3(0.80, 0.012, 0.06); }
vec3 dusk(float up, float sm) { up = max(up, 0.0); return (mix(vec3(0.062, 0.019, 0.052), vec3(0.016, 0.015, 0.078), ss(0.06, 0.55, up)) + vec3(0.42, 0.128, 0.014) * exp(-6.0 * up)) * (0.62 + 0.80 * sm); }     // last light: indigo above, orange at the horizon
const float PAN = 12.0;                                                  // cloth panels, one rib between each two
// The cloth: a angle, r 0 top .. 1 rim, s pattern, px size of a pixel in r. rgb = dye, a = gold thread.
vec4 cloth(float a, float r, float ci, float s, float px) {
  vec3 c1 = dye(ci), c2 = second(ci); float x = a * PAN / (2.0 * PI), n = floor(x), f = x - n - 0.5, e = px + 0.008, m = 0.0, g = 0.0; vec2 q = vec2(f * r * 2.0 * PI / PAN, r);
  if (s < 0.5) { m = ss(0.0, e, r - 0.44) * ss(0.0, e, 0.58 - r); g = ss(0.016 + e, 0.010, abs(r - 0.44)) + ss(0.016 + e, 0.010, abs(r - 0.58)) + ss(0.036 + e, 0.030, length(q - vec2(0, 0.73))); }
  else if (s < 1.5) { m = mod(n, 2.0); g = ss(0.030 + e, 0.022, length(q - vec2(0, 0.66))) + ss(0.012 + e, 0.007, abs(r - 0.30)); }
  else if (s < 2.5) { float p = r - 0.76 * sqrt(max(cos(f * PI), 0.0)); m = ss(e, -e, p); g = ss(0.016 + e, 0.009, abs(p)) + ss(0.012 + e, 0.007, abs(r - 0.24)); }
  else if (s < 3.5) { float z = r - 0.60 + 0.34 * abs(f) * 1.0; m = ss(-e, e, z) * ss(0.20 + e, 0.20 - e, z); g = ss(0.013 + e, 0.008, abs(z)) + ss(0.013 + e, 0.008, abs(z - 0.20)); }
  else { m = ss(0.085 + e, 0.085 - e, length(q - vec2(0, 0.62))) + ss(0.05 + e, 0.05 - e, length(q - vec2(0, 0.38))); g = ss(0.014 + e, 0.008, abs(length(q - vec2(0, 0.62)) - 0.10)) + ss(0.012 + e, 0.007, abs(r - 0.78)); }
  g += ss(0.90 - e, 0.90 + e, r) * (0.72 + 0.28 * sin(x * 25.13)) + ss(0.075 + e, 0.075 - e, r);
  return vec4(mix(c1, c2, sat(m)), sat(g));
}
// ---- fire in the sky ----
vec3 fire; vec3 fdir;                                                     // light of all bursts, and where from (in picture directions)
vec3 fireGlow(vec2 p) { vec3 s = vec3(0); fire = vec3(0); fdir = vec3(0, 0.3, 0); for (int j = 0; j < NB; j++) { float z; vec4 B = burst(j, z); if (B.w < 0.02) continue; float I = B.w * (exp(-2.6 * B.z) + 0.45 * exp(-0.62 * B.z)) * ss(0.0, 0.05, B.z) * z; vec2 d = p - B.xy + vec2(0, 0.09 * B.z); fire += I * FIRE; fdir += I * vec3(B.xy, 0.0); s += FIRE * I * (0.13 * exp(-dot(d, d) * 2.6 / z) + 0.020 * exp(-dot(d, d) * 0.5)); } fdir = normalize(vec3(fdir.xy, 0.9)); return s; }
// ---- a parasol: dome and hanging border. o, d in its own space, middle of the rim at zero ----
struct Hit { float t; int row, i, k; float part, inside, R, h; vec3 q; };
void tier(vec3 o, vec3 d, float R, float h, float L, float fl, int row, int i, int k, inout Hit H) {
  float S = (R * R + h * h) / (2.0 * h), cy = h - S; vec3 oc = o - vec3(0, cy, 0); float b = dot(oc, d), c = dot(oc, oc) - S * S, D = b * b - c;
  if (D > 0.0) { D = sqrt(D); for (int j = 0; j < 2; j++) { float t = j == 0 ? -b - D : -b + D; if (t > 0.05 && t < H.t) { vec3 q = o + d * t; if (q.y > 0.0) { H = Hit(t, row, i, k, 0.0, float(j), R, h, q); } } } }
  float m = -fl, r0 = R + m * o.y, A = dot(d.xz, d.xz) - m * m * d.y * d.y, B = dot(o.xz, d.xz) - m * d.y * r0, C = dot(o.xz, o.xz) - r0 * r0, E = B * B - A * C;
  if (E > 0.0 && abs(A) > 1e-5) { E = sqrt(E); for (int j = 0; j < 2; j++) { float t = (j == 0 ? -B - E : -B + E) / A; if (t < 0.05 || t > H.t) continue; vec3 q = o + d * t; float y = -q.y / L; if (y < 0.0 || y > 1.0) continue; float a = atan(q.z, q.x) + st(10) * 0.0, x = (a + texelFetch(uSim, ivec2(i, 5 + row), 0).z) * PAN / (2.0 * PI), f = abs(fract(x) - 0.5), edge = 0.42 + 0.26 * cos(f * PI) * cos(f * PI); float strand = 0.5 + 0.5 * cos(x * 6.2832 * 9.0 + 3.0 * y * sin(uTime * 2.0 + x)); if (y > edge && (y > edge + 0.30 || strand < mix(0.42, 0.0, ss(9.0, 20.0, t)))) continue; H = Hit(t, row, i, k, 1.0, float(j), R, h, q); H.R = edge; } }
}
mat3 frame(vec2 l) { vec3 Y = normalize(vec3(l.x, 1.0, l.y)), X = normalize(cross(Y, vec3(0, 0, 1))); return mat3(X, Y, cross(X, Y)); }
vec3 shadeSilk(Hit H, vec3 rd, mat3 M, float fo) {
  vec4 a = texelFetch(uSim, ivec2(H.i, 3 + H.row), 0), c = texelFetch(uSim, ivec2(H.i, 5 + H.row), 0); mat3 F = frame(a.xy); float lit = a.z, an = atan(H.q.z, H.q.x) + c.z, x = an * PAN / (2.0 * PI), f = fract(x) - 0.5, px = H.t / fo * 2.0 / uRes.y, ci = c.x + (H.k == 1 || H.k == 3 ? 2.0 : 0.0), hold = st(11); vec3 rad = normalize(vec3(H.q.x, 0.0, H.q.z) + 1e-5), tang = vec3(-rad.z, 0, rad.x), n; vec4 w; float r = 1.0, glow, rib = 0.0;
  if (H.part < 0.5) { float S = (H.R * H.R + H.h * H.h) / (2.0 * H.h); n = normalize(H.q - vec3(0, H.h - S, 0)); r = length(H.q.xz) / H.R; w = cloth(an, r, ci, c.y, px / H.R); n = normalize(n + tang * f * 1.25 * ss(0.0, 0.4, r) + rad * 0.10 * sin(an * 37.0 + r * 9.0) * r); rib = ss(0.055 + px * 3.0, 0.02, (0.5 - abs(f)) * r) * ss(0.06, 0.2, r); glow = mix(1.75, 0.30, pow(r, 1.3)) * (0.55 + 0.45 * cos(f * PI) + 0.15 * sin(an * 90.0 + r * 11.0) * r); }
  else { float y = -H.q.y / 0.52; n = normalize(rad + tang * 0.6 * sin(an * 24.0 + 2.0 * sin(uTime * 2.0 + an)) + vec3(0, 0.12, 0)); w = vec4(dye(ci), ss(0.045, 0.02, abs(y * 1.0 - H.R)) + step(H.R, y) + ss(0.08, 0.05, y) + 0.8 * ss(0.05, 0.03, length(vec2(f * 0.6, y - 0.24)))); w.a = sat(w.a); glow = 0.34 + 0.3 * ss(0.5, 0.0, y); }
  n = F * n; bool in_ = H.inside > 0.5; if (in_) n = -n; vec3 v = -rd, tr = F * (H.part < 0.5 ? normalize(rad * H.R - vec3(0, H.h * r, 0)) : vec3(0, 1, 0)), back = M * fdir, key = normalize(vec3(0.25 * (H.row == 0 ? 1.0 : -1.0), -0.35, -0.9)), top = normalize(vec3(-0.3, 1.0, -0.35));
  if (H.part > 0.5) H.R = 1.5;
  vec3 dy = w.rgb, deep = pow(dy, vec3(1.18)); float shade = 1.0 / (1.0 + 0.35 * float(H.k)), beat = lit + 0.35 * uFlash * (1.0 - uSlow);
  float inner = (0.36 + 0.50 * beat + 0.75 * hold + 0.22 * exp(-0.5 * uDropAge) * (1.0 - uGentle)) * mix(1.0, 0.50, uQuiet);     // the lamp inside the parasol
  vec3 col = deep * inner * glow * (in_ ? 1.35 : 1.0) * (1.0 - 0.72 * rib) * shade * 2.1;
  float through = max(dot(-n, back), 0.0), front = max(dot(n, back), 0.0); col += deep * fire * (1.15 * through * (1.0 - 0.7 * rib) + 0.28 * front);
  col += dy * LAMP * (0.36 + 0.22 * beat) * (0.35 + max(dot(n, key), 0.0)) * mix(1.0, 0.5, uQuiet);
  for (int j = 0; j < 2; j++) { vec3 h = normalize(v + (j == 0 ? key : back)); float th = dot(tr, h), band = pow(max(1.0 - th * th, 0.0), 26.0) * max(dot(n, j == 0 ? key : back) * 0.8 + 0.25, 0.0); col += mix(dy, vec3(1.0, 0.85, 0.65), 0.45) * band * (j == 0 ? LAMP * (0.05 + 0.42 * beat) : fire * 0.30) * (1.0 - w.a); }     // the shine of silk lies across the threads
  vec3 hh = normalize(v + key), hb = normalize(v + back); float sp = pow(max(dot(n, hh), 0.0), 18.0), gl = pow(noise(vec2(an * 60.0, r * 40.0 + uTime * 0.6)), 3.0);
  vec3 au = GOLD * (0.20 + 0.10 * uEnergy + 0.48 * beat * (0.5 + 0.5 * max(dot(n, key), 0.0)) + 0.4 * hold + (1.2 * sp + 1.4 * gl) * (0.30 + beat)) * mix(1.0, 0.55, uQuiet) + GOLD * fire * (0.35 + 1.4 * pow(max(dot(n, hb), 0.0), 10.0) + 0.8 * through);
  col = mix(col, au * (in_ ? 0.45 : 0.85), w.a * 0.92); if (H.part > 0.5) col *= 0.80 + mix(0.20, 0.0, ss(8.0, 18.0, H.t)) * sin(an * 72.0 + 2.0 * sin(uTime * 1.6 + an * 2.0)); float mx = max(col.r, max(col.g, col.b)); col *= mx > 0.50 ? (0.50 + 0.52 * (1.0 - exp(-(mx - 0.50) / 0.52))) / mx : 1.0; return max(mix(vec3(lum(col)), col, 1.20), 0.0);   // the dye stays rich, however bright
}
// ---- an elephant from the front, in metres. turn: head swings to one side. m: 0 skin 1 gold 2 tusk 3 man 4 white cloth ----
float ornW(float y) { return mix(0.115, 0.375, ss(1.45, 2.40, y)) * sqrt(sat((2.88 - y) / 0.34)); }
float eleph(vec2 q, float turn, float sd, bool men, out float m, out vec2 o) {
  float hx = turn * 0.42, one = uSlow > 0.5 ? step(0.72, sd) : 1.0, flap = (0.5 + 0.5 * sin(uTime * (1.1 + 0.7 * sd) + sd * 20.0)) * one, sway = sin(uTime * (0.5 + 0.3 * sd) + sd * 9.0); vec2 h = vec2(q.x - hx, q.y - 0.02 * sway); m = 0.0; o = h;
  float bo = (length((q - vec2(-turn * 0.2, 2.02)) / vec2(0.98, 1.02)) - 1.0) * 0.98; vec2 l = vec2(abs(q.x + turn * 0.2) - 0.60, q.y - 0.70); bo = smin(bo, length(max(abs(l) - vec2(0.13, 0.75), 0.0)) - 0.08, 0.25);
  float he = (length((h - vec2(0, 2.28)) / vec2(0.49, 0.58)) - 1.0) * 0.5; he = smin(he, length(vec2(abs(h.x) - 0.21, h.y - 2.78)) - 0.27, 0.10); float cx = 0.13 * sin(h.y * 2.4 + 1.2 * sway) * ss(1.7, 0.4, h.y); he = smin(he, max(abs(h.x - cx) - mix(0.10, 0.30, ss(0.2, 2.1, h.y)), max(0.22 - h.y, h.y - 2.1)), 0.22);
  vec2 e = vec2(abs(h.x) - 0.40, h.y - 2.26); float ew = 0.70 * (1.0 - 0.36 * flap) * (1.0 + 0.75 * e.y); float ear = (length(vec2((e.x - 0.42 * ew) / ew, (e.y + 0.18 * e.x) / 0.70)) - 1.0) * 0.55;
  vec2 tk = vec2(abs(h.x), h.y); float tu = min(cap(tk, vec2(0.27, 1.80), vec2(0.36, 1.38), 0.060), cap(tk, vec2(0.36, 1.38), vec2(0.55, 1.12), 0.040)), orn = max(abs(h.x - cx * 0.8) - ornW(h.y), 1.18 - h.y), d;
  if (orn < 0.0) { d = orn; m = 1.0; } else if (he < 0.0) d = he; else if (tu < 0.0) { d = tu; m = 2.0; } else if (ear < 0.0) { d = ear; m = 5.0; } else d = min(bo, min(ear, he));
  if (men && q.y > 2.7 && min(min(orn, he), ear) > 0.0) for (int k = -1; k < 2; k++) {
    float x = float(k) * 0.62, be = k == 0 ? 2.96 : 2.66; vec2 p = (q - vec2(x, be)) / 0.86; if (abs(p.x) > 0.80) continue; p.x -= 0.05 * sin(uTime * 0.9 + sd * 12.0 + x) * sat(p.y);
    float leg = max(abs(p.x) - mix(0.23, 0.13, sat(p.y / 0.85)), max(-p.y, p.y - 0.86)), sh = p.y - 1.05, b = max(abs(p.x) - mix(0.115, 0.185, ss(-0.2, 0.18, sh)) * sqrt(sat((0.27 - sh) / 0.10)), max(0.84 - p.y, sh - 0.27)); b = min(b, length((p - vec2(0, 1.52)) / vec2(0.88, 1.15)) - 0.098); b = min(b, cap(p, vec2(0, 1.25), vec2(0, 1.45), 0.045));
    if (k == 0) b = min(b, min(min(cap(p, vec2(0.17, 1.26), vec2(0.25, 1.50), 0.040), cap(p, vec2(0.25, 1.50), vec2(0.03, 1.76), 0.032)), min(cap(p, vec2(-0.17, 1.26), vec2(-0.27, 1.05), 0.040), cap(p, vec2(-0.27, 1.05), vec2(-0.02, 1.17), 0.034))));
    else { float sg = float(k), up = 0.16 * uKick * uDrums * (1.0 - uSlow) + 0.04 * sin(uTime * 1.3 + sd * 30.0); vec2 el = vec2(sg * 0.30, 1.42 + up * 0.4), hnd = vec2(sg * 0.27, 1.70 + up); b = min(b, min(cap(p, vec2(sg * 0.16, 1.25), el, 0.040), cap(p, el, hnd, 0.032))); b = min(b, cap(p, vec2(-sg * 0.17, 1.24), vec2(-sg * 0.21, 0.92), 0.040)); float sw = mix(0.42 * sin(uBeatPhase * PI) * uDrums, 0.22 * sin(uTime * 1.1 + sd * 7.0), max(uSlow, 1.0 - uDrums)); vec2 z = rot(sw + sg * 0.12) * (p - hnd); b = min(b, cap(z, vec2(0), vec2(0, 0.22), 0.016)); z.y -= 0.40; z.x += 0.35 * sw * z.y; float za = atan(z.x, z.y), pf = length(z / vec2(0.86, 1.18)) - 0.175 * (0.80 + 0.24 * noise(vec2(za * 9.0 + 20.0, uTime * 1.5 + sd * 9.0)) + 0.08 * sin(za * 31.0)); if (pf < 0.0 && d > pf) { d = pf; m = 6.0; o = z; } }
    if (b < 0.0) { d = b; m = 3.0; o = p; } else if (leg < 0.0) { d = leg; m = 4.0; o = p; } else if (d > 0.0) d = min(d, min(b, leg));
  }
  return d;
}
vec3 bossed(vec2 o, float px, vec3 L, float beat, out float hot) {       // the gold on the forehead: rows of domes, five big ones, a beaded edge
  float w = ornW(o.y); vec2 g = o / 0.088; float j = floor(g.y); g.x += 0.5 * mod(j, 2.0); vec2 c = fract(g) - 0.5; float r = length(c) / 0.47; vec2 id = vec2(floor(g.x), j);
  for (int k = 0; k < 4; k++) { vec3 b = k == 0 ? vec3(0, 2.58, 0.135) : k == 1 ? vec3(0, 2.20, 0.115) : k == 2 ? vec3(0.0, 1.88, 0.085) : vec3(0.235, 2.36, 0.080); vec2 e = vec2(k == 3 ? abs(o.x) * 1.0 : o.x, o.y) - b.xy; if (k == 3) e.x *= sign(o.x); if (length(e) < b.z * 1.22) { r = length(e) / b.z; c = e / b.z * 0.47; id = vec2(float(k) * 7.0, k == 3 ? sign(o.x) : 0.0); } }
  float edge = w - abs(o.x); if (edge < 0.055) { float a = fract(o.y / 0.055) - 0.5; c = vec2((edge - 0.028) / 0.055, a); r = length(c) / 0.45; id = vec2(floor(o.y / 0.055), 91.0); }
  float far = ss(0.012, 0.045, px); vec3 n = r < 1.0 ? normalize(vec3(c * 2.1 * (1.0 - far), sqrt(max(1.0 - r * r, 0.0)) + 0.12)) : vec3(0, 0, 1); n = normalize(n + vec3(o.x * 1.1, (o.y - 2.2) * 0.35, 0.0));
  float tw = hash(id + 3.0), sp = pow(max(dot(n, normalize(L + vec3(0, 0, 1))), 0.0), 26.0) + 0.6 * pow(max(dot(n, normalize(vec3(-0.7, 0.55, 0.6) + vec3(0, 0, 0.8))), 0.0), 40.0), df = max(dot(n, L), 0.0);
  hot = sp * (0.5 + tw); float gap = ss(1.12, 0.92, r); vec3 base = mix(vec3(0.20, 0.008, 0.010), GOLD, max(gap, 0.6 * far));
  return base * (0.20 + 0.12 * uEnergy + df * df * (0.30 + 0.36 * beat)) + GOLD * hot * (0.50 + 1.4 * beat) + GOLD * 1.8 * pow(tw, 14.0) * pow(0.5 + 0.5 * sin(uTime * 1.7 + 60.0 * tw), 8.0) * gap * (0.3 + uEnergy);
}
// ---- the crowd: rows of heads and raised hands ----
float folk(vec2 q, float sd, float hands) {
  float c = floor(q.x / 0.50), d = 9.0; for (int k = -1; k < 2; k++) { float n = c + float(k); vec3 h = hash3(n * 1.7 + sd * 37.0); vec2 p = q - vec2((n + 0.5 + 0.44 * (h.x - 0.5)) * 0.50, 0.34 * (h.y - 0.7) + 0.05 * uKick * uDrums * (1.0 - uSlow) * h.z + 0.02 * sin(uTime * 1.2 + h.x * 30.0));
    if (abs(p.x) > 0.44) { d = min(d, abs(p.x) - 0.38); continue; }
    d = min(d, length((p - vec2(0, 1.545)) / vec2(0.88, 1.12)) - 0.108); d = min(d, cap(p, vec2(0, 1.30), vec2(0, 1.45), 0.062)); float sh = p.y - 1.33; d = min(d, max(abs(p.x) - 0.235 * sqrt(sat(-sh / 0.10)), sh));
    if (h.z < hands) { float sg = h.x < 0.5 ? -1.0 : 1.0, w = 0.08 * sin(uBeatPhase * PI + h.y * 6.0); vec2 e = vec2(sg * (0.27 + 0.06 * h.y), 1.52), a = vec2(sg * (0.16 + 0.14 * fract(h.y * 7.0)) + w, 1.80 + 0.22 * h.y); d = min(d, min(cap(p, vec2(sg * 0.18, 1.25), e, 0.043), cap(p, e, a, 0.027 + 0.016 * sat((a.y - p.y) * 3.0)))); vec2 g = p - a - vec2(0, 0.06); d = min(d, max(length(g / vec2(1.0, 1.55)) - 0.054, (0.5 - abs(fract(g.x / 0.027) - 0.5)) * -0.02 + 0.004 - 0.5 * max(0.03 - g.y, 0.0))); } }
  return d;
}
float palm(vec2 q, float sd) {                                             // coconut palms behind it all
  float t = q.y; float bend = 0.9 * (sd - 0.5) * t * t * 0.02, d = max(abs(q.x - bend * 5.0) - 0.16 - 0.015 * (9.0 - t), t - 9.0); vec2 p = q - vec2(0.9 * (sd - 0.5) * 81.0 * 0.02 * 5.0, 9.0); float r = length(p); if (r > 4.2) return d; float a = atan(p.x, p.y), k; a -= sign(a) * r * r * 0.055; k = a * 11.0 / 6.2832 + 0.3 * sin(uTime * 0.4 + sd * 9.0) * r * 0.12; float f = abs(fract(k) - 0.5) * 6.2832 / 11.0 * r, len = 3.1 + 0.9 * hash(floor(k) + sd * 7.0); return min(d, max(f - (0.40 * sqrt(sat(r)) * (1.0 - r / len) * (0.70 + 0.30 * sin(r * 34.0))), r - len));
}
// ---- the fourth picture: straight down on a field of silk ----
vec4 cellState(vec2 id, out float rowB, out float lit, out float tn, out float ang) {      // x colour, y pattern, z dip, w height order
  rowB = mod(id.y, 2.0); vec2 c = vec2(id.x + 0.5 * rowB, id.y * 0.866); float cnt = rowB < 0.5 ? st(0) : st(2), old = rowB < 0.5 ? st(16) : st(17), age = rowB < 0.5 ? st(1) : st(3), du = max(rowB < 0.5 ? st(18) : st(19), 0.2), k = mod(floor(cnt), 4.0); vec2 mid = vec2(st(4) * 0.35, 0.0);
  float x = k < 0.5 ? c.x - mid.x + 3.2 : k < 1.5 ? length(c - mid) * 1.6 : k < 2.5 ? 3.2 - c.x + mid.x : 3.2 + 1.5 * c.y; x = sat(x / 6.4); float u = (age - x * du * (du > 1.0 ? 2.2 : 0.95) * step(1.0, uDropAge)) / du, dip = u > 0.0 && u < 1.0 ? sin(PI * pow(u, 0.7)) : 0.0; if (u < 0.36) cnt = old; float h = hash(id + 11.0);
  lit = (rowB < 0.5 ? st(5) : st(6)) * (1.0 + 0.8 * dip) + 0.25 * ss(0.0, 0.3, u) * exp(-2.0 * max(u, 0.0)) * (1.0 - uSlow); lit *= mix(1.0, 0.25 + 0.9 * step(0.5, hash(id + floor(uBeatPhase / 32.0))), uSlow); lit += 0.18 * uSlow; tn = max(1.0, clamp(st(8) + (st(8) > 1.4 && st(8) < 3.2 ? 0.9 * step(0.5, fract(h * 7.0)) - 0.45 : 0.0), 1.0, 4.0) - dip); ang = st(10) * (fract(h * 13.0) < 0.5 ? 1.0 : -1.0) + 6.28 * h;
  return vec4(mod(cnt, 4.0), mod(floor(cnt + rowB * 2.0), 5.0), dip, h);
}
vec4 field(vec2 p) {
  float z = 1.62 + 0.10 * uSlow - 0.05 * uKick * uDrums * (1.0 - uSlow) - 0.25 * exp(-1.5 * uDropAge) + 0.25 * exp(-0.9 * uViewAge); vec2 q = rot(0.16 * sin(st(4) * 0.5 + uViewSeed)) * p * z + vec2(st(4) * 0.35, 0.0); float px = z * 2.0 / uRes.y, jy = floor(q.y / 0.866 + 0.5), best = -1.0, shadow = 1.0; vec2 bid = vec2(0), bq = vec2(0); float bR = 1.0; vec4 bs = vec4(0); float bl = 0.0, bt = 1.0, ba = 0.0, hold = st(11);
  vec2 S = vec2(0.07, -0.10); float hs[9]; vec2 ds[9]; float rs[9]; int n = 0;
  for (int j = -1; j < 2; j++) { float y = jy + float(j), jx = floor(q.x - 0.5 * mod(y, 2.0) + 0.5); for (int i = -1; i < 2; i++) { vec2 id = vec2(jx + float(i), y); float rb, li, tn, an; vec4 s = cellState(id, rb, li, tn, an); float t = uTime * 0.5 + 40.0 * s.w; vec2 c = vec2(id.x + 0.5 * rb, y * 0.866) + 0.045 * vec2(sin(t), cos(t * 0.8)), e = q - c; float R = (0.515 + 0.04 * hold) * st(9) * (1.0 - 0.50 * s.z) * (0.96 + 0.08 * s.w) * (1.0 + 0.03 * uKick * uDrums * (1.0 - uSlow));
    hs[n] = s.w; ds[n] = e; rs[n] = R; n++; float a = atan(e.y, e.x) + an, sc = abs(fract(a * PAN / (2.0 * PI)) - 0.5), RR = R * (1.085 - 0.05 * sc * sc * 4.0); if (length(e) < RR && s.w > best) { best = s.w; bid = id; bq = e; bR = R; bs = s; bl = li; bt = tn; ba = an; } } }
  for (int k = 0; k < 9; k++) if (hs[k] > best + 0.001) shadow *= 1.0 - 0.88 * ss(rs[k] + 0.13, rs[k] - 0.06, length(ds[k] - S));
  vec3 light = normalize(vec3(-0.55, 0.75, 0.62)); vec2 fc = vec2(0.0); fc = fdir.xy * 1.6;
  if (best < 0.0) {                                                       // between the silk, far below: heads and small lamps
    vec2 g = q * 11.0 + 0.4 * noise(q * 3.0), c = floor(g); vec2 h = hash2(c); float d = length(g - c - 0.5 - 0.35 * (h - 0.5)); float hd = ss(0.36, 0.20, d); vec3 col = LAMP * (0.012 + 0.03 * uEnergy + 0.06 * uFlash) * (0.25 + hd * (0.4 + 0.6 * h.x)) * shadow; col += LAMP * 1.5 * ss(0.22, 0.05, d) * step(0.93, h.y) * (0.6 + 0.4 * sin(uTime * 3.0 + 50.0 * h.x)) * shadow; return vec4(col + fire * 0.05 * hd, 0.001); }
  float r = length(bq) / bR, an = atan(bq.y, bq.x), sh = 1.0, r1 = r, ti = 0.0; vec2 dir = bq / max(length(bq), 1e-4);
  for (int k = 1; k < 4; k++) { float s = sat(bt - float(k)), rk = (1.0 - 0.235 * float(k)) * s; if (s < 0.05) break; if (r < rk) { ti = float(k); r1 = r / rk; sh = 1.0; } else { sh *= 1.0 - 0.60 * ss(rk + 0.13, rk - 0.02, length(bq / bR - S * 0.9)); } }
  float a = an + ba * (mod(ti, 2.0) < 0.5 ? 1.0 : -0.7), x = a * PAN / (2.0 * PI), f = fract(x) - 0.5; vec4 w = cloth(a, min(r1, 1.0), bs.x + (mod(ti, 2.0) > 0.5 ? 2.0 : 0.0), mod(bs.y + ti, 5.0), px / bR); vec2 tg = vec2(-dir.y, dir.x);
  vec3 nn = normalize(vec3(dir * (0.18 + 0.72 * r1 * r1) + tg * f * 0.75 * ss(0.05, 0.4, r1), 0.85)); float rib = ss(0.05 + px * 4.0, 0.016, (0.5 - abs(f)) * r1) * ss(0.07, 0.2, r1);
  vec3 h = normalize(light + vec3(0, 0, 1)); float th = dot(normalize(vec3(dir, -0.18 - 0.7 * r1 * r1)), h), band = pow(max(1.0 - th * th, 0.0), 7.0) * (0.35 + 0.65 * abs(dot(dir, light.xy))), df = max(dot(nn, light), 0.0), beat = bl + 0.35 * uFlash * (1.0 - uSlow);
  float inner = (0.07 + 0.52 * beat + 0.75 * hold + 0.2 * exp(-0.5 * uDropAge) * (1.0 - uGentle)) * mix(1.0, 0.45, uQuiet); vec3 deep = pow(w.rgb, vec3(1.15));
  vec3 col = deep * inner * mix(1.55, 0.45, r1) * (1.0 - 0.6 * rib) * 1.5 + w.rgb * df * (0.12 + 0.36 * beat + 0.10 * uSlow) * vec3(1.0, 0.86, 0.68) + mix(w.rgb, vec3(1.0, 0.86, 0.66), 0.35) * band * (0.03 + 0.45 * beat) * (0.6 + 0.4 * sin(a * 60.0 + r1 * 8.0)) * (1.0 - w.a);
  col += w.rgb * fire * (0.03 + 0.32 * max(dot(nn, normalize(vec3(fc - p, 0.5))), 0.0));
  float sp = pow(max(dot(nn, h), 0.0), 20.0); vec3 au = GOLD * (0.05 + 0.08 * uEnergy + df * (0.10 + 0.55 * beat) + 0.35 * hold + (1.3 * sp + 1.2 * pow(noise(vec2(a * 40.0, r1 * 30.0 + uTime * 0.5)), 3.0)) * (0.12 + beat) + 0.18 * fire.r) * 0.75 * mix(1.0, 0.3, uQuiet);
  if (r > 1.0) { float st_ = 0.5 + 0.5 * cos(x * 6.2832 * 9.0); au *= 0.35 + 0.9 * st_; w.a = 1.0; } col = mix(col, au, w.a * 0.92); col *= shadow * sh * (0.55 + 0.45 * ss(1.05, 0.80, r));
  float mx = max(col.r, max(col.g, col.b)); col *= mx > 0.32 ? (0.32 + 0.46 * (1.0 - exp(-(mx - 0.32) / 0.46))) / mx : 1.0; col *= mix(0.16, 1.0, ss(-0.30, 0.62, dot(dir, light.xy) * r1 + 0.45 * (1.0 - r1))) * mix(0.55, 1.0, ss(0.0, 0.7, best)) * 1.15; return vec4(max(mix(vec3(lum(col)), col, 1.38), 0.0), 0.02);
}
void main() {
  for (int i = 0; i < 21; i++) G[i] = texelFetch(uSim, ivec2(i, 0), 0).r;
  float asp = uRes.x / uRes.y; vec2 p = (vUv * 2.0 - 1.0) * vec2(asp, 1.0); vec3 glow = fireGlow(p);
  if (uView > 2.5) { vec4 c = field(p); oCol = vec4(c.rgb, 0.02); return; }
  vec3 ro; mat3 M; float fo; camera(ro, M, fo); vec3 rd = normalize(M * vec3(p, fo)); float calm = mix(1.0, 0.62, uQuiet), beatAll = min(0.5 * (st(5) + st(6)), 0.75);
  Hit H = Hit(1e4, 0, -1, 0, 0.0, 0.0, 1.0, 1.0, vec3(0)); float te = 1e4, em = 0.0, eu = 0.0, sdE = 0.0, turnE = 0.0; vec2 eq = vec2(0), eo = vec2(0); int er = 0, ei = -1; float tp = 1e4, pd = 0.0; int pr = 0, pi_ = 0; vec3 halo = vec3(0), flame = vec3(0); float tf = 1e4;
  for (int row = 0; row < 2; row++) for (int i = 0; i < N; i++) {
    vec4 pl = texelFetch(uSim, ivec2(i, 7 + row), 0), a; vec3 P = pl.xyz, C; a = texelFetch(uSim, ivec2(i, 1 + row), 0); C = a.xyz; float R = a.w; vec2 nb = normalize((ro - P).xz); float dn = dot(rd.xz, nb), sd = pl.w;
    if (dn < -0.05) { float t = dot((P - ro).xz, nb) / dn; vec3 q = ro + rd * t; vec2 u = vec2(dot((q - P).xz, vec2(-nb.y, nb.x)), q.y);
      if (t > 0.3 && t < te && abs(u.x) < 2.2 && u.y > -0.2 && u.y < 6.4) { float m, turn = uView < 0.5 ? (row == 0 ? 0.62 : -0.62) * 1.0 : uView < 1.5 ? 0.5 * (sd - 0.5) : row == 0 ? 0.55 : -0.7; vec2 o; float d = eleph(u / 1.28, turn, sd, true, m, o); if (d < 0.0) { te = t; em = m; eq = u / 1.28; eo = o; er = row; ei = i; sdE = sd; turnE = turn; } }
      // the pole
      vec2 pu = vec2(dot((C - P).xz, vec2(-nb.y, nb.x)), C.y + 0.4); float px = t / fo * 2.0 / uRes.y, dd = cap(u, vec2(0.0, 4.4), pu, 0.026); if (t > 0.3 && dd < px * 0.7 && t < tp) { tp = t - 0.05; pd = u.y; pr = row; pi_ = i; } }
    vec4 b = texelFetch(uSim, ivec2(i, 3 + row), 0); vec3 oc = C + vec3(0, 0.35 * b.w * R, 0) - ro; float al = dot(oc, rd), rr = R * (0.95 + 0.36 * b.w); if (al < -rr || dot(oc, oc) - al * al > rr * rr) { } else {
      float hr = texelFetch(uSim, ivec2(i, 5 + row), 0).w; mat3 F = frame(b.xy); vec3 o = (ro - C) * F, d = rd * F; float fl = 0.05 + 0.055 * min(st(20), 9.0);
      for (int k = 0; k < 4; k++) { float s = sat(b.w - float(k)); if (s < 0.05) break; float Rk = R * (1.0 - 0.20 * float(k)) * s; tier(o - vec3(0, 0.60 * R * float(k) * (0.4 + 0.6 * s), 0), d, Rk, Rk * hr, 0.52 * R / 1.5, fl, row, i, k, H); }
      float s = floor(b.w - 0.01), ya = 0.60 * R * s + R * (1.0 - 0.2 * s) * hr; vec3 k = o - vec3(0, ya + 0.12, 0); float bb = dot(k, d), dd = length(k + d * min(-bb, 1e3)); if (dd < 0.085 && -bb < tp && -bb < H.t) { tp = -bb; pd = 99.0; pr = row; pi_ = i; } }                                   // the gold ball on top
    if (i % 2 == 0) { vec3 L = 0.5 * (P + texelFetch(uSim, ivec2(i + 1, 7 + row), 0).xyz) + vec3(nb.x, 0, nb.y) * 0.7 + vec3(0, 2.75, 0), v = L - ro; float t = dot(v, rd); if (t > 0.5) { vec3 e = v - rd * t; float fl = 0.80 + 0.10 * (1.0 + sin(uTime * 7.0 + float(i) * 9.0 + float(row) * 5.0 + 2.0 * sin(uTime * 3.7 + float(i)))), g = dot(e, e); vec2 u = vec2(dot(e, M[0]), dot(e, M[1])) * -1.0; u.x += 0.04 * sin(u.y * 9.0 - uTime * 9.0 + float(i)) * sat(u.y * 3.0); float w = 0.085 * sqrt(sat((u.y + 0.10) * 9.0)) * ss(0.42 * fl, 0.0, u.y); float fd = abs(u.x) - w; if (fd < 0.0 && u.y > -0.1 && t < tf) { tf = t; flame = mix(vec3(1.0, 0.30, 0.05), vec3(1.0, 0.72, 0.36), sat(-fd / 0.05)) * 3.4 * fl; } halo += LAMP * fl * (0.0085 / (g + 0.03) + 0.016 / (g + 0.9)); } }
  }
  // sky: smoke that takes the light of the lamps and of the fire
  float up = rd.y, sm = fbm(vec2(p.x * 1.3 + uTime * 0.025 + uViewSeed, p.y * 1.9 - uTime * 0.018)), sm2 = noise(vec2(p.x * 3.1 - uTime * 0.05, p.y * 3.7 - uTime * 0.07)); vec3 sky = dusk(up, sm) * calm * (1.0 + 0.25 * beatAll);
  sky += LAMP * exp(-max(up, 0.0) * 6.5) * (0.022 + 0.025 * uEnergy + 0.06 * st(7) + 0.03 * beatAll) * (0.10 + 2.6 * sm * sm) * calm; sky += mix(dye(st(0)), dye(st(2)), sat(0.5 + p.x)) * exp(-max(up, 0.0) * 3.0) * 0.035 * beatAll * sm; sky += glow * (0.05 + 2.1 * sm * sm * sm2 * 1.4 + 0.10 * sm2);
  { vec2 g = vec2(atan(rd.x, rd.z), up) * 70.0, c = floor(g); vec2 h = hash2(c); sky += vec3(0.7, 0.8, 1.0) * 0.35 * ss(0.10, 0.02, length(g - c - 0.2 - 0.6 * h)) * step(0.982, h.x) * sat(up * 3.0 - 0.9) * (1.0 - sat(fire.r)); }
  vec3 hz = (dusk(0.03, 0.45) * 0.85 + LAMP * (0.05 + 0.05 * beatAll) + fire * 0.03) * calm; vec3 col = sky; float t = 1e4, inv = 0.0005;
  if (up > -0.05 && up < 0.62) for (int i = 0; i < 7; i++) { float fi = float(i), D = 42.0 + 6.0 * hash(fi + 4.0); vec3 q = ro + rd * D / max(rd.z, 0.05); float s = 1.15 + 0.35 * hash(fi + 1.0), x = (fi - 3.0) * 9.0 + 5.0 * (hash(fi + 7.0) - 0.5); if (abs(q.x - x) < 6.5) { float d = palm(vec2(q.x - x, q.y) / s, hash(fi + 2.0)); if (d < 0.02) { col = sky * 0.30 + vec3(0.003, 0.002, 0.005); break; } } }
  if (rd.y < 0.0) { t = min((1.05 - ro.y) / rd.y, 400.0); inv = 1.0 / t; col = mix(LAMP * (0.009 + 0.008 * beatAll) * calm, mix(hz, sky, ss(12.0, 45.0, t)), 1.0 - exp(-t * t / 900.0)); col = mix(sky, col, ss(0.0, -0.09, rd.y)); }
  vec3 fh = normalize(vec3(M[2].x, 0, M[2].z)), rh = vec3(fh.z, 0, -fh.x); float ff = dot(rd, fh);
  if (te < 1e3 && te < t + 2.0) { t = te; inv = 1.0 / t; float beat = min((er == 0 ? st(5) : st(6)) + 0.3 * uFlash * (1.0 - uSlow), 0.72), px = te / fo * 2.0 / uRes.y / 1.28, m, d0, dx, dy; vec2 o; d0 = eleph(eq, turnE, sdE, false, m, o); dx = eleph(eq + vec2(0.03, 0), turnE, sdE, false, m, o) - d0; dy = eleph(eq + vec2(0, 0.03), turnE, sdE, false, m, o) - d0; vec2 n = vec2(dx, dy) / 0.03; vec4 pc = texelFetch(uSim, ivec2(ei, 5 + er), 0); vec3 silk = dye(pc.x), L = normalize(vec3(0.5 * sin(uTime * 0.3 + sdE * 6.0) + (er == 0 ? 0.4 : -0.4), -0.15, 0.8)); float edge = ss(-0.12, 0.0, d0), hot, ao = ss(0.0, 1.6, eq.y);
    n = clamp(n, -1.0, 1.0); float wr = 0.7 + 0.5 * noise(eq * vec2(9.0, 26.0) + sdE * 40.0), low = ss(0.4, 2.0, eq.y); col = (vec3(0.0130, 0.0090, 0.0105) + LAMP * 0.020 * max(-n.y + 0.3, 0.0)) * wr * (em > 4.5 ? 1.5 : 1.0) + (LAMP * (0.24 + 0.20 * beat) * (0.30 + 0.70 * max(dot(n, vec2(er == 0 ? 0.8 : -0.8, -0.5)), 0.0)) * (0.35 + 0.65 * low) + silk * (0.28 + 0.60 * beat + 0.5 * st(11)) * max(n.y, 0.0) + fire * 0.07 * max(n.y + 0.2, 0.0)) * edge * edge * edge * wr;
    if (em > 0.5 && em < 1.5) { col = bossed(eo, px, L, beat, hot) + GOLD * fire * 0.07; col += GOLD * 0.35 * st(11) * hot; }
    else if (em > 1.5 && em < 2.5) col = vec3(0.95, 0.72, 0.46) * (0.26 + 0.22 * beat + 0.1 * st(11) + 0.06 * fire.r) * (0.35 + 0.65 * ss(1.2, 1.9, eq.y));
    else if (em > 2.5 && em < 3.5) { float e = ss(0.9, 1.7, eo.y); col = vec3(0.0095, 0.0055, 0.0050) + (LAMP * (0.030 + 0.030 * beat) + silk * (0.020 + 0.035 * beat) + fire * 0.012) * e; }
    else if (em > 3.5 && em < 4.5) col = vec3(1.0, 0.74, 0.48) * (0.080 + 0.09 * beat + 0.05 * st(11) + 0.03 * fire.r) * (0.70 + 0.45 * sin(eo.x * 34.0 + 5.0 * eo.y)) * (0.5 + 0.5 * eo.y);
    else if (em > 5.5) { float zr = length(eo) / 0.19, za = atan(eo.x, eo.y); col = vec3(1.0, 0.90, 0.76) * (0.58 + 0.30 * beat + 0.10 * st(11) + 0.10 * fire.r) * (0.62 + 0.38 * noise(vec2(za * 14.0 + 50.0, zr * 1.5))) * (1.05 - 0.35 * zr) * (0.85 + 0.9 * eo.y); }
    col *= mix(calm, 1.0, 0.3); }
  if (tp < t && tp < H.t + 0.0) { t = tp; inv = 1.0 / t; float beat = pr == 0 ? st(5) : st(6); col = GOLD * (0.14 + (pd > 50.0 ? 1.0 : 0.16 + 0.34 * ss(4.6, 7.4, pd)) * (beat + 0.12) + 0.3 * st(11) + 0.12 * fire.r) * calm; }
  if (H.i >= 0 && H.t < t) { t = H.t; inv = 1.0 / t; col = shadeSilk(H, rd, M, fo); }
  if (tf < t) { col = flame; t = tf; inv = 1.0 / t; }
  float haze = 1.0 - exp(-0.010 * min(t, 60.0)); if (t < 1e3) if (t < 1e3 && rd.y > -9.0 && (H.i >= 0 && t == H.t || t == te || t == tp)) col = mix(col, hz, haze);
  col += halo * (0.75 + 0.25 * uEnergy + 1.1 * uSlow) * (0.2 + 2.6 * sm * sm + 0.3 * sm2) * mix(1.0, 0.75, uQuiet);
  { float base = uView > 0.5 && uView < 1.5 ? 2.1 : 2.6, K = log(uView > 0.5 && uView < 1.5 ? 1.17 : 1.07), n0 = 0.0; if (ro.y > 2.3 && rd.y < 0.0) n0 = max(0.0, ceil(log((2.2 - ro.y) * ff / rd.y / base) / K)); if (ro.y < 2.3 || rd.y < 0.0) for (int l = 0; l < 10; l++) {      // the sea of people, row behind row
    float n = n0 + float(l), D = base * exp(K * n), tl = D / max(ff, 0.05), y = ro.y + rd.y * tl; if (n > 200.0 || D > 70.0 || tl > t || y < 1.05) break; if (y > 2.2) continue; vec2 u = vec2(dot(rd, rh) * tl + ro.x + n * 3.37 + 40.0, y); float hd = 0.24 + 0.34 * uEnergy + 0.25 * exp(-uDropAge), d = folk(u, n + 3.0, hd);
    if (d < 0.0) { float near = ss(4.0, 14.0, D), e = ss(-0.06 - 0.03 * near, 0.0, d), ny = sat((folk(u + vec2(0, 0.02), n + 3.0, hd) - d) / 0.02); vec3 tint = mix(dye(st(0)) * st(5), dye(st(2)) * st(6), ss(-3.0, 3.0, dot(rd, rh) * tl)); col = vec3(0.0060, 0.0036, 0.0045) + LAMP * vec3(0.9, 0.8, 0.9) * 0.050 * calm * (0.25 + 0.75 * ny) * ss(1.1, 1.75, y) + (LAMP * (0.60 + 0.24 * beatAll + 0.3 * st(11)) + tint * 0.45 + fire * 0.09) * calm * e * e * (0.12 + 0.88 * ny * ny) * (0.50 + 0.50 * near) * ss(1.0, 1.6, y); col = mix(col, mix(hz, sky, ss(12.0, 45.0, tl)), 1.0 - exp(-tl * tl / 900.0)); inv = 1.0 / tl; t = tl; break; } } }
  oCol = vec4(max(col, 0.0), inv);
}
