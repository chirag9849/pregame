// name: Data flood
// views: 4
// sim: 128 1024
in vec2 vUv; out vec4 oCol;
#define RN 1022.0
const vec3 COOL = vec3(0.86, 0.94, 1.0), RED = vec3(1.0, 0.0, 0.012);
float S, open, hold, base, bend, K; vec4 A, B2;   // A: stage, roof, back, flash; B2: left, right, streaks (all with afterglow)
vec4 roll(float band, float row) { return texelFetch(uSim, ivec2(int(clamp(band, 0.0, 0.999) * 128.0), 2 + int(mod(floor(row), RN))), 0); }
// Which lamp lights this strip. face: 0 floor, 1 wall ahead, 2 left, 3 right, 4 roof
float lamp(float h, float side, float face, float c) {
  float own = face < 0.5 ? A.x : face < 1.5 ? A.z : face < 2.5 ? B2.x : face < 3.5 ? B2.y : A.y;
  float l = h < 0.40 ? own : h < 0.62 ? (side < 0.0 ? B2.x : B2.y) : h < 0.80 ? A.y : B2.z * step(hash(c * 3.7 + uStreakSeed * 11.0), 0.6);
  return l;
}
// The printed paper. x across, d metres since the print head, fw = size of a pixel in both. Returns light.
float paper(float x, float d, vec2 fw, float face) {
  if (d < 0.0 || d > 100.0) return 0.0;
  x += bend * (0.55 * sin(d * 0.55 - uTime * 0.9) + 0.25 * sin(d * 0.23 + uTime * 0.5 + x * 0.3));
  float row = S - d * 10.0, W = 1.6, B = roll(0.5, row).b, seed = floor(B), dens = fract(B), c = floor(x / W), u = fract(x / W);
  vec3 h = hash3(c * 7.13 + seed * 13.7 + face * 31.0 + 5.0);
  if (h.x > dens) return 0.0;
  float k = h.x / dens, n = k < 0.34 ? 1.0 : k < 0.56 ? 3.0 : k < 0.80 ? 12.0 : 6.0, i = floor(u * n), f = fract(u * n), a = fw.x * n / W;
  float r = hash(vec2(i + c * 17.0, seed + face * 9.0)), w = n < 2.0 ? 0.35 + 0.5 * h.y : 0.18 + 0.55 * r;
  float cov = clamp((0.5 * w - abs(f - 0.5)) / max(a, 1e-4) + 0.5, 0.0, 1.0); cov = mix(cov, w, smoothstep(0.5, 1.5, a));
  float band = n < 2.0 ? 0.03 + 0.16 * h.z : n < 4.0 ? 0.2 + 0.3 * r : n < 8.0 ? 0.35 + 0.3 * r : 0.6 + 0.38 * r, on = 0.0, st = max(fw.y * 10.0, 0.02);
  for (int j = 0; j < 4; j++) { float rr = row + (float(j) - 1.5) * 0.25 * st; vec4 v = roll(band, rr);
    on += n == 6.0 ? step(0.52, hash(vec2(i + c * 6.0, mod(floor(rr / 6.0), 4096.0)))) * step(0.12, v.a) : v.r; }
  on *= 0.25; on = mix(on, 1.0, max(0.8 * hold, 0.7 * uSlow));
  float L = lamp(h.z, x, face, c);
  float calm = hash(c * 5.1 + seed * 3.0 + face);   // some strips simply stay white, most wait for their lamp; whatever was just printed is hot
  return cov * on * (base * (calm > 0.72 ? 5.0 : 1.0) + (1.7 + 0.9 * open) * L + (base * 7.0 + 0.8 * A.w) * exp(-d * 0.55));
}
float seg(vec2 p, vec2 a, vec2 b, float r1, float r2) { vec2 e = b - a; float h = sat(dot(p - a, e) / dot(e, e)); return length(p - a - e * h) - mix(r1, r2, h); }
float join(float a, float b) { float h = max(0.05 - abs(a - b), 0.0); return min(a, b) - h * h * 5.0; }
float person(vec2 p, float id) {   // a visitor from behind, feet at 0, about 1.75 m, weight on one leg, moving a little with the beat
  vec3 h = hash3(id * 3.3 + 1.0); p /= 0.92 + 0.14 * h.x; if (h.y > 0.5) p.x = -p.x; float alive = (1.0 - uQuiet) * mix(1.0, 0.45, uSlow), bt = PI * uBeatPhase * mix(1.0, 0.5, uSlow) + id * 1.9;
  float hip = 0.035 + 0.012 * sin(bt) * alive, sh = -0.012 + 0.022 * sin(bt - 0.5) * alive, up = smoothstep(0.35, 0.9, open) * step(1.5, mod(id, 3.0)), nod = 0.014 * alive * (0.5 + 0.5 * cos(2.0 * PI * uBeatPhase * mix(1.0, 0.5, uSlow))); p.y += nod * 0.5 * smoothstep(0.2, 1.0, p.y);
  float w = 1.0 - 0.13 * step(0.55, h.z), st = 0.07 + 0.05 * h.y, sx = 0.165 * w;
  float d = length((p - vec2(sh * 1.5 + 0.01, 1.625 - nod)) * vec2(1.2, 1.0)) - 0.108;
  d = join(d, seg(p, vec2(sh, 1.55), vec2(sh, 1.40), 0.046, 0.062));
  d = join(d, seg(p, vec2(sh - 0.115 * w, 1.375), vec2(sh + 0.115 * w, 1.355), 0.066, 0.066));
  d = join(d, seg(p, vec2(sh, 1.27), vec2(hip * 0.7, 1.05), 0.148 * w, 0.112)); d = join(d, seg(p, vec2(hip * 0.7, 1.05), vec2(hip, 0.90), 0.112, 0.135));
  d = join(d, seg(p, vec2(hip + 0.055, 0.88), vec2(0.045, 0.48), 0.083, 0.058)); d = join(d, seg(p, vec2(0.045, 0.48), vec2(0.04, 0.05), 0.058, 0.038));   // the leg that carries
  d = join(d, seg(p, vec2(hip - 0.06, 0.87), vec2(-0.10 - st * 0.4, 0.50), 0.080, 0.056)); d = join(d, seg(p, vec2(-0.10 - st * 0.4, 0.50), vec2(-0.09 - st, 0.05), 0.056, 0.036));   // the loose one
  d = join(d, seg(p, vec2(0.03, 0.028), vec2(0.085, 0.022), 0.034, 0.024)); d = join(d, seg(p, vec2(-0.09 - st, 0.028), vec2(-0.16 - st, 0.022), 0.034, 0.024));
  float wave_ = 0.03 * sin(bt * 2.0) * alive; vec2 a = vec2(sh - sx, 1.36), b = vec2(sh + sx, 1.34);
  vec2 ea = mix(vec2(a.x - 0.045, 1.08), vec2(a.x - 0.11, 1.55), up), ha = mix(vec2(a.x + 0.01, 0.82), vec2(a.x - 0.04 + wave_, 1.86), up);
  vec2 eb = mix(vec2(b.x + 0.06, 1.08), vec2(b.x + 0.12, 1.52), up * step(0.4, h.x)), hb = mix(h.z < 0.4 ? vec2(b.x - 0.05, 0.92) : vec2(b.x + 0.02, 0.81), vec2(b.x + 0.07 + wave_, 1.82), up * step(0.4, h.x));
  d = join(d, seg(p, a, ea, 0.050 * w, 0.040)); d = join(d, seg(p, ea, ha, 0.040, 0.030)); d = join(d, seg(p, b, eb, 0.050 * w, 0.040)); d = join(d, seg(p, eb, hb, 0.040, 0.030));
  if (h.x > 0.45) d = join(d, seg(p, vec2(hip * 0.7, 1.05), vec2(hip * 0.4, 0.66), 0.120, 0.150));   // a long coat or a skirt
  if (h.z > 0.55) d = join(d, seg(p, vec2(sh * 1.4, 1.62 - nod), vec2(sh, 1.42), 0.108, 0.085));   // long hair
  return d;
}
// Four printed faces running to a calm white end. away = 1: the print runs off into depth, 0: it comes at the viewer
float corridor(vec3 o, vec3 r, vec2 half_, float mid, float far, float px, float away, float endLight) {
  o.y -= mid; float tx = (sign(r.x) * half_.x - o.x) / r.x, ty = (sign(r.y) * half_.y - o.y) / r.y, t = min(tx, ty), z = o.z + r.z * t;
  if (z > far) { vec2 e = o.xy + r.xy * (far - o.z) / r.z; vec2 q = abs(e) / half_; return endLight * (1.0 - 0.35 * dot(q, q) * 0.5); }
  vec3 p = o + r * t; bool side = tx < ty; float x = side ? p.y + 20.0 : p.x, face = side ? (r.x < 0.0 ? 2.0 : 3.0) : (r.y < 0.0 ? 0.0 : 4.0);
  float c = side ? abs(r.x) : abs(r.y), d = away > 0.5 ? z : far - z; vec2 fw = vec2(t * px, t * px / max(c, 0.02));
  float edge = smoothstep(0.02, 0.05, (side ? half_.y - abs(p.y) : half_.x - abs(p.x)));
  return paper(x, d, fw, face) * edge * (1.0 - 0.75 * smoothstep(0.0, far, z)) + endLight * 0.10 * exp(-(far - z) * 0.12);
}
void main() {
  vec4 s0 = texelFetch(uSim, ivec2(0, 0), 0), s1 = texelFetch(uSim, ivec2(1, 0), 0); S = s0.x; open = s0.z; hold = s1.w * (1.0 - 0.7 * open);
  A = texelFetch(uSim, ivec2(2, 0), 0); B2 = texelFetch(uSim, ivec2(3, 0), 0);
  bend = max(hold, 0.6 * uSlow); K = texelFetch(uSim, ivec2(4, 0), 0).z; float push = K * mix(0.09, 0.045, uSlow); K *= open;   // push: every kick shoves the camera forward, so a beat shows even while a long note holds the lamps still. K: at the drop the kick shoves shapes, it does not light everything
  base = (0.042 + 0.07 * uEnergy + 0.01 * open + 0.12 * hold) * (1.0 - 0.9 * uQuiet);
  vec2 p = (vUv - 0.5) * vec2(uRes.x / uRes.y, 1.0) * (1.0 - push); float px = 1.0 / uRes.y, mir = uViewSeed > 0.5 ? 1.0 : -1.0, L = 0.0; vec3 red = vec3(0.0), col; float M = 1.0, sy = p.y, y0 = -0.5, y1 = 0.62;
  float cue = max(smoothstep(0.35, 0.9, uBuild), step(hash(floor(uBeat / 32.0) + 3.0), 0.12) * uDrums * 0.7) * (1.0 - open);   // the thin red line: builds, and now and then a phrase
  float still = uQuiet * (0.5 + 0.5 * sin(uTime * 1.4));
  if (uView < 0.5) {   // 0: the wall that pours out of its own foot, over the floor, under the viewer
    float D = 14.0, f = 0.95; vec3 o = vec3(1.2 * sin(uTime * 0.05), 1.55, 2.5 * uBuild * uBuild), r = normalize(vec3(p.x, p.y + 0.17, f)); px /= f;
    float tw = (D - o.z) / r.z, tf = r.y < 0.0 ? -o.y / r.y : 1e5, ow = (4.2 + 1.1 * K) * open; y0 = -0.275; vec3 w = o + r * tw;
    if (tf < tw) { vec3 q = o + r * tf; float d = D - q.z; vec2 fw = vec2(tf * px, tf * px / max(-r.y, 0.01));
      L = 1.25 * paper(q.x, d, fw, 0.0) * (0.35 + 0.65 * smoothstep(0.0, 5.0, q.z));
      float yr = -w.y; if (abs(w.x) > ow) L += 0.16 * paper(w.x - sign(w.x) * ow, yr, vec2(tw * px, tw * px * 6.0), 1.0); else L += 0.22 * corridor(vec3(w.x, -w.y, 0.0), vec3(r.x, -r.y, r.z), vec2(ow, 4.5), 4.5, 34.0, px, 0.0, (0.55 + 0.6 * A.w) * open);
    } else if (abs(w.x) < ow && w.y < 9.0) { vec3 q = vec3(w.xy, 0.0); L = corridor(q, r, vec2(ow, 4.5), 4.5, 34.0, px, 0.0, (0.55 + 0.6 * A.w) * open);
    } else L = paper(w.x - sign(w.x) * ow, w.y, vec2(tw * px), 1.0) * 1.5 * (1.0 - 0.8 * smoothstep(5.0, 12.0, w.y));
    float seam = abs(w.y); L += (0.04 * A.w + 0.4 * base) * exp(-seam * mix(0.9, 0.55, uSlow)) + 0.8 * smoothstep(0.03, 0.0, seam) * (base * 2.0 + A.w) * step(ow, abs(w.x)) * (1.0 - cue);
    red = RED * smoothstep(0.035, 0.0, seam) * (1.3 * cue + 0.8 * still) * step(ow, abs(w.x));
    for (int i = 0; i < 6; i++) { float id = float(i) + floor(uViewSeed * 40.0) * 7.0; vec3 h = hash3(id + 0.5); float z = 8.5 + 4.6 * h.x, t = (z - o.z) / r.z; vec2 q = (o + r * t).xy; q.x -= (float(i) - 2.5) * 2.3 + (h.y - 0.5) * 2.8;
      if (abs(q.x) < 0.5 && q.y < 2.1) { float c = smoothstep(0.6, -0.6, person(q, id) / (t * px)); L *= 1.0 - c; red *= 1.0 - c; M *= 1.0 - c; } }
  } else if (uView < 1.5) {   // 1: the corridor
    float a = 0.10 * sin(uTime * 0.11 + uViewSeed * 6.0) + s1.z * open * 1.0; p = rot(a) * p; float f = 0.62 - 0.10 * K; vec3 o = vec3(0.6 * mir + 0.3 * sin(uTime * 0.13), 0.35 * sin(uTime * 0.09), 0.0) * (1.0 - 0.5 * uBuild), r = normalize(vec3(p, f));
    L = corridor(o, r, vec2(3.6, 2.4) * (1.0 - 0.45 * uBuild * uBuild) * (1.0 - 1.5 * push), 0.0, 62.0 - 14.0 * open, px / f, 1.0, 0.05 + 0.10 * uEnergy + (0.25 + 0.8 * open) * A.z + 0.5 * open);
  } else if (uView < 2.5) {   // 2: the city that the sound builds, flown over
    float f = 0.9, lift = 5.8 - 1.4 * uBuild - 1.2 * open; vec3 o = vec3(2.0 * sin(uTime * 0.06) + 5.0 * mir, lift, 0.0), r = normalize(vec3(p.x, p.y - 0.20, f)); r.xy = rot(0.05 * mir + 0.03 * sin(uTime * 0.17)) * r.xy; r.xz = rot(0.16 * mir) * r.xz;
    y0 = 0.2; y1 = -0.62; float far = 58.0, C = 0.8, top = 5.0 + 14.0 * push + (5.0 + 2.6 * K) * open, zs = S / 10.0 - far; o.z += zs;
    float t = max(0.0, (top - o.y) / min(r.y, -1e-4)); if (o.y < top) t = 0.0; vec3 q = o + r * t; vec2 g = floor(q.xz / C), sg = sign(r.xz), inv = 1.0 / max(abs(r.xz), 1e-5), nx = t + ((g + max(sg, 0.0)) * C - q.xz) * sg * inv; float ax = 2.0, t0 = t; 
    if (r.y < 0.0 || o.y < top) for (int i = 0; i < 84; i++) {
      float ex = min(nx.x, nx.y), rowc = (g.y + 0.5) * 8.0, dd = S - rowc, h = 0.0, bit = 0.0, id = hash(g + 0.5); 
      if (t > 62.0) break;
      if (dd > 0.0) { float b = abs(g.x + 0.5) / 26.0; vec4 v = roll(0.02 + b, rowc); float big = hash(floor(g / vec2(2.0, 3.0)) + 9.0), way = smoothstep(1.5, 5.0, abs(g.x * C - o.x));   // a clear avenue under the camera
        v.a = mix(v.a, 0.42 + 0.38 * sin(g.x * 0.22 + uTime * 0.22) * sin(g.y * 0.11 - uTime * 0.17), uSlow);   // slow songs: long hills
        h = b < 1.0 ? max(v.a, 0.75 * open) * mix(step(0.25, id) * (0.25 + 0.75 * big * big * big) * mix(0.25, 1.0, way), 0.60, uSlow) * top * smoothstep(0.0, 12.0, dd) : 0.0; bit = v.r * step(0.45, hash(g + 3.7)); }
      float y0 = o.y + r.y * t, y1 = o.y + r.y * ex, fogd = exp(-t * 0.028), lm = lamp(hash(g.x * 3.1 + floor(S / 640.0)), g.x, id < 0.5 ? 0.0 : 1.0, g.x);
      if (y0 <= h && i > 0) { vec2 bl = floor(g / vec2(2.0, 3.0)); float hb = hash(bl + 21.0), nf = hb < 0.3 ? 1.4 : hb < 0.7 ? 3.0 : 5.0, fl = fract(y0 * nf), aa = t * px * nf / f, wd = 0.12 + 0.30 * hash(vec2(floor(y0 * nf), hb * 91.0));   // every tower is its own barcode
        float win = clamp((wd - abs(fl - 0.5)) / max(aa, 1e-3) + 0.5, 0.0, 1.0); win = mix(win, 0.5, smoothstep(0.4, 1.2, aa)); float dim = 0.35; if (hash(bl + 5.0) > 0.55) { lm += 3.5 * base; dim = 1.25; } L = (ax < 0.5 ? 0.55 : 0.20) * win * dim * (base * 4.0 + 1.6 * lm) * fogd; break; }
      if (y1 <= h) { float tt = t + (y0 - h) / max(y0 - y1, 1e-5) * (ex - t); vec2 u = fract((o.xz + r.xz * tt) / C); float e = min(min(u.x, 1.0 - u.x), min(u.y, 1.0 - u.y)); L = smoothstep(0.04, 0.07, e) * (h > 0.05 ? mix(base * 0.08, base * 4.0 + 1.9 * lm, bit) : 0.0) * exp(-tt * 0.028); break; }
      if (nx.x < nx.y) { nx.x += C * inv.x; g.x += sg.x; ax = 0.0; } else { nx.y += C * inv.y; g.y += sg.y; ax = 1.0; } t = ex;
    }
    float hz = abs(r.y / max(r.z, 0.1)); L += (0.05 + 0.4 * A.w * (0.3 + open)) * exp(-hz * 60.0); red = RED * smoothstep(0.0022, 0.0008, hz) * (1.3 * cue + 0.7 * still);
  } else {   // 3: the wave form as a wall, printed at the viewer's shoulder and running away
    p.x *= mir; float f = 0.72; vec3 o = vec3(0.0, 1.5, 0.0), r = vec3(p.x - 0.0, p.y + 0.08, f); r.xz = rot(-0.50) * r.xz; px /= f; float refl = 1.0;
    r = normalize(r); float side = r.x < 0.0 ? -1.0 : 1.0, X = side < 0.0 ? 2.6 - 0.8 * uBuild : 9.0 - 5.0 * open, t = X / abs(r.x); vec3 q = o + r * t; if (q.y < 0.0) { q.y = -q.y; refl = 0.22 * exp(-q.y * 0.35); }
    float d = q.z - 0.3, on = side < 0.0 ? 1.0 : open; 
    if (d > 0.0 && d < 95.0) { float row = S - d * 10.0, k = floor(row / 8.0), u = fract(row / 8.0), fw = t * px / max(abs(r.x), 0.02) * 1.25 + s0.y / 480.0, g = 0.0; for (int i = 0; i < 8; i++) g = max(g, roll(0.5, k * 8.0 + float(i) + 0.5).g);
      g = mix(g, 0.45 + 0.35 * sin(k * 0.24 - uTime * 0.30), 0.85 * uSlow); float cy = 2.9, hh = 0.05 + (2.2 + 14.0 * push + (0.7 + 1.0 * K) * open) * g * (0.75 + 0.25 * hash(k)), bar = clamp((0.41 - abs(u - 0.5)) / max(fw, 1e-3) + 0.5, 0.0, 1.0); bar = mix(bar, 0.82, smoothstep(0.5, 1.5, fw));   // thin gaps on purpose: columns that pass close by must not flicker
      float v = clamp((hh - abs(q.y - cy)) / (t * px) + 0.5, 0.0, 1.0), lm = lamp(hash(floor(k / 4.0) * 1.3 + 0.7), side, side < 0.0 ? 0.0 : 1.0, floor(k / 4.0));
      L = bar * v * (base * (hash(floor(k / 4.0) + 0.3) > 0.6 ? 3.5 : 1.3) + 1.5 * lm + (base * 2.0 + 0.9 * A.w) * exp(-d * 0.4)) * exp(-d * 0.022) * on * refl;
      if (q.y > 6.3 && q.y < 9.5) L += paper(q.y + side * 8.0, d, vec2(t * px, t * px / max(abs(r.x), 0.02)), side < 0.0 ? 2.0 : 3.0) * on * refl * 0.8; }
    float tf = r.y < 0.0 ? o.y / -r.y : 1e5; if (tf < t) { vec3 g = o + r * tf; L += 0.35 * paper(g.x, g.z - 0.3, vec2(tf * px, tf * px / -r.y), 0.0); }
    for (int i = 0; i < 4; i++) { float id = float(i) + floor(uViewSeed * 40.0) * 5.0 + 3.0; vec3 h = hash3(id + 0.5); float z = 4.6 + 1.9 * float(i) + 1.2 * h.x, tt = z / r.z; if (r.z < 0.05) break; vec2 a = (o + r * tt).xy; a.x -= -1.7 + 0.8 * h.y;
      if (abs(a.x) < 0.5 && a.y < 2.1) { float c = smoothstep(-0.6, 0.6, person(a, id) / (tt * px)); L *= c; M *= c; } }
  }
  if (uDropAge < 0.6 && uSlow < 0.5) {   // the red line lets go: one sweep across the full width
    float e = uDropAge / 0.6, dir = sign(y1 - y0), back = (mix(y0, y1, 1.0 - (1.0 - e) * (1.0 - e)) - sy) * dir, s = back > -0.004 ? exp(-max(back, 0.0) * 42.0) * (1.0 - e * e) * M : 0.0; red += RED * 1.6 * s; L *= 1.0 - 0.9 * s; }
  col = COOL * L * (1.0 - sat(red.r * 1.4)) + red;
  oCol = vec4(min(col, vec3(8.0)), 0.0);
}
