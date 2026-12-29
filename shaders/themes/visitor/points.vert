// Every dot of the hologram. Dots 0..54% lie on scan lines of the shape, 54..84% are hair (or more of the shape when it is not a face), the rest is dust.
// shapes: 0 face, 1 hand, 2 planet, 3 two clapping hands. Between two shapes the dots fly a curved way of their own.
out vec3 vC;
vec4 S(int i) { return texelFetch(uSim, ivec2(i, 0), 0); }
const vec3 C = vec3(0.0, 0.1, 0.0), ICE = vec3(0.70, 0.92, 1.0), ROSE = vec3(1.0, 0.16, 0.55);
vec3 holo(float i) { return i * mix(vec3(0.04, 0.30, 1.0), ICE, smoothstep(0.0, 0.9, i)); }
vec2 uvOf(vec3 d) { float th = atan(abs(d.x), d.z) / PI, ph = asin(clamp(d.y, -1.0, 1.0)); return vec2((-0.45 + sqrt(0.2025 + 2.2 * th)) / 1.1, clamp((ph + 1.35) / 2.85, 0.003, 1.0)); }
float map(vec3 p) { vec3 q = p - C; float l = length(q); return l - texture(uSim, uvOf(q / l)).r; }
float smin(float a, float b, float k) { float h = max(k - abs(a - b), 0.0) / k; return min(a, b) - h * h * k * 0.25; }
float neck(vec3 p) { vec3 a = vec3(0.0, -0.50, -0.20), b = vec3(0.0, -2.0, -0.36), d = b - a; float h = clamp(dot(p - a, d) / dot(d, d), 0.0, 1.0); return length((p - a - h * d) * vec3(1.0, 1.0, 0.95)) - 0.30 - 0.30 * smoothstep(0.45, 1.0, h); }
vec4 r; float side, ks, held, life; mat3 turn; vec3 ri; vec4 L0, L1, K8;
float cutN(float y) { return floor((y + 1.5) * 4.6); }
float cut(float y) { float h = hash(cutN(y) * 3.7 + K8.x * 0.173); return K8.z * (h < 0.5 ? -1.0 : 1.0) * (0.05 + 0.25 * abs(h - 0.5)) * smoothstep(-1.45, -1.0, y); }   // on some kicks the head stands apart in slices
// ---- shapes made of bones: a, b with the radius in w
vec4 A[21], B[21]; bool first[22]; int nb; float melt;
void bone(vec3 a, vec3 b, float ra, float rb) { A[nb] = vec4(a, ra); B[nb] = vec4(b, rb); nb++; }
float bones(vec3 p) {   // the bones of one finger share their joints, so they only touch; whole fingers melt into the palm
  float d = 9.0, g = 9.0; for (int i = 0; i < nb; i++) { vec3 k = B[i].xyz - A[i].xyz, w = p - A[i].xyz; float h = clamp(dot(w, k) / dot(k, k), 0.0, 1.0), e = length(w - h * k) - mix(A[i].w, B[i].w, h); if (first[i]) { d = smin(d, g, melt); g = e; } else g = smin(g, e, i < 5 ? 0.11 : 0.012); } return smin(d, g, melt); }
void hand(float close, float apart) {   // an open right hand, palm to us. close: fingers straight and together, apart: spread wide
  nb = 0; melt = 0.075; first[nb] = true; bone(vec3(0.05, -1.95, -0.10), vec3(0.0, -1.02, 0.0), 0.255, 0.180);
  for (int i = 0; i < 4; i++) { float x = float(i) - 1.5; first[nb] = i == 0; bone(vec3(x * 0.075, -0.95, 0.0), vec3(x * 0.185, -0.10 - 0.032 * x * x - 0.02 * float(i), 0.02 - 0.012 * x * x), 0.150, 0.106); }
  for (int i = 0; i < 4; i++) { float f = float(i), x = f - 1.5, spread = x * mix(0.105, 0.17, apart) * (1.0 - 0.15 * close) + 0.02, a = mix(0.10 + 0.10 * sin(uTime * 0.55 + f * 0.75) + 0.04 * f, 0.03, max(close, apart)); vec3 q = vec3(x * 0.185, -0.10 - 0.032 * x * x - 0.02 * f, 0.02 - 0.012 * x * x);
    float L = i == 0 ? 0.40 : i == 1 ? 0.46 : i == 2 ? 0.42 : 0.32, wd = i == 3 ? 0.080 : 0.092;
    first[nb] = true; for (int j = 0; j < 3; j++) { vec3 n = q + L * vec3(sin(spread) * cos(a), cos(spread) * cos(a), sin(a)); bone(q, n, wd, wd * 0.90); first[nb] = false; q = n; L *= 0.70; wd *= 0.90; a += (0.10 + a) * (1.0 - 0.7 * close); } }
  float t = 0.10 * sin(uTime * 0.5 + 1.0) - 0.16 * close + 0.10 * apart; vec3 k0 = vec3(-0.10, -0.88, 0.05), k1 = vec3(-0.38, -0.52, 0.16), k2 = vec3(-0.60 - t * 0.6, -0.20, 0.22), k3 = vec3(-0.71 - t, 0.07, 0.22);
  first[nb] = true; bone(k0, k1, 0.165, 0.112); first[nb] = false; bone(k1, k2, 0.112, 0.092); first[nb] = false; bone(k2, k3, 0.092, 0.074);
}
// two giant hands on their elbows: they clap on two and four and fly open on one and three; in slow songs they hold the light between them
float clap() { float q = fract(uBeatPhase / 2.0), c = pow(smoothstep(0.16, 0.50, q), 2.2) * (1.0 - smoothstep(0.55, 0.98, q)); return uDrums > 0.5 && uSlow < 0.5 ? c : 0.42 + 0.08 * sin(uTime * 0.5); }
// where dot r sits on a shape: place, its light, and how far it may stray
void shape(float k, vec3 eyeDir, vec3 cam, out vec3 p, out vec3 c, bool hair) {
  float lampK = ks > 0.0 ? L0.z : L0.w, lampR = ks > 0.0 ? L0.w : L0.z; vec3 K = normalize(vec3(-0.80 * ks, 0.55, 0.45)), R = normalize(vec3(0.92 * ks, 0.25, -0.22)), n; float rimk = 1.0, see = 1.0, own = 1.0, sh = 1.0, core = 0.0;
  if (k < 0.5) {
    vec3 cl = (cam) * turn;
    if (hair) {   // strands from the hair line over the skull, then on behind it like hair under water
      float id = floor(r.x * 1400.0), t = r.y, h = hash(id), ps = (hash(id + 0.5) * 2.0 - 1.0) * 2.35; vec3 ax = normalize(vec3(0.0, 0.05, -1.0)), sd = normalize(vec3(sin(ps), cos(ps), 0.05)); float start = mix(2.02, 1.45, smoothstep(0.7, 2.2, abs(ps))) + 0.22 * exp(-pow((abs(ps) - 1.45) * 2.6, 2.0)), off = 0.50 + 0.95 * h, al = start - t * 2.6; vec3 D; float R0;
      float a = max(al, off); D = normalize(ax * cos(a) + (sd - ax * dot(sd, ax)) * sin(a)); R0 = texture(uSim, uvOf(D)).r * (1.004 + 0.09 * h * sat(t * 2.0)); p = C + D * R0; n = D; vec3 tg = normalize(ax * sin(a) - (sd - ax * dot(sd, ax)) * cos(a));
      if (al < off) { float x = (off - al) * (0.9 + 0.5 * h); p += tg * x * vec3(0.8, 0.8, 1.0) + vec3(0.10 * sin(x * 2.6 - uTime * 0.7 + id * 0.02), -0.42 * x + 0.12 * sin(x * 2.2 - uTime * 0.5 + h * 3.0), 0.0) * x; own *= exp(-x * 1.1); }
      own *= smoothstep(0.0, 0.06, t) * (0.35 + 0.9 * h * h); vec3 v = normalize(cl - p); float q = 0.08; for (int i = 0; i < 8; i++) { if (map(p + v * q) < -0.012) { see = 0.0; break; } q += 0.13; }
      own *= 0.75;
    } else {
      float row = floor(r.x * 190.0) / 190.0, y = mix(-1.0, 1.18, row); float th = (r.y * 2.0 - 1.0); th = PI * 0.80 * (0.75 * th + 0.25 * th * th * th); // on a scan line: find the skin at this height
      float ph = asin(clamp((y - C.y) / 1.05, -0.98, 0.98)); vec3 D; for (int i = 0; i < 5; i++) { D = vec3(sin(th) * cos(ph), sin(ph), cos(th) * cos(ph)); float q = texture(uSim, uvOf(D)).r; ph = mix(ph, asin(clamp((y - C.y) / q, -0.98, 0.98)), 0.7); }
      vec4 m = texture(uSim, uvOf(D)); p = C + D * m.r; own *= smoothstep(0.012, 0.004, abs(p.y - y)) * smoothstep(-0.03, 0.02, neck(p)); float s = D.x < 0.0 ? -1.0 : 1.0; vec3 E = vec3(D.x * s, D.yz), T = normalize(vec3(E.z, 0.0, -E.x) + vec3(1e-5, 0, 0)), U = cross(E, T); n = E * sqrt(max(1.0 - dot(m.ba, m.ba), 0.0)) + T * m.b + U * m.a; n.x *= s;
      vec3 v = normalize(cl - p); if (dot(n, v) < 0.02) see = 0.0; float q = 0.05; for (int i = 0; i < 9; i++) { if (map(p + n * 0.012 + v * q) < 0.0) { see = 0.0; break; } q += 0.06; }
      vec3 L = K * turn; q = 0.06; for (int i = 0; i < 7; i++) { sh = min(sh, sat(8.0 * map(p + n * 0.02 + L * q) / q + 0.15)); q += 0.10; }
      if (dot(p - C, vec3(0.0, 0.62, -0.785)) + 0.20 * smoothstep(0.42, 0.66, abs(p.x)) > -0.10) own *= 0.25; if (m.g > 0.0 && m.g < 0.55) own *= 1.0 - m.g; if (m.g < -0.3) own *= 1.0 - 0.7 * S(0).x; own *= smoothstep(-1.02, -0.80, p.y + 0.45 * smoothstep(0.3, 0.75, p.z));
      own *= 0.8;
    }
    if (!hair && r.w < 0.16) { float y = mix(-1.95, -0.72, floor(r.x * 110.0) / 110.0), a = r.y * 6.2832; vec3 ax = vec3(0.0, y, -0.20 - 0.16 * (-0.5 - y) / 1.5); n = vec3(cos(a), 0.0, sin(a)); p = ax + n * 0.30; p -= n * neck(p); p -= n * neck(p); own = 0.9 * smoothstep(-2.0, -1.0, y + 0.5 * (r.z - 0.5)) * smoothstep(0.0, 0.10, map(p + n * 0.08)); sh = 1.0; see = dot(n, normalize(cl - p)) > 0.0 && map(p) > -0.01 ? 1.0 : 0.0; vec3 v = normalize(cl - p); float q = 0.08; for (int i = 0; i < 8; i++) { if (map(p + v * q) < 0.0) see = 0.0; q += 0.10; } p.xz += n.xz * smoothstep(-1.2, -1.9, y) * r.z * 0.35; vec3 L = K * turn; if (map(p + L * 0.25) < 0.0) sh = 0.15; }
    if (K8.w < 5.0) { float x = K8.w - p.y; own *= 1.0 + 3.0 * exp(-x * x * 300.0); }
    float y0 = p.y; p = turn * p - ri * cut(y0); n = turn * n;
  } else if (k > 1.5 && k < 2.5) {
    if (r.z < 0.62) { float y = floor(r.x * 170.0) / 170.0 * 2.0 - 1.0, a = r.y * 6.2832 + uTime * 0.06; float w = sqrt(max(1.0 - y * y, 0.0)); n = vec3(cos(a) * w, y, sin(a) * w); n.xy *= rot(0.35 * side); vec3 g = vec3(cos(r.y * 6.2832) * w, y, sin(r.y * 6.2832) * w); float f = fbm(g * 2.3 + 7.0 * S(1).z); own = 0.7 + 3.2 * smoothstep(0.44, 0.60, f) + 1.5 * smoothstep(0.03, 0.0, abs(f - 0.5)); p = n * 1.08; see = dot(n, eyeDir) > 0.03 ? 1.0 : 0.0; }
    else { float q = floor(r.x * 34.0) / 34.0, rad = 1.42 + 0.85 * q, a = r.y * 6.2832 + uTime * 0.22 / rad; p = vec3(cos(a) * rad, 0.008 * (r.w - 0.5), sin(a) * rad); p.yz *= rot(0.52); p.xy *= rot(0.35 * side); n = K; own = (0.25 + 0.9 * hash(q * 91.0)) * step(0.12, abs(q - 0.55)) * 0.75; float b = dot(p, eyeDir); if (b < 0.0 && length(p - eyeDir * b) < 1.08) see = 0.0; float s = dot(p, K); if (s < 0.0 && length(p - K * s) < 1.08) own *= 0.12; }
    p.y += 0.05;
  } else {
    float cl = k < 1.5 ? 0.0 : clap(), beat1 = k < 1.5 ? 0.10 * uKick * (1.0 - uSlow) : (1.0 - 0.45 * smoothstep(0.0, 0.5, cl)) * uDrums; hand(k < 1.5 ? 0.0 : cl, beat1);
    float tot = 0.0; for (int i = 0; i < nb; i++) tot += (length(B[i].xyz - A[i].xyz) + 0.05) * (A[i].w + B[i].w); float pick = r.z * tot; int j = 0; for (; j < nb - 1; j++) { pick -= (length(B[j].xyz - A[j].xyz) + 0.05) * (A[j].w + B[j].w); if (pick < 0.0) break; }
    vec3 a = A[j].xyz, b = B[j].xyz, ax = normalize(b - a), s = normalize(cross(ax, abs(ax.x) > 0.7 ? vec3(0, 1, 0) : vec3(1, 0, 0))), q = cross(ax, s); float h = r.x * 1.3 - 0.15, g = r.y * 6.2832; vec3 o = s * cos(g) + q * sin(g); p = mix(a, b, clamp(h, 0.0, 1.0)) + (o * sqrt(max(1.0 - pow(max(abs(h - 0.5) - 0.5, 0.0) / 0.15, 2.0), 0.0)) + ax * sign(h - 0.5) * max(abs(h - 0.5) - 0.5, 0.0) / 0.15) * mix(A[j].w, B[j].w, clamp(h, 0.0, 1.0));
    float N = k < 1.5 ? 74.0 : 62.0; own *= smoothstep(-0.045, -0.015, bones(p)); p.y = floor(p.y * N + 0.5) / N; vec2 e = vec2(0.004, 0.0);
    for (int i = 0; i < 3; i++) { float d = bones(p); n = vec3(bones(p + e.xyy) - d, bones(p + e.yxy) - d, bones(p + e.yyx) - d) / e.x; vec2 f = n.xz; if (i < 2 || dot(f, f) > 0.05) p.xz -= f * d / max(dot(f, f), 0.25); }
    n = normalize(n); if (abs(bones(p)) > 0.02) own = 0.0;
    if (k < 1.5) { p *= 1.12; p.y += 0.12; p.xz *= rot(side * (0.30 + 0.25 * sin(uTime * 0.13))); n.xz *= rot(side * (0.30 + 0.25 * sin(uTime * 0.13))); p.y += 0.05; own *= smoothstep(-1.6, -1.0, p.y); } else {   // turn the palm inward, then swing the arm around its elbow
      float s = r.w < 0.5 ? -1.0 : 1.0, m = mix(0.38, s < 0.0 ? 0.75 : 1.25, cl), z = mix(-0.13, 0.285, cl); p.y += 0.25; p.xz *= rot(-m); n.xz *= rot(-m); p.y += 2.2; if (s < 0.0) { z += 0.17 * sqrt(cl); p.y -= 0.24; } else { z += 0.07 * sqrt(cl); p.y += 0.06; } p.xy *= rot(z); n.xy *= rot(z); p.y -= 2.2; p.x += 0.86; p.x *= s; n.x *= s; own *= smoothstep(-1.75, -1.1, p.y);
      vec3 w = vec3(0.0, 0.12, 0.10) - p; float l = length(w), q = fract(uBeatPhase / 2.0); core = sat(dot(n, w / l) * 0.8 + 0.2) / (0.25 + l * l) * (uDrums > 0.5 && uSlow < 0.5 ? 0.16 + 0.9 * (q > 0.5 ? exp(-(q - 0.5) * 6.0) : 0.0) : 0.30 + 0.4 * held); }
    see = dot(n, eyeDir) > 0.0 ? 1.0 : 0.0; own *= k < 1.5 ? 1.5 : 2.0;
  }
  if (k < 0.5 && !hair) { vec3 h = p * turn; if (h.z > 0.5) rimk = smoothstep(0.07, 0.17, length(vec2(h.x, max(abs(h.y + 0.36) - 0.06, 0.0)))); }
  float key = pow(sat(dot(n, K) * 0.85 + 0.15), 1.2) * sh, rim = pow(sat(dot(n, R)), 1.6) * rimk, edge = pow(1.0 - sat(abs(dot(n, eyeDir))), 2.5);
  if (k > 1.5 && k < 2.5 && r.z > 0.62) key = 0.8;
  float lit = core + key * (life * (0.7 + 0.7 * uDrums) + 0.8 * lampK + 0.45 * L0.y + 0.2 * L0.x) + 0.05 * life + edge * (0.3 * life + 0.8 * L1.y) * (k > 1.5 && k < 2.5 ? 0.2 : 1.0) + 0.5 * L1.x * sat(n.y * 0.7 + 0.3);
  lit *= k < 0.5 ? 1.0 - (uView > 1.5 ? 0.62 : 0.45) * S(0).x * max(S(4).y, L0.x) : 1.0;
  lit = 0.9 * (1.0 - exp(-lit / 0.9)); c = (lit * mix(vec3(0.03, 0.24, 1.0), vec3(0.52, 0.86, 1.0), smoothstep(0.05, 0.95, lit)) * 1.25 + ROSE * rim * (0.45 * life + 0.8 * lampR + 0.6 * L1.y + 1.2 * exp(-uSnareAge * 6.0) * uDrums * (1.0 - uSlow))) * own * see;
}
void main() {
  float id = float(gl_VertexID); r = vec4(hash2(vec2(id, 1.7)), hash2(vec2(id, 9.3))); vec4 s0 = S(0), s1 = S(1), cam = S(2), aim = S(3), s4 = S(4), s5 = S(5); L0 = S(6); L1 = S(7); K8 = S(8); float part = fract(id * 0.61803399); bool hair = part > 0.54;
  side = hash(uViewSeed) > 0.5 ? 1.0 : -1.0; ks = uView > 0.5 && uView < 1.5 ? -side : side; held = max(uHold, max(uHoldLead, uHoldBody)); life = (0.40 + 0.25 * uLevel + 0.45 * held) * (1.0 - 0.55 * uQuiet) * (1.0 - 0.45 * s1.w);
  float cy = cos(s1.x), sy = sin(s1.x), cx = cos(s1.y), sx = sin(s1.y), big = 1.0 + 0.006 * s5.w; vec3 mid = vec3(0.0, 0.03 * sin(uTime * 0.5), 0.0); turn = mat3(cy, 0.0, -sy, 0.0, 1.0, 0.0, sy, 0.0, cy) * mat3(1.0, 0.0, 0.0, 0.0, cx, sx, 0.0, -sx, cx);
  vec3 f = normalize(aim.xyz - cam.xyz), up, toEye = normalize(cam.xyz), p, c; ri = normalize(cross(f, vec3(0, 1, 0))); up = cross(ri, f); float size = 1.0;
  if (part > 0.90) {   // dust in the light
    p = (vec3(r.xy, r.z) - 0.5) * vec3(9.0, 4.2, 7.0); p += vec3(sin(uTime * 0.11 + r.w * 40.0), fract(uTime * 0.012 + r.w) * 1.5 - 0.7, cos(uTime * 0.09 + r.w * 70.0)) * 0.5; p += normalize(p + 1e-3) * s4.y * 0.5 * r.w; float l = length(p); c = holo(0.5) * (0.10 + 0.5 * life + 0.9 * L0.x) * exp(-l * 0.75) * 2.6 * pow(r.w, 4.0) * step(0.35, r.w); size = 0.8 + 1.4 * r.w * r.w;
  } else {
    float m = s0.y; vec3 a, b, ca, cb; for (int i = m < 1.0 ? 0 : 1; i < 2; i++) { shape(i == 0 ? s0.z : s0.w, toEye, cam.xyz, p, c, hair); if (i == 0) { a = p; ca = c; } else { b = p; cb = c; } }
    if (m < 1.0) { float w = smoothstep(0.0, 1.0, sat(m * 1.7 - 0.7 * r.w)), arc = sin(w * PI); p = mix(a, b, w); c = mix(ca, cb, w); vec3 q = p * 1.1 + r.zwx * 0.6 + uTime * 0.1; p.xz *= rot(arc * 1.4 * (0.4 + r.w)); p *= 1.0 + 0.35 * arc * r.x; p += arc * 0.55 * (vec3(noise(q), noise(q + 19.0), noise(q + 41.0)) - 0.5) * 2.0; c += arc * holo(0.35) * (0.2 + 0.8 * life); size += 0.5 * arc; }
    // the build pulls it into a turning cloud and winds it up again; the drop blows a shell off it
    float cl = s4.z * (0.25 + 0.75 * r.w); if (cl > 0.001) { vec3 q = normalize(p + 1e-3); float rad = length(p); p.xz *= rot(cl * (2.5 + 2.0 * r.z) * side + 0.0); p = mix(p, normalize(p + 1e-3) * vec3(1.0, 0.55, 1.0) * (0.55 + 1.9 * sqrt(fract(r.z * 7.3 + r.w * 31.0))), cl * 0.75); c = mix(c, holo(0.35 + 0.5 * L0.x) * (0.4 + r.y), cl * 0.8); }
    float out1 = exp(-uDropAge * 1.1) * step(0.72, r.w) * (1.0 - uSlow); if (uDropAge < 5.0) { p *= 1.0 + 3.5 * (1.0 - exp(-uDropAge * 1.6)) * step(0.72, r.w) * -0.30 * log(1.0 - 0.985 * fract(r.z * 7.3 + r.w * 31.0)) * smoothstep(5.0, 2.0, uDropAge); c += mix(vec3(0.10, 0.40, 1.0), ROSE, step(0.6, r.y)) * out1 * 0.6 * r.x; }
    float loose = held * 0.35 + 0.10 * s4.x; if (r.z > 0.72) { float x = (r.z - 0.72) / 0.28; p += loose * x * vec3(0.35 * sin(p.y * 4.0 + uTime * 0.8), 0.45 * x, 0.35 * cos(p.y * 5.0 + uTime * 0.7)); }   // a long note lets strands drift off
    p *= big * (1.0 + 0.020 * uKick * (1.0 - uSlow)); c *= 0.55 + 0.9 * r.x * r.x + 0.5 * uHat * step(0.93, fract(r.w + floor(uBeat * 2.0) * 0.37));
  }
  p += mid; vec3 v = p - cam.xyz; float z = dot(v, f); vec2 s = vec2(dot(v, ri), dot(v, up)) / (z * cam.w); s = s * rot(-aim.w); vec2 nd = vec2(s.x * uRes.y / uRes.x, s.y);
  c *= smoothstep(-2.06, -1.80, p.y) * smoothstep(0.3, 1.0, z); float px = uRes.y / 1080.0; gl_PointSize = clamp(size * 2.4 * px * (0.75 + 1.1 / (z * cam.w)), 1.6 * px, 7.0 * px);
  if (max(c.r, max(c.g, c.b)) < 0.004 || z < 0.1) nd = vec2(9.0); gl_Position = vec4(nd, 0.0, 1.0); vC = c * 0.62;
}
