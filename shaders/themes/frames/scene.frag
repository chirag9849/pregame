// name: Light frames
// views: 4
// sim: 32 5
in vec2 vUv; out vec4 oCol;
const float H = 2.5, NL = 12.0;            // half a frame, lamps on a frame
const vec3 HB = vec3(2.5, 0.30, 0.20);     // half box; the lamps sit on the +e face, the box centre is 0.15 behind it
float flip = 1.0, gold = 0.0;             // gold: after a drop the lamps burn yellower
vec4 at(int x, int y) { return texelFetch(uSim, ivec2(x, y), 0); }
void axes(vec4 C, out vec3 X, out vec3 E, out vec3 N) { X = vec3(C.xy, 0.0); E = C.z * vec3(C.y, -C.x, 0.0) + vec3(0.0, 0.0, -flip * C.w); N = cross(X, E); }
// Tungsten: deep amber when low, gold, then warm white when driven hard.
vec3 lamp(float I, float red) { vec3 c = mix(vec3(1.0, 0.30, 0.055), vec3(1.0, 0.60 - 0.05 * gold, 0.24), smoothstep(0.02, 0.20, I)); c = mix(c, vec3(1.0, 0.82 - 0.04 * gold, 0.58), smoothstep(mix(0.16, 0.45, gold), mix(0.80, 1.15, gold), I)); return mix(c, vec3(1.0, 0.025, 0.012), red); }
// A snare: on some frames one lamp blinks and the blink runs along the steel, lamp by lamp.
float blink(float id, float j) {
  float n = at(30, 0).w, h = hash(vec2(j * 3.1 + 1.0, n)); if (h < 0.55 || n < 0.5) return 0.0;
  float a = uSnareAge - 0.045 * mod((h < 0.78 ? id : -id) + floor(h * 997.0), NL); return a < 0.0 || a > 0.4 ? 0.0 : exp(-16.0 * a) * (1.0 - uSlow);
}
// Which lamps of a frame burn: a pattern that steps with the beat and changes every 8 bars. Full in the drop.
float mask(float id, float j) {
  if (id < 0.0 || id >= NL) return 0.0;
  float b = floor(uBeat), kind = floor(hash(floor(uBeat / 32.0) * 3.1 + 2.0) * 5.0), row = floor(j / 4.0), v = 1.0;
  if (kind == 1.0) v = mod(id + b + row, 2.0) < 0.5 ? 1.0 : 0.42; else if (kind == 2.0) v = mod(id - b * 2.0 + row * 2.0, 6.0) < 2.5 ? 1.0 : 0.45;
  else if (kind == 3.0) v = mod(floor(id / 3.0) + b, 2.0) < 0.5 ? 1.0 : 0.42; else if (kind == 4.0) v = hash(vec2(id + 13.0 * j, b)) > 0.45 ? 1.0 : 0.40;
  float k = max(max(smoothstep(0.15, 0.5, uDrop), 1.0 - uDrums), max(uSlow, smoothstep(0.1, 0.3, uBuild))); return mix(v, 1.0, k) + 2.5 * blink(id, j);
}
float haze(vec3 p) { float n = noise(p * vec3(0.55, 0.8, 0.55) + vec3(uTime * 0.10, -uTime * 0.07, uTime * 0.05)); return 0.35 + 1.25 * n * n * 1.4; }

// Lattice of a truss side; q.x along, q.y across -hw..hw. Returns how far across the tube (-1..1), or 9 for a hole.
float lattice(vec2 q, float hw) {
  const float R = 0.036; float a = hw - R - abs(q.y); if (abs(a) < R) return a / R;
  float P = 0.625, f = abs(fract(q.x / P) - 0.5) * 2.0, d = (f * 2.0 - 1.0) * (hw - R) - q.y; d *= 0.72 / 1.0; if (abs(d) < R * 0.8) return d / (R * 0.8);
  return 9.0;
}
struct Hit { float t; int kind; int j; vec3 n; vec3 q; };   // kind 0 nothing, 1 floor, 2 steel, 3 lamp face, 4 black things, 5 glowing edge
void frame(vec3 ro, vec3 rd, int j, inout Hit h) {
  vec4 A = at(j, 0); vec3 g = ro - A.xyz; float gb = dot(g, rd); if (dot(g, g) - gb * gb > 7.2 || gb > 2.7) return;
  vec3 X, E, N; axes(at(j, 4), X, E, N); vec3 c = ro - (A.xyz - 0.15 * E), o = vec3(dot(c, X), dot(c, E), dot(c, N)), d = vec3(dot(rd, X), dot(rd, E), dot(rd, N));
  vec3 m = 1.0 / d, k = abs(m) * HB, a = -m * o - k, b = -m * o + k; float t1 = max(max(a.x, a.y), a.z), t2 = min(min(b.x, b.y), b.z); if (t1 > t2 || t2 < 0.0 || t1 > h.t) return;
  for (int f = 0; f < 2; f++) {
    float t = f == 0 ? t1 : t2; if (t < 0.02) continue; if (t > h.t) return; vec3 q = o + d * t, n;
    vec3 w = abs(q) / HB; vec3 L; float v; int kind = 2;
    if (w.x > w.y && w.x > w.z) { L = vec3(sign(q.x), 0, 0); v = 0.0; if (max(abs(q.y), abs(q.z)) < 0.12) continue; }
    else if (w.y > w.z) { if (q.y > 0.0) { L = vec3(0, 1, 0); v = 0.0; kind = f == 0 ? 3 : 2; } else { v = lattice(q.xz, HB.z); L = vec3(0, -1, v * 0.8); } }
    else { if (q.y > 0.02) { v = 0.0; L = vec3(0, 0, sign(q.z)); if (q.y > 0.235) kind = 5; } else { v = lattice(vec2(q.x, q.y + 0.14), 0.16); L = vec3(0, v * 0.8, sign(q.z)); } }
    if (v > 1.5) continue; L = normalize(L); if (f == 1) L = -L;
    h.t = t; h.kind = kind; h.j = j; h.q = q; h.n = L.x * X + L.y * E + L.z * N; return;
  }
}
float cap(vec2 p, vec2 a, vec2 b, float r) { vec2 g = p - a, u = b - a; return length(g - u * sat(dot(g, u) / dot(u, u))) - r; }
float body(vec2 p) {   // one person at the desk, headphones on
  float nod = 0.02 * uDrums * sin(uBeatPhase * 2.0 * PI); vec2 a = p - vec2(0.02 + nod, 1.70 + 0.5 * nod), s = vec2(abs(p.x), p.y); float d = length(a * vec2(1.10, 0.90)) - 0.108;
  d = min(d, length(max(abs(vec2(abs(a.x) - 0.105, a.y)) - vec2(0.012, 0.03), 0.0)) - 0.018); d = min(d, abs(length(a) - 0.125) + step(a.y, 0.0) - 0.011);
  d = min(d, cap(p, vec2(0.0, 1.45), vec2(0.015, 1.62), 0.056)); d = min(d, cap(s, vec2(0.0, 1.475), vec2(0.17, 1.415), 0.062)); d = min(d, cap(s, vec2(0.08, 1.38), vec2(0.06, 0.9), 0.125));
  d = min(d, cap(s, vec2(0.185, 1.40), vec2(0.27, 1.17), 0.052)); d = min(d, cap(s, vec2(0.27, 1.17), vec2(0.20, 1.02), 0.044)); return d;
}
void main() {
  vec2 p = (vUv - 0.5) * vec2(uRes.x / uRes.y, 1.0) * 2.0; float sd = hash(uViewSeed * 1.7), sg = sd < 0.5 ? -1.0 : 1.0, va = min(uViewAge, 40.0);
  vec3 ro, ta; float fov, rl = 0.0, bd = smoothstep(0.12, 0.65, at(30, 2).y);   // in a build the near cameras close in on the red bar and the desk
  if (uView < 0.5) { ro = vec3(0.6 * sin(uTime * 0.05), 1.55, mix(-9.5 + 0.05 * va, -1.5, bd)); ta = vec3(0.0, mix(4.7, 2.6, bd), 8.0); fov = mix(1.32, 1.7, bd); }
  else if (uView < 1.5) { ro = vec3(sg * 0.9, 0.7, 0.2 + 0.10 * va); ta = ro + vec3(-sg * 0.10, mix(0.80, 0.27, bd), 1.0); fov = mix(0.92, 1.5, bd); rl = sg * 0.10 * (1.0 - bd); }
  else if (uView < 2.5) { ro = mix(vec3(sg * (6.2 - 0.03 * va), 1.2, -7.0 + 0.06 * va), vec3(sg * 2.6, 1.25, 3.6), bd); ta = mix(vec3(-sg * 1.8, 6.2, 8.0), vec3(-sg * 0.15, 2.15, 9.0), bd); fov = mix(1.40, 1.55, bd); }
  else { ro = vec3(sg * 1.3 + 0.2 * sin(uTime * 0.07), 2.15, mix(14.7 - 0.02 * va, 13.4, bd)); ta = vec3(-sg * 0.2, mix(4.0, 2.6, bd), 0.0); fov = 1.05; flip = -1.0; }
  vec3 w = normalize(ta - ro), u = normalize(cross(vec3(0, 1, 0), w)), v = cross(w, u); p = rot(rl) * p; p *= 1.0 - 0.02 * uKick * uDrop;
  vec3 rd = normalize(p.x * u + p.y * v + fov * w), col = vec3(0.0), T = vec3(1.0); float all = at(31, 1).w;
  // The room: haze in the colour of the song behind the steel, white-gold after a drop, black in a build, almost nothing in silence.
  float warm = gold = smoothstep(0.25, 0.60, uDrop), air = (0.11 + 0.07 * uEnergy + 0.03 * uSlow * sin(uTime * 0.4) + 0.06 * uHold) * (1.0 - 0.88 * uQuiet) * (1.0 - smoothstep(0.12, 0.42, uBuild)); vec3 room = mix(at(30, 1).rgb * air, vec3(1.0, 0.52, 0.2) * 0.10 * all, warm);
  vec4 rb = at(9, 0), rl9 = at(9, 1); room += vec3(1.0, 0.03, 0.015) * 0.16 * rl9.w * rl9.z * smoothstep(0.38, 0.60, at(30, 2).y);
  for (int b = 0; b < 3; b++) {
    Hit h; h.t = 70.0; h.kind = 0; h.j = -1;
    if (rd.y < 0.0) { float t = -ro.y / rd.y; if (t < h.t) { h.t = t; h.kind = 1; h.n = vec3(0, 1, 0); } }
    for (int j = 0; j < 28; j++) frame(ro, rd, j, h);
    { vec3 c = vec3(0.0, 0.52, 9.0), e = vec3(1.5, 0.52, 0.42), m = 1.0 / rd, k = abs(m) * e, a = -m * (ro - c) - k, z = -m * (ro - c) + k; float t1 = max(max(a.x, a.y), a.z), t2 = min(min(z.x, z.y), z.z);   // the desk
      if (t1 < t2 && t1 > 0.0 && t1 < h.t) { h.t = t1; h.kind = 4; h.n = a.x > a.y && a.x > a.z ? vec3(-sign(rd.x), 0, 0) : a.y > a.z ? vec3(0, -sign(rd.y), 0) : vec3(0, 0, -sign(rd.z)); }
      float t = (9.75 - ro.z) / rd.z; if (t > 0.0 && t < h.t) { vec3 q = ro + rd * t; if (q.y < 2.0 && abs(q.x) < 0.6 && body(q.xy) < 0.0) { h.t = t; h.kind = 6; } } }
    { float t = (sign(rd.x) * 10.4 - ro.x) / rd.x, z = ro.z + rd.z * t + 13.0, y = ro.y + rd.y * t, c = fract(z / 3.0), id = floor(z / 3.0); if (t > 0.01 && t < h.t && z > 0.0 && z < 39.0 && y < 14.0) { h.t = t; h.kind = c > 0.025 && y > 0.15 ? 7 : 6; float tw = (mod(id, 2.0) - 0.5) * 0.07; h.n = normalize(vec3(-sign(rd.x), 0.03, tw)); } }   // walls of tall mirrors
    float tEnd = h.t; vec3 P = ro + rd * tEnd, vol = vec3(0.0), pool = vec3(0.0);
    for (int j = 0; j < 28; j++) {
      vec4 A = at(j, 0), B = at(j, 1), C = at(j, 4); vec3 X, E, N; axes(C, X, E, N);
      if (b == 0 && abs((ro.x - A.x) * rd.z - (ro.z - A.z) * rd.x) < 2.1 * length(rd.xz)) for (int k = 0; k < 2; k++) {   // two steel cables per frame
        vec3 g = A.xyz + (k == 0 ? -2.0 : 2.0) * X - 0.45 * E * max(C.x * C.z, 0.0); vec2 c = ro.xz - g.xz; float t = -dot(c, rd.xz) / dot(rd.xz, rd.xz), y = ro.y + t * rd.y;
        if (t > 0.0 && t < tEnd && y > g.y) { float px = t / uRes.y / fov * 2.0, d = length(c + t * rd.xz); vol += 0.05 * all * vec3(1.0, 0.62, 0.3) * smoothstep(0.012 + px, 0.012, d) * min(1.0, 0.024 / px) * exp(-0.12 * (y - g.y)); }
      }
      if (B.z < 0.012) continue; vec3 c = ro - A.xyz, o = vec3(dot(c, X), dot(c, E), dot(c, N)), d = vec3(dot(rd, X), dot(rd, E), dot(rd, N)), lc = lamp(B.z * 0.55, B.w) * B.z;
      float t = clamp(-o.z / (abs(d.z) < 1e-4 ? 1e-4 : d.z), 0.0, tEnd); vec3 q = o + d * t; q.y -= 0.15;
      if (q.y > 0.0) {
        float wd = 0.10 + 0.05 * q.y, g = exp(-q.z * q.z / (wd * wd)); if (g > 0.003) {
          float x0 = q.x / (1.0 + B.y * q.y), l = (x0 / H * 0.5 + 0.5) * NL, f = l - floor(l) - 0.5, id = floor(l), s = 0.17 + 0.012 * q.y, nb = id + sign(f), smear = smoothstep(0.35, 1.2, wd * abs(d.x) / max(abs(d.z), 0.05) * 2.4);
          float m0 = mask(id, float(j)), m1 = mask(nb, float(j)), cb = m0 * exp(-f * f / (2.0 * s * s)) + m1 * exp(-(1.0 - abs(f)) * (1.0 - abs(f)) / (2.0 * s * s)); cb = mix(cb, 0.5 * (m0 + m1) * 0.45 * smoothstep(H + 0.10, H - 0.15, abs(x0)), smear);
          float ph = 0.55 + 1.6 * pow(max(dot(E, -rd), 0.0), 4.0); vol += lc * cb * g * ph * wd * 1.77 / sqrt(d.z * d.z + 0.012) * exp(-0.11 * q.y) / (1.0 + 0.10 * q.y) * haze(ro + rd * t) * (b == 0 ? smoothstep(-0.5, 4.0, t) : 1.0);
        }
      }
      if (h.kind == 1) { vec3 r = P - A.xyz; float e = dot(r, E), n = dot(r, N), x0 = dot(r, X) / (1.0 + B.y * e), wd = 0.20 + 0.075 * e; if (e > 0.0) pool += lc * exp(-n * n / (wd * wd)) * smoothstep(H + 0.3, H - 0.3, abs(x0)) * (0.6 + 0.4 * cos((x0 / H * 0.5 + 0.5) * NL * 2.0 * PI + PI)) / (1.0 + 0.2 * e); }
    }
    float fog = exp(-0.022 * tEnd); col += T * vol * 1.6 / (1.0 + 7.5 * all) * mix(0.62, 1.0, max(warm, bd));
    { vec3 k = vec3(0.36, 1.0, 1.0), o = (ro - rb.xyz) * k, d = rd * k; float t = clamp(-dot(o, d) / dot(d, d), 0.0, tEnd); o += d * t; float q = dot(o, o); if (rl9.w > 0.01) col += T * vec3(1.0, 0.028, 0.015) * rl9.w * rl9.z * (0.16 / (0.5 + q) + 0.03 / (0.06 + q)) * haze(ro + rd * t); }   // red haze round the bar
    // Smoke in the whole room, lit from behind the stage.
    col += T * room * 0.55 * (1.0 - fog);
    if (h.kind == 0) { float u = (rd.y - 0.08) / 0.30, n = noise(rd * vec3(3.0, 5.0, 3.0) + vec3(0.05 * uTime, -0.04 * uTime, 0.0)); col += T * room * (0.35 + 2.2 * n * n) * exp(-u * u); break; }
    T *= fog;
    if (h.kind == 3) {
      vec4 B = at(h.j, 1), C = at(h.j, 4); vec3 X, E, N; axes(C, X, E, N); float l = (h.q.x / H * 0.5 + 0.5) * NL, id = floor(l); vec2 q = vec2((l - id - 0.5) * 2.0 * H / NL, h.q.z); float r = length(q) / 0.165, I = B.z * mask(id, float(h.j)), c = max(dot(-rd, E), 0.0);
      float face = smoothstep(1.0, 0.93, r) * (0.86 + 0.14 * cos(38.0 * r)); col += T * lamp(I, B.w) * I * mix(1.9, 1.0, smoothstep(0.35, 1.1, I)) * (face * (0.9 + 5.0 * exp(-5.0 * r * r)) * (0.25 + 0.95 * c * c) + 0.05); col += T * (1.0 - face) * 0.02 * all; break;
    }
    if (h.kind == 6) break;
    if (h.kind == 5) { vec4 B = at(h.j, 1); col += T * lamp(B.z, B.w) * B.z * 0.9; break; }
    if (h.kind == 2) { vec4 B = at(h.j, 1); float skin = 1.0;
      if (h.q.y > 0.02) { float px = 2.0 * h.t / uRes.y / fov, a = abs(fract(h.q.x / 1.25 + 0.5) - 0.5) * 1.25, bolt = length(vec2(abs(abs(fract(h.q.x / 0.625) - 0.5) * 0.625 - 0.26), h.q.y - 0.07)); skin = (0.45 + 2.6 * h.q.y) * (0.85 + 0.3 * noise(h.q.xy * vec2(1.5, 60.0))) * (1.0 - 0.7 * smoothstep(0.008 + px, 0.004, a) * min(1.0, 0.012 / px)) * (1.0 - 0.6 * smoothstep(0.018 + px, 0.012, bolt) * min(1.0, 0.03 / px)); }   // plate seams and bolts
      col += T * skin * (lamp(B.z, B.w) * B.z * 0.11 + vec3(1.0, 0.62, 0.32) * all * 0.07 * (0.4 + 0.6 * max(-h.n.y, 0.0)) + room * (0.05 + 0.40 * pow(1.0 - abs(dot(h.n, rd)), 2.0))); vec3 rv = rb.xyz - P; col += T * vec3(1.0, 0.03, 0.015) * rl9.w * rl9.z * 1.6 * max(dot(normalize(rv), h.n) * 0.8 + 0.2, 0.0) / (1.0 + 0.16 * dot(rv, rv)); T *= vec3(0.62, 0.56, 0.50); }
    else if (h.kind == 7) { T *= mix(vec3(0.62, 0.56, 0.50), vec3(1.0), smoothstep(3.0, 17.0, abs(P.z - 6.0))); }   // far away the mirrors melt into the haze
    else if (h.kind == 4) { col += T * vec3(1.0, 0.6, 0.25) * 0.8 * all * smoothstep(0.03, 0.0, abs(P.y - 0.97)) + T * vec3(1.0, 0.03, 0.015) * 0.7 * rl9.w * smoothstep(0.03, 0.0, abs(P.y - 0.97)); T *= 0.28; }
    else { vec2 q = P.xz; float n = noise(q * vec2(1.3, 0.7)) - 0.5, m = noise(q * 7.0) - 0.5; float cs = max(-rd.y, 0.0); col += T * pool * 0.045; h.n = normalize(vec3(0.006 * n + 0.002 * m, 1.0, 0.008 * n)); T *= 0.34 + 0.56 * pow(1.0 - cs, 4.0); }
    ro = P + h.n * 0.01; rd = reflect(rd, h.n); if (max(T.r, T.b) < 0.05) break;
  }
  oCol = vec4(max(col, 0.0), 0.0);
}
