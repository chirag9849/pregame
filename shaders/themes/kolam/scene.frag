// name: Kolam, one line
// views: 4
// sim: 512 168
// points: 209880
// mode: triangles
// The floor: black polished stone, a field of rice-powder dots, the thread of powder and light as far as it is drawn, and the glow it throws. sim.frag thinks, points.vert draws what stands up.
in vec2 vUv; out vec4 oCol;
// ---- shared by sim, scene and points: the state table (row 0 of uSim) and the thread as a smooth curve ----
vec4 T(int x, int y) { return texelFetch(uSim, ivec2(x, y), 0); }
// thread at order o (0..N, one unit = a quarter turn round a dot): place on the dot grid, direction, over (+1) or under (-1)
void thread(float o, int N, out vec2 p, out vec2 d, out float over) {
  o = mod(o, float(N)); int i = int(o); float t = o - float(i); i = i % N; vec4 a = T(i, 3), b = T((i + 1) % N, 3); float l = length(a.xy - b.xy) * 1.15;
  vec2 u = vec2(cos(a.z), sin(a.z)) * l, v = vec2(cos(b.z), sin(b.z)) * l; float t2 = t * t, t3 = t2 * t;
  p = (2.0 * t3 - 3.0 * t2 + 1.0) * a.xy + (t3 - 2.0 * t2 + t) * u + (3.0 * t2 - 2.0 * t3) * b.xy + (t3 - t2) * v;
  d = (6.0 * t2 - 6.0 * t) * (a.xy - b.xy) + (3.0 * t2 - 4.0 * t + 1.0) * u + (3.0 * t2 - 2.0 * t) * v; over = mix(a.w, b.w, t * t * (3.0 - 2.0 * t));
}
const float WR = 3.2, PITCH = 6.7;   // radius of the drawing and distance to the next one, in metres
// the wall of kolams: square ones stand in rows, diamonds on a grid turned by an eighth, so that both close up
const float P2 = 4.95;
bool dia() { int s = int(T(0, 0).y); return s == 2 || s == 4; }
vec2 centre(vec2 id) { return dia() ? rot(-PI * 0.25) * (id * P2) : id * PITCH; }
vec2 cell(vec2 h, out float edge) { vec2 q = dia() ? rot(PI * 0.25) * h / P2 : h / PITCH, id = floor(q + 0.5); q = abs(q - id); edge = 0.5 - max(q.x, q.y); return id; }
// ---- shared by scene and points: colours ----
void inks(out vec3 A, out vec3 B) {   // while it is drawn: one powder and one strong colour, another pair for every kolam
  float h = T(8, 0).y * 4.0; A = h < 1.0 ? vec3(1.0, 0.47, 0.12) : h < 2.0 ? vec3(1.0, 0.78, 0.50) : h < 3.0 ? vec3(0.62, 0.74, 1.0) : vec3(1.0, 0.62, 0.14);
  B = h < 1.0 ? vec3(1.0, 0.05, 0.03) : h < 2.0 ? vec3(1.0, 0.24, 0.02) : h < 3.0 ? vec3(0.16, 0.14, 1.3) : vec3(1.0, 0.05, 0.20);
}
vec3 pig(float i) {   // the four powders of the feast, each one stronger with its own part of the sound
  i = mod(floor(i + 0.01), 4.0); return i < 0.5 ? vec3(1.0, 0.36, 0.02) * (0.8 + 0.5 * uMid) : i < 1.5 ? vec3(1.15, 0.03, 0.07) * (0.8 + 0.6 * uBass) : i < 2.5 ? vec3(1.0, 0.68, 0.06) * (0.75 + 0.5 * uHigh) : vec3(0.24, 0.20, 1.7) * (0.85 + 0.5 * uLevel);
}
float feast() { return smoothstep(0.5, 0.7, T(3, 0).y); }   // 1 from a drop on
vec3 threadInk(float o, float N, vec3 A) {   // the main thread: four colours along it, mirrored like the line
  float Q = N * 0.25, k = mod(o, 2.0 * Q); k = min(k, 2.0 * Q - k) / Q * 4.0 + floor(T(8, 0).y * 40.0); return mix(A, mix(pig(floor(k)), pig(floor(k) + 1.0), smoothstep(0.75, 1.0, fract(k))), feast());
}
vec3 pulseInk() { return mix(pig(T(10, 0).w), vec3(1.0, 0.9, 0.75), 0.15) * 1.25; }
float pigOf(vec2 id) { return mod(id.x + 2.0 * id.y + 40.0 + floor(T(8, 0).y * 40.0), 4.0); }
float answer(vec2 id) {   // the small ones answer a snare: those on the left, those on the right, then all
  vec4 s = T(10, 0); vec3 f = T(5, 0).xyz - T(4, 0).xyz; float side = dot(centre(id) / PITCH, normalize(vec2(f.z, -f.x) + 1e-5)), n = mod(s.z, 3.0);
  return exp(-s.y * 5.5) * smoothstep(0.0, 0.03, s.y) * (n < 0.5 ? smoothstep(-0.1, -0.5, side) : n < 1.5 ? smoothstep(0.1, 0.5, side) : 0.7) * uDrums * (1.0 - uSlow);
}
float ripple(vec2 q) {   // height of the black water: slow swell and a ring for every kick
  float r = length(q); return 0.012 * (noise(q * 1.7 + uTime * 0.25) + 0.5 * noise(q * 4.1 - uTime * 0.4)) + 0.02 * exp(-uKickAge * 2.2) * sin((r - uKickAge * 5.0) * 5.0) * exp(-pow((r - uKickAge * 5.0) * 0.9, 2.0));
}
vec2 slope(vec2 q) { float h = ripple(q); return vec2(ripple(q + vec2(0.03, 0)) - h, ripple(q + vec2(0, 0.03)) - h) / 0.03; }
vec3 halo(vec2 g) { float m = max(abs(g.x), abs(g.y)); return m > 7.3 ? vec3(0) : texture(uSim, ((g + 7.5) / 15.0 * 126.0 + 1.0 + vec2(0, 40)) / vec2(512.0, 168.0)).rgb * smoothstep(7.3, 5.6, m); }
void main() {
  vec4 a = T(0, 0), b = T(1, 0), c = T(2, 0), e = T(3, 0), cp = T(4, 0), ct = T(5, 0), x0 = T(8, 0); int N = max(int(a.z), 4); float ext = max(x0.x, 1.0), sc = WR / ext, Q = float(N) / 4.0;
  vec3 A, B; inks(A, B); vec2 u = (vUv * 2.0 - 1.0) * vec2(uRes.x / uRes.y, 1.0) * cp.w; vec3 f = normalize(ct.xyz - cp.xyz), r = normalize(cross(vec3(0, 1, 0), f)), v = cross(f, r), rd = normalize(f + r * u.x + v * u.y);
  float up = smoothstep(0.02, 0.35, c.y), wet = up; vec3 col = vec3(0);
  float t = -cp.y / min(rd.y, -1e-4); vec2 h = cp.xz + rd.xz * t, hx = dFdx(h), hy = dFdy(h); float foot = max(length(hx), length(hy)), far = exp(-t * 0.045);
  // light in the air round the standing lantern
  vec3 mid = vec3(0, 1.9, 0) - cp.xyz; float z = dot(mid, rd), dd = length(mid - rd * z); col += (A * uFlash * 0.5 + B * (uBack + uTop) * 0.25) * wet * e.y * 0.035 * exp(-dd * dd * 0.30) * smoothstep(2.5, 6.0, length(mid));
  if (rd.y < -0.0005 && t < 90.0) {
    vec4 k9 = T(9, 0), s10 = T(10, 0); float hl = length(h), zr = (hl - s10.x * 15.0) * 0.75, ring = exp(-zr * zr) * exp(-s10.x * 2.5) * uDrums * (1.0 - uSlow); vec2 h0 = h; float rim = 1.0;   // every kick: a ring runs out over the floor, bends the lines and lights them
    h -= h / max(hl, 0.3) * ring * 0.42 * smoothstep(0.0, 1.0, hl); h *= 1.0 - 0.045 * k9.x;
    float edge; vec2 id = cell(h, edge), l = h - centre(id); bool main_ = dot(id, id) < 0.5; float hs = hash(id + 3.0), rr = length(centre(id)) / PITCH;
    float an = main_ ? e.w : floor(hs * 4.0) * PI * 0.5; mat2 M = rot(an); vec2 g = M * l / sc, gx = M * hx / sc, gy = M * hy / sc; float gf = foot / sc;
    // how much of this drawing is alight: the middle one while it lies on the floor, all the others in one wave from the drop
    float wave_ = (b.w > 2.5 ? 99.0 : e.z) * 13.0 - rr * PITCH, field = b.w > 1.5 ? e.y * step(0.6, e.y) * max(0.30, smoothstep(0.0, 3.0, wave_) * (0.42 + 1.5 * exp(-max(wave_, 0.0) * 0.12))) * (b.w > 2.5 ? exp(-e.z) : 1.0) : 0.0;
    // before that they are drawn too, one after the other, always a little behind the middle one
    float st = rr < 1.2 ? 0.03 + 0.20 * hs : 0.12 + 0.30 * hs, qn = b.w > 0.5 && b.w < 1.5 && !main_ ? clamp((b.z / Q - st) / (0.90 - st), 0.0, 1.0) : 1.0; if (b.w < 1.5 && !main_ && qn > 0.0 && b.w > 0.5) field = 0.50; qn *= Q; rim = length(g) / ext - 1.28 * pow(1.0 - qn / Q, 1.8); float sn = main_ ? 0.0 : answer(id),   // the neighbours close from the rim inwards, like a wreath
      fe = feast(); vec3 Cn = main_ ? A : mix(A, pig(pigOf(id)), 0.45 + 0.55 * fe), pI = pulseInk();
    float amt = main_ ? 1.0 - 0.93 * up : field * (b.w > 1.5 ? mix(0.85, uView > 0.5 && uView < 1.5 ? 0.45 : 0.65, uDrums) : 1.0) * (1.0 + 2.6 * sn);
    float grain = mix(0.75 + 0.5 * noise(h * 90.0), 1.0, smoothstep(0.002, 0.02, foot)), stone = 0.6 + 0.8 * fbm(h * 2.3), dust = (0.35 + 0.65 * noise(h * 3.1)) * pow(noise(h * 57.0) * noise(h * 140.0 + 9.0), 2.0) * 2.6;
    h = h0; vec3 glow = halo(g) * amt * (main_ ? 1.0 : 0.6 * qn / Q * smoothstep(0.0, 0.10, edge)), gm = vec3(0); if (!main_) gm = halo(rot(e.w) * h / sc) * (1.0 - 0.93 * up);   // the middle one shines past its own square
    col += (Cn * glow.x + B * glow.y + pI * glow.z * 0.7 + A * gm.x + B * gm.y + pI * gm.z * 0.7) * (0.028 * stone + 0.13 * dust) * far;
    vec2 d0 = floor(g + 0.5), q = g - d0; int ix = (int(d0.x) + 7) * 4, iy = int(d0.y) + 15;
    if (max(abs(d0.x), abs(d0.y)) < 7.5 && T(ix, iy).x > -0.5) {
      float dw = 0.075, w2 = dw * dw + gf * gf; col += vec3(0.95, 0.92, 0.85) * (main_ ? 0.16 + 0.25 * min(glow.x + glow.y, 2.0) : 0.11 + 0.1 * field) * (1.0 - wet * 0.85 * float(main_)) * exp(-dot(q, q) / w2) * dw * dw / w2 * grain * far;   // the dot
      if (amt > 0.004) for (int k = 0; k < 4; k++) {
        float o = T(ix + k, iy).x; vec4 s0 = T(int(o), 4), s1 = T((int(o) + 1) % N, 4); vec2 p0, d; float ov, best = 9.0, bt = 0.0; vec2 bn = vec2(1, 0); thread(o, N, p0, d, ov);
        int J = foot > 0.012 ? 3 : 6; for (int j = 1; j <= J; j++) { vec2 p1; thread(o + float(j) / float(J) - (j == J ? 0.0005 : 0.0), N, p1, d, ov); vec2 ba = p1 - p0, pa = g - p0; float s = clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0); vec2 n = pa - ba * s; float dd2 = dot(n, n); if (dd2 < best) { best = dd2; bt = (float(j - 1) + s) / float(J); bn = vec2(-ba.y, ba.x); } p0 = p1; }
        bn = normalize(bn); float pxw = length(vec2(dot(bn, gx), dot(bn, gy))) * 0.7, ds = sqrt(best), oo = o + bt, on = 1.0;
        if (b.w < 1.5) { float kq = mod(oo, 2.0 * Q); kq = min(kq, 2.0 * Q - kq); on = main_ ? max(smoothstep(0.0, 0.06, b.x - oo), smoothstep(0.0, 0.06, b.z - kq)) : smoothstep(-0.02, 0.02, rim); }
        if (on < 0.001) continue; vec3 li = mix(s0.xyz, s1.xyz, bt); if (!main_) li.xy = mix(li.xy, vec2(0.40, 0.08) * step(0.001, li.x + li.y), 0.75 - 0.35 * fe);   // the wide field glows steadily, so that the whole picture never flashes with the lamps
        li.x += (main_ ? 1.3 : 0.7) * ring; if (!main_ && b.w < 1.5) li.x += 1.0 * exp(-max(rim, 0.0) * 9.0) * step(qn, Q * 0.99); if (!main_) li.x += 0.8 * sn;
        float wd = 0.062 * (0.85 + 0.3 * noise(g * 6.0)), W = sqrt(wd * wd + pxw * pxw), body = exp(-ds * ds / (W * W)) * wd / W;
        float gr = hash(floor(h * 260.0)), scat = smoothstep(0.0, 0.25, exp(-ds * ds / (wd * wd * 2.6)) - gr) * (0.5 + hash(floor(h * 260.0) + 7.0)); float near = 1.0 - smoothstep(0.0012, 0.005, foot); body = mix(body, scat * 0.95, near);
        float core = 0.022, C = sqrt(core * core + pxw * pxw), thr = exp(-ds * ds / (C * C)) * core / C;   // the thread of light inside the powder
        vec3 em = (main_ ? threadInk(oo, float(N), A) : Cn) * li.x + B * li.y + pI * li.z * (main_ ? 1.0 : 0.45); col += amt * on * mix(far, 1.0, 0.4) * (body * (em * 0.9 + 0.035 * vec3(0.95, 0.92, 0.85) * (1.0 + 2.0 * float(main_))) * grain + thr * em * 2.2);
      }
    }
    // black water under the lantern: its light comes back broken by the ripples
    if (wet > 0.0) { vec2 s = slope(h) * exp(-t * 0.03); vec3 n = normalize(vec3(-s.x, 1.0, -s.y)), rf = reflect(rd, n), P = vec3(h.x, 0, h.y), m2 = vec3(0, 1.9, 0) - P; float zz = max(dot(m2, rf), 0.0), q2 = length((m2 - rf * zz) * vec3(1.0, 0.7, 1.0)); col += (A * uFlash + B * (uBack + uTop) * 0.5) * wet * (0.15 + e.y) * 0.05 * exp(-q2 * q2 * 0.9) * far; }
  }
  float focus = length(ct.xyz - cp.xyz), blur = uView > 1.5 && uView < 2.5 ? clamp(abs(1.0 / max(t, 0.05) - 1.0 / focus) * 1.1 - 0.12, 0.0, 0.8) * step(rd.y, 0.0) : 0.0;
  oCol = vec4(col, blur * (1.0 - up));
}
