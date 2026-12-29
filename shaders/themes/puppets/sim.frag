// The puppets, cut and posed once a frame. A sheet of 3 x 2 cells (dancer, dancer, drummer / rider, peacock, tree); in the close-up view the whole sheet is one enlarged puppet
// and the six cells shrink into a strip on top. rgb = light the leather lets through (1 = nothing there, above 1 = a punched hole), a = distance to the outline in puppet units.
// Bottom row, texel 0: puppets on the cloth, torn open, tail open, flame closeness. 1: last uDropAge, spin, slow, clock. 2: lamps that let go slowly (all, stage, top, sides). 3: lift, tree, drums, held note.
in vec2 vUv; out vec4 oCol;
const vec3 INK = vec3(0.012, 0.007, 0.005), HOLE = vec3(3.0), RED = vec3(0.80, 0.030, 0.015), ORG = vec3(1.0, 0.27, 0.025), YEL = vec3(1.1, 0.66, 0.10), GRN = vec3(0.05, 0.50, 0.13), IND = vec3(0.06, 0.17, 1.0), MAR = vec3(0.26, 0.010, 0.018), CRM = vec3(1.25, 1.0, 0.66), SKW = vec3(1.0, 0.50, 0.15), SKM = vec3(0.86, 0.31, 0.085), HAIR = vec3(0.030, 0.012, 0.009);
vec3 C; float D, px, beatT, prevK, curK, dr, clk, slow; vec4 S0, S1, S2, S3;
float cov(float d) { return sat(0.5 - d / px); }
void put(float d, vec3 c) { C = mix(C, c, cov(d)); }
vec3 hide(vec3 c, vec2 q) { float n = noise(q * 7.0 + 3.0), m = noise(q * vec2(31.0, 23.0)), g = noise(q * 140.0), v = smoothstep(0.10, 0.0, abs(noise(q * 11.0 + 40.0) - 0.5)); return pow(c, vec3(1.30 - 0.55 * n)) * (0.66 + 0.42 * n + 0.22 * m) * (0.86 + 0.28 * g) * (1.0 - 0.16 * v); }
bool body(float d, vec3 c, vec2 q) { D = min(D, d); if (d > px) return false; put(d, hide(c, q)); return true; }
void rim(float d) { put(abs(d + 0.006) - 0.007, INK); }
vec2 dir(float a) { return vec2(sin(a), -cos(a)); }
float ell(vec2 p, vec2 r) { float k = length(p / r); return k < 1e-4 ? -min(r.x, r.y) : k * (k - 1.0) / length(p / (r * r)); }
float ves(vec2 p, float a, float b) { float R = (a * a + b * b) / (2.0 * b), k = R - b; return max(length(p - vec2(0.0, k)) - R, length(p + vec2(0.0, k)) - R); }
float cap(vec2 p, vec2 a, vec2 b, float ra, float rb) { vec2 e = b - a, q = p - a; float h = sat(dot(q, e) / dot(e, e)); return length(q - e * h) - mix(ra, rb, h); }
float row(float s, float step1, float v, float r) { return length(vec2((fract(s / step1) - 0.5) * step1, v)) - r; }                    // a row of dots along s
// a flat jointed piece, pinned at a
void limb(vec2 p, vec2 a, vec2 b, float ra, float rb, vec3 c, vec3 t, float kind) {
  vec2 e = b - a, q = p - a; float L = length(e); e /= L; float s = dot(q, e), v = dot(q, vec2(-e.y, e.x)), h = sat(s / L), d = length(vec2(s - h * L, v)) - mix(ra, rb, h);
  if (!body(d, c, vec2(s, v) + ra * 9.0)) return;
  if (kind > 1.5) { float k = fract(s / 0.075); put(abs(k - 0.5) * 0.075 - 0.013, t); put(row(s + 0.0375, 0.075, abs(v) - 0.022, 0.0075), HOLE); }          // striped sleeve or trouser
  else if (kind > 0.5) { for (int i = 0; i < 3; i++) { float x = s - L * 0.80 + float(i) * 0.036; put(abs(x) - 0.012, i == 1 ? RED : YEL); put(abs(abs(x) - 0.015) - 0.003, INK); } put(row(v, 0.028, s - L * 0.80 + 0.036, 0.0065), HOLE); }  // bare skin with bangles
  if (kind > 1.5) { put(abs(d + 0.021) - 0.007, t); put(row(s, 0.036, d + 0.021, 0.0055), HOLE); }
  rim(d); float r = length(q); put(r - 0.021, INK); put(r - 0.0125, YEL); put(r - 0.006, INK);
}
void hand(vec2 p, vec2 a, float an, float side, vec3 skin, float open) {
  vec2 q = p - a; if (length(q) > 0.30) { D = min(D, length(q) - 0.17); return; } vec2 e = dir(an), l = vec2(dot(q, vec2(-e.y, e.x)) * side, dot(q, e));
  for (int i = 0; i < 5; i++) { float f = float(i), g = i == 4 ? -1.15 : (f - 1.2) * mix(0.12, 0.36, open), L = i == 4 ? 0.072 : 0.105 - 0.010 * abs(f - 1.2); vec2 o = vec2((f - 1.5) * 0.021, 0.060); if (i == 4) o = vec2(-0.034, 0.030); vec2 g1 = o + vec2(sin(g), cos(g)) * L * 0.55, g2 = g1 + vec2(sin(g * 1.5 + 0.2 * open), cos(g * 1.5 + 0.2 * open)) * L * 0.55;
    float d = min(cap(l, o, g1, 0.0155, 0.0135), cap(l, g1, g2, 0.0135, 0.0085)); if (body(d, skin, l)) { put(max(d, 0.028 - length(l - o) + 0.045), RED); put(abs(d + 0.002) - 0.0042, INK); } }
  float d = ell(l - vec2(0.0, 0.035), vec2(0.046, 0.052)); if (body(d, skin, l)) { put(abs(d + 0.002) - 0.0045, INK); put(length(l - vec2(0.0, 0.040)) - 0.018, RED); float an2 = atan(l.x, l.y - 0.040); put(length(vec2((fract(an2 * 8.0 / 6.2832) - 0.5) * 0.022, length(l - vec2(0.0, 0.040)) - 0.028)) - 0.0042, HOLE); }
}
// profile, looking to +x, about 1 high, middle of the head at 0
const int NF = 24; const vec2 FP[NF] = vec2[NF](vec2(0.02, 0.50), vec2(0.17, 0.46), vec2(0.27, 0.38), vec2(0.315, 0.28), vec2(0.325, 0.20), vec2(0.310, 0.13), vec2(0.355, 0.05), vec2(0.430, -0.025), vec2(0.440, -0.055), vec2(0.405, -0.085), vec2(0.355, -0.095), vec2(0.385, -0.135), vec2(0.385, -0.160), vec2(0.350, -0.178), vec2(0.375, -0.205), vec2(0.365, -0.235), vec2(0.325, -0.262), vec2(0.335, -0.315), vec2(0.310, -0.375), vec2(0.250, -0.410), vec2(0.130, -0.380), vec2(-0.02, -0.300), vec2(-0.20, -0.10), vec2(-0.26, 0.20));
float face(vec2 p) { float d = dot(p - FP[0], p - FP[0]), s = 1.0; for (int i = 0, j = NF - 1; i < NF; j = i, i++) { vec2 e = FP[j] - FP[i], w = p - FP[i], b = w - e * sat(dot(w, e) / dot(e, e)); d = min(d, dot(b, b)); bvec3 c = bvec3(p.y >= FP[i].y, p.y < FP[j].y, e.x * w.y > e.y * w.x); if (all(c) || all(not(c))) s = -s; } return s * sqrt(d) - 0.022; }
void head(vec2 p, vec2 at, float sc, float tilt, bool man, vec3 c1, vec3 c2) {
  vec2 q = (p - at) / sc; if (length(q - vec2(0.0, 0.5)) > 1.25) { D = min(D, (length(q - vec2(0.0, 0.5)) - 0.7) * sc); return; }
  float D0 = D, px0 = px; D = 9.0; px /= sc; q = rot(tilt) * q; vec3 skin = man ? SKM : SKW; float d;
  d = cap(q, vec2(-0.04, -0.05), vec2(-0.02, 0.22), 0.145, 0.125); if (body(d, skin, q)) { rim(d); for (int i = 0; i < 2; i++) { float y = q.y - 0.02 - 0.075 * float(i) + 0.25 * q.x * q.x; put(abs(y) - 0.024, i == 0 ? c1 : YEL); put(row(q.x, 0.042, y, 0.011), HOLE); put(abs(abs(y) - 0.027) - 0.004, INK); } }
  q.y -= 0.52;
  if (!man) {   // bun with a string of flowers, and the plait
    vec2 b = q - vec2(-0.43, 0.10); float r = length(b), a = atan(b.y, b.x), k = fract(a * 13.0 / 6.2832) - 0.5; d = r - 0.245 - 0.028 * sqrt(max(1.0 - 4.0 * k * k, 0.0));
    if (body(d, CRM, b)) { put(max(r - 0.262, 0.165 - r), mix(CRM, ORG, 0.35 * step(0.5, fract(a * 6.5 / 6.2832)))); put(abs(k) * r * 0.483 - 0.006, INK); put(length(vec2(k * 0.10, r - 0.222)) - 0.017, HOLE); rim(d); put(r - 0.172, HAIR); put(r - 0.115, c1); put(length(vec2((fract(a * 9.0 / 6.2832) - 0.5) * 0.095, r - 0.140)) - 0.014, HOLE); put(r - 0.055, YEL); put(r - 0.022, INK); }
  } else { d = cap(q, vec2(-0.24, 0.20), vec2(-0.33, -0.22), 0.13, 0.075); if (body(d, HAIR, q)) put(row(q.y, 0.07, d + 0.045, 0.012), HOLE);
    float t = 0.05 * sin(clk * 2.0 + q.y * 6.0); d = cap(q, vec2(-0.40, 0.36), vec2(-0.60 + t, -0.34), 0.075, 0.13); if (body(d, c1, q)) { put(abs(fract(q.y * 7.0 + q.x * 3.0) - 0.5) / 7.0 - 0.016, c2); put(max(abs(q.y + 0.30) - 0.035, d), YEL); put(row(q.x, 0.05, q.y + 0.30, 0.013), HOLE); rim(d); } }
  float f = face(q);
  if (body(f, skin, q)) {
    put(ell(q - vec2(0.16, -0.12), vec2(0.13, 0.10)), hide(mix(skin, RED, 0.35), q)); put(length(q - vec2(0.17, -0.13)) - 0.036, RED); { vec2 b = q - vec2(0.17, -0.13); put(length(vec2((fract(atan(b.y, b.x) * 8.0 / 6.2832) - 0.5) * 0.045, length(b) - 0.060)) - 0.0085, HOLE); }
    vec2 e = rot(-0.06) * (q - vec2(0.170, 0.085)); float v = ves(e, 0.180, 0.086);       // the great almond eye
    put(ves(e - vec2(-0.015, 0.012), 0.235, 0.125), hide(mix(skin, ORG, 0.6) * 0.75, q)); put(v - 0.022, INK); put(cap(e, vec2(-0.14, 0.0), vec2(-0.29, 0.035), 0.018, 0.006), INK); put(v, CRM * 1.25); float r = length(e - vec2(0.022, 0.0)); put(max(r - 0.071, v), INK); put(max(abs(r - 0.050) - 0.006, v), ORG); put(length(e - vec2(0.040, 0.026)) - 0.013, HOLE);
    float bw = length(q - vec2(0.15, -0.14)), ba = (q.x - 0.13) / 0.24; put(max(abs(bw - 0.365 - 0.012 * ba) - 0.024 * (1.0 - ba * ba * 0.8), abs(ba) - 1.0) , INK);
    put(max(ell(q - vec2(0.385, -0.145), vec2(0.075, 0.030)), f + 0.004), RED * 0.8); put(max(ell(q - vec2(0.370, -0.215), vec2(0.070, 0.030)), f + 0.004), RED * 0.8); put(cap(q, vec2(0.30, -0.178), vec2(0.40, -0.176), 0.007, 0.005), INK);
    put(cap(q, vec2(0.365, -0.055), vec2(0.395, -0.075), 0.012, 0.007), INK); put(abs(length(q - vec2(0.375, -0.02)) - 0.045) - 0.0045, INK * step(q.x, 0.365)); if (q.x > 0.366) {} rim(f); }
  if (man) {   // moustache, side hair, turban with a crest
    d = min(cap(q, vec2(0.395, -0.112), vec2(0.23, -0.125), 0.022, 0.036), cap(q, vec2(0.23, -0.125), vec2(0.12, -0.045), 0.036, 0.010)); D = min(D, d); put(d, INK);
    put(cap(q, vec2(-0.02, 0.18), vec2(-0.03, -0.06), 0.06, 0.02), HAIR);
    { vec2 b = q - vec2(-0.02, 0.56); float r = length(b), a = atan(b.x + 0.12 * b.y, b.y), k = fract(a * 6.0 + 0.5) - 0.5; d = max((abs(a) - 0.75) * r, r - 0.47 + 0.09 * abs(k)); d = max(d, 0.05 - r); if (body(d, mod(floor(a * 6.0 + 0.5), 2.0) < 0.5 ? c2 : c1, b)) { put(abs(abs(k) - 0.5) * r / 6.0 - 0.005, INK); put(abs(r - 0.36) - 0.018, YEL); put(length(vec2(k * r / 6.0, r - 0.36)) - 0.014, HOLE); put(length(vec2(k * r / 6.0, r - 0.27)) - 0.009, HOLE); rim(d); } }
    vec2 b = rot(-0.22) * (q - vec2(-0.055, 0.395)); d = ell(b, vec2(0.455, 0.235));
    if (body(d, c1, b)) { float s = b.y + 0.55 * b.x * b.x - 0.28 * b.x, k = fract(s / 0.105); float id = mod(floor(s / 0.105), 3.0); put(abs(k - 0.5) * 0.105 - 0.034, hide(id < 0.5 ? c1 : id < 1.5 ? c2 : YEL, b)); put((0.5 - abs(k - 0.5)) * 0.105 - 0.006, INK); if (id > 1.5) put(row(b.x, 0.055, (k - 0.5) * 0.105, 0.013), HOLE); put(row(b.x, 0.036, d + 0.028, 0.008), HOLE); rim(d); }
    b = q - vec2(0.27, 0.42); d = ves(b.yx, 0.15, 0.060); if (body(d, YEL, b)) { put(d + 0.022, GRN); put(length(b) - 0.018, HOLE); rim(d); }
    d = abs(length(q - vec2(-0.06, -0.10)) - 0.055) - 0.013; if (body(d, YEL, q)) rim(d);
  } else {   // hair, pearls along the hairline, forehead drop, bell earring, nose ring
    vec2 h = q - vec2(-0.435, 0.33); float hr = length(h), m = ell(q - vec2(-0.07, 0.20), vec2(0.395, 0.385)); d = max(m, hr - 0.52);
    if (body(d, HAIR, q)) { put(abs(fract(hr * 13.0) - 0.5) / 13.0 - 0.004, HAIR * 3.5); float a = atan(h.y, h.x); put(abs(hr - 0.485) - 0.024, YEL); put(abs(abs(hr - 0.485) - 0.026) - 0.005, INK); put(length(vec2((fract(a * 9.0) - 0.5) * 0.054, hr - 0.485)) - 0.014, HOLE); put(length(vec2((fract(a * 5.0) - 0.5) * 0.078, hr - 0.40)) - 0.011, HOLE); put(length(vec2((fract(a * 4.0) - 0.5) * 0.07, hr - 0.29)) - 0.010, HOLE); rim(m); }
    vec2 b = q - vec2(0.150, 0.330); d = ves(b.yx, 0.085, 0.040); put(d, RED); put(length(b) - 0.013, HOLE); put(abs(d) - 0.007, INK);
    float sw = 0.12 * sin(clk * 2.6) + 0.5 * S3.x; b = rot(sw) * (q - vec2(-0.07, 0.00)); d = length(b) - 0.062; if (body(d, YEL, b)) { put(length(b) - 0.030, RED); put(length(b) - 0.012, HOLE); rim(d); }
    b.y += 0.185; d = max(length(b) - 0.110, -b.y - 0.005); if (body(d, YEL, b)) { put(abs(length(b) - 0.075) - 0.008, INK); put(row(b.x, 0.036, b.y - 0.030, 0.010), HOLE); rim(d); } d = max(row(b.x + 0.021, 0.042, b.y + 0.030, 0.018), abs(b.x) - 0.105); if (abs(b.x) < 0.15) { D = min(D, d); put(d, RED); }
    d = abs(length(q - vec2(0.435, -0.085)) - 0.072) - 0.010; D = min(D, d); put(d - 0.004, INK); put(d, YEL * 1.3); put(length(q - vec2(0.468, -0.148)) - 0.020, HOLE);
  }
  D = min(D0, D * sc); px = px0;
}
// skirt or coat, drawn in rings and folds around a point above the waist
void skirt(vec2 p, vec2 at, float r0, float R, float A, float sway, vec3 c1, vec3 c2, vec3 c3, float N, bool rich) {
  vec2 q = p - at; float r = length(q), t = atan(q.x, -q.y) - sway * (r - r0) * (r - r0) - 0.020 * sin(q.x * 9.0 + clk * 2.5) * sat((r - r0) * 2.0), w = 2.0 * A / N, u = t / w + 0.5 * N, id = floor(u), k = fract(u) - 0.5, hem = R + 0.030 * sqrt(max(1.0 - 4.0 * k * k, 0.0)) - 0.02 * t * t, x = k * w * r;
  float d = max(max((abs(t) - A) * r, r - hem), r0 - r); vec3 fc = mod(id, 2.0) < 0.5 ? c1 : c2; if (!body(d, fc, vec2(t, r) * 1.3)) return;
  float e = hem - r, h = (r - r0) / (R - r0);
  put((0.5 - abs(k)) * w * r - 0.004, INK);
  put(max(row(r, 0.070, x, 0.010), e * -1.0 + 0.30), HOLE);
  put(max(abs(e - 0.045) - 0.026, d), c3); put(abs(abs(e - 0.045) - 0.029) - 0.0035, INK); { float j = fract(u * 3.0) - 0.5; put(length(vec2(j * w * r / 3.0, e - 0.045)) - 0.0105, HOLE); }
  float m = ves(vec2(e - 0.150, x), 0.066, min(0.040, 0.36 * w * r)); put(m, YEL); put(m + 0.014, mod(id, 2.0) < 0.5 ? GRN : IND); put(abs(m) - 0.004, INK); put(length(vec2(x, e - 0.135)) - 0.010, HOLE); { float z = abs(x) - 0.45 * w * r; put(length(vec2(z, e - 0.10)) - 0.0065, HOLE); put(length(vec2(z, e - 0.20)) - 0.0065, HOLE); }
  put(abs(e - 0.245) - 0.020, c3); put(abs(abs(e - 0.245) - 0.023) - 0.0035, INK); { float j = abs(fract(u * 2.0) - 0.5); put(abs(e - 0.245 - 0.03 * (j - 0.25)) - 0.004, INK); }
  if (rich) { put(abs(e - 0.42) - 0.028, YEL); put(abs(abs(e - 0.42) - 0.031) - 0.0035, INK); float z = abs(x) + abs(e - 0.42); put(z - 0.024, RED); put(z - 0.010, HOLE); z = abs(x) + abs(e - 0.335) * 0.7; put(z - 0.022, c3); put(abs(z - 0.022) - 0.0035, INK); }
  rim(d);
}
void torso(vec2 p, vec3 c1, vec3 c2, bool man) {
  float y = p.y, w = man ? mix(0.150, 0.245, smoothstep(-0.05, 0.40, y)) : mix(0.105, 0.205, smoothstep(0.0, 0.34, y)); vec2 b = vec2(abs(p.x) - w, abs(y - 0.20) - 0.235); float d = length(max(b + 0.05, 0.0)) + min(max(b.x + 0.05, b.y + 0.05), 0.0) - 0.05;
  if (!body(d, c1, p)) return; if (!man) { put(max(d, abs(y - 0.055) - 0.055), hide(SKW, p)); put(abs(y - 0.115) - 0.012, YEL); put(row(p.x, 0.030, y - 0.115, 0.006), HOLE); }
  vec2 n = p - vec2(0.0, 0.47); float r = length(n), a = atan(n.x, -n.y);
  if (man) { put(abs(p.x) - 0.030, c2); put(row(y, 0.060, p.x, 0.012), HOLE); put(abs(abs(p.x) - 0.033) - 0.0035, INK); put(max(row(y, 0.052, abs(p.x) - 0.10 - 0.02 * sin(y * 60.0), 0.008), d + 0.03), HOLE); }
  for (int i = 0; i < 3; i++) { float f = float(i), R = 0.125 + 0.058 * f; put(max(abs(r - R) - 0.017, d + 0.012), i == 1 ? RED : YEL); put(max(abs(abs(r - R) - 0.020) - 0.0035, d), INK); put(max(length(vec2((fract(a * (3.0 + f * 1.5)) - 0.5) * R / (3.0 + f * 1.5), r - R)) - 0.0085, d + 0.02), HOLE); }
  vec2 g = p - vec2(0.0, 0.20); float v = ves(g.yx, 0.050, 0.028); put(v, GRN); put(abs(v) - 0.005, INK); put(length(g) - 0.009, HOLE); rim(d);
}
// ---- movement: a new pose on every beat, reached with a snap and a little too far
float snap(float t, float w) { t = max(t, 0.0); return 1.0 - exp(-t * 8.5) * cos(t * w); }
// high poses on even beats, wide or one-sided ones on odd beats, so two beats never look alike
vec4 pose(float k) { float h = hash(floor(k * 0.5) * 1.73 + 0.31); if (mod(k, 2.0) < 0.5) return h < 0.6 ? vec4(2.55, 3.30, -2.55, -3.30) : vec4(2.20, 3.75, -2.20, -3.75); h *= 4.0; return h < 1.0 ? vec4(2.65, 3.05, -0.95, 0.85) : h < 2.0 ? vec4(0.95, -0.85, -2.65, -3.05) : h < 3.0 ? vec4(1.50, 1.75, -1.50, -1.75) : vec4(1.35, 0.35, -1.35, -2.90); }
// weight thrown from hip to hip: -1..1, there within a tenth of a second and a little past it. bell: the skirt flies out after it and settles
float hipSide() { float a = mod(curK, 2.0) * 2.0 - 1.0; return mix(-a, a, snap(beatT, 12.0)) * dr * (uView > 0.5 && uView < 1.5 ? 0.45 : 1.0); }
float bell() { return sin(min(beatT * 6.5, 2.0 * PI)) * exp(-beatT * 2.0) * dr; }
float upLeg(float odd) { return (step(0.5, mod(curK + odd, 2.0)) > 0.5 ? sat(beatT * 14.0) * (0.55 + 0.45 * exp(-beatT * 3.0)) : 0.65 * exp(-beatT * 18.0)) * dr; }
vec4 arms(float seed) {
  float hs = floor(curK / 2.0) * 2.0; vec4 a = pose(prevK + seed), b = pose(curK + seed); float s = snap(beatT, 15.0), s2 = snap(beatT - 0.035, 12.0) ; vec4 f = vec4(mix(a.x, b.x, s), mix(a.y, b.y, s2), mix(a.z, b.z, s), mix(a.w, b.w, s2));
  float c = clk * 0.55 + seed; vec4 g = vec4(2.0 + 0.45 * sin(c), 2.8 + 0.5 * sin(c - 0.6), -1.6 + 0.5 * sin(c * 0.8 + 1.0), -2.3 + 0.7 * sin(c * 0.8 + 0.3)); return mix(g, f, dr);
}
void arm(vec2 p, vec2 sh, float a, float b, float side, vec3 c, vec3 t, vec3 skin, float open) { vec2 el = sh + dir(a) * 0.33, w = el + dir(b) * 0.30; float ha = b + 0.35 * side * sin(clk * 1.7 + side) * (1.0 - dr) + 0.45 * side * cos(beatT * 13.0) * exp(-beatT * 5.0) * dr; hand(p, w, ha, side, skin, open); limb(p, el, w, 0.056, 0.036, skin, YEL, 1.0); limb(p, sh, el, 0.078, 0.058, c, t, 2.0); }
void leg(vec2 p, vec2 hip, float a, float b, vec3 c, vec3 t, vec3 skin, float face1) {
  vec2 k = hip + dir(a) * 0.42, f = k + dir(b) * 0.40, e = dir(b), n = vec2(-e.y, e.x) * face1; float d = min(cap(p, f, f + e * 0.045 + n * 0.055, 0.042, 0.036), cap(p, f + e * 0.045 + n * 0.055, f + e * 0.050 + n * 0.165, 0.032, 0.014)); if (body(d, skin, p)) { put(max(d, -dot(p - f, n) + 0.115), RED); rim(d); }
  limb(p, k, f, 0.068, 0.040, c, t, 2.0); limb(p, hip, k, 0.100, 0.072, c, t, 2.0); vec2 q = p - f; d = max(abs(dot(q, e) + 0.03) - 0.024, abs(dot(q, n)) - 0.050); if (body(d, YEL, q)) { put(row(dot(q, n), 0.024, dot(q, e) + 0.03, 0.007), HOLE); rim(d); }
}
vec4 nearArms(vec4 a) { if (uView > 0.5 && uView < 1.5) { float s = snap(beatT, 13.0); vec2 h0 = hash2(vec2(prevK, 5.0)), h1 = hash2(vec2(curK, 5.0)), h = mix(vec2(0.5 + 0.4 * sin(clk * 0.5), 0.5 + 0.4 * sin(clk * 0.37)), mix(h0, h1, s), dr); a = vec4(1.35 + 0.25 * h.y, 2.55 + 0.75 * h.x, -1.50 - 0.3 * h.x, -2.75 - 0.6 * h.y); } return a; }
void woman(vec2 p) {
  vec4 a = nearArms(arms(0.0));
float hs = hipSide(), hip = 0.03 * sin(clk) * (1.0 - dr) + 0.13 * hs, fl = 0.24 * abs(bell()); p.y -= mix(0.0, 0.06 * abs(bell()) - 0.03, dr);
  for (int i = 0; i < 2; i++) { float s = float(i) * 2.0 - 1.0, up = upLeg(float(i)); vec2 f = vec2(0.13 * s + 0.02 + 0.70 * s * up, -1.05 + 0.33 * up); limb(p, f + vec2(-0.24 * s * up, 0.24), f, 0.05, 0.034, SKW, YEL, 1.0); float d = cap(p, f + vec2(0.0, -0.035), f + vec2(0.14, -0.055), 0.036, 0.014); if (body(d, SKW, p)) { put(max(d, 0.07 - (p.x - f.x)), RED); rim(d); } }
  skirt(p, vec2(hip, 0.24), 0.25, 1.20 - 0.35 * fl, 0.68 + fl, 0.45 * bell() * (mod(curK, 2.0) * 2.0 - 1.0) + 0.10 * sin(clk * 1.1), RED, MAR * 1.8, ORG, 13.0, true);
  p = rot(0.20 * hs) * (p - vec2(hip, -0.02)) + vec2(0.0, -0.02); arm(p, vec2(-0.175, 0.38), a.z, a.w, -1.0, GRN, YEL, SKW, 1.0); torso(p, GRN, YEL, false);
  { float d = max(abs(p.y + 0.012) - 0.036, abs(p.x) - 0.155); if (body(d, YEL, p)) { put(row(p.x, 0.044, p.y + 0.012, 0.012), HOLE); rim(d); } }
  head(p, vec2(0.0, 0.44), 0.50, 0.10 * sin(clk * 0.8) + dr * 0.16 * (hash(curK + 7.0) - 0.5) * 2.0 * snap(beatT, 15.0) + 0.14 * S3.w * sin(clk), false, RED, GRN);
  arm(p, vec2(0.175, 0.38), a.x, a.y, 1.0, GRN, YEL, SKW, 1.0);
}
vec2 stepLeg(float side) { float up = upLeg(side > 0.0 ? 1.0 : 0.0); return vec2(side * 0.20 + side * 1.25 * up, side * 0.05 - side * 0.35 * up); }
void man(vec2 p, float seed, vec3 c1, vec3 c2, vec3 tc, bool drum) {
  float hop = dr * 0.08 * abs(sin(min(beatT * 7.0, PI))); p.y -= hop; vec2 l = stepLeg(-1.0), r = stepLeg(1.0); leg(p, vec2(-0.11, -0.27), l.x, l.y, CRM, ORG, SKM, 1.0); leg(p, vec2(0.11, -0.27), r.x, r.y, CRM, ORG, SKM, 1.0);
  float hs = hipSide() * (drum ? 0.5 : 1.0), hip = 0.11 * hs; skirt(p, vec2(hip, 0.30), 0.30, 0.90, 0.56 + 0.26 * abs(bell()), 0.60 * bell() * (mod(curK, 2.0) * 2.0 - 1.0) + 0.10 * sin(clk * 1.3 + seed), c1, c1 * 0.72, c2, 9.0, false);
  vec4 a = nearArms(arms(seed)); float sL = uSnareAge, sR = uKickAge; if (drum) { float hL = mix(1.0 - exp(-sL * 7.0) * cos(sL * 11.0), 0.7 + 0.2 * sin(clk), 1.0 - dr), hR = mix(1.0 - exp(-sR * 7.0) * cos(sR * 11.0), 0.6 + 0.2 * sin(clk * 1.2), 1.0 - dr); a = vec4(0.62 + 1.45 * hR, 0.80 + 2.15 * hR, -0.62 - 1.05 * hL, -0.80 - 1.75 * hL); }
  p = rot(0.18 * hs + (drum ? 0.13 * exp(-sR * 6.0) - 0.10 * exp(-sL * 6.0) : 0.0) * dr) * (p - vec2(hip, -0.02)) + vec2(0.0, -0.02);   // the whole upper body leans over the hip, the drummer throws himself into the stroke
  if (!drum) arm(p, vec2(-0.215, 0.37), a.z, a.w, -1.0, c1, c2, SKM, 0.8); torso(p, c1, c2, true);
  { float d = max(abs(p.y + 0.015) - 0.045, abs(p.x) - 0.175); if (body(d, RED, p)) { put(row(p.x, 0.050, p.y + 0.015, 0.013), HOLE); put(abs(abs(p.y + 0.015) - 0.028) - 0.004, YEL); rim(d); } }
  head(p, vec2(0.0, 0.44), 0.48, 0.08 * sin(clk * 0.7 + seed) + dr * (0.13 * (hash(floor(curK * 0.5) + seed) - 0.5) + 0.22 * exp(-uSnareAge * 5.0) * cos(uSnareAge * 12.0)), true, tc, c2);
  if (drum) {
    vec2 q = rot(0.10) * (p - vec2(0.02, -0.16)); float R = 0.235 - 0.42 * q.x * q.x, d = max(abs(q.x) - 0.42, abs(q.y) - R); put(cap(p, vec2(-0.20, 0.42), vec2(0.38, -0.05), 0.022, 0.022), RED);
    if (body(d, ORG * vec3(0.8, 0.6, 1.0), q.yx)) { float z = abs(fract(q.x / 0.14) - 0.5) * 2.0; put(abs(q.y - (z * 2.0 - 1.0) * R * 0.95) * 0.35 - 0.0045, CRM); put(abs(q.y) - 0.052, RED); put(abs(abs(q.y) - 0.055) - 0.004, INK); float g = abs(fract(q.x / 0.10) - 0.5) * 0.10 + abs(q.y); put(g - 0.030, YEL); put(g - 0.013, HOLE); float e = abs(q.x) - 0.375; put(abs(e) - 0.026, CRM); put(row(q.y, 0.045, e, 0.010), HOLE); put(abs(abs(e) - 0.028) - 0.004, INK); put(0.405 - abs(q.x), YEL); rim(d); }
    for (int i = 0; i < 2; i++) { float s = i == 0 ? -1.0 : 1.0; vec2 w = vec2(0.215 * s, 0.37) + dir(i == 0 ? a.z : a.x) * 0.33 + dir(i == 0 ? a.w : a.y) * 0.30, e = dir((i == 0 ? a.w : a.y) - 0.75 * s); float k = cap(p, w - e * 0.05, w + e * 0.27, 0.014, 0.019); if (body(k, YEL, p)) rim(k); }
    arm(p, vec2(-0.215, 0.37), a.z, a.w, -1.0, c1, c2, SKM, 0.0);
  }
  arm(p, vec2(0.215, 0.37), a.x, a.y, 1.0, c1, c2, SKM, drum ? 0.0 : 0.8);
}
void hleg(vec2 p, vec2 h, float a, float b, vec3 c) { vec2 k = h + dir(a) * 0.36, f = k + dir(b) * 0.36; float d = cap(p, f, f + dir(b) * 0.055 + vec2(0.02, 0.0), 0.040, 0.062); if (body(d, INK * 3.0, p)) put(row(p.x, 0.04, p.y - f.y - 0.01, 0.010), HOLE); limb(p, k, f, 0.058, 0.036, c, YEL, 1.0); limb(p, h, k, 0.115, 0.060, c, ORG, 0.0); }
void horse(vec2 p) {
  vec3 H = vec3(1.05, 0.80, 0.50); float g = mix(0.12 * sin(clk), (mod(curK, 2.0) * 2.0 - 1.0) * (1.0 - 1.6 * exp(-beatT * 6.0) * cos(beatT * 12.0)), dr), up = dr * 0.06 * exp(-beatT * 5.0); p.y -= up - 0.02; p.x += 0.10;
  float tb = mod(uBeat, 4.0) + uBeatAge * max(uBpm, 60.0) / 60.0, rear = dr * smoothstep(0.0, 0.40, tb) * smoothstep(3.0, 1.9, tb), th = 0.55 * rear; p = rot(th) * (p - vec2(-0.41, -0.22)) + vec2(-0.41, -0.22); g *= 1.0 - 0.8 * rear;   // up on the hind legs on the bar line
  for (int i = 0; i < 6; i++) { float f = float(i), t = 0.07 * sin(clk * 2.4 - f * 0.4); vec2 a = vec2(-0.55, -0.02 - 0.015 * f), b = a + vec2(-0.20 - 0.03 * f + t, 0.10 - 0.05 * f), c = b + vec2(-0.12 + 0.03 * f + t, -0.38 - 0.03 * f); float d = min(cap(p, a, b, 0.045, 0.050), cap(p, b, c, 0.050, 0.012)); if (body(d, mod(f, 2.0) < 0.5 ? MAR : RED, p)) { put(row(p.y, 0.07, d + 0.030, 0.009), HOLE); rim(d); } }
  hleg(p, vec2(-0.42, -0.24), -0.30 + 0.30 * g - th, -0.35 - 0.10 * g - th, H * 0.72); hleg(p, vec2(0.36, -0.24), mix(0.65 - 0.60 * g, 1.15 + 0.25 * sin(tb * 9.0), rear), mix(-0.55 + 0.25 * g, -0.35 + 0.4 * sin(tb * 9.0), rear), H * 0.72);
  float bd = min(cap(p, vec2(-0.42, -0.10), vec2(0.34, -0.07), 0.235, 0.215), cap(p, vec2(0.36, 0.0), vec2(0.64, 0.42), 0.190, 0.105));
  { float s = dot(p - vec2(0.20, 0.13), normalize(vec2(0.28, 0.42))); vec2 n = p - vec2(0.20, 0.13) - normalize(vec2(0.28, 0.42)) * s; float d = max(length(vec2((fract(s / 0.085) - 0.5) * 0.085, dot(n, normalize(vec2(-0.42, 0.28))) - 0.02)) - 0.060, abs(s - 0.24) - 0.30); if (body(d, MAR, p)) { put(d + 0.022, RED); put(d + 0.044, HOLE); rim(d); } }
  if (body(bd, H, p)) { put(row(p.x, 0.045, bd + 0.034, 0.008), HOLE); vec2 q = p - vec2(0.50, 0.16); float s = dot(q, normalize(vec2(0.42, -0.28))) , t = dot(q, normalize(vec2(0.28, 0.42))); put(max(abs(t) - 0.030, bd), RED); put(max(row(s, 0.044, t, 0.012), bd), HOLE); put(max(abs(t + 0.10 - 0.8 * s * s) - 0.022, bd), YEL); put(max(row(s, 0.040, t + 0.10 - 0.8 * s * s, 0.009), bd), HOLE); rim(bd); }
  hleg(p, vec2(-0.40, -0.20), 0.10 - 0.35 * g - th, -0.42 + 0.10 * g - th, H); hleg(p, vec2(0.34, -0.20), mix(0.85 + 0.60 * g, 1.45 - 0.25 * sin(tb * 9.0), rear), mix(-0.25 - 0.45 * g, 0.0 - 0.4 * sin(tb * 9.0), rear), H);
  { vec2 q = rot(-0.12 * g * dr) * (p - vec2(0.64, 0.46)); float d = min(cap(q, vec2(0.0, 0.03), vec2(0.27, -0.20), 0.118, 0.062), cap(q, vec2(-0.03, 0.10), vec2(-0.05, 0.24), 0.036, 0.008)); if (body(d, H, q)) { float s = dot(q, normalize(vec2(0.27, -0.23))), v = dot(q, normalize(vec2(0.23, 0.27))); put(max(abs(s - 0.24) - 0.016, d), RED); put(max(abs(s - 0.07) - 0.016, d), RED); put(max(abs(v + 0.02) - 0.012, max(d, abs(s - 0.155) - 0.09)), RED); put(row(v, 0.036, s - 0.24, 0.007), HOLE); put(row(v, 0.036, s - 0.07, 0.007), HOLE); vec2 e = vec2(s - 0.10, v - 0.045); float z = ves(e, 0.052, 0.024); put(z - 0.008, INK); put(z, CRM); put(length(e) - 0.017, INK); put(length(vec2(s - 0.32, v - 0.01)) - 0.012, INK); rim(d); } }
  { vec2 q = p - vec2(-0.06, -0.06); float w = 0.27 + 0.05 * q.y, d = max(abs(q.x) - w, abs(q.y) - 0.20); if (body(d, IND, q)) { float e = min(w - abs(q.x), 0.20 - abs(q.y)); put(abs(e - 0.038) - 0.022, ORG); put(abs(abs(e - 0.038) - 0.025) - 0.004, INK); put(row(abs(q.y) > 0.13 ? q.x : q.y, 0.046, e - 0.038, 0.010), HOLE); float r = length(q), a = atan(q.y, q.x), k = (fract(a * 8.0 / 6.2832) - 0.5) * 6.2832 / 8.0 * r; float f = ves(vec2(r - 0.065, k), 0.045, 0.020); put(f, YEL); put(abs(f) - 0.004, INK); put(length(vec2(k, r - 0.070)) - 0.008, HOLE); put(r - 0.022, RED); rim(d); } d = max(row(q.x, 0.060, q.y + 0.225, 0.024), abs(q.x) - 0.25); if (abs(q.x) < 0.3) { D = min(D, d); put(d, YEL); put(abs(d) - 0.005, INK); } }
  // the rider
  float D0 = D, p0 = px; D = 9.0; vec2 q = (p - vec2(-0.08, 0.20 + 0.02 * g)) / 0.66; px /= 0.66; q = rot(0.06 * g - 0.5 * th) * q; limb(q, vec2(0.02, -0.06), vec2(0.20, -0.42), 0.12, 0.085, CRM, RED, 2.0); limb(q, vec2(0.20, -0.42), vec2(0.10, -0.74), 0.080, 0.050, CRM, RED, 2.0); { float d = cap(q, vec2(0.10, -0.80), vec2(0.27, -0.80), 0.050, 0.020); if (body(d, MAR, q)) rim(d); }
  arm(q, vec2(-0.20, 0.37), -2.15 - 0.35 * g, -2.95 - 0.5 * g, -1.0, ORG, RED, SKM, 1.0); torso(q, ORG, RED, true); head(q, vec2(0.0, 0.44), 0.48, 0.10 * g, true, GRN, YEL); arm(q, vec2(0.20, 0.37), 0.75, 1.75, 1.0, ORG, RED, SKM, 0.0); D = min(D0, D * 0.66); px = p0;
}
void peacock(vec2 p) {
  float open = S0.z, H = mix(0.17, 1.62, open), dirA = mix(-1.95, 0.0, smoothstep(0.0, 0.85, open)); p.x += 0.02;
  { vec2 q = p - vec2(-0.03, -0.38); float r = length(q) * mix(1.16, 1.0, open), a = atan(q.x, q.y) - dirA; a = mod(a + PI, 2.0 * PI) - PI; a += 0.03 * sin(r * 7.0 - clk * 2.0) + 0.06 * open * exp(-beatT * 6.0) * dr * sin(r * 5.0);
    for (int j = 0; j < 4; j++) { float n = 17.0 - 2.0 * float(j), L = 1.14 - 0.20 * float(j), st1 = 2.0 * H / (n - 1.0), i = clamp(floor(a / st1 + 0.5), -0.5 * (n - 1.0), 0.5 * (n - 1.0)), s = (a - i * st1) * r, w = clamp(0.47 * st1 * (L - 0.09), 0.028, 0.092), glow = 1.0 + 0.9 * S3.w;
      float stem = max(abs(s) - 0.010, max(r - L, 0.12 - r)), v = ell(vec2(s, r - L + 0.09), vec2(w, 0.125)), web = max(abs(s) - 0.44 * st1 * r, max(r - L + 0.06, 0.10 - r)); if (j == 0 || j == 2) if (body(web, mix(GRN, IND, 0.35) * 0.75, vec2(s, r))) { put(abs(fract(r * 16.0 + abs(s) * 14.0) - 0.5) / 18.0 - 0.006, GRN * 1.6); }
      D = min(D, stem); put(stem, YEL); if (body(v, GRN * glow, vec2(s, r))) { vec2 e = vec2(s, r - L + 0.075); float k = w / 0.092; put(ell(e, vec2(0.070 * k, 0.082)), YEL * glow); put(ell(e, vec2(0.052 * k, 0.062)), ORG * glow); put(ell(e, vec2(0.038 * k, 0.045)), IND * 1.3 * glow); put(length(e / vec2(max(k, 0.4), 1.0)) - 0.016, HOLE); float z = atan(e.x / k, e.y); put(length(vec2((fract(z * 10.0 / 6.2832) - 0.5) * 0.05, length(e / vec2(k, 1.0)) - 0.100)) - 0.0065, HOLE); put(abs(v + 0.004) - 0.0055, INK); } }
  }
  for (int i = 0; i < 2; i++) { float x = i == 0 ? -0.05 : 0.10, u = dr * step(0.5, mod(curK + float(i), 2.0)) * exp(-beatT * 5.0) * 0.09; vec2 f = vec2(x + 0.02, -1.08 + u); float d = min(cap(p, vec2(x, -0.62), f, 0.020, 0.015), min(cap(p, f, f + vec2(0.13, -0.03), 0.016, 0.008), cap(p, f, f + vec2(-0.07, -0.03), 0.014, 0.008))); if (body(d, ORG, p)) { rim(d); put(row(p.y, 0.05, p.x - x - 0.01, 0.006), HOLE); } }
  float nod = 0.05 * sin(clk * 1.1) + dr * 0.10 * exp(-beatT * 5.0) * cos(beatT * 13.0); vec2 h = vec2(0.36 + nod, 0.34);
  float t = sat((p.y + 0.30) / 0.60), cx = mix(0.16, h.x, t) + 0.085 * sin(t * PI * 1.6) , nk = max((abs(p.x - cx) - mix(0.165, 0.062, smoothstep(0.0, 0.8, t))) * 0.9, max(p.y - 0.32, -0.42 - p.y)), bd = ell(rot(-0.35) * (p - vec2(0.02, -0.44)), vec2(0.33, 0.225)); bd = min(bd, nk);
  if (body(bd, IND * 1.2, p)) { vec2 g = p / 0.062; g.x += 0.5 * mod(floor(g.y), 2.0); vec2 f = fract(g) - vec2(0.5, 0.9); float s = length(f) * 0.062; put(max(abs(s - 0.036) - 0.0045, bd + 0.02), GRN * 1.5); put(max(length(f + vec2(0.0, 0.45)) * 0.062 - 0.008, bd + 0.03), HOLE); put(max(abs(p.y + 0.13) - 0.022, bd), YEL); put(max(row(p.x, 0.040, p.y + 0.13, 0.010), bd), HOLE); rim(bd); }
  { vec2 q = rot(-0.25) * (p - vec2(-0.08, -0.42)); float d = ves(q, 0.27, 0.115); if (body(d, ORG, q)) { float k = fract(q.x / 0.075 + 4.0 * q.y * q.y) - 0.5; put(abs(k) * 0.075 - 0.006, INK); put(length(vec2(k * 0.075 - 0.037 * sign(k), abs(q.y) - 0.035)) - 0.010, HOLE); put(abs(d + 0.024) - 0.008, YEL); rim(d); } }
  { vec2 q = p - h; float d = min(length(q) - 0.082, cap(q, vec2(0.05, 0.0), vec2(0.185, -0.035), 0.036, 0.004)); if (body(d, q.x > 0.075 ? YEL : IND * 1.4, q)) { float e = ves(q - vec2(0.018, 0.016), 0.052, 0.030); put(e - 0.008, CRM); put(e, INK); put(length(q - vec2(0.026, 0.020)) - 0.009, HOLE); rim(d); }
    for (int i = 0; i < 5; i++) { float a = -0.75 + 0.30 * float(i) + 0.08 * sin(clk * 2.0 + float(i)); vec2 e = vec2(sin(a), cos(a)); float c = cap(q, e * 0.07, e * 0.19, 0.006, 0.005), b = length(q - e * 0.205) - 0.026; D = min(D, min(b, c)); put(c, INK); put(b, YEL); put(b + 0.010, IND * 1.4); put(abs(b) - 0.004, INK); } }
}
void tree(vec2 p) {
  float g = S3.y; p.x += 0.02 * sin(clk * 0.7 + p.y * 1.5) * (p.y + 1.15);
  { vec2 b = vec2(0.04 * sin(p.y * 5.0), 0.0); float w = 0.095 + 0.16 * exp(-(p.y + 1.15) * 5.0), d = max((abs(p.x - b.x) - w) * 0.8, max(-1.15 - p.y, p.y - 0.10)); for (int i = 0; i < 4; i++) { float s = i < 2 ? -1.0 : 1.0, k = mod(float(i), 2.0); d = min(d, cap(p, vec2(0.03 * s, -0.30 + 0.24 * k), vec2(s * (0.62 - 0.30 * k), 0.12 + 0.40 * k) * mix(0.5, 1.0, g), 0.070, 0.028)); }
    if (body(d, vec3(0.36, 0.085, 0.02), p.yx * 0.8)) { put(abs(fract(p.x * 13.0 + 1.2 * sin(p.y * 6.0) + 0.6 * sin(p.y * 17.0)) - 0.5) / 15.0 - 0.0045, INK); put(max(row(p.y, 0.085, p.x - b.x, 0.011), abs(p.x) - 0.1), HOLE); put(max(abs(d + 0.026) - 0.007, 0.0), ORG); rim(d); } }
  const vec3 K[8] = vec3[8](vec3(-0.78, 0.12, 0.33), vec3(0.78, 0.14, 0.33), vec3(-0.46, 0.50, 0.36), vec3(0.48, 0.52, 0.36), vec3(0.0, 0.80, 0.36), vec3(-0.36, 0.08, 0.27), vec3(0.36, 0.09, 0.27), vec3(0.0, 0.36, 0.33));
  for (int i = 0; i < 8; i++) { float gr = smoothstep(float(i) * 0.08, float(i) * 0.08 + 0.42, g) ; if (gr < 0.02) continue; float R = K[i].z * gr; vec2 q = p - K[i].xy * mix(0.6, 1.0, gr); if (length(q) > R * 1.15) { D = min(D, length(q) - R * 1.01); continue; } q = rot(0.10 * sin(clk * 0.8 + float(i) * 2.0) + float(i)) * q;
    float r = length(q) / R, a = atan(q.y, q.x);
    for (int j = 0; j < 3; j++) { float n = 15.0 - 4.0 * float(j), o = 0.5 * mod(float(j), 2.0), k = fract(a * n / 6.2832 + o) - 0.5, rc = 0.82 - 0.25 * float(j), id = floor(a * n / 6.2832 + o) + 17.0 * float(j) + 31.0 * float(i); vec2 e = vec2(r - rc, k * 6.2832 / n * r) * R; float d = ves(e, 0.21 * R, 0.085 * R * (1.0 + 0.10 * float(j))); float h = hash(id);
      if (body(d, h < 0.5 ? GRN : h < 0.8 ? GRN * vec3(2.6, 1.2, 0.6) : vec3(0.75, 0.62, 0.05), e * 2.0)) { put(max(abs(e.y) - 0.0030, -e.x - 0.17 * R), INK); put(row(e.x, 0.030, abs(e.y) - 0.012, 0.0045), HOLE); put(abs(d + 0.002) - 0.0050, INK); } }
    float c = length(q) - 0.21 * R; if (body(c, i == 4 || i == 1 || i == 5 ? RED : ORG, q)) { float k = (fract(a * 7.0 / 6.2832) - 0.5) * 6.2832 / 7.0 * length(q); put(length(vec2(k, length(q) - 0.13 * R)) - 0.011, HOLE); put(length(q) - 0.05 * R, YEL); rim(c); } }
}
void draw(int ch, vec2 p) { C = vec3(1.0); D = 9.0; if (ch == 0) woman(p); else if (ch == 1) man(p, 3.0, IND, YEL, RED, false); else if (ch == 2) man(p, 9.0, RED, GRN, ORG, true); else if (ch == 3) horse(p); else if (ch == 4) peacock(p); else tree(p); }
struct Slot { vec2 at; float sz, fx, lift, on; int ch; };
// who stands where, in cloth units (height 1, middle 0). Feet stand on y = -0.44
Slot slot(int i) {
  Slot s; float f = float(i), act = floor(uBeat / 32.0), m = hash(act + 3.0) < 0.5 ? 1.0 : -1.0, b4 = floor(uBeat / 4.0), t4 = (mod(uBeat, 4.0) * 60.0 / max(uBpm, 60.0)) + uBeatAge; s.on = smoothstep(f, f + 1.0, S0.x); s.lift = S3.x; float x, sz, fx = 1.0, y = 0.0; bool alt = hash(act + 11.0) < 0.5;
  if (i == 0) { x = -0.205; sz = 0.345; s.ch = 0; } else if (i == 1) { x = 0.165; sz = 0.335; s.ch = 1; fx = -1.0; } else if (i == 2) { x = 0.60 + 0.42 * smoothstep(4.0, 5.0, S0.x); sz = 0.385; s.ch = 5; s.lift = 0.16 + 0.2 * uBuild; } else if (i == 3) { x = -0.605; sz = 0.315; s.ch = 2; }
  else if (i == 4) { x = 0.56; sz = 0.31; s.ch = alt ? 4 : 3; fx = -1.0; } else if (i == 5) { x = -0.42; sz = 0.40; s.ch = alt ? 3 : 4; s.lift += 0.30; y = 0.10; }
  else if (i < 9) { float k = f - 6.0; x = k < 0.5 ? -0.80 : k < 1.5 ? 0.82 : 0.38; sz = 0.225; s.ch = int(mod(f, 3.0)); fx = x < 0.0 ? 1.0 : -1.0; } else { float k = f - 9.0; x = (k - 1.0) * 0.52; sz = 0.55 + 0.05 * k; y = 0.10; s.ch = int(k); s.lift = 0.44 + 0.12 * uBuild; fx = k < 1.0 ? 1.0 : -1.0; }
  // a flat puppet turns by swinging edge on
  if (i < 2) { float a = mod(b4 - 1.0, 2.0) < 0.5 ? 1.0 : -1.0, k = mix(a, -a, clamp(snap(t4, 14.0), 0.0, 1.0)); fx *= mix(1.0, k, S3.z); x *= 1.0 - 0.17 * k * S3.z; }   // the pair: face to face for a bar, back to back for a bar
  else if (i != 2) { float a = hash(b4 - 1.0 + f * 7.3) < 0.30 ? -1.0 : 1.0, b = hash(b4 + f * 7.3) < 0.30 ? -1.0 : 1.0; fx *= mix(1.0, mix(a, b, clamp(snap(t4, 14.0), -0.2, 1.2)), S3.z); }
  x += 0.032 * S3.z * (mod(uBeat, 2.0) * 2.0 - 1.0) * cos(uBeatAge * 9.0) * exp(-uBeatAge * 3.0) + 0.010 * sin(clk * 0.5 + f * 2.0); x *= m; fx *= m;
  if (S1.z > 0.01) { float k = S1.z, tx = i == 2 ? 0.0 : i == 0 ? -0.60 : i == 1 ? 0.60 : x, a = clk * 0.42 + (i == 1 ? PI : 0.0); x = mix(x, tx, k); sz = mix(sz, i == 2 ? 0.43 : i < 2 ? 0.33 : sz, k); if (i < 2) { fx = mix(fx, sign(cos(a)) * sqrt(abs(cos(a))), k); s.lift = mix(s.lift, 0.10 + 0.10 * sin(a), k); } if (i == 2) s.lift = mix(s.lift, 0.12, k); }
  // a long note without drums: the others step aside for the peacock
  float pk = smoothstep(0.12, 0.45, S3.w) * (1.0 - S3.z); if (i == 12) { x = 0.0; sz = 0.40; y = 0.0; fx = 1.0; s.ch = 4; s.lift = 0.02; s.on = pk; } else if (i == 2 || i > 3) s.on *= 1.0 - pk; else x = mix(x, sign(x) * (i == 3 ? 0.95 : 0.62), pk);
  fx = abs(fx) < 0.09 ? (fx < 0.0 ? -0.09 : 0.09) : fx; s.sz = sz * (1.0 + 0.30 * s.lift + 0.5 * (1.0 - s.on)); s.at = vec2(x + (1.0 - s.on) * sign(x) * 0.45, -0.44 + 1.13 * sz + y); s.fx = fx; s.lift = min(s.lift + 0.9 * (1.0 - s.on), 1.0); return s;
}
vec4 state(int i) {
  if (i > 3) { Slot s = slot((i - 4) / 2); return i % 2 == 0 ? vec4(s.at, s.sz, s.fx) : vec4(s.lift, s.on, float(s.ch), 0.0); }
  vec4 a = S0, b = S1, c = S2, d = S3; float dt = min(uDt, 0.05), beats = dt * (uBpm > 0.0 ? uBpm : 100.0) / 60.0, on = uDrums * (1.0 - uQuiet), first = step(b.w, 0.001); bool drop = uDropAge < b.x - 0.05 && uDropAge < 0.5;
  if (i == 0) { float n = mix(mix(2.6, 5.2 + 1.6 * uEnergy, on), 12.0, sqrt(uBuild) * on); n = mix(n, 3.0, uSlow); n = mix(n, 0.0, uQuiet); a.x += clamp(n - a.x, -dt * 4.0, dt * 4.0); if (drop) a.x = 12.0;
    bool o = uDropAge * max(uBpm, 60.0) / 60.0 < 40.0 && on > 0.5 && uDropAge < 60.0 && uSlow < 0.5; a.y += o ? dt * 2.6 : -dt * 0.8; a.y = sat(a.y); if (first > 0.5) a.y = o ? 1.0 : 0.0; a.z += ((max(uHold, a.y * 0.9) - 0.02) - a.z) * (1.0 - exp(-dt * (uHold > a.z ? 0.6 : 0.4))); a.z = sat(a.z); a.w += (uBuild * on - a.w) * (1.0 - exp(-dt * 2.0)); return a; }
  if (i == 1) { b.x = uDropAge; b.y = mod(b.y + beats * (0.06 + 0.13 * exp(-uDropAge * 0.25) + 0.16 * exp(-uBeatAge * 5.0)) * mix(0.3, 1.0, on), 628.3185); b.z += (uSlow - b.z) * (1.0 - exp(-dt * 0.8)); b.w = mod(b.w + dt * (0.6 + 1.0 * uEnergy * on + 1.5 * uBuild) * mix(1.0, 0.75, uSlow) * mix(1.0, 0.4, uQuiet), 4000.0) + 0.0011; return b; }
  if (i == 2) return max(vec4(uFlash, uStage, uTop, 0.5 * (uLeft + uRight)), c * exp(-dt * mix(5.0, 2.0, uSlow)));
  float l = on * (0.20 + 0.10 * uBuild) * smoothstep(0.10, 0.45, uBeatAge); d.x += (mix(l, 0.05, uSlow) - d.x) * (1.0 - exp(-dt * (l < d.x ? 38.0 : 9.0))); d.y += (mix(mix(0.72, 1.0, max(uSlow, uEnergy)), 0.15, uQuiet) - d.y) * (1.0 - exp(-dt * 0.45)); d.z += (on * (1.0 - uSlow) - d.z) * (1.0 - exp(-dt * 3.0)); d.w += (uHold - d.w) * (1.0 - exp(-dt * 2.0)); return d;
}
void main() {
  S0 = texelFetch(uSim, ivec2(0), 0); S1 = texelFetch(uSim, ivec2(1, 0), 0); S2 = texelFetch(uSim, ivec2(2, 0), 0); S3 = texelFetch(uSim, ivec2(3, 0), 0); ivec2 g = ivec2(gl_FragCoord.xy); clk = S1.w; if (g.y == 0) { oCol = g.x < 30 ? state(g.x) : vec4(1.0, 1.0, 1.0, 9.0); return; }
  curK = uBeat; prevK = uBeat - 1.0; beatT = uBeatAge; dr = S3.z; slow = S1.z; vec2 f = gl_FragCoord.xy; int ch; vec2 p;
  if (uView > 0.5 && uView < 1.5) {
    if (f.y > 1296.0) { vec2 c = (f - vec2(0.0, 1296.0)) / 240.0; ch = int(c.x); if (ch > 5) { oCol = vec4(1.0, 1.0, 1.0, 9.0); return; } p = (fract(c) - 0.5) * 2.5; px = 2.5 / 240.0; }
    else { float h = uViewSeed < 0.6 || uSlow > 0.5 ? 0.0 : 1.0, z = mix(0.80, 0.88, h); z *= 1.0 - 0.10 * sat(uViewAge * 0.06); ch = uHold > 0.55 && uDrums < 0.5 ? 4 : h > 0.5 ? 1 : 0; p = (f / 1296.0 - vec2(0.8889, 0.5)) * z + (ch == 0 ? vec2(0.03, 0.74) : ch == 4 ? vec2(0.20, 0.16) : vec2(0.05, 0.74)); px = z / 1296.0; }
  } else { vec2 c = f / 768.0; ch = int(c.x) + 3 * int(c.y); p = (fract(c) - 0.5) * 2.5; px = 2.5 / 768.0; }
  px *= 1.2; draw(ch, p); oCol = vec4(C, D);
}
