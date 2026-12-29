// name: Sheesh Mahal
// views: 4
// sim: 128 3
// A Rajasthani mirror palace. Every piece of glass is a small convex mirror with its own tilt; what it shows is worked out from where the lights are.
in vec2 vUv; out vec4 oCol;
const int NL = 9;
vec3 LP[NL], LC[NL], WO, WC; float LR[NL], WS; vec4 M, MW, MC, MD, MA, MK, MT; int V; float LV[NL]; bool soft = false;
vec4 past(int row, float ago) { return texture(uSim, vec2((clamp(ago * 60.0, 0.0, 126.0) + 0.5) / 128.0, (float(row) + 0.5) / 3.0)); }
const vec3 CANDLE = vec3(1.0, 0.50, 0.16), GOLD = vec3(1.0, 0.62, 0.20), RUBY = vec3(1.0, 0.03, 0.10), EMER = vec3(0.02, 0.85, 0.32), PEAC = vec3(0.04, 0.34, 1.0), CLEAR = vec3(1.0, 0.95, 0.86);
// The colours of eight bars: three zones and the main light. Once in 64 bars the palace stands in moonlight.
void pal(float k, out vec3 a, out vec3 b, out vec3 c, out vec3 l) {
  k = mod(k, 8.0); l = GOLD; const vec3 TURQ = vec3(0.02, 0.72, 0.70), ROSE = vec3(1.0, 0.05, 0.42), VIOL = vec3(0.40, 0.10, 1.0), AMB = vec3(1.0, 0.34, 0.04);
  if (k < 0.5) { a = RUBY; b = PEAC; c = GOLD; } else if (k < 1.5) { a = PEAC; b = TURQ; c = GOLD; } else if (k < 2.5) { a = AMB; b = GOLD; c = RUBY; } else if (k < 3.5) { a = ROSE; b = VIOL; c = vec3(1.0, 0.42, 0.20); }
  else if (k < 4.5) { a = EMER; b = TURQ; c = GOLD; } else if (k < 5.5) { a = vec3(0.50, 0.70, 1.0); b = vec3(0.86, 0.92, 1.0); c = vec3(0.16, 0.34, 1.0); l = vec3(0.62, 0.78, 1.0); } else if (k < 6.5) { a = GOLD; b = ROSE; c = AMB; } else { a = VIOL; b = PEAC; c = ROSE; }
}
vec3 PA, PB, PC, PL;

// ---- the ornament: one cell, -0.5..0.5. d = distance to the edge of the glass (below 0 inside), q = place on the piece, s = its half size, c = kind of glass
struct Tile { float d; vec2 q; float s; vec2 k; float c; };
void put(inout Tile t, float d, vec2 q, float s, vec2 k, float c) { if (d < t.d) t = Tile(d, q, s, k, c); }
void ring(inout Tile t, vec2 p, vec2 id, float n, float off, float r0, vec2 ab, float key, float c) {
  float st = 2.0 * PI / n, i = floor(atan(p.y, p.x) / st - off + 0.5) + off, a = i * st; vec2 e = vec2(cos(a), sin(a)), q = p - e * r0, l = vec2(dot(q, e), dot(q, vec2(-e.y, e.x)));
  l.y *= 1.0 + 0.45 * l.x / ab.x; put(t, (length(l / ab) - 1.0) * min(ab.x, ab.y), q, max(ab.x, ab.y), id + vec2(key + mod(i, n) * 0.37, key), c);
}
Tile flower(vec2 p, vec2 id) {
  Tile t = Tile(9.0, vec2(0), 1.0, id, 0.0); float r = length(p); float n = hash(id + 3.0) < 0.5 ? 8.0 : 12.0; vec2 sg = sign(p), c = p - 0.5 * sg, ci = id + 0.5 * sg;
  put(t, r - 0.072, p, 0.072, id, 3.0);
  ring(t, p, id, 8.0, 0.0, 0.150, vec2(0.056, 0.040), 11.1, 1.0);
  ring(t, p, id, n, 0.5, 0.272, n > 9.0 ? vec2(0.062, 0.052) : vec2(0.064, 0.074), 23.3, 0.0);
  ring(t, p, id, 16.0, 0.0, 0.376, vec2(0.026, 0.026), 31.7, 2.0);
  put(t, length(c) - 0.060, c, 0.060, ci * 1.7, 1.0);
  ring(t, c, ci * 1.7, 4.0, 0.5, 0.128, vec2(0.056, 0.036), 41.9, 2.0);
  vec2 e = p - (abs(p.x) > abs(p.y) ? vec2(0.5 * sg.x, 0.0) : vec2(0.0, 0.5 * sg.y)); put(t, length(e) - 0.040, e, 0.040, (id * 2.0 + p - e) * 1.3 + 7.0, 3.0);
  if (t.d > 0.028) { vec2 g = p * 16.0; float row = floor(g.y); g.x += 0.5 * mod(row, 2.0); vec2 h = fract(g) - 0.5; put(t, max(length(h) / 16.0 - 0.021, 0.030 - t.d), h / 16.0, 0.021, id * 16.0 + floor(g) + 0.3, 0.0); }
  return t;
}
Tile star(vec2 p, vec2 id) {
  Tile t = Tile(9.0, vec2(0), 1.0, id, 0.0); vec2 a = abs(p), sg = sign(p), c = p - 0.5 * sg; const float g = 0.011;
  float ds = min(max(a.x, a.y), (a.x + a.y) * 0.7071) - 0.345, st = PI / 4.0, i = floor(atan(p.y, p.x) / st + 0.5); vec2 e = vec2(cos(i * st), sin(i * st)); float u = dot(p, e), w = abs(dot(p, vec2(-e.y, e.x)));
  put(t, max(max(ds, 0.205 - u), w * 0.9239 - u * 0.3827) + g, p - e * 0.31, 0.12, id + vec2(i * 0.71, 5.5), mod(i, 2.0) < 0.5 ? 0.0 : 3.0);
  ring(t, p, id, 8.0, 0.0, 0.135, vec2(0.048, 0.040), 13.1, 1.0); put(t, length(p) - 0.065, p, 0.065, id + 0.4, 0.0);
  put(t, max(max(-ds, 0.105 - length(c)), max(a.x, a.y) - 0.5) + g, c + sg * 0.16, 0.13, id + sg * 0.21, hash(id + 8.0) < 0.5 ? 2.0 : 0.0);
  put(t, length(c) - 0.085, c, 0.085, (id + 0.5 * sg) * 1.9, 0.0); return t;
}
Tile field(vec2 p, vec2 id) { vec2 g = p * 6.0; float row = floor(g.y + 0.01); g.x += 0.5 * mod(row, 2.0); vec2 h = fract(g) - 0.5, k = id * 6.0 + floor(g); float r = 0.42; return Tile(((abs(h.x) + abs(h.y)) * 0.8 + 0.2 * length(h) - r) / 6.0, h / 6.0, r / 6.0, k + 0.13, hash(k) < 0.12 ? 1.0 : hash(k) < 0.22 ? 2.0 : 0.0); }
Tile band(vec2 p, vec2 id) { Tile t = Tile(9.0, vec2(0), 1.0, id, 0.0); put(t, (abs(p.x) + abs(p.y)) * 0.707 - 0.26, p, 0.30, id, mod(id.x, 2.0) < 0.5 ? 1.0 : 2.0); vec2 c = p - vec2(0.5 * sign(p.x), 0.0); put(t, length(c) - 0.12, c, 0.12, id + vec2(sign(p.x) * 0.5, 9.0), 3.0); return t; }
Tile lotus(vec2 p) {                                       // the crown of the dome
  Tile t = Tile(9.0, vec2(0), 1.0, vec2(3), 0.0); vec2 id = vec2(77.0, 3.0); put(t, length(p) - 0.052, p, 0.052, id, 0.0); ring(t, p, id, 8.0, 0.0, 0.100, vec2(0.036, 0.030), 3.1, 1.0); ring(t, p, id, 16.0, 0.0, 0.172, vec2(0.034, 0.027), 5.3, 0.0);
  ring(t, p, id, 16.0, 0.5, 0.240, vec2(0.038, 0.036), 7.7, 3.0); ring(t, p, id, 16.0, 0.0, 0.338, vec2(0.074, 0.050), 9.9, 0.0); ring(t, p, id, 16.0, 0.5, 0.412, vec2(0.024, 0.026), 12.1, 2.0); return t;
}
Tile pattern(float kind, vec2 p) { if (kind > 3.5) return lotus(p); vec2 id = floor(p), f = fract(p) - 0.5; return kind < 0.5 ? flower(f, id) : kind < 1.5 ? star(f, id) : kind < 2.5 ? field(f, id) : band(f, id); }

// ---- the rooms
float gR, gS, gB, gT, gW, gH, gN;
float arch(vec2 p, float w, float h, float n) {           // a cusped arch, below 0 in the opening
  p.x = abs(p.x); if (p.y < h) return p.x - w; p.y = (p.y - h) / 1.18; float st = PI / n, i = floor(atan(p.y, p.x) / st), a = (i + 0.5) * st, rf = w * 0.190 * 9.0 / n; vec2 c = (w - rf) * vec2(cos(a), sin(a)) * 1.02;
  return min(length(p - c) - rf, length(p) - (w - rf) * 0.985);
}
float air(vec3 p) {
  float z = mod(p.z, gB) - 0.5 * gB, x = abs(p.x), a = p.y > gS ? length(vec2(x, p.y - gS)) - gR : x - gR;
  if (gN > 0.5) a = min(a, max(arch(vec2(z, p.y - 0.35), 0.95, 1.05, 7.0), x - gR - 0.5));
  float w = abs(z) - 0.5 * gB + gT; return w <= a ? a : max(a, min(arch(p.xy, gW, gH, 9.0), w));   // the cross wall with its opening
}
float march(vec3 ro, vec3 rd, int n, float far) { float t = 0.02; for (int i = 0; i < n; i++) { float d = -air(ro + rd * t); if (d < 0.0008 * t + 0.0004) break; t += d * 0.94; if (t > far) return 200.0; } return -air(ro + rd * t) > 0.004 * t ? 200.0 : t; }

struct Hit { float t; vec3 p, n, T, B, rb; vec2 uv; float cell, kind, rib, glow, zone; vec3 gc; };
vec3 lampCol(int i) { return i == 1 ? PL : i == 2 ? PB : i == 3 ? PC : i == 4 ? PA : PL; }
void hall(vec3 ro, vec3 rd, inout Hit h, int n) {
  float t = march(ro, rd, n, 60.0); vec3 p = ro + rd * t; vec2 e = vec2(0.002, 0.0); float a0 = air(p);
  vec3 N = -normalize(vec3(air(p + e.xyy) - a0, air(p + e.yxy) - a0, air(p + e.yyx) - a0) + 1e-6);
  h.t = t; h.p = p; h.rib = 0.0; h.glow = 0.0; h.rb = vec3(0); h.zone = floor(p.z / gB + 0.5) + (p.y > gS ? 0.0 : 1.0); float z = mod(p.z, gB) - 0.5 * gB, bay = floor(p.z / gB), x = abs(p.x), sx = sign(p.x);
  if (abs(N.z) > 0.8 && abs(abs(z) - 0.5 * gB + gT) < 0.02) {                       // face of a cross wall
    h.zone = floor(p.z / gB + 0.5) + 1.0; h.T = vec3(1, 0, 0); h.B = vec3(0, 1, 0); float d = arch(p.xy, gW, gH, 9.0); h.cell = gN > 0.5 ? 0.42 : 0.80; h.uv = vec2(p.x + 0.5 * h.cell, p.y) / h.cell; h.kind = 0.0;
    if (d < 0.30) { h.kind = 9.0; h.rib = d < 0.075 || d > 0.262 ? 1.0 : 0.0; float rx = d < 0.075 ? (d - 0.037) / 0.037 : (d - 0.281) / 0.019; float a = p.y < gH ? (p.y - gH) / gW : atan((p.y - gH) / 1.18, x); h.cell = 0.19; vec2 c = vec2(a * gW / 0.21, (d - 0.168) / 0.19); h.uv = vec2(c.x, c.y + 0.5); h.kind = 3.0; h.T = normalize(vec3(-(p.y - gH) * sx, x, 0.0) * (p.y < gH ? vec3(0, 1, 0) : vec3(1))); h.B = cross(N, h.T); h.rb = normalize(vec3(p.x, max(p.y - gH, 0.0), 0.0)) * rx; if (abs(p.y - gH + 0.02) < 0.055) { h.rib = 1.0; h.rb = vec3(0, (p.y - gH + 0.02) / 0.055, 0); } }
  } else if (N.y < 0.98 && abs(z) > 0.5 * gB - gT + 0.01) {                         // inside of the opening
    h.T = vec3(0, 0, 1); h.B = normalize(cross(N, h.T)); h.cell = gT; h.uv = vec2(p.z / gT, (p.y < gH ? p.y : gH + gW * atan(p.y - gH, x)) / gT); h.kind = 2.0;
  } else if (gN > 0.5 && x > gR + 0.03) {                                           // a niche with a lamp
    h.T = vec3(0, 0, 1); h.B = vec3(0, 1, 0); h.cell = 0.48; h.uv = vec2(z, p.y - 0.35) / h.cell; h.kind = 0.0; if (abs(N.x) < 0.7) { h.kind = 2.0; h.cell = 0.36; h.T = normalize(cross(N, vec3(1, 0, 0)) + 1e-4); h.B = cross(N, h.T); h.uv = vec2(abs(N.z) > 0.6 ? p.y : z, x) / h.cell; }
    h.glow = 1.0;
  } else {
    h.T = vec3(0, 0, 1); h.B = normalize(cross(N, h.T)) * -sx; if (h.B.y < 0.0) h.B = -h.B; float s = p.y > gS ? gR * atan(p.y - gS, x) : p.y - gS; h.cell = gR * 0.5 * PI / (gN > 0.5 ? 4.0 : 8.0); h.uv = vec2(z, s) / h.cell; h.kind = mod(floor(h.uv.y) + bay, 2.0);
    h.uv.x += bay * 8.0; h.uv.y += sx * 40.0; float f = (fract(h.uv.y + 0.5) - 0.5) * h.cell; if (abs(f) < 0.03 && (gN > 0.5 ? p.y > gS - 0.1 : p.y > gS - 0.1 && mod(floor(h.uv.y + 0.5), 2.0) < 0.5)) { h.rib = 1.0; h.rb = h.B * f / 0.03; }
    if (gN > 0.5) { float d = arch(vec2(z, p.y - 0.35), 0.95, 1.05, 7.0); if (d < 0.09) { h.rib = 1.0; h.rb = normalize(vec3(0, max(p.y - 1.4, 0.0), z)) * (d - 0.045) / 0.045; } }
  }
  h.n = N;
}
void dome(vec3 ro, vec3 rd, inout Hit h) {
  const float R = 5.0; vec3 o = ro - vec3(0, R, 0); float b = dot(o, rd), t = -b + sqrt(b * b - dot(o, o) + R * R); vec3 p = ro + rd * t; h.rib = 0.0; h.glow = 0.0; h.rb = vec3(0); h.zone = 0.0; const float N = 12.0;
  if (p.y > R) {
    vec3 n = (p - vec3(0, R, 0)) / R; float az = atan(n.z, n.x), sp = length(n.xz), v = N / (2.0 * PI) * log(sp / (1.0 + n.y)), u = az * N / (2.0 * PI);
    h.n = -n; vec3 A = vec3(-n.z, 0, n.x) / max(sp, 1e-3), D = cross(A, n); D *= sign(D.y) * -1.0; // away from the top
    float wd = R * sp * 2.0 * PI / N;
    if (sp < 0.458) { h.T = vec3(1, 0, 0); h.B = vec3(0, 0, 1); h.uv = n.xz; h.kind = 4.0; h.cell = 5.0; h.rib = step(0.438, sp); h.rb = vec3(n.x, 0, n.z) / sp * (sp - 0.448) / 0.010; }
    else if (v > -0.32) { h.T = A; h.B = D; h.cell = wd; h.uv = vec2(u * 2.0, (v + 0.32) * 2.0 / 0.64); h.cell = wd * 0.5; h.kind = v > -0.27 && v < -0.05 ? 3.0 : 3.0; h.uv.y = (v + 0.16) / 0.5 + 0.5; h.rib = v > -0.045 || v < -0.275 ? 1.0 : 0.0; h.rb = D * (v > -0.1 ? (v + 0.022) / 0.022 : (v + 0.297) / 0.022); }
    else { vec2 q = vec2(u + v, u - v); h.T = (A + D) * 0.7071; h.B = (A - D) * 0.7071; h.uv = q; h.cell = wd * 0.7071; vec2 i = floor(q); h.zone = i.x; float lv = i.x - i.y; h.kind = mod(lv, 3.0) < 1.0 ? 1.0 : 0.0; h.uv = q; vec2 f = (fract(q + 0.5) - 0.5) / 0.027; bool xx = abs(f.x) < abs(f.y); float g = xx ? f.x : f.y; if (abs(g) < 1.0) { h.rib = 1.0; h.rb = (xx ? h.T : h.B) * g; } }
  } else {
    float a = dot(rd.xz, rd.xz), bb = dot(ro.xz, rd.xz), c = dot(ro.xz, ro.xz) - R * R; t = (-bb + sqrt(max(bb * bb - a * c, 0.0))) / a; p = ro + rd * t; vec3 n = vec3(p.x, 0, p.z) / R; float az = atan(n.z, n.x), w = 2.0 * PI * R / N, u = az * N / (2.0 * PI);
    h.n = -n; h.T = vec3(-n.z, 0, n.x); h.B = vec3(0, 1, 0); h.cell = w * 0.5; h.uv = vec2(u * 2.0, p.y / h.cell); h.kind = mod(floor(h.uv.y), 2.0); h.zone = floor(u);
    float d = arch(vec2((fract(u) - 0.5) * w, p.y - 3.1), 0.56, 0.75, 7.0); if (p.y < 3.05) d = 1.0;
    float D = arch(vec2((fract(u * 0.5) - 0.5) * w * 2.0, p.y), 1.55, 0.7, 9.0); if (D < d) d = D;
    if (d < 0.0) { h.glow = 2.0; h.gc = vec3(d, p.y, floor(u)); h.cell = p.y > 3.05 ? (fract(u) - 0.5) * w : (fract(u * 0.5) - 0.5) * w * 2.0; } else if (d < 0.08) { h.rib = 1.0; h.rb = h.T * sign(p.y > 3.05 ? fract(u) - 0.5 : fract(u * 0.5) - 0.5) * (d - 0.04) / 0.04; } if (abs(p.y - 3.0) < 0.05 || p.y > 4.92) { h.rib = 1.0; h.rb = h.B * (p.y > 4.0 ? (p.y - 4.96) / 0.04 : (p.y - 3.0) / 0.05); }
  }
  h.t = t; h.p = p;
}

// ---- the wave a kick sends over the mirrors, from the left, the right or the crown. It is gone before the next beat.
float waveAt(vec3 P, float late) {
  float spb = uBpm > 1.0 ? clamp(60.0 / uBpm, 0.34, 0.8) : 0.5, k = (MW.z - late) / (mix(0.30, 0.90, uSlow) * spb); if (k < 0.0 || k > 1.0) return 0.0;
  float x = (WS * pow(k, 0.85) - length(P - WO)) / WS; return MW.w * (x < 0.0 ? exp(-x * x * 900.0) : exp(-x * 6.5)) * (1.0 - smoothstep(0.55, 1.0, k));
}
float ringAt(vec3 P, float late) {                          // after the flash a thin ring of glints runs on over the glass until the next beat
  float spb = uBpm > 1.0 ? clamp(60.0 / uBpm, 0.34, 0.8) : 0.5, k = (MW.z - late) / (0.95 * spb); if (k < 0.0 || k > 1.0) return 0.0;
  float x = k - length(P - WO) / WS; return MW.w * (x < 0.0 ? exp(-x * x * 1500.0) : exp(-x * 13.0)) * (1.0 - smoothstep(0.75, 1.0, k)) * (1.0 - uSlow);
}
vec3 glassTint(float c, float r) { vec3 t = c < 0.5 ? CLEAR : c < 1.5 ? vec3(1.0, 0.10, 0.13) : c < 2.5 ? vec3(0.10, 0.90, 0.42) : vec3(1.0, 0.66, 0.24); return c > 0.5 && c < 2.5 && r > 0.8 ? vec3(0.12, 0.42, 1.0) : t; }
float lampAt(int i, float D, vec3 P, float late) {               // late: every piece answers a moment after its neighbour, so the light arrives tile by tile
  if (uSlow < 0.02) return LV[i]; float ago = D / 15.0; if (i > 5) return smoothstep(0.0, 0.2, M.w * 3.4 - float(i - 6) - 0.15) * 0.8 + M.x * 0.8;
  if (V == 1 && (i == 2 || i == 3 || i == 4)) ago = max(P.z - LP[5].z, 0.0) / 26.0;
  ago = (ago + late) * uSlow;                                // party songs: every lamp lands on the beat itself; slow songs: the light still travels
  vec4 a = past(0, ago), b = past(1, ago); return i == 1 ? a.x : i == 2 ? a.y : i == 3 ? a.z : i == 4 ? a.w : b.x;
}
// ---- the dancer: 1.72 m, faces -z, feet at 0. Joints are worked out once a picture.
const float DS = 1.15; vec3 DP, jS[2], jE[2], jW[2], jT[2]; float dYaw, dOpen, dHead, dHip, dBob, dTw;
float smin(float a, float b, float k) { float h = sat(0.5 + 0.5 * (b - a) / k); return mix(b, a, h) - k * h * (1.0 - h); }
float cap(vec3 p, vec3 a, vec3 b, float r, float s) { vec3 q = p - a, e = b - a; float h = sat(dot(q, e) / dot(e, e)); return length(q - e * h) - mix(r, s, h); }
void arm(float k, out vec3 e, out vec3 w, out vec3 t) {     // elbow, wrist and finger tips for the right arm: up, to the side, at the chest, on the hip, high diagonal, low sweep
  if (k < 0.5) { e = vec3(0.37, 1.63, -0.04); w = vec3(0.12, 1.87, -0.05); t = vec3(-0.6, 0.75, 0.0); } else if (k < 1.5) { e = vec3(0.45, 1.44, -0.05); w = vec3(0.69, 1.40, -0.12); t = vec3(0.6, 0.9, -0.2); }
  else if (k < 2.5) { e = vec3(0.44, 1.32, -0.10); w = vec3(0.20, 1.36, -0.24); t = vec3(-0.5, 0.9, -0.1); } else if (k < 3.5) { e = vec3(0.43, 1.23, 0.05); w = vec3(0.20, 1.07, -0.05); t = vec3(-0.8, -0.3, -0.2); }
  else if (k < 4.5) { e = vec3(0.39, 1.59, -0.03); w = vec3(0.58, 1.78, -0.06); t = vec3(0.9, 0.35, 0.0); } else { e = vec3(0.38, 1.24, -0.06); w = vec3(0.62, 1.17, -0.12); t = vec3(0.9, 0.5, -0.1); }
}
vec2 pose(float n) { return n < 0.5 ? vec2(0, 0) : n < 1.5 ? vec2(1, 1) : n < 2.5 ? vec2(0, 1) : n < 3.5 ? vec2(2, 4) : n < 4.5 ? vec2(3, 0) : n < 5.5 ? vec2(4, 2) : n < 6.5 ? vec2(1, 2) : n < 7.5 ? vec2(0, 3) : n < 8.5 ? vec2(4, 5) : vec2(1, 0); }
float eas(float x) { x = sat(x); return x * x * x * (x * (6.0 * x - 15.0) + 10.0); }
void dancerSet() {
  dYaw = MD.x; dOpen = MD.z; dTw = MK.x; float u = MA.z / max(MA.w, 0.05), b = uBeatPhase, go = (1.0 - uSlow) * (1.0 - uQuiet) * uDrums, br = mix(sin(0.9 * uTime), sin(PI * b), go); dHip = 0.045 * sin(PI * b) * go; dBob = 0.030 * (0.5 + 0.5 * cos(2.0 * PI * b)) * go; vec2 A = pose(MA.x), B = pose(MA.y); dHead = (mix(mod(MA.x, 2.0), mod(MA.y, 2.0), eas(u)) - 0.5) * 1.1;
  // shoulder first, then the wrist, then the hand, through a curve in front of the body
  for (int i = 0; i < 2; i++) { vec3 e0, w0, t0, e1, w1, t1; arm(A[i], e0, w0, t0); arm(B[i], e1, w1, t1); vec3 g = vec3(i == 0 ? 1.0 : -1.0, 1, 1), sh = vec3(0.165, 1.405, 0.0); float q = u - 0.10 * float(i), f = eas(q), f1 = eas(q - 0.12), f2 = eas(q - 0.28), c = f * (1.0 - f) * 4.0, c2 = f1 * (1.0 - f1) * 4.0;
    vec3 e = sh + 0.285 * normalize(mix(e0, e1, f) - sh + vec3(0.06, 0.0, -0.10) * c), w = e + 0.245 * normalize(mix(w0 - e0, w1 - e1, f1) + vec3(0.05, 0.0, -0.17) * c2 + vec3(0, 0.022 * br, -0.02)), t = w + 0.135 * normalize(mix(t0, t1, f2) + vec3(0, 0.16 * br, -0.02) + vec3(0.0, -0.5, -0.3) * c2);
    vec3 o = vec3(-0.4 * dHip, 0, 0); jS[i] = sh * g + o; jE[i] = e * g + o; jW[i] = w * g + o; jT[i] = t * g + o; }
}
float hemR(float y) { return 0.100 + 0.045 * smoothstep(0.0, 0.25, y) + (0.27 + 0.52 * dOpen) * pow(y, 1.25 + 0.35 * dOpen); }
float skirt(vec3 p) {
  p.x -= dHip * (1.0 - 0.5 * sat(1.14 - p.y)); float y = sat((1.15 - p.y) / 1.10), a = atan(p.z, p.x) - dTw * y * y, r = length(p.xz), R = hemR(y) * (1.0 + y * (0.055 * cos(a * 15.0) + (0.03 + 0.04 * dOpen) * sin(a * 3.0 + 1.7 * uBeatPhase)));
  return max((r - R) * (0.72 - 0.22 * dOpen), max(0.025 + dOpen * (0.10 + 0.045 * sin(a * 3.0 + 1.7 * uBeatPhase)) - p.y, p.y - 1.17));
}
float body(vec3 p, out float mt) {                          // mt: 0 skin, 1 skirt, 2 bodice, 3 hair
  p.y += dBob * smoothstep(0.0, 0.9, p.y); float d = p.y > 1.40 ? p.y - 1.17 : skirt(p); mt = 1.0;
  if (p.y < 0.72) return min(d, 0.94 - p.y);               // down here only the skirt is near
  vec3 o = vec3(-0.4 * dHip, 0, 0), q = p - o; q.z *= 1.35;
  float c = smin(cap(q, vec3(1.4 * dHip, 1.10, 0), vec3(0, 1.31, 0), 0.092, 0.122), cap(q, vec3(-0.12, 1.395, 0), vec3(0.12, 1.395, 0), 0.056, 0.056), 0.06) * 0.8; if (c < d) mt = 2.0; d = smin(d, c, 0.03);
  float n = 9.0; for (int i = 0; i < 2; i++) { float u = cap(p, jS[i], jE[i], 0.050, 0.037), l = smin(cap(p, jE[i], jW[i], 0.036, 0.022), cap(p, jW[i], jT[i], 0.026, 0.008), 0.02); if (min(u, l) < d) mt = u < l ? 2.0 : 0.0; d = smin(d, smin(u, l, 0.02), 0.025); }
  n = cap(p, o + vec3(0, 1.42, 0), o + vec3(0, 1.53, -0.01), 0.043, 0.038); if (n < d) mt = 0.0; d = smin(d, n, 0.03);
  vec3 h = p - o - vec3(0.25 * dHip, 1.605, -0.015); h.xz = rot(dHead) * h.xz; float f = length(h * vec3(1.20, 0.94, 1.05)) - 0.098; f = smin(f, length(h - vec3(0, -0.012, -0.100)) - 0.013, 0.025); f = smin(f, length(h - vec3(0, -0.078, -0.060)) - 0.022, 0.03);
  float hr = smin(length((h - vec3(0, 0.022, 0.022)) * vec3(1.12, 1.0, 1.0)) - 0.103, length(h - vec3(0, 0.020, 0.125)) - 0.056, 0.02); if (h.z < -0.045 + 0.35 * abs(h.x) && h.y < 0.075) hr = max(hr, 0.01);
  if (f < d) mt = 0.0; d = min(d, f); if (hr < d) mt = 3.0; d = min(d, hr);
  float sw = 0.10 * MD.y, y0 = 1.58; vec3 b0 = o + vec3(0, y0, 0.11), b1 = vec3(-0.6 * sw * 0.4, 1.24, 0.16 + 0.04 * dOpen), b2 = vec3(-sw * 0.55, 1.02 + 0.03 * dOpen, 0.19 + 0.12 * dOpen); float pl = min(cap(p, b0, b1, 0.026, 0.022), cap(p, b1, b2, 0.022, 0.008)); if (pl < d) mt = 3.0; return min(d, pl);
}
vec4 dancer(vec3 ro, vec3 rd, float px, out float tt) {     // colour and cover, tt = how far
  tt = 1e3; mat2 R = rot(dYaw); vec3 o = (ro - DP) / DS, r = rd; o.xz = R * o.xz; r.xz = R * r.xz; float a = dot(r.xz, r.xz), b = dot(o.xz, r.xz), rm = max(0.86, 1.13 * hemR(1.0)), c = dot(o.xz, o.xz) - rm * rm, q = b * b - a * c; if (q < 0.0) return vec4(0); q = sqrt(q); float t = max((-b - q) / a, 0.0), t1 = (-b + q) / a; if (t1 < 0.0) return vec4(0);
  if (r.y > 0.0) t1 = min(t1, (2.12 - o.y) / r.y); else { t = max(t, (2.12 - o.y) / r.y); t1 = min(t1, -o.y / r.y); } float best = 1e3, tb = t, mt; 
  for (int i = 0; i < 56; i++) { if (t > t1) break; float d = body(o + r * t, mt), k = d / t; if (k < best) { best = k; tb = t; } if (d < 0.0006 * t) { best = 0.0; break; } t += d * 0.85; }
  float cov = 1.0 - smoothstep(0.0, px, best); if (cov <= 0.0) return vec4(0); vec3 p = o + r * tb; vec2 e = vec2(0.003, 0); float z, d0 = body(p, mt); vec3 n = normalize(vec3(body(p + e.xyy, z), body(p + e.yxy, z), body(p + e.yyx, z)) - d0 + 1e-6);
  float y = 1.15 - p.y, yt = sat(y / 1.10), ang = atan(p.z, p.x) - dTw * yt * yt, gold = 0.0; vec3 alb = mt < 0.5 ? vec3(0.26, 0.115, 0.060) : mt > 2.5 ? vec3(0.018, 0.012, 0.012) : vec3(0.34, 0.012, 0.030);
  if (mt > 0.5 && mt < 1.5) { float hem = p.y - 0.025 - 0.10 * dOpen; gold = max(smoothstep(0.115, 0.105, hem), smoothstep(0.012, 0.006, abs(hem - 0.16))); gold = max(gold, smoothstep(0.022, 0.016, abs(p.y - 1.135))); }
  if (mt > 1.5 && mt < 2.5) gold = smoothstep(0.012, 0.007, abs(length(p.xy - vec2(0, 1.45)) - 0.085)); alb = mix(alb, vec3(0.50, 0.25, 0.05), gold);
  if (mt < 0.5 && p.y > 1.5) {                              // her face: eyes, brows, lips, soft cheeks
    vec3 h = vec3(p.x, p.y + dBob, p.z) - vec3(-0.15 * dHip, 1.605, -0.015); h.xz = rot(dHead) * h.xz; if (h.z < -0.03) { vec2 f = vec2(abs(h.x) - 0.036, h.y - 0.012 - 0.10 * (abs(h.x) - 0.036)), b = vec2(f.x, h.y - 0.036 + 6.0 * f.x * f.x);
      alb *= 1.0 - 0.45 * exp(-dot(f, f) * 2600.0); alb = mix(alb, vec3(0.012, 0.007, 0.006), max(smoothstep(1.15, 0.8, length(f / vec2(0.019, 0.0085))), 0.8 * smoothstep(1.2, 0.7, length(b / vec2(0.022, 0.0042)))));
      vec2 l = vec2(h.x, h.y + 0.047); alb = mix(alb, vec3(0.30, 0.012, 0.022), smoothstep(1.15, 0.75, length(l / vec2(0.019, 0.0085)))); } }
  vec2 g = vec2(ang * 15.0 / 6.2832 * 2.0, y * 11.0), gi = floor(g), gf = fract(g) - 0.5; float mir = mt > 0.5 && mt < 1.5 ? smoothstep(0.20, 0.12, length(gf)) : 0.0;   // mirror work sewn on the skirt
  float under = smoothstep(-0.55, -0.85, n.y) * step(p.y, 0.3); mir *= 1.0 - under; alb *= 1.0 - 0.85 * under;
  n.xz = n.xz * R; vec3 P = DP + DS * vec3(p.x * R[0][0] + p.z * R[0][1], p.y, p.x * R[1][0] + p.z * R[1][1]), col = vec3(0), all = vec3(0); float fr = pow(1.0 - sat(-dot(n, rd)), 2.5), bk = past(0, 0.0).x;
  for (int i = 0; i < NL; i++) { if (i == 1) continue; vec3 l = LP[i] - P; float D = length(l); l /= D; float lev = i == 0 ? 1.0 : lampAt(i, D, P, 0.0); vec3 k = LC[i] * lev / (1.0 + 0.5 * D * D); col += k * (alb * 0.8 * pow(sat(0.15 + 0.85 * dot(n, l)), 1.5) + (0.05 + 0.5 * gold) * pow(sat(dot(n, normalize(l - rd))), 24.0)); all += k; }
  float wv = MW.w * exp(-MW.z * 6.0); vec3 wl = normalize(WO - P); col += WC * wv * (alb + 0.12) * 0.75 * sat(0.2 + 0.8 * dot(n, wl)); all += WC * wv;
  col += (alb * 0.9 + 0.05) * PL * (0.02 + 0.03 * MC.w + 0.16 * M.x) * (0.5 + 0.5 * n.y); col += fr * (LC[0] * 0.14 + LC[1] * 0.10 * bk + PL * 0.35 * M.x + WC * wv) * (mt > 2.5 ? 0.4 : 1.0) * smoothstep(-0.4, 0.5, n.z + 0.4);
  col += mir * (all + GOLD * (0.05 * MC.w + 0.4 * M.x)) * (0.05 + 2.6 * pow(0.5 + 0.5 * sin(6.2832 * hash(gi) + 7.0 * dYaw + 5.0 * dTw + 0.8 * uTime), 22.0)); tt = tb * DS; return vec4(col, cov);
}
// ---- light on a hit point
vec3 shade(Hit h, vec3 rd, float px) {
  float nv = max(-dot(h.n, rd), 0.12), pix = h.t * px / nv, beatLight = past(1, 0.0).z, thump = max(MW.w * exp(-9.0 * MW.z), 1.3 * past(1, 0.0).w) * (1.0 - uSlow);
  float reach = V == 0 ? length(h.p - vec3(0, 3, 0)) : V == 2 ? 2.0 * length(h.p - LP[0]) : V == 3 ? length(h.p - DP - vec3(0, 1.2, 0)) : abs(h.p.z - LP[5].z) * 0.7, front = uDropAge * (V == 3 ? 13.0 : 20.0) * (1.0 - 0.75 * uSlow) - reach;   // the drop runs outward, tile by tile
  float on = M.x * (uDropAge < 30.0 ? smoothstep(-1.0, 0.5, front) * (1.0 + (V == 0 ? 0.6 : 2.5) * (1.0 - uSlow) * exp(-0.25 * front * front)) : 1.0), beat = 0.36 + 1.0 * past(1, reach / 18.0 * uSlow).z + 0.24 * thump;
  if (h.glow > 1.5) {                                       // lit arches: a lamp behind a second, smaller arch
    float up = h.gc.y > 3.05 ? 1.0 : 0.0, k = h.gc.z, w = up > 0.5 ? 0.56 : 1.55, y0 = up > 0.5 ? 3.1 : 0.0, y = h.gc.y - y0, l = up > 0.5 ? past(0, mod(k * 5.0, 16.0) * 0.02 * uSlow)[int(mod(k, 3.0)) + 1] : past(0, 0.1 * uSlow).x; vec3 c = up > 0.5 ? lampCol(1 + int(mod(k + 16.0, 3.0))) : PL;
    vec2 q = vec2(h.cell, y); float in2 = arch(vec2(q.x, q.y), w * 0.68, w * 1.2, 7.0), lv = 0.02 + 1.1 * l + 0.8 * on * beat; float lamp = exp(-length((q - vec2(0, 0.55 * w)) * vec2(1.2, 1.0)) * 2.6 / w);
    vec3 col = c * lv * (0.05 + 1.9 * lamp * lamp) * smoothstep(0.0, -0.05, in2) + c * lv * 0.10 * smoothstep(0.0, 0.03, in2) * (1.0 - 0.7 * smoothstep(0.0, 0.2, in2)) + (c * 0.35 + 0.5 * GOLD) * lv * 0.5 * smoothstep(0.022, 0.0, abs(in2 - 0.012));
    return col * (up > 0.5 ? 1.0 : 0.45);
  }
  Tile t = pattern(h.kind, h.uv); float s = t.s * h.cell, d = t.d * h.cell; vec2 q = t.q * h.cell; float glass = (1.0 - h.rib) * smoothstep(0.5 * pix, -0.5 * pix, d);
  vec2 r2 = hash2(t.k * 7.31 + 1.7), r3 = hash2(t.k * 3.17 + 9.1); vec2 tilt = (r2 - 0.5) * 0.42; float curv = mix(0.16, 0.70, r3.x * r3.x);
  // a beat bends the pieces a little as its ring passes, so the reflections jump outward from the flame
  float fd = length(h.p - LP[0]), wv = past(1, fd / 15.0 * uSlow).w; tilt += (hash2(t.k + 4.4) - 0.5) * 0.22 * wv * (1.0 - uSlow);
  vec2 m = tilt + curv * q / s; vec3 tint = glassTint(t.c, r3.y);
  // the colours change every eight bars, piece by piece, outward
  float bt = max(uBeat + uPhase - reach * 0.11 - 0.35 * r2.x, 0.0), ph = floor(bt / 32.0); vec3 pa, pb, pc, pl; pal(ph, pa, pb, pc, pl); if (t.c > 0.5 && t.c < 2.5) tint = mix(tint, t.c < 1.5 ? pa : pb, 0.8);
  // plaster: raised between the pieces, gold leaf on the ribs
  float ed = h.rib > 0.5 ? 0.0 : exp(-max(d, 0.0) / (0.006 + 0.07 * s)); vec3 pn = normalize(h.n + h.rb * 0.9 + (h.T * q.x + h.B * q.y) / s * 0.9 * ed);
  vec3 alb = mix(vec3(0.050, 0.026, 0.020), vec3(0.40, 0.20, 0.050), max(h.rib, 0.35 * ed)), dif = vec3(0), gls = vec3(0), spc = vec3(0);
  float fall = 0.0, bev = smoothstep(-0.16 * s, 0.0, d);     // bev: the cut edge of the glass
  for (int i = 0; i < NL; i++) {
    vec3 l = LP[i] - h.p; float D = length(l); l /= D; float lev = i == 0 ? 1.0 : lampAt(i, D, h.p, 0.13 * r2.x * r2.x * min(D, 3.0) / 3.0); if (i > 5) lev *= smoothstep(8.0, 6.0, D); if (lev < 0.004) continue; vec3 c = LC[i] * lev;
    vec3 hv = l - rd; float hn = dot(hv, h.n); if (dot(l, h.n) < 0.0) continue; float near = 1.0 / (1.0 + 0.12 * D * D + 0.02 * D * D * D * D); if (V == 2) near = 1.0 / (1.0 + 2.5 * D * D + 3.0 * D * D * D * D);
    dif += c * max(dot(pn, l), 0.0) * near; if (bev > 0.0 || h.rib > 0.5) spc += c * pow(max(dot(pn, normalize(hv)), 0.0), 40.0) * near; fall += near * lum(c);
    if (glass < 0.004) continue; vec2 hs = vec2(dot(hv, h.T), dot(hv, h.B)) / max(hn, 0.05), e = m - hs; float el = dot(e, e);
    float ri = max(LR[i] / D * 0.5 * s / curv, 0.0008), s2 = ri * ri + 0.30 * pix * pix; vec2 dq = e * s / curv; if (i == 0 || i > 5) dq.y *= dq.y > 0.0 ? 0.55 : 1.1;
    gls += c * (16.0 * pow(ri * ri / s2, 0.55) * exp(-dot(dq, dq) / s2) + 0.05 * exp(-el * 14.0)) * (0.10 + 2.4 * near);
  }
  // what else the glass sees: the far walls, themselves full of small flames
  vec2 eye = vec2(dot(rd, h.T), dot(rd, h.B)), g = m * 3.2 - 2.6 * eye + vec2(h.n.x + h.n.z, h.n.y) * 5.0 + vec2(0.23 * M.z, 0.15 * M.z), gi = floor(g), gj = hash2(gi + 2.2), gf = fract(g) - 0.5 - 0.6 * (gj - 0.5); float gb = hash(gi + 9.7), gs = 0.004 + 0.012 * gb + pow(3.2 * curv * pix / s, 2.0) * 0.25;
  float many = 1.6 * gb * gb * pow(0.008 / gs, 0.7) * exp(-dot(gf, gf) / gs), hh = fract(hash(gi + 5.5) + 0.31 * floor(bt / 8.0)); float zn = mod(h.zone + floor(bt / 8.0), 3.0); vec3 zc = zn < 0.5 ? pa : zn < 1.5 ? pb : pc, mc = hh < 0.6 ? zc : hh < 0.9 ? pl : CLEAR;
  float turn = abs(2.0 * fract(0.5 * r2.y + dot(eye, r3 - 0.5) * 3.5 + 0.03 * M.z * (r3.x - 0.5)) - 1.0), facet = pow(turn, 3.0) * (0.55 + 0.45 * clamp(dot(q, vec2(0.6, 0.8)) / s, -1.0, 1.0)); vec3 far = CANDLE * min(fall, 1.5);
  float gv = MC.w, wa = waveAt(h.p, 0.07 * r2.x), fa = pow(turn, 1.6) * (0.7 + 0.3 * clamp(dot(q, vec2(0.6, 0.8)) / s, -1.0, 1.0)); vec3 wt = mix(vec3(1), 1.0 / max(tint, 0.25), 0.75);
  gls += WC * wt * wa * (4.0 * many + 2.4 * fa * fa + 0.40 * fa + 0.04) + mix(WC, CLEAR, 0.35) * wt * ringAt(h.p, 0.05 * r2.x) * (4.0 * many + 2.2 * fa * fa) + gv * (0.55 + 1.3 * beatLight + 2.6 * thump) * mix(pl, zc, 0.55) * (0.7 * many + 0.12 * fa + 0.003);
  float pick = step(0.955, hash(t.k * 1.7 + MC.y * 3.1)) * exp(-uSnareAge / 0.085) * (1.0 - uQuiet) * (1.0 - 0.7 * uSlow) * mix(smoothstep(0.35, 0.8, beatLight), 1.0, uSlow); gls += vec3(1.0, 0.92, 0.75) * wt * pick * (9.0 * exp(-dot(q, q) / (s * s) * 6.0) + 0.7);   // a snare lights single pieces
  dif += WC * wa * 0.45 + pl * gv * 0.02; spc += (WC * wa * 0.8 + pl * gv * 0.04) * pow(max(dot(pn, normalize(vec3(0.2, -0.3, -0.3) - rd)), 0.0), 8.0);
  gls += far * (1.1 * many + 0.045 * facet + 0.006) + on * beat * (mc * 5.0 * many + mix(pl, zc, 0.88) * (2.3 * facet + 0.07)); gls *= tint;
  dif += pl * on * beat * 0.16 * max(0.2, 0.6 + 0.6 * pn.y); spc += pl * on * beat * 0.5 * pow(max(dot(pn, normalize(vec3(0.2, -0.3, -0.3) - rd)), 0.0), 12.0);
  if (h.rib > 0.5) { vec3 rr = reflect(rd, pn); spc += (pl * on * beat * 0.9 + CANDLE * min(fall, 1.0) * 0.12) * smoothstep(0.55, 0.85, noise(rr * 3.5 + h.p * 1.2)); }
  vec3 col = mix(alb * (dif + 2.0 * spc) * (0.45 + 0.55 * smoothstep(0.0, 0.015, d + h.rib)), gls * (1.0 - 0.7 * bev) + tint * spc * 0.25 * bev, glass);
  if (V == 1 && h.glow > 0.5) { float z = mod(h.p.z, gB) - 0.5 * gB; int i = h.p.x < 0.0 ? 2 : 3; float l = length(vec2(z, h.p.y - 1.15)); col += LC[i] * (0.010 + 0.10 * lampAt(i, 0.0, h.p, 0.0) + 0.05 * on * beat) * (exp(-2.2 * l) + 1.2 * exp(-60.0 * l * l)); }
  return col;
}

// Now and then a drop brings a shower of marigold and rose petals from the roof. Real places in the room, so they pass the camera.
void petals(inout vec3 col, vec3 o, vec3 r, float lim, float td, float cov) {
  float age = MT.y; if (age <= 0.0) return; const float v = 1.25; float fallen = v * age, top = V == 0 ? 9.0 : V == 2 ? o.y + 0.9 : 4.2; int n = V == 0 ? 9 : V == 2 ? 3 : 6; vec3 li = LC[0] * 0.16 + PL * (0.30 + 1.1 * past(1, 0.0).z);
  for (int i = n - 1; i >= 0; i--) {
    float t, id, st; vec2 q;
    if (V == 0) { st = 0.95; id = float(i) + floor(fallen / st); t = (st * (id + 1.0) - fallen + 0.3) / max(r.y, 0.05); st *= id + 1.0; vec3 w = o + r * t; q = w.xz; }
    else { float sp = V == 2 ? 0.27 : 0.9, dz = V == 2 ? -1.0 : 1.0; id = V == 2 ? float(i) : floor(o.z / sp) + 1.0 + float(i); t = V == 2 ? (0.80 - sp * id - o.z) / min(r.z, -0.05) : (id * sp - o.z) / max(r.z, 0.05); vec3 w = o + r * t; q = vec2(w.x, w.y + fallen); st = 0.0; }
    if (t < 0.25 || t > lim || (t > td && cov > 0.5)) continue; float cs = V == 0 ? 0.85 : V == 2 ? 0.30 : 0.50; q.x += 0.37 * id; vec2 g = q / cs, c = floor(g), h = hash2(c + id * 17.3), k = hash2(c * 1.7 + id * 5.1 + 3.0); if (h.x < 0.25) continue;
    float from = V == 0 ? st : (c.y + 0.5) * cs; if (from < top || from > top + v * 11.0) continue;
    float s = age * (1.6 + 2.4 * k.x) + 6.3 * k.y; vec2 e = (fract(g) - 0.5 - 0.42 * (h - 0.5) - vec2(0.12 * sin(s), 0.05 * cos(2.0 * s))) * cs; e = rot(6.3 * k.x + 0.6 * sin(s)) * e; float face = cos(s * 1.3 + 4.0 * h.y), a = V == 0 ? 0.085 : V == 2 ? 0.020 : 0.036;
    e.y /= 0.25 + 0.75 * abs(face); e.x /= 1.0 - 0.35 * e.y / a; float d = length(e / vec2(0.68, 1.0)) - a, w = t * 0.0022; vec3 pc = k.y < 0.45 ? vec3(1.0, 0.34, 0.02) : k.y < 0.75 ? vec3(1.0, 0.55, 0.04) : vec3(0.85, 0.02, 0.08);
    col = mix(col, pc * li * (0.70 + 0.30 * abs(face)) * (0.75 + 0.35 * e.y / a) * (V == 0 ? 1.3 : 1.0), smoothstep(w, -w, d) * smoothstep(0.5, 1.3, V == 2 ? t + 0.6 : t));
  }
}
vec3 pic(vec2 p, out float blur) {
  float T = uTime, c = M.z, sd = fract(uViewSeed * 0.137); vec3 ro, fw, up = vec3(0, 1, 0); float zoom;
  float calm = mix(0.3, 1.0, uSlow), flick = 1.0 + calm * (0.10 * (noise(vec2(T * 9.0, 1.0)) - 0.5) + 0.12 * (noise(vec2(T * 3.0, 7.0)) - 0.5)), camz = 0.0; vec3 jit = 0.012 * calm * (vec3(noise(vec2(T * 7.0, 3.0)), noise(vec2(T * 6.0, 5.0)), noise(vec2(T * 8.0, 9.0))) - 0.5);
  gR = 2.15; gS = 2.6; gB = 4.0; gT = 0.30; gW = 1.80; gH = 2.25; gN = 1.0;
  if (V == 0) {
    ro = vec3(0.5 * sin(0.11 * T), 1.0, 0.5 * cos(0.13 * T)); float a = M.y + sd * 6.3, tl = 0.40 + 0.10 * sin(0.07 * T); fw = vec3(sin(tl) * cos(a), cos(tl), sin(tl) * sin(a)); up = vec3(cos(a), 0, sin(a)) * -1.0; zoom = 0.95 - 0.20 * M.w;
    LP[0] = vec3(2.5 * cos(0.83 * c), 4.6 + 1.3 * sin(0.57 * c), 2.5 * sin(1.07 * c)); vec3 sx = vec3(-sin(a), 0, cos(a)), sy = vec3(cos(a), 0, sin(a));
    LP[1] = vec3(0, 2.0, 0) + sy * 1.0; LP[2] = sx * -4.0 + vec3(0, 4.0, 0); LP[3] = sx * 4.0 + vec3(0, 4.0, 0); LP[4] = vec3(0, 8.6, 0); LP[5] = sy * 2.8 + vec3(0, 5.4, 0);
    for (int i = 6; i < 9; i++) { float q = c * 0.9 + float(i) * 2.1; LP[i] = vec3(2.9 * cos(q), 5.0 + sin(q * 1.3), 2.9 * sin(q)); }
  } else if (V == 1) {
    float sg = fract(sd * 7.0) < 0.5 ? 1.0 : -1.0, hi = fract(sd * 13.0); camz = MT.x + sd * 200.0; ro = vec3(sg * (-0.55 + 0.25 * sin(0.17 * T)), mix(0.55, 1.55, hi), camz); fw = normalize(vec3(sg * (0.10 + 0.05 * sin(0.13 * T)), mix(0.26, 0.08, hi), 1.0)); zoom = 0.78 - 0.16 * M.w;
    LP[0] = vec3(1.0 * sin(0.9 * c), 1.9 + 0.4 * sin(1.3 * c), camz + 5.5 + 2.5 * sin(0.43 * c));
    LP[1] = vec3(0, 1.7, camz + 26.0); LP[2] = vec3(0); LP[3] = LP[2]; LP[4] = LP[2]; LP[5] = vec3(0, 2.0, camz + 0.5); for (int i = 6; i < 9; i++) LP[i] = vec3(1.2 * sin(c + float(i) * 2.0), 2.1 + 0.4 * cos(c * 1.2 + float(i)), camz + 3.0 + 3.5 * float(i - 6));
  } else if (V == 2) {
    ro = vec3(0.10 * T + sd * 90.0, 1.5 + 0.10 * sin(0.2 * T), 1.05); fw = normalize(vec3(0.55, 0.05, -1.0)); zoom = 0.60 - 0.12 * M.w;
    LP[0] = ro + vec3(0.55 + 0.50 * sin(0.8 * c), 0.03 + 0.26 * sin(1.27 * c), -0.66 + 0.12 * sin(0.63 * c)); LP[1] = ro + vec3(0.6, -1.1, 0.2); LP[2] = ro + vec3(-0.9, 0.3, 0.1); LP[3] = ro + vec3(2.9, 0.4, 0.3); LP[4] = ro + vec3(1.0, 1.4, 0.1); LP[5] = ro + vec3(0.2, 0.0, 0.8);
    for (int i = 6; i < 9; i++) LP[i] = ro + vec3(0.2 + 0.75 * float(i - 6) + 0.2 * sin(c + float(i)), 0.42 * sin(c * 0.9 + float(i) * 2.0), -0.55);
  } else {
    gR = 4.4; gS = 2.7; gB = 5.0; gT = 0.35; gW = 1.95; gH = 1.45; gN = 0.0; float ar = sin(0.12 * T + 6.3 * sd), hi = 0.5 + 0.5 * sin(0.10 * T + 40.0 * sd); ro = vec3(0.95 * ar, mix(0.55, 1.55, hi), 0.9 + 0.25 * sin(0.09 * T)); fw = normalize(vec3(-0.25 * ar, mix(0.21, -0.02, hi), 1.0)); zoom = 0.60 - 0.12 * M.w; DP = vec3(0.30 * sin(0.33 * T), 0, 4.35); dancerSet();
    LP[0] = DP + vec3(1.60 * sin(c), 1.50 + 0.25 * sin(1.4 * c) - 0.55 * max(-cos(c), 0.0), 1.35 * cos(c));   // it dips as it passes in front of her, never over her face
    LP[1] = vec3(0, 1.3, 13.8); LP[2] = vec3(-3.2, 1.8, 2.2); LP[3] = vec3(3.2, 1.8, 2.2); LP[4] = vec3(0, 4.6, 7.5); LP[5] = vec3(0, 2.2, 0.6);
    for (int i = 6; i < 9; i++) LP[i] = vec3(1.7 * sin(c * 0.7 + float(i) * 2.1), 2.2 + 0.5 * cos(c + float(i)), 3.0 + 1.2 * float(i - 6));
  }
  zoom *= 1.0 + 0.24 * (1.0 - exp(-uDropAge * 12.0)) * exp(-uDropAge * 1.2) * (1.0 - uSlow);   // the drop throws the picture wide open, then it settles
  LP[0] += jit; vec3 rt = normalize(cross(fw, up)), uu = cross(rt, fw), rd = normalize(fw + zoom * (p.x * rt + p.y * uu)); float px = 2.0 * zoom / uRes.y;
  float fl = flick * mix(1.0, 0.45, uQuiet) * (1.0 + 0.7 * uHold) * (V == 2 ? 1.3 : V == 0 ? 4.0 : V == 3 ? 2.0 : 1.8);
  fl *= 1.0 + (1.0 - uSlow) * (1.0 - 0.6 * M.x) * (0.9 * past(1, 0.0).z + 1.4 * max(MW.w * exp(-9.0 * MW.z), 1.3 * past(1, 0.0).w));   // the flames flare on the beat; in a dark build they carry it
  LC[0] = CANDLE * fl; LR[0] = 0.05; for (int i = 1; i < 6; i++) { LC[i] = lampCol(i) * (V == 0 ? 12.0 - 7.0 * M.x : V == 2 ? 7.0 : V == 3 ? 11.0 : 5.0); LR[i] = 0.11; } for (int i = 6; i < 9; i++) { LC[i] = CANDLE * fl * 0.8; LR[i] = 0.05; }

  float wo = MW.y; vec3 sd3 = V == 0 ? vec3(-fw.z, 0, fw.x) / max(length(fw.xz), 0.01) : vec3(-1, 0, 0); float jw = mod(MC.x, 3.0); WC = jw < 0.5 ? PA : jw < 1.5 ? PB : PC; WS = V == 0 ? 11.0 : V == 1 ? 13.0 : V == 2 ? 5.0 : 9.5;
  WO = V == 0 ? (wo < 0.5 ? -sd3 * 4.9 + vec3(0, 3, 0) : wo < 1.5 ? sd3 * 4.9 + vec3(0, 3, 0) : vec3(0, 10, 0)) : V == 1 ? vec3(wo < 0.5 ? -gR : wo < 1.5 ? gR : 0.0, wo < 1.5 ? 1.4 : gS + gR, camz + 3.6) : V == 2 ? vec3(ro.x + (wo < 0.5 ? -0.5 : wo < 1.5 ? 3.4 : 0.8), ro.y + (wo < 1.5 ? 0.0 : 1.3), 0) : vec3(wo < 0.5 ? -4.2 : wo < 1.5 ? 4.2 : 0.0, wo < 1.5 ? 1.5 : 4.0, 4.6);
  Hit h; vec3 att = vec3(1), flo = vec3(0), col = vec3(0), r0 = rd, o0 = ro; float t0 = 1e3;
  if (V == 0) { dome(ro, rd, h); t0 = h.t; }
  else if (V == 2) { h.t = -ro.z / min(rd.z, -0.02); h.p = ro + rd * h.t; h.n = vec3(0, 0, 1); h.T = vec3(1, 0, 0); h.B = vec3(0, 1, 0); h.rib = 0.0; h.glow = 0.0; h.rb = vec3(0); t0 = h.t;
    float ax = fract(h.p.x / 1.8) * 1.8 - 0.9, d = arch(vec2(ax, h.p.y), 0.66, 1.45, 9.0), i = floor(h.p.x / 1.8), r = d - 0.03, r2 = d - 0.150; h.cell = d < 0.0 ? 0.62 : 0.36; h.uv = vec2(ax + (d < 0.0 ? 0.31 : 0.18), h.p.y - 1.45) / h.cell; h.uv.x += i * (d < 0.0 ? 8.0 : 5.0); h.kind = d < 0.0 ? 0.0 : 1.0; h.zone = d < 0.0 ? i : 0.0;
    vec2 gd = normalize(vec2(ax, max(h.p.y - 1.45, 0.0))); if (abs(r) < 0.024) { h.rib = 1.0; h.rb = vec3(gd, 0) * r / 0.024; } else if (abs(r2) < 0.014) { h.rib = 1.0; h.rb = vec3(gd, 0) * r2 / 0.014; }
    else if (d > 0.0 && d < 0.15) { h.kind = 3.0; h.cell = 0.085; float a = h.p.y < 1.45 ? h.p.y - 1.45 : 0.66 * atan((h.p.y - 1.45) / 1.18, abs(ax)); h.uv = vec2(a / 0.095 + i * 40.0 + 20.0 * sign(ax), (d - 0.095) / 0.085 + 0.5); h.T = normalize(vec3(-gd.y, gd.x, 0)); h.B = vec3(gd, 0); }
    float cp = h.p.y - 1.44; float cd = abs(ax) - 0.66; if (abs(cp) < 0.036 && cd > -0.03 && cd < 0.19) { h.rib = 1.0; h.rb = vec3(0, abs(cp) > 0.018 ? sign(cp) * (abs(cp) - 0.027) / 0.009 : cp / 0.018, 0); } }
  else {
    hall(ro, rd, h, 90); t0 = h.t; float tf = rd.y < 0.0 ? -ro.y / rd.y : 1e3;
    if (tf < h.t) { t0 = tf; vec3 fp = ro + rd * tf; vec2 g = fract(fp.xz * 1.25) - 0.5; float k = smoothstep(0.012, 0.0, abs(min(max(abs(g.x), abs(g.y)), (abs(g.x) + abs(g.y)) * 0.7071) - 0.33)); vec3 n = normalize(vec3(0.010 * (noise(fp.xz * 9.0) - 0.5), 1.0, 0.010 * (noise(fp.xz * 9.0 + 40.0) - 0.5)));
      att = vec3(0.74, 0.66, 0.60) * mix(0.50, 1.0, pow(1.0 + rd.y, 3.0)) * (1.0 - 0.45 * k);
      for (int i = 0; i < NL; i++) { vec3 l = LP[i] - fp; float D = length(l), lev = i == 0 ? 1.0 : lampAt(i, D, fp, 0.0); flo += LC[i] * lev * (i > 5 ? 0.4 : 1.0) * max(l.y / D, 0.0) / (1.0 + 0.5 * D * D); } flo += WC * waveAt(fp, 0.0) * 0.5 + PL * (0.04 * MC.w + 0.08 * M.x);
      flo *= mix(vec3(0.115, 0.085, 0.066) * (0.75 + 0.5 * fbm(fp.xz * 2.3 + 3.0 * noise(fp.xz * 1.1))), vec3(0.30, 0.17, 0.05), k); if (V == 3) flo *= 1.0 - 0.65 * exp(-dot(fp.xz - DP.xz, fp.xz - DP.xz) * 2.2); rd = reflect(rd, n); ro = fp + vec3(0, 0.002, 0); hall(ro, rd, h, 50); h.t += tf; }
    if (V == 1) { float bc = (floor(h.p.z / gB) + 0.5) * gB; LP[2] = vec3(-gR - 0.15, 1.15, bc); LP[3] = vec3(gR + 0.15, 1.15, bc); LP[4] = vec3(0, gS + 1.1, bc); }
  }
  col = shade(h, rd, att.x > 0.99 ? px : px * 2.5); if (V == 1 || V == 3) col *= exp(-max(h.t - 8.0, 0.0) * 0.045);

  // light in the air, the flame itself, and the dancer in the last arch
  for (int s = 1; s >= 0; s--) {                              // first what the floor mirrors, then the room itself
    if (s == 1 && att.x > 0.99) continue; vec3 o = s == 0 ? o0 : ro, r = s == 0 ? r0 : rd; float lim = s == 0 ? t0 : h.t; vec3 a = vec3(0);
    float td = 1e3; vec4 dn = vec4(0); vec3 af = vec3(0);
    if (V == 3) { float t = (9.55 - o.z) / r.z; vec3 q = o + r * t; float bk = past(0, 0.0).x; if (t > 0.0 && t < lim) { vec2 e = q.xy - vec2(0, 1.35); col += mix(LC[0] * 0.38, LC[1] * 0.18, sat(2.0 * bk)) * exp(-dot(e, e) * 0.55) * (0.20 + 0.7 * bk + 0.20 * M.x); } dn = dancer(o, r, px, td); if (td > lim) dn.a = 0.0; }
    for (int i = 0; i < NL; i++) { if (i > 0 && i < 6) continue; vec3 l = LP[i] - o; float t = dot(l, r); if (t < 0.0 || t > lim) continue; float lev = i == 0 ? 1.0 : lampAt(i, 0.0, o, 0.0); if (lev < 0.01) continue; vec3 q = o + r * t - LP[i]; vec2 e = vec2(dot(q, rt), dot(q, V == 0 ? uu : vec3(0, 1, 0))) / (V == 2 ? 0.030 : 0.055);
      float fy = e.y, bend = 0.16 * sin(fy * 1.6 - T * 6.0) * max(fy, 0.0) * 0.5, w = fy < 0.0 ? 0.62 * sqrt(max(1.0 - fy * fy, 0.0)) : 0.62 * pow(max(1.0 - fy / 3.0, 0.0), 1.25) * (1.0 + 0.35 * fy * exp(-fy)), u = abs(e.x + bend) / max(w, 0.02), f = smoothstep(1.0, 0.55, u) * smoothstep(-1.0, -0.6, fy) * smoothstep(3.0, 1.9, fy), core = f * smoothstep(0.9, 0.2, u + 0.25 * max(fy, 0.0));
      float r2 = dot(e, e); vec3 fc = (vec3(3.2, 1.25, 0.25) * f + vec3(6.0, 4.6, 2.4) * core + CANDLE * (0.55 / (1.0 + r2 * 0.5) + (V == 2 ? 0.03 : V == 3 && i > 5 ? 0.012 : 0.06) / (1.0 + r2 * 0.03))) * lev * (i > 5 ? 0.6 : 1.0) * mix(1.0, 0.5, uQuiet); if (t < td) af += fc; else a += fc; }
    if (V == 1) { float bk = past(0, 0.0).x; vec3 l = LP[1] - o; float t = min(dot(l, r), lim); vec3 q = l - r * t; a += LC[1] * bk * 0.25 * exp(-dot(q, q) * 0.10) * smoothstep(4.0, 24.0, t); }
    col = mix(col + a, dn.rgb, dn.a) + af; if (s == 1) col = col * att + flo; else { petals(col, o, r, lim, td, dn.a); soft = att.x < 0.99 && dn.a <= 0.0; }
  }
  col *= 1.0 - 0.72 * uQuiet; if (any(isnan(col)) || any(isinf(col))) col = vec3(0);
  blur = V == 2 ? 0.55 * sat(abs(t0 - 1.3) / t0 * 1.3 - 0.25) : 0.0;
  return min(col, vec3(9.0));
}
void main() {                                                 // two samples a pixel keep the thin gold lines clean; the polished floor is soft and needs only one
  V = int(uView + 0.5); M = texelFetch(uSim, ivec2(0, 2), 0); MW = texelFetch(uSim, ivec2(1, 2), 0); MC = texelFetch(uSim, ivec2(2, 2), 0); MD = texelFetch(uSim, ivec2(3, 2), 0); MA = texelFetch(uSim, ivec2(4, 2), 0); MK = texelFetch(uSim, ivec2(5, 2), 0); MT = texelFetch(uSim, ivec2(7, 2), 0); pal(floor(uBeat / 32.0), PA, PB, PC, PL); vec2 p = (vUv - 0.5) * vec2(uRes.x / uRes.y, 1.0) * 2.0, o = vec2(0.5, 0.25) / uRes.y; float b;
  vec4 l0 = past(0, 0.0); LV[0] = 1.0; LV[1] = l0.x; LV[2] = l0.y; LV[3] = l0.z; LV[4] = l0.w; LV[5] = past(1, 0.0).x; for (int i = 6; i < 9; i++) LV[i] = smoothstep(0.0, 0.2, M.w * 3.4 - float(i - 6) - 0.15) * 0.8 + M.x * 0.8;
  vec3 a = pic(p + o, b), c = soft ? a : pic(p - o, b); oCol = vec4(0.5 * (a + c), b);
}
