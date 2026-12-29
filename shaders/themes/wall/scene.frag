// name: Behind the wall
// views: 4
// sim: 64 20
// points: 2600
// The projected picture is his own wall: z = 0 is the wall itself, seen from the middle of the room, EYE wall-half-heights away (about 3.2 m). The head sways a little (EY): the wall stays nailed to the picture, all that is behind it shifts. What is pushed in is behind the wall, what comes out stands in the room.
in vec2 vUv; out vec4 oCol;
#define EYE 2.9
#define FL 2.15   // the floor of the hall lies this far under the viewer's eyes
#define MAN 2.0   // people: size against the drawing below, so that they are as tall as real ones
vec4 A, Pt; float Sk, Fl; vec3 HUE, HUE2; vec2 EY; float KB, PL; vec3 SUN;              // the lamps, cooling down slowly: front, left, right, top; streak, flash; Pt.z = an extra beat that lights only part Pt.w of the hall; HUE = the colour of this drop
int L; vec3 H; int N;            // which wall, half size of a block, how many
const vec3 WARM = vec3(1.0, 0.80, 0.56), PALE = vec3(1.0, 0.90, 0.76), WHITE = vec3(0.96, 0.98, 1.0);
vec3 qr(vec4 q, vec3 v) { return v + 2.0 * cross(q.xyz, cross(q.xyz, v) + q.w * v); }
vec4 cj(vec4 q) { return vec4(-q.xyz, q.w); }
ivec2 cell(int i) { int c = L == 0 ? 6 : L == 3 ? 18 : 7; return ivec2(i % c, i / c); }
vec2 home(ivec2 g) {
  vec2 c = vec2(g);
  if (L == 0) return (c - vec2(2.5, 1.5)) * vec2(0.59259, 0.5);
  if (L == 1) return vec2((c.x - ((g.y & 1) == 1 ? 3.0 : 2.5)) * 0.59259, (c.y - 3.0) * 0.285714);
  if (L == 2) return vec2((c.x - 3.0) * 0.534, (c.y - ((g.x & 1) == 1 ? 2.0 : 1.5)) * 0.6166);
  return vec2((c.x - 8.5) * 0.197531, 0.0);
}
vec3 posOf(int i) { return vec3(home(cell(i)), H.z) + texelFetch(uSim, ivec2(i, L * 5), 0).xyz; }
vec4 quatOf(int i) { return texelFetch(uSim, ivec2(i, L * 5 + 4), 0); }
// Ray against one block in its own space: x = way in, y = way out, n = face that is hit.
vec2 slab(vec3 o, vec3 d, out vec3 n) {
  vec3 k = 1.0 / (d + vec3(equal(d, vec3(0))) * 1e-6); vec3 a = -o * k, b = abs(k) * H, t0 = a - b, t1 = a + b; float tn, tf;
  if (L == 2) {
    tn = t0.z; tf = t1.z; n = vec3(0, 0, -sign(d.z));
    for (int j = 0; j < 3; j++) { vec2 m = j == 0 ? vec2(0, 1) : j == 1 ? vec2(0.8660254, 0.5) : vec2(0.8660254, -0.5); float dd = dot(d.xy, m), q = 1.0 / (abs(dd) < 1e-6 ? 1e-6 : dd), u = -dot(o.xy, m) * q, v = abs(q) * H.y; if (u - v > tn) { tn = u - v; n = vec3(-sign(dd) * m, 0); } tf = min(tf, u + v); }
    return vec2(tn, tf);
  }
  tn = max(max(t0.x, t0.y), t0.z); tf = min(min(t1.x, t1.y), t1.z); n = tn == t0.x ? vec3(-sign(d.x), 0, 0) : tn == t0.y ? vec3(0, -sign(d.y), 0) : vec3(0, 0, -sign(d.z)); return vec2(tn, tf);
}
float edgeOf(vec2 l) { if (L == 2) { l = abs(l); return H.y - max(l.y, dot(l, vec2(0.8660254, 0.5))); } vec2 q = H.xy - abs(l); return min(q.x, q.y); }
float sdBlock(vec3 l) { vec2 e = L == 2 ? vec2(-edgeOf(l.xy), -1.0) : abs(l.xy) - H.xy; vec3 q = vec3(e, abs(l.z) - H.z); return length(max(q, 0.0)) + min(max(q.x, max(q.y, q.z)), 0.0); }
// The blocks around the one that is hit, for shadows and dark corners.
vec3 nP[9], nO[9]; vec4 nQ[9]; int nn = 0;
void around(int me) {
  ivec2 g = cell(me), sz = L == 0 ? ivec2(6, 4) : L == 1 ? ivec2(7, 7) : L == 2 ? ivec2(7, 5) : ivec2(18, 1); nn = 0;
  for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { ivec2 q = g + (L == 3 ? ivec2(y * 3 + x, 0) : ivec2(x, y)); if (q == g || q.x < 0 || q.y < 0 || q.x >= sz.x || q.y >= sz.y) continue; int i = q.y * sz.x + q.x; nP[nn] = posOf(i); nQ[nn] = cj(quatOf(i)); nn++; }
}
void seenFrom(vec3 p) { for (int j = 0; j < nn; j++) nO[j] = qr(nQ[j], p - nP[j]); }   // the point being lit, in the space of every neighbour
float shadow(vec3 d, float far, float w) {
  float s = 1.0; vec3 n;
  for (int j = 0; j < nn; j++) { vec2 t = slab(nO[j], qr(nQ[j], d), n); if (t.y < 0.0 || t.x > far) continue; float a = max(t.x, 0.0); s *= 1.0 - smoothstep(-w * (0.15 + a), w * (0.25 + a), t.y - a); }
  return s;
}
float dark(vec3 n) { vec3 h = vec3(0.027, 0.108, 0.243), d = h; for (int j = 0; j < nn; j++) { vec3 m = qr(nQ[j], n); d = min(d, vec3(sdBlock(nO[j] + m * h.x), sdBlock(nO[j] + m * h.y), sdBlock(nO[j] + m * h.z))); } return 1.0 - dot((h - max(d, 0.0)) / h, vec3(0.30, 0.30, 0.28)); }
float grain(vec2 q) { return 0.55 * noise(q * 4.0) + 0.26 * noise(rot(0.7) * q * 13.0 + 7.0) + 0.14 * noise(rot(1.9) * q * 37.0 + 3.0) + 0.09 * noise(rot(2.6) * q * 97.0); }
// Distance to the nearest crack: borders of warped cells, two sizes.
float cells(vec2 x, float wrap) {
  vec2 n = floor(x), f = fract(x), mr, mg; float md = 8.0;
  #define CELL(G) vec2 e = n + (G); e.x = mod(e.x, wrap); vec2 r = (G) + hash2(e + 3.0) - f
  for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) { vec2 g = vec2(i, j); CELL(g); float d = dot(r, r); if (d < md) { md = d; mr = r; mg = g; } }
  md = 8.0; for (int j = -2; j <= 2; j++) for (int i = -2; i <= 2; i++) { vec2 g = mg + vec2(i, j); CELL(g); if (dot(mr - r, mr - r) > 1e-5) md = min(md, dot(0.5 * (mr + r), normalize(r - mr))); }
  return md;
}
// Broken from behind: long cracks run away from the middle, short ones join them, splinters only beside the big ones. px = one pixel, gr = how far the break has come here.
float cracks(vec2 m, float gr, float px) {
  vec2 w = m - vec2(0.05, 0.08) + 0.10 * (vec2(noise(m * 3.1), noise(m * 3.1 + 40.0)) - 0.5) + 0.034 * (vec2(noise(m * 14.0), noise(m * 14.0 + 9.0)) - 0.5); float r = length(w), K = 11.0 / 6.28318;
  float c = cells(vec2(atan(w.y, w.x) * K, K * 0.62 * log(r + 0.16)), 11.0) * (r + 0.05) / K, keep = smoothstep(0.30, 0.42, noise(m * 1.9 + 21.0)) * smoothstep(0.12, 0.46, r), wd = 0.016 * sat(gr) * keep * (0.35 + 1.1 * noise(m * 2.6 + 3.0));
  float k = keep * (1.0 - smoothstep(wd * 0.4, wd + px, c));
  if (gr > 0.6 && c < 0.13) { float d = cells(w * 6.5 + 11.0, 999.0) / 6.5, a = sat(1.0 - c / 0.13) * keep * smoothstep(0.45, 0.6, noise(m * 4.0 + 77.0)); k = max(k, 0.75 * a * (1.0 - smoothstep(0.0, 0.0035 + px, d))); }
  return k;
}
// ---- the hall behind ----
// Every wall hides another one: a vaulted nave, a concrete hall with heavy beams, a tunnel of six-sided rings, a canyon of tall fins.
float PER;
float arch(vec2 q) { return L == 1 ? max(abs(q.x) - 1.15, q.y - 1.5) : L == 2 ? abs(q.x) - 0.50 : L == 3 ? abs(q.x) - 0.42 : q.y < 1.1 ? abs(q.x) - 1.2 : length(q - vec2(0, 1.1)) - 1.2; }   // opening between two pillars
float zc(float z) { return mod(z, PER) - 0.5 * PER; }
float hall(vec3 q) {
  float ax = abs(q.x), z = zc(q.z), e = 0.5 * PER - abs(z), f = q.y + FL;
  if (L == 2) { vec2 a = vec2(ax, abs(q.y - 0.75)); float h = max(a.x, dot(a, vec2(0.5, 0.8660254))); return min(f, min(3.05 - h, max(2.55 - h, e - 0.36))); }
  if (L == 3) return min(f, min(3.6 - ax, length(max(vec2(2.35 - ax, e - 0.13), 0.0)) - 0.02));
  float w = max(abs(ax - 3.65) - 0.45, -arch(vec2(z, q.y)));
  if (L == 1) return min(min(f, w), min(7.5 - ax, max(min(3.3 - q.y, max(2.55 - q.y, e - 0.32)), ax - 3.3)));
  float h = length(vec2(ax, q.y - 1.9)), v = q.y > 1.9 ? min(3.35 - h, max(3.05 - h, e - 0.26)) : 9.0; if (ax > 3.3) v = 9.0;
  return min(min(f, min(w, length(vec2(ax - 3.2, e)) - 0.24)), min(v, 7.5 - ax));
}
vec3 sunPos() { return vec3(0.0, 0.75, 46.0); }
// Moving heads under the roof: thin cones of light in the haze, swinging slowly with the crowd's clock. Every lamp group feeds its own.
vec3 heads(vec3 ro, vec3 rd, float tt) {
  vec3 sum = vec3(0); float mv = uBeatPhase * PI / 8.0, fig = floor(uBeat / 16.0);
  for (int i = 0; i < 10; i++) {
    float fi = float(i), sd = (i & 1) == 0 ? -1.0 : 1.0, k = floor(fi * 0.5), g = mod(fi + floor(k * 0.5), 4.0), pw = (g < 0.5 ? A.x : g < 1.5 ? A.y : g < 2.5 ? A.z : A.w) + 0.9 * Sk * step(0.6, hash(fi + uStreakSeed)); if (pw < 0.02) continue;
    vec3 o = vec3(sd * (L == 3 ? 2.0 : 2.5), L == 2 ? 2.7 : 2.35, 3.6 + 3.1 * k); float sw = sin(mv + k * (0.5 + 0.5 * hash(fig)) + (hash(fig + 0.3) > 0.5 ? 0.0 : sd));
    vec3 a = normalize(vec3(-sd * (0.35 + 0.75 * sw), -0.75 - 0.25 * cos(mv * 0.5 + k), -0.35 + 0.55 * sin(mv * 0.7 + fi)));
    vec3 w = ro - o; float b = dot(rd, a), d = dot(rd, w), e = dot(a, w), q = 1.0 / max(1.0 - b * b, 0.02), t = clamp((b * e - d) * q, 0.0, tt), h = clamp(e + b * t, 0.0, 7.0); vec3 v = w + rd * t - a * h; float wd = 0.035 + 0.075 * h, r2 = dot(v, v) / (wd * wd);
    sum += mix(WHITE, (i / 2 & 1) == 0 ? HUE : HUE2, 0.72) * pw * exp(-r2 * 2.2) * (0.10 / (0.12 + wd)) * sqrt(q) * smoothstep(7.0, 3.0, h) * exp(-0.03 * t);
    sum += WHITE * pw * 0.9 * smoothstep(0.10, 0.03, length(o - ro - rd * dot(o - ro, rd))) * step(length(o - ro), tt + 0.3);
  }
  return sum;
}
float window(vec3 p, float s) { vec3 d = vec3(s, 0.62, 0.22); float t = (s * 3.4 - p.x) * s; vec3 q = p + d * t; return smoothstep(0.06, -0.10, arch(vec2(zc(q.z), q.y))) * step(0.0, t); }
float smin(float a, float b, float k) { float h = max(k - abs(a - b), 0.0) / k; return min(a, b) - h * h * k * 0.25; }
vec3 behind(vec3 ro, vec3 rd, float tb, vec3 cb, float bk, float open, out float mask) {
  float t = (0.05 - ro.z) / rd.z, j = hash(gl_FragCoord.xy + 13.0); bool hit = false; float far = min(tb, 52.0);
  for (int i = 0; i < 56; i++) { float d = hall(ro + rd * t); if (d < 0.002 * t) { hit = true; break; } t += d * 0.92; if (t > far) break; }
  vec3 S = sunPos(), sd = normalize(S - ro); float ca = dot(rd, sd), ang = acos(min(ca, 1.0));
  float pw = mix(1.35, 0.9, open) * min(bk, 1.15) * (1.0 - 0.35 * PL), sideL = open * (0.05 + 0.75 * A.y + 0.25 * A.x), sideR = open * (0.05 + 0.75 * A.z + 0.25 * A.x);
  vec3 fogc = pw * (PALE * 0.03 * (1.0 - open) + open * HUE * (0.24 + 0.22 * KB) * exp(-ang * 2.6) + mix(SUN, HUE, 0.45 * open) * (mix(0.55, 0.22, open) * exp(-ang * mix(5.0, 9.0, open)) + 1.5 * exp(-ang * ang * mix(60.0, 90.0, open)))) + HUE * 0.02 * (sideL + sideR);
  vec3 c = vec3(0); float tt = min(t, far);
  if (hit && t < tb) {
    vec3 p = ro + rd * t; vec2 e = vec2(0.004, 0); vec3 n = normalize(vec3(hall(p + e.xyy) - hall(p - e.xyy), hall(p + e.yxy) - hall(p - e.yxy), hall(p + e.yyx) - hall(p - e.yyx)));
    vec3 l = normalize(S - p); float ao = sat(hall(p + n * 0.35) / 0.35) * 0.7 + 0.3, al = 0.55 + 0.12 * noise(p.xz * 3.0 + p.y * 2.0);
    c = mix(PALE, HUE, 0.35 * open) * pw * mix(1.0, 0.42, open) * (1.5 * max(dot(n, l), 0.0) + 0.05 * ao);
    c += mix(WHITE, HUE, 0.75) * (1.3 * sideL * max(dot(n, normalize(vec3(-1, 0.62, 0.22))), 0.0) * window(p, -1.0) + 1.3 * sideR * max(dot(n, normalize(vec3(1, 0.62, 0.22))), 0.0) * window(p, 1.0));
    float hx = L == 2 ? max(abs(p.x), dot(vec2(abs(p.x), abs(p.y - 0.75)), vec2(0.5, 0.8660254))) : abs(p.x), rec = L == 2 ? smoothstep(2.60, 3.0, hx) : L == 3 ? smoothstep(2.45, 3.5, hx) : smoothstep(3.4, 4.3, hx), here = Pt.z * smoothstep(4.5, 2.0, abs(p.z - 4.0 - 5.5 * Pt.w));
    vec3 hz = mix(HUE, HUE2, smoothstep(-0.3, 0.3, sin(floor(p.z / PER + 0.5) * 1.5708 + 0.8 + 3.1416 * floor(uBeat / 16.0)))); c += open * hz * (0.30 + 0.70 * exp(-0.9 * abs(p.y + 0.4))) * rec * (0.55 + 1.1 * (p.x < 0.0 ? A.y : A.z) + 0.5 * A.x + 3.0 * here + 1.2 * KB);   // the colour of the song stands in the niches
    c *= al * ao;
    float zz = 0.5 * PER - abs(zc(p.z)); if ((L == 0 ? p.y > 1.9 && abs(p.x) < 3.3 : L == 1 ? p.y > 2.5 && abs(p.x) < 3.3 : p.y > (L == 2 ? -1.0 : 0.1 - FL)) && n.z > -0.95) c += WHITE * open * 5.0 * smoothstep(0.09, 0.05, zz) * (0.9 * here + 0.8 * KB + A.w * (0.25 + 1.5 * exp(-0.12 * pow(p.z - 34.0 * uKickAge, 2.0))) + 1.2 * Sk * step(0.6, hash(floor(p.z / PER + 0.5) + uStreakSeed)));   // light in the ribs runs away from us on the kick
    if (n.y > 0.7 && p.y < 0.1 - FL) { vec3 r = reflect(rd, normalize(vec3(0.05 * (noise(p.xz * vec2(5.0, 1.6)) - 0.5), 1, 0.05 * (noise(p.xz * vec2(5.0, 1.6) + 9.0) - 0.5)))); float a = acos(min(dot(r, normalize(S - p)), 1.0)), F = 0.12 + 0.75 * pow(1.0 - max(-rd.y, 0.0), 5.0); c += SUN * pw * F * (1.4 * exp(-a * 6.0) + 1.5 * smoothstep(0.17, 0.13, a)); c *= 1.0 - 0.88 * open * smoothstep(17.0, 13.0, p.z); }
  } else if (tb > 52.0) { c = SUN * pw * mix(7.0, 2.2, PL) * smoothstep(0.128, 0.122, ang) + fogc; }
  if (tb < tt + 0.01 && tb < 60.0) { c = cb; tt = tb; }
  // the party on the other side: rows of people between us and the light, black against it
  if (open > 0.01) for (int k = 0; k < 13; k++) {
    float fk = float(k), z = 1.25 + 0.95 * fk + 0.05 * fk * fk, tr = (z - ro.z) / rd.z; if (tr > tt) break; vec3 p = ro + rd * tr; if (abs(p.x) > 3.1 || p.y > MAN * 0.86 - FL) continue;
    float dd = 1.0, sx1 = 0.0, u = p.x * 3.4 / MAN + 5.37 * fk; for (int q = -1; q <= 1; q++) {
      float id = floor(u) + float(q), h = hash(id + 31.0 * fk), h2 = hash(id * 1.9 + 7.0 * fk), h3 = hash(id * 3.7 + 3.0 * fk), h4 = hash(id * 5.3 + 11.0 * fk); if (h < 0.10) continue;
      // a jump has weight: knees bend, off the floor, down again just as the beat lands
      float ph = fract(uBeatPhase - 0.07 * h2), fly = max(1.0 - pow((ph - 0.56) / 0.38, 2.0), 0.0), some = smoothstep(0.75 - 0.75 * uEnergy, 1.0 - 0.6 * uEnergy, h4) * uDrums * (1.0 - uSlow), ju = some * ((0.055 + 0.035 * h3) * fly - 0.040 * smoothstep(0.24, 0.0, min(ph, 1.0 - ph)));
      float hh = 0.47 + 0.14 * h2, big = 0.86 + 0.32 * h3, sway = uBeatPhase * PI * (h4 > 0.5 || uSlow > 0.5 ? 0.5 : 1.0) + (uSlow > 0.5 ? 0.8 * h3 : 6.0 * h3), lean = 0.05 * (h - 0.5) + (0.03 + 0.03 * uSlow) * sin(sway);
      vec2 v = vec2((u - id - 0.5 - 0.6 * (h - 0.5)) / 3.4, (p.y + FL) / MAN - ju); v.x -= lean * smoothstep(0.1, hh, v.y) * 1.6;
      // head (tilted, nodding), hair or a cap, neck, sloping shoulders, waist
      vec2 hd = rot(0.5 * (h3 - 0.5) + 0.16 * sin(uBeatPhase * PI + 6.0 * h)) * (v - vec2(0.012 * (h4 - 0.5), hh)); float sd = length(hd * vec2(1.0, 0.76)) - 0.046 * (0.92 + 0.2 * h);
      if (h4 < 0.22) sd = smin(sd, length(hd - vec2(0.0, 0.058)) - 0.020, 0.012); else if (h4 < 0.50) sd = smin(sd, length(max(abs(hd - vec2(0, -0.035)) - vec2(0.030, 0.045), 0.0)) - 0.016, 0.02); else if (h4 < 0.64) sd = min(sd, length(hd - vec2(sat(hd.x / 0.062 * (h > 0.5 ? 1.0 : -1.0)) * 0.062 * (h > 0.5 ? 1.0 : -1.0), 0.022)) - 0.007);
      float y = hh - 0.092 - v.y, bw = (0.094 - 0.10 * sat(y - 0.05) + 0.05 * sat(y - 0.22)) * big; vec2 b = vec2(abs(v.x) - bw + 0.045, 0.045 - y - 0.25 * (0.09 - min(abs(v.x), 0.09)));
      float bd = length(max(b, 0.0)) + min(max(b.x, b.y), 0.0) - 0.045; bd = smin(bd, max(abs(v.x) - 0.025, abs(v.y - hh + 0.07) - 0.045), 0.050); sd = smin(sd, bd, 0.022);
      // arms: up and pumping on the beat, bent, clapping over the head, or down
      for (int m = 0; m < 2; m++) { float sx = m == 0 ? 1.0 : -1.0, kind = fract(h2 * 3.0 + h4 + float(m) * (h3 > 0.45 ? 0.0 : 0.41)), pump = 0.5 + 0.5 * cos(uBeatPhase * 2.0 * PI + 2.0 * h3); vec2 a = v - vec2(sx * 0.070 * big, hh - 0.128), e1, e2;
        if (kind < 0.36) { e1 = vec2(sx * (0.030 + 0.05 * h), 0.080 + 0.025 * pump * uDrums); e2 = vec2(sx * (0.035 * h3 - 0.030 + 0.02 * sin(uBeatPhase * PI + 6.0 * h)), 0.085 + 0.045 * pump * uDrums); }
        else if (kind < 0.54) { e1 = vec2(sx * 0.055, 0.075); e2 = vec2(-sx * (0.075 + 0.025 * pump), 0.095); }
        else if (kind < 0.72) { e1 = vec2(sx * 0.058, -0.075); e2 = vec2(sx * 0.018, 0.085 + 0.04 * pump); }
        else { e1 = vec2(sx * 0.024, -0.10); e2 = vec2(-sx * 0.015, -0.10); }
        float q1 = sat(dot(a, e1) / dot(e1, e1)); sd = smin(sd, length(a - e1 * q1) - mix(0.030, 0.024, q1), 0.030); a -= e1; float q2 = sat(dot(a, e2) / dot(e2, e2)); sd = min(sd, length(a - e2 * q2) - mix(0.024, 0.018, q2) - 0.005 * smoothstep(0.75, 1.0, q2)); }
      if (sd < dd) { dd = sd; sx1 = v.x; } }
    float aa = tr * 1.2 / uRes.y / MAN, s = smoothstep(aa, -aa, dd); if (s > 0.0) { float ed = smoothstep(-0.034, 0.006, dd) * sat(0.40 - 7.0 * sx1 * clamp(p.x - 0.3, -1.0, 1.0)) * (0.35 + 0.65 * smoothstep(0.0, 5.0, fk)) * smoothstep(0.26, 0.50, (p.y + FL) / MAN); vec3 pc = vec3(0.002) + ed * ed * pw * open * (SUN * 0.55 * exp(-ang * 5.5) + HUE * 0.03) + ed * open * (HUE * (p.x < 0.0 ? sideL : sideR) + HUE2 * 0.35 * A.w) * 0.16 * smoothstep(-1.0, 4.0, fk); c = mix(c, pc, s);   // black, with the light creeping round the side that looks at it
      if (s > 0.98) { tt = tr; break; } }
  }
  float t0 = -ro.z / rd.z, fog = 1.0 - exp(-0.034 * max(tt - t0 - 1.0, 0.0)); c = mix(c, fogc, fog);
  if (open > 0.01) { float a = 0.0, b = 0.0, st = min(tt - t0, 24.0) / 10.0; for (int i = 0; i < 10; i++) { vec3 p = ro + rd * (t0 + (float(i) + j) * st); if (abs(p.x) < 3.2) { a += window(p, -1.0); b += window(p, 1.0); } } c += mix(WHITE, HUE, 0.8) * st * 0.016 * (a * sideL + b * sideR); }
  if (open > 0.01) c += heads(ro, rd, tt) * open * (1.0 - 0.7 * uSlow) * (1.3 + 1.2 * PL);
  mask = mix(sat(lum(c) * 0.8), smoothstep(1.0, 3.0, lum(c)), open); return c;
}
void main() {
  L = int(uView + 0.5) & 3; N = L == 0 ? 24 : L == 1 ? 49 : L == 2 ? 35 : 18;
  H = L == 0 ? vec3(0.2948, 0.2486, 0.16) : L == 1 ? vec3(0.2948, 0.1414, 0.14) : L == 2 ? vec3(0.3068, 0.3068, 0.16) : vec3(0.0974, 1.05, 0.035);
  vec2 s = (vUv * 2.0 - 1.0) * vec2(uRes.x / uRes.y, 1.0); vec4 X = texelFetch(uSim, ivec2(62, L * 5), 0); EY = X.xy; vec3 ro = vec3(EY, -EYE), rd = normalize(vec3(s, 0) - ro);
  vec4 G = texelFetch(uSim, ivec2(63, L * 5), 0); A = texelFetch(uSim, ivec2(63, L * 5 + 1), 0); vec4 B = texelFetch(uSim, ivec2(63, L * 5 + 2), 0); Sk = B.x; Fl = B.w; Pt = texelFetch(uSim, ivec2(63, L * 5 + 3), 0); HUE = texelFetch(uSim, ivec2(62, L * 5 + 1), 0).rgb; HUE2 = texelFetch(uSim, ivec2(62, L * 5 + 2), 0).rgb; KB = texelFetch(uSim, ivec2(62, L * 5 + 2), 0).w; PL = texelFetch(uSim, ivec2(62, L * 5 + 3), 0).x; SUN = mix(WARM, HUE2 * 1.5 + 0.12, PL); PER = L < 2 ? 3.4 : L == 2 ? 2.6 : 1.7; float bk = G.x + 0.22 * KB, open = X.z;
  // nearest block
  float rad = L == 2 ? 0.40 : length(H), tb = 1e9; int me = -1; vec3 n = vec3(0), ln = n, l = n;
  for (int i = 0; i < N; i++) {
    vec3 P = posOf(i), v = P - ro; float b = dot(v, rd); if (dot(v, v) - b * b > rad * rad || b - rad > tb) continue;
    vec4 q = cj(quatOf(i)); vec3 o = qr(q, -v), d = qr(q, rd), m; vec2 t = slab(o, d, m); if (t.x < t.y && t.x > 0.0 && t.x < tb) { tb = t.x; me = i; ln = m; l = o + d * t.x; }
  }
  // the hole in the real wall: its four sides, as deep as the blocks
  float T = 2.0 * H.z + 0.10; vec2 lim = vec2(uRes.x / uRes.y, 1.0), tk = (lim - ro.xy * sign(rd.xy)) / max(abs(rd.xy), 1e-5); float te = min(tk.x, tk.y), ze = ro.z + rd.z * te; bool rim = ze < T && te < tb && ze > 0.0;
  vec3 c = vec3(0); float mask = 0.0;
  vec3 Lb = vec3(0.25 * sin(uTime * 0.07 + uViewSeed), 0.15, 2.4);
  if (me >= 0 || rim) {
    vec3 p; float glow = 0.0, al = 0.62, bv = 0.0, face = 0.0; vec3 fn;
    if (rim) { p = ro + rd * te; n = tk.x < tk.y ? vec3(-sign(rd.x), 0, 0) : vec3(0, -sign(rd.y), 0); fn = n; float e = 1e9; int bi = 0; for (int i = 0; i < N; i++) { vec2 d = home(cell(i)) - p.xy; if (L == 3) d.y = 0.0; float q = dot(d, d); if (q < e) { e = q; bi = i; } } around(bi); nP[nn] = posOf(bi); nQ[nn] = cj(quatOf(bi)); nn++; al = 0.55; }
    else {
      p = ro + rd * tb; vec4 q = quatOf(me); fn = ln; face = step(0.5, abs(ln.z)) * open; around(me); float off = length(texelFetch(uSim, ivec2(me, L * 5), 0).xyz) + 0.4 * length(q.xyz), loose = smoothstep(0.004, 0.07, off); vec2 hm = home(cell(me)), uvw = abs(ln.z) > 0.5 ? l.xy : vec2(l.x + l.y, l.z + 3.0); vec2 mt = hm + uvw; float px = 1.3 * tb / uRes.y;
      if (abs(ln.z) > 0.5) {
        float e = edgeOf(l.xy); vec2 g2 = vec2(edgeOf(l.xy + vec2(0.002, 0)) - e, edgeOf(l.xy + vec2(0, 0.002)) - e) / 0.002; bv = smoothstep(0.013 + px, 0.002, e) * mix(0.12, 1.0, loose); ln = normalize(ln + vec3(-g2 * bv * 1.1, 0));
        float g0 = grain(mt); ln.xy += vec2(g0 - grain(mt + vec2(0.006, 0)), g0 - grain(mt + vec2(0, 0.006))) * 1.7 * exp(-0.12 * max(tb - EYE, 0.0)); al *= 0.88 + 0.22 * g0 + 0.05 * loose * (hash(float(me) * 3.3 + float(L)) - 0.5);
        // cracks: they start in the middle and eat outwards while the build rises
        if (G.y > 0.02 && l.z < 0.0) { float gr = G.y * 3.2 - length(mt * vec2(0.85, 1.0)) - 0.9 * noise(mt * 1.7 + 5.0), k = gr > 0.0 ? cracks(mt, gr, px) : 0.0; al *= 1.0 - 0.9 * k * exp(-0.15 * max(p.z, 0.0));
          glow = k * smoothstep(0.0, 1.0, gr) * exp(-14.0 * max(p.z, 0.0)) * smoothstep(0.35, 1.0, G.y); }
      } else { float e = H.z - abs(l.z); ln.z += sign(l.z) * 0.8 * smoothstep(0.012, 0.0, e); al *= 0.85 + 0.25 * noise(mt * 14.0); }
      n = normalize(qr(q, normalize(ln))); fn = qr(q, fn);
    }
    if (open < 0.99) { float q = (p.x - (Pt.w - 2.0) * 0.7) * 2.0; bk += 0.9 * Pt.z * exp(-q * q) * (1.0 - open); }
    seenFrom(p + fn * 0.002); float ao = dark(fn), z = p.z; vec3 f = vec3(0), d; float r, k; float room = exp(-1.1 * max(z, 0.0));
    // lamps in the room: one soft from the front, the others graze the wall so every block that moves throws a long shadow
    #define LAMP(POS, POW, W, COL) if ((POW) > 0.004) { d = (POS) - p; r = length(d); d /= r; k = max(dot(n, d), 0.0) * step(0.0, dot(fn, d)); if (k > 0.0) f += (COL) * (POW) * k * shadow(d, r, W); }
    float d2, quiet = (1.0 - 0.8 * uBuild * uBuild) * (1.0 - 0.60 * uSlow) * (1.0 - 0.62 * open * open * smoothstep(0.10, 0.80, uDropAge));   // after a drop they sink slowly: cut at once, the drop would flash twice
      // in the build only the light behind counts; slow songs stay dim
    LAMP(vec3(-1.1, 1.7, -2.7), 0.85 * A.x * quiet, 0.35, WHITE)
    d2 = dot(p - vec3(-2.3, 0.35, -0.5), p - vec3(-2.3, 0.35, -0.5)); LAMP(vec3(-2.3, 0.35, -0.5), 4.6 * A.y * quiet / (0.5 + 1.3 * d2), 0.12, WHITE)
    d2 = dot(p - vec3(2.3, 0.35, -0.5), p - vec3(2.3, 0.35, -0.5)); LAMP(vec3(2.3, 0.35, -0.5), 4.6 * A.z * quiet / (0.5 + 1.3 * d2), 0.12, WHITE)
    d2 = dot(p.yz - vec2(1.55, -0.5), p.yz - vec2(1.55, -0.5)); LAMP(vec3(p.x * 0.5, 1.55, -0.5), 2.6 * A.w * quiet / (0.4 + 1.6 * d2), 0.14, WHITE)
    float sx = 2.6 * hash(uStreakSeed + 3.0) - 1.3; d2 = dot(p - vec3(sx, -1.4, -0.45), p - vec3(sx, -1.4, -0.45)); LAMP(vec3(sx, -1.4, -0.45), 1.8 * Sk * quiet / (0.3 + 2.5 * d2), 0.12, WHITE)
    LAMP(vec3(-1.9, 1.5, -0.75), (0.10 + 0.10 * uDrums * (1.0 - uSlow)) * (1.0 - 0.75 * uQuiet) * (1.0 - 0.6 * uBuild), 0.16, vec3(1.0, 0.93, 0.84))   // always on, very dim: the wall as it is
    f += WHITE * (0.010 + 0.05 * Fl + 0.035 * KB * min(uBuild * 3.0, 1.0)) * (0.6 + 0.4 * n.y); f *= room;
    // the light behind: candle-warm in slow songs
    vec3 WB = mix(WARM, vec3(1.0, 0.58, 0.26), 0.85 * uSlow);
    float zf = smoothstep(0.7, 1.7, z); vec3 LB = mix(Lb, sunPos(), zf * zf); d = LB - p; r = length(d); d /= r; k = max(dot(n, d), 0.0); if (k > 0.0 && !rim) f += mix(WB, HUE + 0.10, 0.55 * face) * bk * 2.6 * (1.0 - 0.80 * face) * k * mix(shadow(d, r, 0.10), 0.7, zf);
    float side = (1.0 - abs(fn.z)) * (1.0 - 0.95 * face); f += WB * bk * side * (0.20 + (rim ? 0.8 : 2.2) * smoothstep(-0.02, T + 0.15, z)) * mix(1.0, 0.15, zf);   // it creeps along the joints
    f += vec3(1.0, 0.66, 0.36) * bk * 0.24 * (1.0 - 0.7 * face) * smoothstep(0.03, 0.5, z) * smoothstep(2.5, 1.0, z) + WB * bk * bv * 0.20 * room;                                                                             // and fills the holes
    f += open * smoothstep(0.15, 1.0, z) * (HUE * (0.6 * A.y * max(-n.x, 0.0) + 0.6 * A.z * max(n.x, 0.0) + 0.05) + WHITE * 0.3 * A.w * max(n.y, 0.0));
    if (rim) f *= 1.0 - 0.80 * open; else f *= 1.0 - 0.55 * open * smoothstep(0.1, 0.6, z);   // the edge of the real wall stays darker than the hall it frames
    f *= 1.0 - 0.55 * face * smoothstep(0.98, 0.5, abs(fn.z));   // slabs turned into the hall stay darker than its light
    f = mix(f, f * vec3(1.10, 0.95, 0.78), uSlow);
    c = f * al * ao + WARM * vec3(1, 0.93, 0.8) * glow * (0.25 + 3.2 * bk) * sat(1.0 - 1.4 * open); mask = sat(glow * bk * 0.9 * (1.0 - 0.9 * open) + side * bk * 0.35 * smoothstep(0.0, T, z));
    if (rim) tb = te;
  }
  if (!rim && (me < 0 || ro.z + rd.z * tb > 0.45)) { float m; c = behind(ro, rd, tb, c, bk, open, m); mask = tb < 60.0 ? max(mask, m * 0.6) : m; }
  oCol = vec4(min(c, 12.0), mask);
}
