// name: Event horizon
// views: 4
// sim: 2048 512
// A black hole one unit across. Every pixel follows its ray of light round the hole step by step; the disc, the stars and the far lamps are where the bent ray arrives.
// Views: 0 over a mirror plain with a tiny stage, 1 the disc almost from the side, 2 from above, 3 close over the disc, the hole half out of the picture.
in vec2 vUv; out vec4 oCol;
const float RIN = 2.7, ROUT = 15.0;
vec4 S0, S1, S2; float gBuild, gOpen, gHold, gCalm, gQuiet, gRun, gPx, gPulse, gFlash; vec3 P0, P1, P2, gSky;   // P: the plasma of the moment, deep to hot
vec3 warm(float t) { return mix(mix(P0, P1, smoothstep(0.0, 0.45, t)), P2, smoothstep(0.4, 1.0, t)); }

// ---- the disc -------------------------------------------------------------------------------------------------
vec4 disc(vec3 x, vec3 v) {
  float r0 = length(x.xz); if (r0 < RIN * 0.93 || r0 > ROUT * 1.05) return vec4(0.0);
  vec3 n = normalize(v); float sl = clamp(0.035 * r0 / max(abs(n.y), 0.02), 0.0, 0.32 * r0), dens = 0.0, knot = 0.0, wav = 0.0, wisp = 0.0;
  for (int i = -1; i <= 1; i++) {
    vec2 q = x.xz + n.xz * sl * float(i); float r = length(q), h = log(r / RIN) / log(ROUT / RIN);
    vec4 d = texture(uSim, vec2(atan(q.y, q.x) / 6.28318 + 0.5, (clamp(h, 0.0, 1.0) * 510.0 + 1.5) / 512.0));
    float w = i == 0 ? 0.44 : 0.28; dens += w * d.g; wisp += w * d.a; knot += w * d.r; wav += w * d.b;
  }
  if (uView > 1.5) { float hh = log(r0 / RIN) / log(ROUT / RIN); vec2 q = x.xz; float fine = texture(uSim, vec2(fract(atan(q.y, q.x) / 6.28318 * 2.0 + 0.5), 0.01 + 0.98 * abs(2.0 * fract(hh * 2.6) - 1.0))).g; dens *= 0.62 + 0.95 * fine; }   // close up the gas needs finer threads
  float h = log(r0 / RIN) / log(ROUT / RIN), rim = mix(0.80, 1.0, max(gOpen, gHold)) * (1.0 - 0.86 * gBuild) * (1.0 - 0.2 * gCalm);
  float body = smoothstep(0.0, 0.05, h) * (1.0 - smoothstep(rim * 0.35, rim, h + 0.25 * (wisp - 0.5)));
  float a = body * smoothstep(0.16, 0.62, dens + 0.16 * (1.0 - h) + 0.3 * wav);
  vec3 orb = vec3(-x.z, 0.0, x.x) / r0; float be = 0.62 * sqrt(0.5 / (r0 - 1.0)), g = sqrt(1.0 - be * be) / (1.0 + be * dot(orb, n)), dop = pow(g, 3.0);
  float heat = pow(RIN / r0, 1.55), k = smoothstep(0.20, 0.72, dens), lit = heat * (0.10 + 1.55 * k * k);
  vec3 c = warm(sat(heat * 1.15 * g - 0.12 + 0.5 * wav)) * lit * gRun * dop;
  c += warm(0.75 + 0.25 * knot) * knot * (0.35 + 1.3 * dens) * (0.5 + 1.1 * gFlash) * dop * (uView > 2.5 ? 0.6 : 1.3) * (1.0 - gBuild);
  c += warm(0.25 + 0.75 * heat) * wav * (0.2 + 1.2 * dens) * heat * 3.2 * (1.0 - 0.8 * gBuild);
  float o = 1.0 - a; return vec4(c * a, 0.97 * (1.0 - o * o * o));
}
// ---- far away: stars, dust, strings of lamps ------------------------------------------------------------------
vec3 stars(vec3 d, float px, float seed, float many) {
  vec3 o = vec3(0.0), m = abs(d); vec2 q; float f; if (m.x > m.y && m.x > m.z) { q = d.yz / m.x; f = d.x > 0.0 ? 1.0 : 2.0; } else if (m.y > m.z) { q = d.xz / m.y; f = d.y > 0.0 ? 3.0 : 4.0; } else { q = d.xy / m.z; f = d.z > 0.0 ? 5.0 : 6.0; }
  for (int i = 0; i < 2; i++) {
    float N = i == 0 ? 22.0 : 60.0; vec2 g = q * N, id = floor(g) + f * 211.0 + seed * 37.0; vec2 z = hash2(id), y = hash2(id + 71.3); vec2 e = (g - floor(g) - 0.15 - 0.7 * z) / N;
    float big = pow(y.x, 6.0), r = 0.0006 + 0.0007 * big, R = max(r, px * 0.9); if (y.y > many) continue;
    o += mix(vec3(1.0, 0.78, 0.55), vec3(0.85, 0.92, 1.0), hash(id + 5.0)) * exp(-dot(e, e) / (R * R)) * (r * r) / (R * R) * (0.5 + 7.0 * big);
  }
  return o;
}
vec3 lampRow(vec2 a, float px, float el, float sag, float gap, float side) {
  float k = floor(a.x / gap + 0.5), s = fract(a.x / 0.55 + side) * 2.0 - 1.0, y = el - sag * (1.0 - s * s); vec2 e = vec2(a.x - k * gap, a.y - y);
  float grp = a.x < -0.12 ? uLeft : a.x > 0.12 ? uRight : uStage, r = 0.0030, R = max(r, px), l = dot(e, e);
  return (exp(-l / (R * R)) * (r * r) / (R * R) * 9.0 + 0.030 * exp(-sqrt(l) / 0.016)) * (0.10 + grp) * mix(vec3(1.0, 0.62, 0.30), vec3(1.0, 0.86, 0.68), sat(grp)) * smoothstep(1.0, 0.25, abs(a.x));
}
vec3 far(vec3 d, vec3 F, float px, float lamps) {
  float seed = S0.w; vec3 t = d; t.xy = rot(seed * 1.7 + 0.5) * t.xy; t.yz = rot(seed * 2.3) * t.yz;
  vec3 c = stars(t, px, mod(seed, 7.0), mix(0.16, 0.45, gOpen)) * (0.55 + 0.6 * gOpen) * (1.0 - 0.9 * gBuild);
  float band = exp(-t.y * t.y * 22.0), n = fbm(t * 6.0 + seed * 3.0); 
  c += band * gSky * mix(0.05, 0.24, gOpen) * pow(n * 1.45, 4.5) * smoothstep(0.75, 0.35, fbm(t * 11.0 + 20.0) * exp(-t.y * t.y * 60.0) * 1.35) * (1.0 - gBuild) * (0.5 + 1.2 * gOpen);
  if (lamps > 0.0) {                                                                      // the far concert, right behind the hole: seen as rings
    vec3 R = normalize(cross(vec3(0, 1, 0), F)); vec2 a = vec2(atan(dot(d, R), dot(d, F)), asin(clamp(d.y, -1.0, 1.0)) - asin(F.y));
    a.x += 0.03 * sin(uTime * 0.07);
    c += lamps * (lampRow(a, px, 0.10, 0.05, 0.030, 0.0) + lampRow(a, px, -0.02, 0.06, 0.030, 0.5) + lampRow(a, px, -0.15, 0.04, 0.030, 0.2));
  }
  return c;
}
// ---- one ray --------------------------------------------------------------------------------------------------
float haze(float y, float H) { return sign(y) * H * (1.0 - exp(-abs(y) / H)); }
vec3 ray(vec3 x, vec3 v, float ang, float pxb, float lamps, out float cover) {
  vec3 col = vec3(0.0), F = -normalize(x), L = cross(x, v); float h2 = dot(L, L), b = sqrt(h2), T = 1.0; bool gone = false; int cuts = 0;
  float r = length(x), D = r; vec3 a = -1.5 * h2 * x / (r * r * r * r * r);
  for (int i = 0; i < 72; i++) {
    float dt = r * mix(0.075, 0.24, smoothstep(2.0, 9.0, r)); vec3 vh = v + 0.5 * dt * a, y = x + vh * dt; float ry = length(y); vec3 ay = -1.5 * h2 * y / (ry * ry * ry * ry * ry);
    if (x.y * y.y < 0.0 && cuts++ < 3) { float k = x.y / (x.y - y.y); vec4 d = disc(mix(x, y, k), vh); col += T * d.rgb; T *= 1.0 - d.a; }
    float H = 0.05 * r, dy = y.y - x.y, m = abs(dy) < 1e-4 ? exp(-abs(x.y) / H) : (haze(y.y, H) - haze(x.y, H)) / dy, hp = smoothstep(RIN * 0.95, RIN * 1.6, r) * smoothstep(ROUT, 5.0, r) / r;
    col += T * dt * m * hp * warm(sat(2.3 / r)) * 0.045 * gRun * (1.0 - gBuild);
    float s0 = dot(x.xz, vh.xz), s1 = dot(y.xz, vh.xz);
    if (gOpen > 0.02 && s0 < 0.0 && s1 >= 0.0) {                                           // the jets, only after a drop
      vec3 j = mix(x, y, -s0 / (s1 - s0)); float q = abs(j.y), w = 0.02 + 0.050 * q, p2 = dot(j.xz, j.xz), n = noise(vec2(q * 0.9 - S2.w * 5.0, sign(j.y) * 9.0)) * 0.6 + 0.4 * noise(vec2(q * 3.0 - S2.w * 11.0, atan(j.z, j.x) * 2.0));
      col += T * gOpen * (exp(-p2 / (w * w)) * P2 * 2.4 + exp(-p2 / (w * w * 9.0)) * mix(P1, gSky, 0.4) * 0.40) * smoothstep(1.0, 4.0, q) * exp(-q * 0.05) * (0.25 + 1.2 * n) * (0.12 + 1.3 * gFlash) / (0.4 + 0.10 * q);
    }
    x = y; v = vh + 0.5 * dt * ay; a = ay; r = ry;
    if (r < 1.02) { gone = true; break; }
    if (T < 0.02) break;
    if (r > max(D, 16.0) * 1.9 && dot(x, v) > 0.0) break;
  }
  cover = gone ? 1.0 : 1.0 - T;
  if (!gone && T > 0.02 && r > 3.0) { vec3 d = normalize(v); float px = min(length(fwidth(d)) * 0.75, 0.3); col += T * far(d, F, max(px, gPx), lamps); }
  // light that went round the hole many times: a hair of a ring, and a second one that grows with a held note
  float w = max(0.010 + 0.022 * gBuild, pxb * 1.1), rg = texture(uSim, vec2(fract(ang / 6.28318 + 0.5), 0.12)).g, e = abs(b - 2.605), e2 = abs(b - 2.605 - 0.42 * gHold - 0.05);
  float ring = (0.5 + 0.9 * rg) * (0.35 + 0.65 * gRun + 1.5 * gPulse * (0.4 + gBuild)) * mix(1.0, 0.8 + 0.5 * cos(ang - 2.6 - uTime * 0.3), 0.8);
  col += T * T * mix(P1, P2, 0.75) * ring * (3.2 * exp(-e * e / (w * w)) + (0.05 + 0.16 * gBuild) * exp(-e / 0.10));
  col += T * mix(P1, P2, 0.9) * gHold * (2.6 * exp(-e2 * e2 / (w * w * 1.7)) + 0.12 * exp(-e2 / 0.12));
  return col;
}
// ---- the tiny stage on the plain ------------------------------------------------------------------------------
vec3 plain(vec2 q, vec3 sky) {                                                             // q: x, height above the horizon, in screen heights
  float px = 1.0 / uRes.y, ground = 0.006 + 0.004 * noise(q.x * 9.0 + vec2(3.0)) ; vec3 c = sky;
  float gl = exp(-abs(q.x) * 5.0) * exp(-q.y * 16.0); c += mix(vec3(1.0, 0.60, 0.30), P1, 0.6) * gl * (0.05 + 0.55 * uStage + 0.25 * uBack);     // light in the dust round the stage
  for (int i = 0; i < 5; i++) { float k = float(i) - 2.0, a = k * (0.20 + 0.06 * sin(uBeatPhase * 0.39)) , w = 0.0022 + 0.02 * q.y; float e = q.x - k * 0.030 - tan(a) * q.y; c += mix(P1, P2, 0.7) * exp(-e * e / (w * w)) * exp(-q.y * 15.0) * 0.0034 / w * (uTop * 0.9 + uStreak * 0.8 * hash(k + uStreakSeed)); }
  float ax = abs(q.x), roof = 0.074 - 0.16 * q.x * q.x * 8.0, dark = 0.0;
  dark = max(dark, smoothstep(px, -px, abs(ax - 0.088) - 0.0022) * step(q.y, roof)); dark = max(dark, smoothstep(px, -px, abs(q.y - roof) - 0.0030) * step(ax, 0.09)); // towers and roof of the stage
  for (int i = 0; i < 3; i++) {                                                            // the people: heads close together on the horizon, some arms up
    float g = 0.0080 + 0.0021 * float(i), k = floor(q.x / g), z = hash(k + 40.0 * float(i)), z2 = hash(k * 1.7 + 9.0 * float(i) + 3.0), x0 = (k + 0.5 + 0.12 * (z - 0.5)) * g, s = 0.0021 + 0.0004 * float(i);
    if (abs(x0) > 0.50 + 0.12 * z || z2 < smoothstep(0.22, 0.60, abs(x0)) * 0.75) continue;
    float hh = 0.0205 - 0.0030 * float(i) + 0.0050 * (z - 0.5) + 0.0024 * uKick * (0.4 + z2) * (1.0 - uSlow); vec2 e = vec2(q.x - x0, q.y - hh);
    float m = min(length(e * vec2(1.12, 0.92)) - s, max(length(vec2(e.x, min(e.y + s * 3.1, 0.0) + max(e.y + s * 3.1, 0.0) * 1.0)) - s * 1.95, -1.0)); m = min(m, max(abs(e.x) - s * 1.75, e.y + s * 3.0));
    if (i > 0 && z2 > 0.70 - 0.25 * uEnergy) { float sd = z > 0.5 ? 1.0 : -1.0, ay = clamp(e.y, -s * 2.0, s * (1.3 + 1.3 * z)); m = min(m, length(vec2(e.x - sd * (s * 1.20 + 0.10 * ay), e.y - ay)) - s * 0.42); if (z2 > 0.9) m = min(m, length(vec2(e.x + sd * (s * 1.20 + 0.10 * ay), e.y - ay)) - s * 0.42); }
    dark = max(dark, smoothstep(px * 0.8, -px * 0.8, m));
  }
  dark = max(dark, smoothstep(px, -px, q.y - ground)); c *= 1.0 - dark;
  // strings of lamps from the roof of the stage out to masts
  float L = 0.0; vec3 lc = vec3(0.0); for (int i = 0; i < 3; i++) {
    float x0 = 0.088 + 0.21 * float(i), s = (ax - x0) / 0.21; if (s < 0.0 || s > 1.0) continue; float y0 = i == 0 ? roof * 0.0 + 0.066 : 0.050 - 0.008 * float(i - 1), y1 = 0.050 - 0.008 * float(i), y = mix(y0, y1, s) - 0.022 * 4.0 * s * (1.0 - s) * 0.8;
    float k = floor(s * 14.0) + 0.5; float sx = x0 + k / 14.0 * 0.21, ss = k / 14.0, yy = mix(y0, y1, ss) - 0.022 * 3.2 * ss * (1.0 - ss); vec2 e = vec2(ax - sx, q.y - yy); float l = dot(e, e), grp = q.x < 0.0 ? uLeft : uRight;
    lc += vec3(1.0, 0.70, 0.40) * (exp(-l / 4.0e-6) * 5.0 + 0.12 * exp(-sqrt(l) / 0.006)) * (0.22 + 1.2 * grp) * (1.0 - 0.25 * float(i));
    c *= 1.0 - 0.7 * smoothstep(px, 0.0, abs(q.y - y) - 0.0003) ; c *= 1.0 - smoothstep(px, 0.0, abs(ax - x0 - 0.21) - 0.0010) * step(q.y, y1);
  }
  float k = clamp(floor(q.x / 0.018 + 0.5), -4.0, 4.0); vec2 e = vec2(q.x - k * 0.018, q.y - (0.074 - 1.28 * k * k * 0.000324) + 0.006); lc += vec3(1.0, 0.86, 0.68) * (exp(-dot(e, e) / 7.0e-6) * 9.0 + 0.25 * exp(-length(e) / 0.010)) * (0.12 + 1.3 * uStage);
  return c + lc;
}
// ---- the fall through: every view has its own way in -----------------------------------------------------------
vec3 streaks(float tw, float z, float t, int i) {                                          // the gas of the disc again, drawn out along the way we fall; long black gaps between the bundles
  vec4 g = texture(uSim, vec2(fract(z * 0.045 + t * (0.060 + 0.025 * float(i)) + 0.31 * float(i)), (abs(2.0 * fract(tw) - 1.0) * 509.0 + 2.0) / 512.0)), l = texture(uSim, vec2(fract(z * 0.012 + t * 0.017 + 0.4), (abs(2.0 * fract(tw * 2.0 + 0.2) - 1.0) * 509.0 + 2.0) / 512.0));
  float fil = pow(smoothstep(0.34, 0.88, g.g), 3.0) * smoothstep(0.48, 0.66, l.a), deep = exp(-z * 0.20) * smoothstep(0.0, 0.5, z);
  vec3 c = i == 1 ? mix(gSky, P2, 0.30 * fil) * 1.15 : warm(sat(0.05 + 1.0 * fil + 0.15 * exp(-z))); return c * fil * deep * (3.6 - 0.6 * float(i));
}
vec3 tunnel(vec2 p, float bt) {
  float sd = hash(uViewSeed) < 0.5 ? -1.0 : 1.0, far0 = smoothstep(5.9, 4.0, bt), zz = uDropAge * (3.2 + 0.4 * uDropAge) * (1.0 - 0.6 * uSlow), bp = fract(uBeatPhase), lamp = 0.45 + 0.75 * uFlash, wet = 1.0; vec3 c = vec3(0.0), hoop = mix(P1, P2, 0.7);
  bool lake = uView < 0.5, slit = uView > 0.5 && uView < 1.5, down = uView > 1.5 && uView < 2.5;
  if (lake && p.y < -0.25) { float d = -0.25 - p.y, z = 0.03 / (d + 0.004), n = noise(vec2(p.x * z * 18.0, z * 66.0 + uTime * 1.5)) - 0.5; p.y = -0.25 + d * 1.25 + n * 0.10 * d / (0.1 + d); p.x += n * 0.05 * d; wet = 0.55 * smoothstep(0.42, 0.02, d) + 0.10; }   // the light arches over the water and lies on it
  vec2 o = lake ? vec2(0.0, -0.10 + 0.10 * smoothstep(0.0, 4.0, bt)) : slit ? vec2(0.0) : down ? 0.10 * vec2(cos(bt * 0.8), 0.7 * sin(bt * 0.8)) : vec2(0.50 * sd, 0.12); p -= o * far0 * smoothstep(1.3, 0.0, length(p));
  if (slit) p = rot(0.13 * sd + 0.10 * sin(bt * 0.5)) * p; if (!lake && !slit && !down) p = rot(0.35 * sd * bt * 0.3) * p;
  float r = length(p), a = atan(p.y, p.x), sr = slit ? abs(p.y) * 1.25 + 0.012 : r;
  for (int i = 0; i < 3; i++) {
    float z = (0.34 + 0.26 * float(i)) / max(sr, 0.004), fi = float(i), tw;
    if (slit) tw = (p.y > 0.0 ? 0.0 : 0.5) + 0.075 * p.x / (abs(p.y) + 0.02) + 0.37 * fi;                      // between two sheets of the disc
    else if (down) tw = (a + (1.55 - 0.25 * fi) * log(max(r, 0.004)) - bt * (0.50 + 0.12 * fi)) / 6.28318 + 0.37 * fi;               // round and round the drain
    else tw = (a + 0.35 * sin(z * 0.30 - bt * 0.5 + 2.0 * fi)) / 6.28318 + 0.010 * z * (i == 1 ? -1.0 : 1.0) + 0.37 * fi;
    c += streaks(tw * (i == 2 ? 2.0 : 1.0), z, zz, i);
  }
  for (int i = 0; i < 8; i++) {                                                            // lamps on hoops, or in two flat rows, or on one long coil: one turn flies past on every beat
    float z = float(i) + 1.0 - bp - (down ? a / 6.28318 + 0.5 : 0.0); if (z < 0.05) continue; float w = 0.012 / z, on = exp(-z * 0.33) * smoothstep(0.0, 0.25, z), R = 0.62 / z, l, e;
    if (slit) { float y = 0.36 / z, k = clamp(floor(p.x * z / 0.16 + 0.5), -14.0, 14.0); e = abs(abs(p.y) - y); l = length(vec2(p.x - k * 0.16 / z, abs(p.y) - y)) * z; on *= smoothstep(2.6, 0.8, abs(p.x) * z); }
    else { float n = 36.0, k = floor(a / 6.28318 * n + 0.5) / n * 6.28318; e = abs(r - R); l = length(p - R * vec2(cos(k), sin(k))) * z; }
    c += on * hoop * (6.0 * exp(-l * l / 0.00006) + 0.006 / (0.02 + l * l * 90.0)) * lamp; c += on * (hoop * 1.3 * exp(-e / (w * 0.35)) + P0 * 0.12 * exp(-e / (w * 4.0))) * lamp;
  }
  c *= smoothstep(0.015, slit ? 0.05 : down ? 0.13 : 0.20, sr); c += mix(P1, P2, 0.3) * (slit ? 1.2 * exp(-sr / 0.010) * exp(-abs(p.x) * 2.2) : 0.0) * (0.4 + gFlash); c += P2 * (exp(-r / 0.007) * 4.0 + exp(-r / 0.05) * 0.10 * smoothstep(1.0, 7.0, bt)) * (0.5 + 0.5 * gFlash);
  return c * wet * (0.85 + 0.35 * gFlash) * mix(1.0, 0.5, uSlow);
}
void main() {
  S0 = texelFetch(uSim, ivec2(0, 0), 0); S1 = texelFetch(uSim, ivec2(1, 0), 0); S2 = texelFetch(uSim, ivec2(2, 0), 0); P0 = texelFetch(uSim, ivec2(4, 0), 0).rgb; P1 = texelFetch(uSim, ivec2(5, 0), 0).rgb; P2 = texelFetch(uSim, ivec2(6, 0), 0).rgb; gSky = texelFetch(uSim, ivec2(7, 0), 0).rgb;
  gBuild = smoothstep(0.0, 1.0, S0.y); gOpen = S0.z; gHold = S1.x; gCalm = S1.y; gQuiet = S2.z; gFlash = texelFetch(uSim, ivec2(8, 0), 0).x; gPulse = max(gFlash, 0.8 * exp(-uKickAge * 6.0) * uKick);
  float asp = uRes.x / uRes.y, bt = uDropAge * (uBpm > 20.0 ? uBpm : 120.0) / 60.0, sl = max(uSlow, gCalm); vec2 p = (vUv - 0.5) * vec2(asp, 1.0), p0 = p;
  gRun = (mix(0.42, 0.34, sl) + 0.75 * gFlash + 0.30 * gHold + 0.45 * gOpen) * (1.0 - 0.99 * gBuild) * (uView > 2.5 ? 0.25 : uView > 1.5 ? 0.75 : 1.0) * (1.0 - 0.75 * gQuiet);
  // the fall: the ring rushes out past the walls, eight beats of light, then the far end opens
  float hole = 9.0, mouth = -1.0; if (bt < 8.6) { hole = 0.40 + 2.2 * bt * bt * 3.0; mouth = 0.02 * smoothstep(5.8, 6.6, bt) + 1.3 * pow(sat((bt - 6.3) / 2.0), 3.0); }
  // from the lake the ring drops over us like a hoop, from the side it opens like a gate, from above we fall through one orbit after another, close by it passes on one side
  float rp = length(p), kd = hash(uViewSeed) < 0.5 ? -1.0 : 1.0, rh = rp; if (uView < 0.5) { hole = 0.40 + 1.5 * bt * bt + 0.5 * bt; rh = length((p + vec2(0.0, 0.75 * bt)) * vec2(1.0, 1.0 + 1.1 * bt)); } else if (uView < 1.5) { hole = 0.40 + 2.4 * bt * bt; rh = length(p * vec2(1.0 / (1.0 + 5.0 * bt), 1.0)); } else if (uView > 2.5) { hole = 0.40 + 3.5 * bt * bt; rh = length(p - vec2(0.55 * kd, 0.1) * min(bt * 2.0, 1.0)); }
  bool inTunnel = bt < 8.6 && rp > mouth;
  if (inTunnel) {
    vec3 c = tunnel(p, bt); float e = abs(rh - hole), m = abs(rp - mouth); if (bt < 3.0) c *= smoothstep(hole + 0.01, hole - 0.05, rh);
    if (uView > 1.5 && uView < 2.5) for (int i = 1; i < 4; i++) { float h2 = hole * pow(0.36, float(i)); e = min(e, abs(rp - h2) * (1.0 + float(i))); } c += mix(P1, P2, 0.75) * (exp(-e / 0.008) * 5.0 + 0.22 * exp(-e / 0.05)) * smoothstep(2.4, 1.2, bt); if (mouth > 0.03) c += P2 * (3.0 * exp(-m / 0.010) + 0.35 * exp(-m / (0.02 + 0.12 * mouth)));
    oCol = vec4(min(c, 12.0), 0.0); return;
  }
  if (mouth > 0.0 && mouth < 0.95) p *= mix(1.0, 0.95 / mouth, 0.85);                      // seen small through the far end at first
  // the camera
  float D, el, ro, f; vec2 c; float s1 = hash(uViewSeed), s2 = hash(uViewSeed + 3.0), sd = s1 < 0.5 ? -1.0 : 1.0, push = min(uViewAge, 60.0) / 60.0; bool plainOn = false;
  if (uView < 0.5)      { D = 25.5 - 2.0 * push; el = 0.115 + 0.03 * s2; ro = 0.17 * sd; f = 2.30; c = vec2(0.0, 0.115); plainOn = true; }
  else if (uView < 1.5) { D = 17.5 - 2.5 * push; el = 0.075 + 0.05 * s2 + 0.02 * sin(uTime * 0.05); ro = 0.13 * sd; f = 1.65; c = vec2(0.10 * sd, 0.02); }
  else if (uView < 2.5) { D = 21.0 - 3.0 * push; el = 0.58 + 0.22 * s2; ro = 0.5 * sd + 0.012 * uViewAge; f = 1.55; c = vec2(-0.16 * sd, 0.03); }
  else                  { D = 8.4 - 0.8 * push; el = 0.17 + 0.05 * s2; ro = -0.20 * sd; f = 1.25; c = vec2(0.62 * sd, 0.10); }
  float hor = -0.25; D *= 1.0 - 0.02 * exp(-uKickAge * 5.0) * uKick * (1.0 - sl);
  float gb = gBuild; D = mix(D, 9.2, gb); f = mix(f, 1.40, gb); c = mix(c, vec2(0.0), smoothstep(0.0, 0.8, gb)); ro *= 1.0 - 0.5 * gb; hor -= 0.45 * smoothstep(0.1, 0.9, gb);
  gPx = 1.0 / (uRes.y * f); float up = 1.0;
  if (plainOn && p.y < hor) {                                                              // still water: the same sky upside down, stirred by the kicks
    float dep = hor - p.y, z = 0.03 / (dep + 0.004); vec2 w = vec2(p.x * z * 30.0, z * 22.0); float rip = noise(w * vec2(0.6, 3.0) + vec2(0.0, uTime * 0.7)) - 0.5 + 0.5 * (noise(w * vec2(1.7, 8.0) - vec2(0.0, uTime * 1.1)) - 0.5);
    float ring = sin(z * 60.0 + uKickAge * 14.0) * exp(-uKickAge * 3.0) * uKick; p.y = hor + dep * 1.55 + (rip * 0.085 + 0.012 * ring) * dep / (0.10 + dep) * (1.0 - 0.5 * gQuiet); p.x += rip * 0.010 * dep * 4.0; up = 0.72 * smoothstep(0.42, 0.0, dep) + 0.14;
  }
  vec2 q = rot(ro) * (p - c); float az = S0.x + 6.28318 * (uView < 0.5 ? 0.0 : s2);
  vec3 F = -vec3(cos(el) * cos(az), sin(el), cos(el) * sin(az)), R = normalize(cross(F, vec3(0, 1, 0))), U = cross(R, F); float cover;
  vec3 col = ray(-F * D, normalize(F * f + R * q.x + U * q.y), atan(q.y, q.x), D / (uRes.y * f), plainOn || uView > 1.5 && uView < 2.5 ? 0.0 : (1.0 - gb) * (1.0 - 0.8 * gQuiet), cover);
  if (plainOn) col = plain(vec2(p.x, p.y - hor) / 1.3, col) * up;
  oCol = vec4(min(max(col, 0.0), 12.0), 0.0);
}
