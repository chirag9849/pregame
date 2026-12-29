// Everything that leaves the floor, as strips of light: the lantern, its reflection in the water, a wider second shell on a drop, small ones far out, and sparks.
out vec3 vQ; out vec3 vC;   // vQ.x across the strip, y halo share, z kind (0 thread, 1 spark)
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
const int SEG = 280, BIG = SEG * 14 * 6, SHELL = SEG * 8 * 6, NEAR = 2 * (BIG + SHELL), SMALL = SEG * 3 * 6, FAR = 24;
float gOpen = 0.0, gCopy = 0.0, gBase = 0.0; bool gFlat = false; vec4 gc, ge, gg; float gExt; vec3 cam, F, R, U; float gFov;
vec3 shape(float f, float r, float an) {   // where the thread stands: 0 a spire, 1 a hanging globe, 2 an open lotus; from above always a flat flower of twelve petals
  float rad, y, w = gOpen; if (gFlat) { rad = 0.75 + 2.75 * pow(r, 0.9) * (1.0 + 0.26 * w * r); y = 0.25 + 0.7 * r; } else if (f < 0.5) { rad = 0.10 + 2.6 * pow(r, 1.7); y = 0.10 + 4.3 * pow(1.0 - r, 1.25); } else if (f < 1.5) { float t = 0.12 + r * 2.72; rad = 1.65 * sin(t); y = 2.05 + 1.65 * cos(t); } else { rad = 0.25 + 2.7 * pow(r, 0.8) * (1.0 + 0.10 * cos(4.0 * an)); y = 0.12 + 3.3 * r * r * (1.0 + 0.18 * cos(4.0 * an)); rad *= 1.0 + 0.55 * w * r; y *= 1.0 - 0.42 * w * r; }
  if (!gFlat && f < 0.5) { rad *= 1.0 + 0.55 * w * r; y *= 1.0 - 0.20 * w; } else if (!gFlat && f < 1.5) rad *= 1.0 + 0.12 * w;
  return vec3(rad, y, 0);
}
vec3 place(float o, int N, float layer, float lift) {
  vec2 p, d; float ov; thread(o, N, p, d, ov); p /= gExt; float r = min(length(p), 1.12), an = atan(p.y, p.x); an = gBase + mod(an - gBase + PI, 2.0 * PI) - PI; float l = clamp(lift * 1.5 - r * 0.5, 0.0, 1.0); l = lift > 1.0 ? lift : l * l * (3.0 - 2.0 * l);
  vec3 s = mix(shape(gg.w, min(r, 1.0), an), shape(gc.w, min(r, 1.0), an), smoothstep(0.0, 1.0, gg.y)); float k = sin(clamp((uKickAge * 3.2 - r) * 3.0, 0.0, 3.1416)) * exp(-uKickAge * 3.0);
  s.x *= 1.0 + 0.22 * k + 0.05 * ov; s.y += 0.05 * ov; float grow = 1.0;
  if (layer > 0.5) { grow = 1.0 + 0.55 * min(1.0, uDropAge * 1.2) + 0.06 * uKick; s.x *= grow; s.y *= mix(1.0, grow, 0.35); }
  float rad = mix(r * WR, s.x, l), y = s.y * l, an2 = gFlat ? mix(an, an / 3.0 + gCopy * 2.0944, clamp(l, 0.0, 1.0)) : an, a = an2 + (layer > 0.5 ? -1.0 : 1.0) * ge.w + (gFlat ? 0.0 : 0.10 * l * sin(uTime * 0.23 + y)); return vec3(cos(a) * rad, y, sin(a) * rad);
}
vec3 proj(vec3 p) { p -= cam; float z = dot(p, F); return vec3(dot(p, R) / gFov * uRes.y / uRes.x, dot(p, U) / gFov, z); }
vec3 water(vec3 p) { vec3 m = vec3(p.x, -p.y, p.z); float k = cam.y / (cam.y + p.y); vec2 h = mix(cam.xz, m.xz, k); vec2 s = slope(h) * 0.6; m.xz += s * p.y * 1.3; return m; }
void strip(vec3 P, vec3 O, vec3 Q, float side, float width, float mir) {   // P the point, O a little before it, Q a little after, width in metres
  vec3 a = proj(P), b = proj(Q), c = proj(O); vC *= smoothstep(0.12, 0.8, a.z); float z = max(a.z, 0.05); vec2 s = b.xy / max(b.z, 0.05) - c.xy / max(c.z, 0.05); float fl = length(s) * z / max(length(Q - O), 1e-5); vC *= smoothstep(0.04, 0.5, fl); s.x *= uRes.x / uRes.y; s = normalize(s + 1e-6);
  float w = width * min(1.0, 0.35 + 0.2 * a.z) / (gFov * z), m = 1.1 / uRes.y; vC *= min(1.0, w / m); w = max(w, m) * 3.4;
  gl_Position = vec4(a.xy + vec2(-s.y * uRes.y / uRes.x, s.x) * side * w * z, 0, a.z); vQ.x = side * 3.4; vQ.y = mir;
}
void main() {
  int id = gl_VertexID; vec4 a = T(0, 0), b = T(1, 0), cp = T(4, 0), ct = T(5, 0); gc = T(2, 0); ge = T(3, 0); gg = T(7, 0); gOpen = T(9, 0).x; gFlat = uView > 0.5 && uView < 1.5; vec3 pI = pulseInk(); gExt = max(T(8, 0).x, 1.0); int N = max(int(a.z), 4); float Q = float(N) / 4.0;
  cam = cp.xyz; gFov = cp.w; F = normalize(ct.xyz - cam); R = normalize(cross(vec3(0, 1, 0), F)); U = cross(F, R); vec3 A, B; inks(A, B);
  gl_Position = vec4(2, 2, 2, 1); vC = vec3(0); vQ = vec3(0); float lift = gc.y, up = smoothstep(0.02, 0.3, lift);
  int v = id % 6; float e = v == 1 || v == 2 || v == 4 ? 1.0 : 0.0, side = v == 2 || v == 4 || v == 5 ? 1.0 : -1.0;
  if (id < NEAR + SMALL * FAR) {
    if (b.w < 1.5 || up <= 0.0) return; bool big = id < NEAR, one = id < 2 * BIG; int lay = one ? id / BIG : big ? 2 + (id - 2 * BIG) / SHELL : (id - NEAR) / SMALL, k = one ? id % BIG : big ? (id - 2 * BIG) % SHELL : (id - NEAR) % SMALL, sub = one ? 14 : big ? 8 : 3, seg = k / (sub * 6); if (seg >= N) return;
    float o = float(seg) + (float(k / 6 % sub) + e) / float(sub), i0 = floor(o), ft = o - i0; vec4 l0 = T(int(i0) % N, 4), l1 = T((int(i0) + 1) % N, 4); vec3 li = mix(l0.xyz, l1.xyz, ft); vec3 em = threadInk(o, float(N), A) * li.x + B * li.y + pI * li.z * 1.5; bool mir;
    if (gFlat) {   // three thirds of a circle, each the whole line: twelve petals. Nothing behind it, no reflection: a clear flower
      if (!big || lay > 2) return; gCopy = float(lay); vec2 q0, q1; float ov; thread(float(seg) + float(k / 6 % sub) / float(sub), N, q0, q1, ov); gBase = atan(q0.y, q0.x);
      vec3 P = place(o, N, 0.0, lift), P2 = place(o + 0.04, N, 0.0, lift), P0 = place(o + float(N) - 0.04, N, 0.0, lift); vC = em * up * (lay > 0 ? up : 1.0) * 0.8; strip(P, P0, P2, side, 0.015, 0.0); return;
    }
    if (big) {
      mir = (lay & 1) == 1; float shell = lay > 1 ? 1.0 : 0.0; if (shell > 0.5) { if (ge.y < 0.6) return; em = (mix(B, pig(T(8, 0).y * 40.0 + 3.0), feast()) * (0.7 * li.x + li.y) + pI * li.z * 0.6) * 0.30 * smoothstep(0.0, 0.3, uDropAge); }
      vec3 P = place(o, N, shell, lift), P2 = place(o + 0.04, N, shell, lift), P0 = place(o + float(N) - 0.04, N, shell, lift); float dz = dot(P - cam, F), mid = length(cam); em *= mix(1.5, 0.34, smoothstep(mid - 2.2, mid + 2.2, dz));   // near side bright, far side dim: that is what makes it round
      if (mir) { float dep = P.y; P = water(P); P2 = water(P2); P0 = water(P0); em *= 0.50 * exp(-dep * 0.16); }
      vC = em * up; strip(P, P0, P2, side, (shell > 0.5 ? 0.011 : 0.017) * (mir ? 1.6 : 1.0), mir ? 1.0 : 0.0);
    } else {
      if (ge.y < 0.6 || b.w > 2.5) return; mir = (lay & 1) == 1; int c = lay / 2; float an = (float(c) + 0.5) / 12.0 * 6.2832; vec2 id2 = c < 4 ? vec2(c < 2 ? -1 : 1, (c & 1) * 2 - 1) : c < 8 ? (c < 6 ? vec2(c == 4 ? -2 : 2, 0) : vec2(0, c == 6 ? -2 : 2)) : vec2(c < 10 ? -2 : 2, (c & 1) * 4 - 2);
      float sn = answer(id2); em = pig(pigOf(id2)) * (li.x + li.y + 0.3 * li.z) * (1.0 + 2.4 * sn) + pig(pigOf(id2)) * 1.1 * sn; gOpen = 0.9 * sn;
      float t = ge.z - length(centre(id2)) / 13.0, lf = 1.0 - exp(-max(t, 0.0) * 2.5) * cos(max(t, 0.0) * 5.0); if (t <= 0.0) return; vec3 off = centre(id2).xxy * vec3(1, 0, 1), P = place(o, N, 0.0, lf) * 0.8 + off, P2 = place(o + 0.03, N, 0.0, lf) * 0.8 + off;
      if (mir) { P = water(P); P2 = water(P2); em *= 0.45; } vC = em * 0.75 * exp(-length(P - cam) * 0.05) * smoothstep(6.0, 10.0, length(off - cam)); strip(P, P, P2, side, 0.016, mir ? 1.0 : 0.0);
    }
    return;
  }
  // sparks: from the hands that draw, from the pulses, and a fountain off the whole line on the drop
  int s = (id - NEAR - SMALL * FAR) / 6; vec3 rnd = hash3(float(s) * 1.7 + 3.0), P, V; float life, br; vec3 col = A;
  if (s < 700) {
    float per = 0.35 + 0.75 * rnd.x, tt = uTime / per + rnd.y, n = floor(tt), ag = (tt - n) * per; vec3 r2 = hash3(n * 7.13 + float(s)); int hand = s & 3; if (b.w > 1.5 || b.w < 0.5 || hand > 0 && gg.x < 0.5) return;
    float back_ = ag * 1.6 * max(uDrums, 0.4) + 0.05, o = hand == 0 ? b.x - back_ : hand == 1 ? 4.0 * Q - b.z + back_ : hand == 2 ? 2.0 * Q - b.z + back_ : 2.0 * Q + b.z - back_; if ((hand == 0 ? b.x : b.z) < back_) return; P = place(o, N, 0.0, 0.0); float th = r2.x * 6.2832; V = vec3(cos(th) * r2.y * 0.7, 0.5 + 1.5 * r2.z, sin(th) * r2.y * 0.7) * (0.45 + 0.6 * exp(-uKickAge * 5.0) + 0.6 * uBuild);
    P += V * ag - vec3(0, 2.2, 0) * ag * ag; if (P.y < 0.0) return; V.y -= 4.4 * ag; br = (1.0 - ag / per) * (0.5 + 1.2 * exp(-uKickAge * 6.0) + 0.5 * uSlow) * (1.0 - uQuiet) * step(rnd.z, 0.25 + 0.75 * max(uDrums, uBuild)); col = mix(A, B, 0.3 * r2.y);
  } else {
    float ag = uDropAge - 0.25 * rnd.z; if (ag < 0.0 || ag > 4.0 || b.w < 1.5) return; vec3 r2 = hash3(float(s) * 3.1 + 11.0); gCopy = float(s % 3); P = place(rnd.x * float(N), N, 0.0, clamp(rnd.z * 1.2, 0.0, 1.0)); vec3 out_ = normalize(vec3(P.x, 0.0, P.z) + 1e-3); float dr = (1.0 - exp(-ag * 1.5)) / 1.5;
    V = out_ * (1.0 + 4.5 * r2.x) + vec3(0, 2.5 + 6.0 * r2.y * r2.y, 0); P += V * dr; P.y -= 1.6 * ag * ag; V = V * exp(-ag * 1.5) - vec3(0, 3.2 * ag, 0); if (P.y < 0.0) return; br = 1.6 * exp(-ag * 0.9) * smoothstep(1.0, 4.0, dot(P - cam, F)) * (0.6 + 0.4 * sin(ag * 30.0 + rnd.x * 40.0)); col = pig(float(s / 3)) * 1.2;
    if ((s & 3) == 0) { P = water(P); V.y = -V.y; br *= 0.4; }
  }
  vC = col * br; vec3 P2 = P + normalize(V + 1e-4) * (0.02 + 0.022 * length(V)); strip(e > 0.5 ? P2 : P, P, P2, side, 0.0030, 0.0); vQ.z = 1.0; vQ.y = e;
}
