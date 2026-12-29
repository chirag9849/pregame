// name: Pyramid
// views: 4
// sim: 4 1
in vec2 vUv; out vec4 oCol;
// A stepped pyramid of light tubes and screens on a black mirror stage, a wall of triangles behind it, a corridor of light behind that. Metres; camera looks along +z.
const float TIERS = 8.0, TH = 1.6, B0 = 9.0, WALL = 14.3, FLOOR = -1.7, S = 11.5, CY = 9.0;
float gStage, gTop, gBack, after, L1, L2, L3, L4, opn, climb, hands, run, party, lamp, dark, capY, capA, rain, look, hitN, hitE, phrase; vec3 cA, cB, cC, cH;
const vec3 WHITE = vec3(1.0, 0.93, 0.86), RED = vec3(1.0, 0.022, 0.03);

vec3 pal(float i) { i = mod(i, 7.0); return i < 1.0 ? vec3(0.03, 0.16, 1.0) : i < 2.0 ? vec3(1.0, 0.03, 0.32) : i < 3.0 ? vec3(0.02, 0.85, 0.25) : i < 4.0 ? vec3(0.42, 0.05, 1.0) : i < 5.0 ? vec3(1.0, 0.27, 0.02) : i < 6.0 ? vec3(0.02, 0.6, 0.95) : vec3(1.0, 0.55, 0.02); }
vec3 hue(float h) { vec3 c = sat(abs(fract(h + vec3(0.0, 0.667, 0.333)) * 6.0 - 3.0) - 1.0); return c * c * vec3(1.0, 0.8, 1.0) + 0.02; }
float line(float d, float r, float px) { return sat((r + px - d) / (2.0 * px)) * min(1.0, r / px * 1.6); }

// ---- what the pyramid shows
float tierLamp(float i, float u) {
  float low = smoothstep(5.0, 1.0, i), top = smoothstep(3.5, 6.5, i), mid = 1.0 - max(low, top);
  float v = gStage * low + gTop * top + 0.8 * gBack * mid + 0.7 * mix(uLeft, uRight, smoothstep(-2.0, 2.0, u)) + 0.9 * uStreak * step(0.6, hash(i + uStreakSeed * 7.0));
  return min(v, 1.5);
}
float held(float i) { return 0.8 * (uHoldLow * smoothstep(4.0, 0.0, i) + uHoldBody * smoothstep(3.0, 0.0, abs(i - 3.0)) + uHoldLead * smoothstep(3.0, 0.0, abs(i - 6.0)) + uHoldAir * smoothstep(5.0, 8.0, i)) + 0.25 * uHold; }
vec3 tierCol(float i, float a) {
  vec3 c = mix(cA, cC, smoothstep(0.25, 0.75, 0.5 + 0.5 * sin(i * 0.55 - run * 0.35 + a)));
  return mix(c, hue(i * 0.09 - run * 0.11 + a * 0.05), rain);
}
// the beat: every hit one clear block of the pyramid jumps from dark to bright and falls back, never the same block twice in a row; two blocks once the wall is open
float blockOne(float k, float i, float u) {
  float a = abs(u);
  if (k < 0.5) return step(i, 2.5);                       // the foot
  if (k < 1.5) return step(a, 1.75);                      // a column up the middle
  if (k < 2.5) return step(4.5, i);                       // the top
  if (k < 3.5) return step(0.5, mod(i, 2.0));             // every second step
  if (k < 4.5) return step(B0 - i - 2.4, a);              // the corners
  if (k < 5.5) return step(abs(i - 3.5), 1.0);            // the belt
  return step(abs(a - 0.6 * (7.0 - i)), 1.0);             // a big arrow
}
float block(float i, float u) {
  if (hitE < 0.004) return 0.0; float k = mod(hitN * 3.0 + floor(hitN / 7.0), 7.0), v = blockOne(k, i, u);
  if (opn > 0.3) v = max(v, blockOne(mod(k + 2.0, 7.0), i, u)); return v * hitE * sqrt(hitE);
}
// screen picture in whole pixels: x = pixels from the middle, y = pixels from the ground (4 a tier), w = half width of this tier in pixels
vec3 show(vec2 c, float w, float i, float side) {
  float x = abs(c.x) / 30.0, y = c.y / 32.0, v = 0.0, k = look;
  if (k < 0.5) v = smoothstep(0.02, 0.10, spec(0.03 + 0.8 * x * x + 0.1 * x, 0.0) * 1.25 - y * 0.9);                      // the spectrum, standing on the ground
  else if (k < 1.5) v = pow(spec(0.02 + 0.85 * x, i * 0.10 + mod(c.y, 4.0) * 0.025), 2.0) * 1.7;                          // the last second of sound climbs the steps
  else if (k < 2.5) v = step(fract((c.y - abs(c.x)) / 14.0 - run * 0.5), 0.34);                                          // arrows racing up
  else if (k < 3.5) v = step(fract((abs(c.x) + abs(c.y - 15.0)) / 12.0 - run * 0.5), 0.32);                                     // diamonds
  else if (k < 4.5) v = step(fract(c.y / 12.0 - run * 0.5), 0.45) * step(0.12, fract(abs(c.x) / 9.0 + run * 0.25 * (mod(i, 2.0) * 2.0 - 1.0)));   // bands climbing, cut by gaps that run sideways
  else if (k > 9.5) v = step(fract((c.y + abs(mod(c.x + 100.0, 20.0) - 10.0)) / 13.0 - run * 0.4), 0.38);                 // zigzags
  else if (k > 8.5) v = step(fract(atan(c.y - 14.0, c.x) / 6.2832 * 3.0 + length(vec2(c.x, c.y - 14.0)) / 34.0 - run * 0.35), 0.36);   // a big spiral
  else if (k > 7.5) { float s = hash(floor(c.x / 2.0)); v = smoothstep(0.55, 0.0, fract(c.y / 32.0 + run * (0.15 + 0.25 * s) + s * 7.0)); v *= v; }   // light raining down in columns
  else if (k > 6.5) v = step(fract(length(vec2(c.x, c.y - 4.0)) / 15.0 - run * 0.4), 0.36);                              // circles spreading from the foot
  else if (k > 5.5) v = step(abs(c.y - 15.5 - 11.0 * sin(c.x * 0.10 + run * 1.2)), 3.0) + step(abs(c.y - 15.5 + 11.0 * sin(c.x * 0.10 + run * 1.2)), 1.5);   // two waves crossing
  else v = step(0.55, hash(vec2(floor((c.x + (hash(c.y + 3.0) < 0.5 ? -1.0 : 1.0) * floor(run * (3.0 + 6.0 * hash(c.y)))) / 4.0), c.y)));       // lines of data racing round the steps
  vec3 col = mix(tierCol(i, side), cB, k > 1.5 && k < 4.5 ? 0.0 : smoothstep(0.35, 1.0, x + y));
  float beat = mix(0.30, 0.22, opn) + 0.22 * lamp + 0.12 * tierLamp(i, c.x);
  // slow songs and held notes: a soft gradient rolls round the faces
  float roll = 0.5 + 0.5 * sin(c.x * 0.07 + side * 1.57 + y * 3.0 - uTime * 0.5); roll *= roll;
  float soft = max(uSlow * 1.7, 1.0 - uDrums) * 0.55 * roll * (0.80 + lamp + uLevel * 0.6) * after + 0.6 * held(i) * roll;
  return col * (v * beat * mix(1.0, 0.25, uSlow) * L2 + soft);
}
// red climb: one stripe up the front, the step it has reached glows all round
float climbY() { return climb * 1.12 * (TIERS * TH + 2.6); }
vec3 redAt(vec3 p, float px, float i) {
  if (climb < 0.02) return vec3(0.0); float y = climbY(), on = smoothstep(0.03, 0.12, climb);
  float s = p.z < 0.0 ? line(abs(p.x), 0.42, px) * smoothstep(0.05, -0.05, p.y - y) * (0.9 + 0.8 * exp(-(y - p.y) * 0.7)) : 0.0;
  return RED * on * s * (2.6 + 2.2 * lamp);
}
vec3 skin(vec3 p, vec3 n, float i, float px) {
  float hw = i < 0.0 ? 14.0 : B0 - i, y0 = i < 0.0 ? FLOOR : i * TH, hh = i < 0.0 ? -FLOOR : TH, u = abs(n.x) > 0.5 ? p.z : p.x, side = abs(n.x) > 0.5 ? 1.0 + step(n.x, 0.0) * 2.0 : step(0.0, n.z) * 2.0;
  vec3 c = vec3(0.0), tc = tierCol(max(i, 0.0), side * 0.4); float d, tl = tierLamp(max(i, 0.0), u);
  float wave = pow(0.5 + 0.5 * cos(6.2832 * (run * 0.25 - i / 8.0)), 6.0);
  float hb = i < 0.0 ? 0.0 : block(i, u), e = (0.23 + 0.05 * L1 + 0.30 * wave * party * L1 + 0.35 * tl * (0.35 + 0.65 * L1) + 1.1 * hb + held(i)) * mix(1.0, 0.22, dark); if (i < 0.0) e *= 0.6;
  float r = step(max(i, 0.0) * TH, climbY()) * smoothstep(0.03, 0.12, climb), headT = exp(-abs(climbY() - (i + 1.0) * TH) * 1.1) * r; tc = mix(tc, WHITE, 0.75 * dark); tc = mix(tc, RED, r); e += headT * 1.6 + 0.10 * r;
  if (n.y > 0.5) { d = hw - max(abs(p.x), abs(p.z)); c += tc * e * 0.08 * exp(-d * 2.5) + cH * hb * 0.55 * smoothstep(1.02, 0.9, d); }
  else {
    float v = p.y - y0; d = min(hh - v, hw - abs(u)); c += tc * e * 0.16 * exp(-d * 2.2);
    if (i >= 0.0) {
      vec2 g = vec2(u, v - 0.1) / 0.3175; vec2 id = floor(g + vec2(0.5, 0.0)), f = abs(g + vec2(0.5, 0.0) - id - 0.5); float w = (hw - 0.22) / 0.3175;
      if (id.y >= 0.0 && id.y < 4.0 && abs(id.x) + 0.5 < w) { float q = px / 0.3175, m = mix(smoothstep(0.40 + q, 0.40 - q, max(f.x, f.y)), 0.62, smoothstep(0.35, 0.8, q)); vec3 s = show(vec2(id.x, id.y + i * 4.0), w, i, side); c += (s * (1.0 - 0.7 * min(hb, 1.0)) * mix(1.0, 0.06, dark) + cH * hb * mix(1.0, 0.45, dark)) * m * 2.4; }
    }
  }
  float core = line(d, 0.065, px); c = mix(c, tc * e * 3.4 + WHITE * e * 0.55 * (1.0 - r), core);
  return c + redAt(p, px, i);
}

// ---- wall of triangles; every tube is lit as a whole
vec3 lattice(vec2 p, float s, float px, float lev, float kind) {
  vec3 acc = vec3(0.0); float h = s * 0.8660254;
  for (int i = 0; i < 3; i++) {
    vec2 n = i == 0 ? vec2(0.0, 1.0) : vec2(0.8660254, i == 1 ? 0.5 : -0.5), t = vec2(n.y, -n.x);
    float a = dot(p, n) / h, k = floor(a + 0.5), d = abs(a - k) * h, b = dot(p, t) / s + 0.5 * k, j = floor(b), f = b - j, ends = min(f, 1.0 - f) * s;
    vec2 c = n * k * h + t * (j + 0.5 - 0.5 * k) * s; float id = hash(vec2(k + 91.0 * float(i), j)), g = max(-(c.y - CY) , 0.8660254 * abs(c.x) + 0.5 * (c.y - CY));
    float w = line(d, 0.055, px) * smoothstep(0.16, 0.24, ends), gl = 0.020 / (0.03 + d * d) * smoothstep(0.0, 0.5, ends) * 0.10;
    float way = phrase < 1.0 ? g / 13.0 : phrase < 2.0 ? abs(c.x) / 15.0 : phrase < 3.0 ? c.y / 11.0 : (c.x + c.y * 0.6) / 16.0, ring = pow(0.5 + 0.5 * cos(6.2832 * (way - run * 0.25)), 8.0), blk = step(fract(way * 0.8 + hitN * 0.382), 0.34) * hitE, jump = step(0.86, hash(vec2(id * 57.0, floor(run * 0.5)))), all = 0.25 + 0.75 * step(0.55, fract(id * 7.0 + floor(uBeat / 4.0) * 0.37));
    float e = kind > 0.5 ? ring * 0.5 + jump * 0.7 + 0.15 : 0.10 * ring * party + jump * (0.14 + 0.5 * uStreak) + gBack * all * 0.16 + 0.10 * mix(uLeft, uRight, step(0.0, c.x)) * all + blk * (0.55 + 0.45 * opn) + uHold * 0.5 * ring + 0.02;
    acc += (mix(cB, WHITE, 0.35 * jump) * (w * 3.0 + gl) + WHITE * w * 0.35) * e * lev;
  }
  return acc;
}
// everything behind the pyramid: the wall, and when it opens a three-sided corridor of tubes that climbs away
vec3 behind(vec3 ro, vec3 rd, float px1) {
  float ts = (sign(rd.x) * 27.0 - ro.x) / rd.x; if (rd.z < 0.02 || ts < (WALL - ro.z) / rd.z) { // side walls of the room
    vec3 q = ro + rd * ts; if (q.y < FLOOR || ts < 0.0 || abs(ro.x) > 27.0) return vec3(0.0); float g = max(1.0, 0.6 / max(abs(rd.x), 0.05));
    return lattice(vec2(q.z + 1.7, q.y), 3.4, px1 * ts * g, 0.8 * L3 * exp(-max(length(vec2(q.z - 8.0, q.y - 8.0)) - 10.0, 0.0) * 0.08) * mix(1.0, 0.03, dark), 0.0); }
  float t = (WALL - ro.z) / rd.z; vec3 p = ro + rd * t; if (t < 0.0 || p.y < FLOOR) return vec3(0.0);
  vec3 c = vec3(0.0); vec2 q = p.xy - vec2(0.0, CY); float g = max(-q.y, 0.8660254 * abs(q.x) + 0.5 * q.y), R = S * opn, px = px1 * t;
  float fade = exp(-max(length(q * vec2(0.6, 0.8)) - 10.0, 0.0) * 0.09);
  if (g > R) { vec2 z = q * sqrt(max(1.0 - R * R / (g * g), 0.0)); c = lattice(z + vec2(0.0, CY), 3.4, px / max(length(z) / length(q), 0.25), L3 * fade * mix(1.0, 0.03, dark) * (1.0 + 0.5 * opn), 0.0);
    c += mix(cB, WHITE, 0.3) * line(27.0 - abs(p.x), 0.09, px) * L3 * (0.12 + 0.3 * lamp) * mix(1.0, 0.03, dark) * exp(-max(p.y - 12.0, 0.0) * 0.08);
    if (opn > 0.01) c += mix(cB, WHITE, 0.4) * (line(abs(g - R), 0.16, px) * 3.0 + 0.10 / (0.12 + (g - R) * (g - R))) * smoothstep(0.0, 0.2, opn) * (0.35 + 0.25 * lamp + 0.6 * hitE); return c; }
  vec3 o = vec3(q, 0.0), d = vec3(rd.x, rd.y - 0.24 * rd.z, rd.z); float tm = 1e4, w = 0.0;     // the corridor climbs: sheared so that it runs straight
  for (int i = 0; i < 3; i++) { vec2 n = i == 0 ? vec2(0.0, -1.0) : vec2(i == 1 ? 0.8660254 : -0.8660254, 0.5); float dn = dot(d.xy, n); if (dn > 1e-4) { float x = (S - dot(o.xy, n)) / dn; if (x < tm) { tm = x; w = float(i); } } }
  vec3 e = o + d * tm; vec2 tn = w < 0.5 ? vec2(1.0, 0.0) : vec2(-0.5, w < 1.5 ? 0.8660254 : -0.8660254); float al = dot(e.xy, tn), z = e.z, fog = exp(-z * 0.012), pz = px1 * (t + tm) * max(1.0, 0.25 * z / S), step1 = 7.0;
  float zz = z / step1 + run * 0.5, k = floor(zz), f = abs(fract(zz) - 0.5) * step1; float pulse = pow(0.5 + 0.5 * cos(6.2832 * (zz - run * 0.5) / 5.0 - 6.2832 * run * 0.25), 3.0);
  vec3 col = mix(mix(cB, cA, 0.5 + 0.5 * sin(k * 0.9)), hue(k * 0.07 + 0.1), rain);
  float fr = line(f, 0.20, pz), hw = S * 1.732;
  c = (col * 2.4 + WHITE * 0.3) * fr * (0.16 + 0.15 * lamp + 0.6 * pulse + 1.3 * hitE * step(fract((k + hitN) / 3.0), 0.3)) + col * 0.05 / (0.25 + f * f) * (0.3 + lamp);
  c += (col * 2.2 + WHITE * 0.4) * (line(abs(abs(al) - hw), 0.22, pz) + 0.6 * line(abs(abs(al) - hw * 0.333), 0.10, pz)) * (0.2 + 0.4 * lamp);
  c = c * fog + mix(cB, WHITE, 0.55) * (1.0 - fog) * (0.12 + 0.5 * lamp) * smoothstep(60.0, 300.0, z);
  return c * smoothstep(0.0, 0.3, opn);
}

// ---- solid things. Returns the distance, 1e5 when nothing is there
float tier; vec3 nrm;
float solid(vec3 ro, vec3 rd) {
  float best = 1e5; vec3 inv = 1.0 / rd; tier = -2.0; nrm = vec3(0.0);
  for (int i = -1; i < 8; i++) {
    float fi = float(i), hw = i < 0 ? 14.0 : B0 - fi, y0 = i < 0 ? FLOOR : fi * TH, y1 = i < 0 ? 0.0 : y0 + TH;
    vec3 a = (vec3(-hw, y0, -hw) - ro) * inv, b = (vec3(hw, y1, hw) - ro) * inv, lo = min(a, b), hi = max(a, b); float n = max(max(lo.x, lo.y), lo.z), f = min(min(hi.x, hi.y), hi.z);
    if (n < f && n > 0.001 && n < best) { best = n; tier = fi; nrm = n == lo.y ? vec3(0.0, -sign(rd.y), 0.0) : n == lo.x ? vec3(-sign(rd.x), 0.0, 0.0) : vec3(0.0, 0.0, -sign(rd.z)); }
  }
  // the cap: a small pyramid that lifts off at the drop
  mat2 m = rot(capA); vec3 o = ro - vec3(0.0, capY, 0.0), d = rd; o.xz = m * o.xz; d.xz = m * d.xz; float n = -1e5, f = 1e5; vec3 cn = vec3(0.0);
  for (int i = 0; i < 5; i++) {
    vec3 w = i == 4 ? vec3(0.0, -1.0, 0.0) : vec3(i == 0 ? 0.8575 : i == 1 ? -0.8575 : 0.0, 0.5145, i == 2 ? 0.8575 : i == 3 ? -0.8575 : 0.0);
    float dn = dot(d, w), x = ((i == 4 ? 0.0 : 1.3377) - dot(o, w)) / dn; if (dn < 0.0) { if (x > n) { n = x; cn = w; } } else f = min(f, x);
  }
  if (n < f && n > 0.001 && n < best) { best = n; tier = 8.0; cn.xz = cn.xz * m; nrm = cn; }
  return best;
}
vec3 capSkin(vec3 p, float px) {
  vec3 q = p - vec3(0.0, capY, 0.0); q.xz = rot(capA) * q.xz; float w = max(abs(q.x), abs(q.z)), o = min(abs(q.x), abs(q.z)), edge = min(w - o, q.y * 0.6), rr = smoothstep(0.88, 1.0, climb);
  float e = 0.12 + 0.05 * uLevel + 0.6 * gTop + 0.3 * lamp + 0.5 * opn * (0.4 + lamp) + uHoldAir + uHold * 0.3 + 2.0 * rr; vec3 c = mix(mix(cA, WHITE, 0.75), RED, rr);
  return c * e * (0.06 + 0.9 * pow(sat(q.y / 2.6), 2.0) + 0.25 * exp(-edge * 5.0)) + (c * 2.5 + 0.5 * WHITE * (1.0 - rr)) * e * line(edge, 0.07, px);
}
// one unknown person at a desk on the fourth step, black against the screens
float person(vec3 ro, vec3 rd, float tmax, float px1) {
  float t = (-(B0 - 4.0) - 0.45 - ro.z) / rd.z; if (t < 0.0 || t > tmax || rd.z < 0.05) return 0.0; vec2 p = (ro + rd * t).xy - vec2(0.0, 4.0 * TH); if (abs(p.x) > 2.2 || p.y > 2.5 || p.y < -0.1) return 0.0;
  float sw = 0.05 * sin(uBeatPhase * PI) * party, bob = 0.05 * abs(sin(uBeatPhase * PI)); p.y /= 1.12; vec2 q = p - vec2(sw, -bob);
  float d = length((q - vec2(0.03, 1.66)) * vec2(1.12, 1.0)) - 0.13; d = min(d, length(max(abs(q - vec2(0.0, 1.2)) - vec2(0.17 - 0.04 * (1.4 - q.y), 0.22), 0.0)) - 0.07);
  float s = abs(q.x); vec2 a = vec2(s - 0.23, q.y - 1.36), b = vec2(0.22, -0.42); d = min(d, length(a - b * sat(dot(a, b) / dot(b, b))) - 0.06);
  d = min(d, length(max(abs(p - vec2(0.0, 0.45)) - vec2(1.25, 0.47), 0.0)) - 0.02);
  float up = step(0.75, hash(floor(uBeat / 16.0))) * opn; a = q - vec2(0.22, 1.36); b = vec2(0.20, 0.62); d = mix(d, min(d, length(a - b * sat(dot(a, b) / dot(b, b))) - 0.055), up);
  return smoothstep(px1 * t, -px1 * t, d);
}
vec3 beams(vec3 ro, vec3 rd, float tmax) {
  vec3 c = vec3(0.0); float lev = 0.45 * L4 * (1.0 - dark) * party; if (lev < 0.01) return c; 
  for (int i = 0; i < 10; i++) {
    float s = (float(i) - 4.5) / 4.5, a = s * (0.55 + 0.35 * sin(run * 0.13)) + 0.15 * sin(run * 0.2 + float(i)); vec3 o = vec3(s * 17.0, 0.0, 11.5), d = normalize(vec3(sin(a), 1.0, -0.25 - 0.35 * sin(run * 0.17)));
    vec3 w = o - ro; float b = dot(rd, d), q = dot(w, rd), r = dot(w, d), dn = 1.0 - b * b, tr = (q - b * r) / dn, tb = (b * q - r) / dn; tb = max(tb, 0.0); tr = max(dot(o + d * tb - ro, rd), 0.0); if (tr > tmax) continue;
    float ds = length(ro + rd * tr - o - d * tb), wd = 0.10 + 0.022 * tb; float on = 0.10 + 1.2 * gBack + 0.8 * uStreak * step(0.5, hash(float(i) + uStreakSeed * 3.0)) + 0.8 * opn * lamp;
    c += mix(cB, WHITE, 0.5 * exp(-tb * 0.15)) * exp(-ds * ds / (wd * wd)) * exp(-tb * 0.045) * on * 0.55;
  }
  return c * lev;
}
vec3 trace(vec3 ro, vec3 rd, float px1, float deep, out float t) {
  t = solid(ro, rd); float i = tier; vec3 n = nrm, c; if (t > 9e4) return behind(ro, rd, px1);
  vec3 p = ro + rd * t; float px = max(px1 * t, 0.001);
  c = i > 7.5 ? capSkin(p, px) : skin(p, n, i, px);
  if (n.y > 0.9 && i < 0.0 && opn > 0.01 && deep > 0.0) for (int k = 1; k < 13; k++) { // at the drop the stage is a well of light: squares going down for ever
    float fk = float(k); vec3 q = p + rd * (fk * 1.7 * opn / max(-rd.y, 0.02)); float sq = abs(max(abs(q.x), abs(q.z)) - 13.4); vec3 w = mix(mix(cB, cA, 0.5 + 0.5 * sin(fk * 0.9)), hue(fk * 0.07 - run * 0.1), rain);
    c += (w * 2.2 + WHITE * 0.2) * (line(sq, 0.09, px) + 0.02 / (0.06 + sq * sq)) * exp(-fk * 0.16) * opn * deep * (0.22 + 0.2 * lamp + 1.2 * hitE * step(fract((fk + hitN) / 3.0), 0.3) + 0.6 * pow(0.5 + 0.5 * cos(6.2832 * (fk / 6.0 - run * 0.5)), 4.0));
  }
  if (n.y > 0.9 && deep > 0.0) { // black mirror
    vec3 r = reflect(rd, n), q = p + n * 0.002; float t2 = solid(q, r), j = tier, fr = 0.16 + 0.6 * pow(1.0 - sat(dot(-rd, n)), 4.0); vec3 m = nrm, q2 = q + r * t2;
    c += deep * fr * (t2 > 9e4 ? behind(q, r, px1 * 7.0) : j > 7.5 ? capSkin(q2, px * 3.0) : skin(q2, m, j, px * 3.0));
  }
  return c;
}

// ---- people
float seg(vec2 p, vec2 a, vec2 b, float ra, float rb) { p -= a; b -= a; float h = sat(dot(p, b) / dot(b, b)); return length(p - b * h) - mix(ra, rb, h); }
float hand(vec2 p, float kind) { // wrist at 0, fingers up
  float d = length((p - vec2(0.0, 0.13)) * vec2(1.0, 0.8)) - 0.075;
  if (kind < 0.62) { for (int i = 0; i < 4; i++) { float s = (float(i) - 1.5); d = min(d, seg(p, vec2(s * 0.042, 0.17), vec2(s * 0.085, 0.36 - 0.022 * s * s), 0.024, 0.017)); } d = min(d, seg(p, vec2(0.05, 0.10), vec2(0.16, 0.20), 0.027, 0.018)); }
  else if (kind < 0.8) d = min(d, seg(p, vec2(-0.03, 0.16), vec2(-0.05, 0.38), 0.026, 0.018));
  return d;
}
float people(vec2 q, float fr, out float who) {
  who = 0.0; float d = 9.0, sp = 1.12, cell = floor(q.x / sp);
  for (int j = -1; j <= 1; j++) {
    float id = cell + float(j), h1 = hash(vec2(id + 57.0, fr * 13.0 + uViewSeed)), h2 = hash(vec2(id + 11.0, fr * 7.0 + 3.0 + uViewSeed)), h3 = hash(vec2(id + 5.0, fr + 40.0 + uViewSeed));
    float ph = uBeatPhase + 0.16 * (h2 - 0.5), hop = pow(abs(sin(ph * PI)), 1.4) * mix(0.05, 0.13 + 0.22 * opn * h1, party * uDrums) * (1.0 - uQuiet), sway = 0.09 * sin(uBeatPhase * PI * 0.25 * (0.9 + 0.2 * h1) + h2 * 6.28);
    vec2 b = q - vec2((id + 0.5 + 0.42 * (h1 - 0.5)) * sp + sway, 0.26 * (h2 - 0.5) + hop); float ti = 0.2 * (h3 - 0.5) + sway, d0 = d;
    vec2 hd = b - vec2(ti * 0.3, 0.0); hd.x += hd.y * ti * 0.5; d = min(d, length(hd * vec2(1.26, 1.0)) - 0.23 - 0.02 * h1); if (h3 > 0.72) d = min(d, seg(vec2(abs(hd.x), hd.y), vec2(0.0, 0.08), vec2(0.13, -0.42), 0.17, 0.07)); d = min(d, seg(b, vec2(0.0, -0.1), vec2(0.0, -0.45), 0.115, 0.15)); d = min(d, seg(vec2(abs(b.x), b.y), vec2(0.0, -0.42), vec2(0.38, -0.56), 0.13, 0.15)); d = min(d, max(abs(b.x) - 0.50, b.y + 0.51));
    float up = smoothstep(h3 - 0.06, h3 + 0.06, hands * 1.06 - 0.06); if (up > 0.01) {
      float m = h1 > 0.5 ? 1.0 : -1.0, two = step(0.66, h2), wv = 0.10 * sin(uBeatPhase * PI + h2 * 6.0) * party;
      for (int k = 0; k < 2; k++) { if (k == 1 && two < 0.5) break; float sg = k == 0 ? m : -m; vec2 a = vec2(b.x * sg, b.y), el = vec2(0.62, mix(-1.1, -0.18, up)), wr = vec2(0.50 + 0.25 * (h1 - 0.5) + wv, mix(-1.5, 0.42 + 0.35 * h2, up)); d = min(d, seg(a, vec2(0.42, -0.66), el, 0.12, 0.095)); d = min(d, seg(a, el, wr, 0.095, 0.058)); vec2 w = rot(-0.35 * (h2 - 0.4) - wv) * (a - wr); d = min(d, hand(w, fract(h2 * 7.0 + float(k) * 0.3))); }
    }
    if (d < d0) who = h2;
  }
  return d;
}
vec3 crowd(vec2 p, vec3 bg, float hor, vec3 light) {
  float s = 0.165, who; vec3 over = vec3(0.0); float left = 1.0;
  for (int r = 0; r < 7; r++, s *= 0.66) {
    float fr = float(r); vec2 q = vec2(p.x + 0.031 * fr * fr, p.y - hor) / s; q.y += 1.0; if (q.y > 1.6) continue; float d = people(q, fr, who), px = 1.4 / uRes.y / s, m = smoothstep(px, -px, d) * left, rim = 0.0;
    if (m > 0.0 && d > -0.07) { float w2, up = (people(q + vec2(0.0, 0.03), fr, w2) - d) / 0.03; rim = smoothstep(-0.07, 0.0, d) * smoothstep(0.1, 1.0, up) * (0.12 + 1.1 * who * who); }   // light from behind and above: only edges that look up
    over += m * light * (0.0002 + 0.0018 * fr + rim * (0.12 + 0.03 * fr)); left -= m; if (left < 0.01) break;
  }
  return over + bg * left;
}
// the crowd from far above
vec3 below(vec3 p, float px, vec3 light) {
  vec2 q = p.xz, g = floor(q / 0.62); float r = max(abs(q.x), abs(q.y)); vec3 c = vec3(0.0); float fall = exp(-(r - 14.0) * 0.075), wave = exp(-pow((length(q) - 14.0 - uDropAge * 16.0) * 0.28, 2.0)) * step(uDropAge, 4.0);
  c += lattice(q + vec2(0.0, 20.0), 6.8, px, 0.6 * L3 * mix(1.0, 0.05, dark) * (0.3 + 1.2 * opn), 0.0) * exp(-(r - 14.0) * 0.03); float cov = 0.0, rim = 0.0;
  for (int i = 0; i < 9; i++) { vec2 id = g + vec2(i % 3 - 1, i / 3 - 1), h = hash2(id + 7.0), ce = (id + 0.5 + 0.7 * (h - 0.5)) * 0.62; if (hash(id + 31.0) < 0.10 || max(abs(ce.x), abs(ce.y)) < 15.0) continue; vec2 dir = -normalize(ce), a = q - ce; float fw = dot(a, dir), sd = dot(a, vec2(-dir.y, dir.x)); float hop = 0.02 * abs(sin(uBeatPhase * PI + h.x));
    float d = min(length(a) - 0.14 - hop, length(vec2(sd, fw * 1.9 + 0.05)) - 0.27), m = smoothstep(px, -px, d); cov = max(cov, m); rim = max(rim, m * smoothstep(0.0, 0.14, fw + 0.02) * (0.1 + 1.4 * h.y * h.y)); }
  return mix(c, light * ((0.25 + rim) * (0.25 * fall + 1.3 * wave + 1.3 * hitE * step(abs(r - 17.5 - 4.0 * mod(hitN * 2.0, 5.0)), 2.0)) + 0.002), cov);
}

void main() {
  vec4 a = texelFetch(uSim, ivec2(0), 0), b = texelFetch(uSim, ivec2(1, 0), 0); opn = a.y; climb = a.z; hands = a.w; run = b.z; party = (1.0 - uSlow) * (1.0 - 0.6 * uGentle) * (1.0 - uQuiet);
  after = 0.25 + 0.75 * exp(-max(uDropAge - 20.0, 0.0) * 0.03) * step(0.5, b.x); L1 = smoothstep(0.5, 1.2, a.x); L2 = smoothstep(1.2, 1.7, a.x); L3 = smoothstep(2.0, 2.6, a.x); L4 = smoothstep(3.0, 3.6, a.x); vec4 lit = mix(vec4(uFlash, uStage, uTop, uBack), texelFetch(uSim, ivec2(2, 0), 0), 0.9 * opn); lamp = min(lit.x, 1.4); gStage = lit.y; gTop = lit.z; gBack = lit.w; dark = smoothstep(0.12, 0.6, climb); vec4 ht = texelFetch(uSim, ivec2(3, 0), 0); hitN = ht.x; hitE = ht.y; phrase = mod(floor(uBeat / 32.0) + floor(uViewSeed), 4.0);
  // cB lights the wall and the beat: orange and yellow would turn to mud there
  float pid = b.x * 2.0 + floor(uBeat / 32.0) + floor(uNight * 5.0) + 7.0 * step(0.5, b.x); cA = pal(pid); cB = pal(pid + 1.0); float ci = mod(pid + 1.0, 7.0); if (abs(ci - 4.0) < 0.5) cB = vec3(0.75, 0.02, 0.9); if (ci > 5.5) cB = vec3(0.05, 0.35, 1.0); cC = pal(pid + 3.0); rain = opn * step(0.5, fract(b.x * 0.5)) * exp(-max(uDropAge - 8.0, 0.0) * 0.4); cA = mix(cA, vec3(1.0, 0.42, 0.12), 0.96 * uSlow); cC = mix(cC, vec3(1.0, 0.16, 0.05), 0.96 * uSlow);
  cH = mix(mix(cB, WHITE, 0.15 + 0.7 * sat(hitE)), RED, dark);   // white-hot on the hit, falls back through its colour
  // before the first drop only the two sound pictures; from then on eleven, a new one every 8 bars and with every camera cut
  look = b.x < 0.5 ? floor(mod(uBeat / 16.0, 2.0)) : uDropAge < 14.0 ? 2.0 + floor(mod(uBeat / 8.0 + b.x, 4.0)) : mod(floor(uBeat / 32.0) * 3.0 + floor(uViewSeed) + b.x, 11.0);
  capY = TIERS * TH + 0.02 + 0.06 * uBass + opn * (2.6 + 0.35 * sin(uTime * 0.9)); capA = opn * uDropAge * 0.5;
  vec2 p = (vUv - 0.5) * vec2(uRes.x / uRes.y, 1.0); vec3 ro, rd, c = vec3(0.0); float sd = uViewSeed > 450.0 ? 1.0 : -1.0, f, hor = 0.0, push = 1.0 - exp(-uViewAge * 0.03);
  mat3 M = mat3(1.0); int v = int(uView + 0.5);
  if (v == 0) { ro = vec3(sd * (17.0 - 5.0 * push), 1.0, -39.0 + 5.0 * push); f = 1.62; hor = -0.27; }
  else if (v == 2) { ro = vec3(0.0, 6.4, -46.0 + 6.0 * push); f = 2.55; hor = -0.03; }
  else {
    vec3 at; if (v == 1) { float an = sd * (0.70 - 0.30 * push); ro = vec3(sin(an) * 17.0, 0.6, -cos(an) * 17.0); at = vec3(0.0, 9.5, 0.0); f = 0.74; } else { float an = sd * (0.35 + 0.02 * uViewAge); ro = vec3(sin(an) * 23.0, 36.0 - 4.0 * push, -cos(an) * 23.0); at = vec3(0.0, 1.5, 1.5); f = 1.22; }
    vec3 w = normalize(at - ro), u = normalize(cross(vec3(0.0, 1.0, 0.0), w)); M = mat3(u, cross(w, u), w);
  }
  f *= 1.0 + 0.012 * uKick * party; float px1 = 0.6 / uRes.y / f, t = 1e5, hit; vec3 ground = vec3(-1.0);   // the crowd from above has soft edges of its own: once a pixel is enough
  for (int i = 0; i < 4; i++) {
    vec2 j = (i == 0 ? vec2(0.375, 0.125) : i == 1 ? vec2(-0.125, 0.375) : i == 2 ? vec2(-0.375, -0.125) : vec2(0.125, -0.375)) / uRes.y, q = p + j; float yaw = v == 0 ? ro.x / 39.0 : 0.0; vec3 d = vec3(q.x, q.y - hor, f); if (v == 0) d.xz = rot(-yaw * 0.95) * d.xz; rd = normalize(M * d);
    vec3 s = trace(ro, rd, px1, i % 2 == 0 ? 2.0 : 0.0, hit); if (hit > 9e4) { t = 1e5; if (rd.y < 0.0) { float tf = (FLOOR - ro.y) / rd.y; if (tf < (WALL - ro.z) / max(rd.z, 1e-4) || rd.z < 0.02 || v == 3) { if (v == 3 && ground.x < 0.0) ground = below(ro + rd * tf, px1 * tf * 1.6, mix(cB, WHITE, 0.25) * (0.22 + 0.25 * lamp + 0.3 * opn)); s = max(ground, 0.0); hit = tf; } } }
    if (v != 3) s *= 1.0 - person(ro, rd, hit, px1); t = hit; c += min(s, vec3(6.0)) / 4.0;
  }
  c += beams(ro, rd, t);
  // haze: the light of the pyramid hangs in the air
  float tc = max(-dot(ro - vec3(0.0, 6.0, 0.0), rd), 0.0), dc = length((ro + rd * tc - vec3(0.0, 6.0, 0.0)) * vec3(0.8, 1.0, 0.8)); vec3 hc = mix(mix(cA, cB, 0.4), RED, dark * 0.8);
  float smoke = 0.55 + 0.9 * fbm(vec3(p * 2.2 + vec2(uTime * 0.02, -uTime * 0.03), uTime * 0.05)); c += hc * smoke * exp(-dc * 0.16) * (v == 3 ? 0.2 : 1.0) * (0.005 + 0.014 * lamp + 0.004 * opn);
  // a shaft of white from under the cap, seen at the drop
  if (opn > 0.02) { vec3 o = vec3(0.0, TIERS * TH, 0.0), w = o - ro; float bb = rd.y, dn = 1.0 - bb * bb, th = max((bb * dot(w, rd) - w.y) / dn, 0.0), tr = dot(o + vec3(0.0, th, 0.0) - ro, rd); float ds = length(ro + rd * tr - o - vec3(0.0, th, 0.0)); if (tr > 0.0 && tr < t + 6.0) c += mix(cB, WHITE, 0.85) * exp(-ds * ds / (0.9 + 0.02 * th * th)) * exp(-th * 0.06) * opn * (0.10 + 0.35 * lamp); }
  if (v == 0) c = crowd(p, c, hor, mix(mix(cA, cB, 0.4), RED, dark) * (2.0 + 0.8 * lamp + 2.6 * hitE + 0.8 * opn) + 0.12);
  c *= 1.0 + 1.6 * exp(-uDropAge * 5.0);
  oCol = vec4(c * (1.0 - 0.75 * uQuiet), 0.0);
}
