// Half a million grains. Rows 0..511: x, y, height, speed up. Rows 512..1023: speed x, speed y, unused, 2 = born (the buffer starts as 0 0 0 1). The last five texels hold the figure.
out vec4 oCol;
// The figure. s0 = (figure number, its age, pitch, 1 = drop figure), s2 = (ring phase, macro x, macro y, line width). Kept the same in every file of this look.
const vec2 PL = vec2(1.78, 1.0);
const vec3 M[10] = vec3[10](vec3(1, 3, 1), vec3(2, 4, -1), vec3(3, 5, 1), vec3(1, 5, -1), vec3(2, 6, 1), vec3(3, 5, -1), vec3(4, 6, 1), vec3(1, 7, 1), vec3(3, 7, -1), vec3(5, 7, 1));
vec4 st(int i) { return texelFetch(uSim, ivec2(1023 - i, 1023), 0); }
float fig(vec2 p, vec4 s0, vec4 s2) {
  int i = int(s0.x + 0.5) % 10;
  if (s0.w > 0.5) { float r = length(p) + 1e-4, n = float(6 + 2 * (i % 4)), k = 8.5 + 1.5 * float(i % 3); return cos(k * r - s2.x) + 0.93 * smoothstep(0.0, 0.5, r) * cos(n * atan(p.y, p.x)); }
  vec3 m = M[i]; vec2 q = (p + 1.0) * PI * 0.5; return cos(m.x * q.x) * cos(m.y * q.y) + m.z * cos(m.y * q.x) * cos(m.x * q.y);
}
vec3 figd(vec2 p, vec4 s0, vec4 s2) { float e = 0.004, f = fig(p, s0, s2); return vec3(f, (vec2(fig(p + vec2(e, 0), s0, s2), fig(p + vec2(0, e), s0, s2)) - f) / e); }
vec2 rnd(ivec2 g, int salt) {                                        // even random numbers for a grain (PCG), no combs or stripes
  uvec3 v = uvec3(uint(g.x), uint(g.y), uint(salt)) * 1664525u + 1013904223u; v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y; v ^= v >> 16u; v.x += v.y * v.z; v.y += v.z * v.x; return vec2(v.xy >> 8u) / 16777216.0;
}
float G = 22.0;                                                                                                     // heavy sand: it lands and lies still before the next beat
vec4 state(int i) {
  vec4 a = st(0), b = st(1), c = st(2), d = st(3); bool first = c.w > 0.5 || c.w == 0.0, on = uDrums > 0.5 && uBpm > 0.0;
  if (i == 4) { vec4 e = st(4); bool lamp = uFlash > e.y + 0.15 && e.x > 0.10, bt = on && uBeat != e.w; float ag = lamp || bt ? 0.0 : min(e.x + uDt, 99.0); return vec4(ag, uFlash, ag == 0.0 ? uFlash : ag < 0.10 ? max(e.z, uFlash) : e.z, uBeat); }   // seconds since the last beat or strike of the lamps, and how strong the lamps were
  if (i == 1) return vec4(uKickAge < b.y - 0.02 ? 1.0 : 0.0, uKickAge, b.w > 1.0 && uDropAge < b.w - 0.05 && uDropAge < 0.5 ? 1.0 : 0.0, max(uDropAge, 0.001));
  float block = floor(uBeat / (uBuild > 0.25 ? 4.0 : 16.0)), pitch = 0.0, best = 0.02;   // the strongest note between about 180 Hz and 2 kHz
  for (int k = 0; k < 28; k++) { float x = 0.27 + 0.0143 * float(k), v = spec(x, 0.02) + spec(x, 0.06) + spec(x, 0.10); if (v > best) { best = v; pitch = float(k); } }
  bool drop = b.z > 0.5, change = first || drop || (on ? block != d.x && a.y > 1.2 : a.y > mix(11.0, 17.0, uSlow) && uQuiet < 0.5) || (uHold > 0.55 && abs(pitch - a.z) > 1.5 && a.y > 2.5);
  if (!first && a.w > 0.5 && !drop && uDropAge < 15.0 && a.y < 7.4) change = false;                                           // the drop figure stands for four bars
  bool rest = !first && a.w > 0.5 && !on && d.z > 0.5; change = change || rest;                                      // the drums stop: the big figure is laid once more, clean and still
  if (i == 0) {
    if (!change) return vec4(a.x, a.y + uDt, a.z, a.w);
    float n = floor(hash(pitch + 3.0) * 10.0); if (abs(n - a.x) < 0.5) n = mod(n + 1.0 + floor(hash(uBeat + 5.0) * 8.0), 10.0);
    return vec4(n, 0.0, pitch, drop || (!first && a.w > 0.5 && uDropAge < 15.0) ? 1.0 : 0.0);
  }
  if (i == 2) {
    float ph = drop ? 0.0 : c.x + uDt * (on ? 0.5 + 5.0 * uKick : 0.10), w = mix(c.w, mix(0.030, 0.011, sat(uHold)) * (a.w > 0.5 ? 1.25 : 1.0), 1.0 - exp(-uDt * 1.5)); if (first) w = 0.03;
    vec2 t = c.yz; if (uViewAge < 0.05 || first) t = (hash2(vec2(uViewSeed, 3.0)) - 0.5) * vec2(1.6, 0.9);
    vec3 f = figd(t, a, c); vec2 s = -f.x * f.yz / (dot(f.yz, f.yz) + 0.3); t += clamp(s, -0.2, 0.2) * (uViewAge < 0.2 ? 0.7 : 1.0 - exp(-uDt * 2.5)); return vec4(ph, clamp(t, -PL * 0.72, PL * 0.72), w);
  }
  float lit = sat(0.45 * uFlash + 0.5 * uStage + 0.35 * (uLeft + uRight) + 0.5 * uBack);                                 // w: the steady light
  return vec4(change ? block : d.x, max(min(uFlash, 1.0), d.y * exp(-uDt * 4.0)), on ? 1.0 : 0.0, mix(d.w, lit, 1.0 - exp(-uDt * (lit > d.w ? 1.2 : 2.5))));                               // y: the lamps cool down slowly, so the hop is seen
}
void main() {
  if (uDropAge < 1.5) G = 9.0;
  ivec2 c = ivec2(gl_FragCoord.xy), g = ivec2(c.x, c.y & 511); if (c.y == 1023 && c.x >= 1019) { oCol = state(1023 - c.x); return; }
  vec4 P = texelFetch(uSim, g, 0), V = texelFetch(uSim, g + ivec2(0, 512), 0), a = st(0), b = st(1), s2 = st(2);
  vec2 h = rnd(g, 1), tr = rnd(g, 100 + int(mod(uTime * 60.0, 100000.0))), hb = rnd(g, 2), h0 = rnd(g, 3);
  if (V.w < 1.5) { P = vec4((h0 * 2.0 - 1.0) * PL, 0, 0); V = vec4(0, 0, 0, 2); }
  float dt = min(uDt, 0.033), loose = smoothstep(0.12, 0.75, uBuild) * smoothstep(1.5, 3.0, uDropAge), hot = a.w; if (h0.y < 0.5) loose *= smoothstep(0.80, 1.0, uBuild);                // half the sand holds the figure until late in the build
  vec3 f = figd(P.xy, a, s2); float gl = length(f.yz) + 0.25, d = min(abs(f.x) / gl, 0.3); vec2 dir = -sign(f.x) * normalize(f.yz + 0.02 * (hb - 0.5) + 1e-5);
  float stray = hb.x > 0.97 ? 2.0 + 14.0 * hb.y : 0.62 * abs(sqrt(-2.0 * log(hb.y + 1e-6)) * cos(6.2832 * hb.x)), ex = max(d - s2.w * stray, 0.0), alive = sat(0.25 + 1.5 * uLevel) * (1.0 - uQuiet);
  float hr = 22.0 * (st(4).x < 0.45 ? st(4).x : uKickAge), pr = length(P.xy);                                             // the hop runs with the lamps, and with the kick when they rest
  float calm = (1.0 - 0.6 * smoothstep(0.1, 0.4, uBuild)) * mix(1.0, 0.55, uSlow);                                                                // smaller hops in the build, so the figure stands
  bool air = P.z > 0.0 || P.w > 0.0;
  if (b.z > 0.5) {                                                                                                   // the drop: everything shoots out from the middle
    vec2 home = rnd(g, 7 + int(a.x)) * 2.0 - 1.0; home = sign(home) * pow(abs(home), vec2(0.75)) * PL; float an = atan(home.y, home.x), ry = noise(vec2(cos(an), sin(an)) * 5.0 + 20.0) * 0.55 + noise(vec2(cos(an), sin(an)) * 17.0 + 50.0) * 0.45, T = (length(home) / 3.4 + 0.05) * (0.45 + 1.15 * smoothstep(0.25, 0.8, ry) + 0.25 * tr.x); V.xy = (home - P.xy) / T; P.w = G * T * 0.5 - P.z / T; air = true;
  } else if (loose < 0.05 && a.y < 0.001 && uDropAge > 0.5) {                                                                          // a new figure: every grain is thrown off its old line
    vec2 off = (tr - 0.5) * 0.55; P.w = (1.2 + 1.8 * h.x) * calm; if (hb.y < 0.35 || hot > 0.5) { off = (rnd(g, 7 + int(a.x)) * 2.0 - 1.0) * PL - P.xy; P.w = (3.4 + 1.4 * h.x) * calm; } V.xy = off * G / (2.0 * P.w); air = true;          // a third lands anywhere, so every line gets sand
  } else if (!air && uDropAge > 0.9 && pr <= hr + 0.02 && pr > hr - 25.0 * uDt) {                                                                                    // the kick: a hop that runs out from the middle with the ring of light
    P.w = (1.1 + 1.9 * h.y * h.y + 0.9 * sat(d * 12.0) * tr.x) * calm * (0.55 + 0.45 * uBass) * mix(1.0, 1.35, hot); float T = 2.0 * P.w / G; V.xy = (f.yz / gl * (tr.x + tr.y - 1.0) * 0.17 + P.xy * 0.035) * (0.5 + 0.5 * uBass) * calm * mix(1.0, 0.4, uSlow) * (uView > 0.5 && uView < 2.5 ? 0.5 : 1.0) / T + vec2(-dir.y, dir.x) * (h0.x + tr.y - 1.0) * 0.45; air = true;
  }
  if (loose > 0.02) {                                                                                                // the build: shaken loose, then drawn to the middle
    float zt = loose * (0.03 + 0.50 * h.x * h.x), pull = smoothstep(0.62, 1.0, uBuild), r = length(P.xy) + 1e-3; zt *= mix(1.0, exp(-9.0 * r * r) * 1.1, pull); vec2 q = P.xy * 2.6 + vec2(0.0, uTime * 0.25);
    vec2 cu = vec2(noise(q + vec2(0, 0.1)) - noise(q - vec2(0, 0.1)), noise(q - vec2(0.1, 0)) - noise(q + vec2(0.1, 0))) * 5.0, wv = cu * (0.35 + 0.5 * loose) + (tr - 0.5) * 3.0 * loose;
    vec2 in2 = -P.xy / r; wv += pull * (in2 * (r - 0.02 - 0.20 * h.y) * 5.0 + vec2(-in2.y, in2.x) * 1.8 * exp(-r));
    float k = 1.0 - exp(-dt * (2.0 + 8.0 * pull) * loose); V.xy = mix(V.xy, wv, k); P.w += ((zt - P.z) * 30.0 - P.w * 5.0) * dt * loose; air = air || loose > 0.05;
  }
  if (air) {
    P.w -= G * (1.0 - loose) * dt; P.xy += V.xy * dt; P.z += P.w * dt;
    if (P.z <= 0.0) { P.z = 0.0; if (P.w < -0.5 && loose < 0.1) { P.w *= -0.22; V.xy *= 0.3; } else { P.w = 0.0; V.xy = vec2(0); } }
  } else {
    P.xy += dir * min(ex * mix(15.0, 18.0, hot), 1.8) * dt * alive * mix(1.0, 0.45, uSlow); P.xy += vec2(-dir.y, dir.x) * (h.x - 0.5) * 0.08 * alive * dt;   // sand creeps along the lines
    if (hot > 0.5 && tr.y < 0.22 * dt) P.xy = (vec2(tr.x, fract(tr.y * 9973.0)) * 2.0 - 1.0) * PL;
  }
  P.xy = mix(P.xy, sign(P.xy) * 2.0 * PL - P.xy, step(PL, abs(P.xy))); P.xy = clamp(P.xy, -PL, PL);
  oCol = c.y >= 512 ? V : P;
}
