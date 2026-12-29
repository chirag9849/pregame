// name: Struck
// views: 4
// sim: 1280 720
// points: 92160
// mode: triangles
// A black sea at night under one turning storm. Calm: moon glitter and a tide that glows blue where the music touches it. Party: lamps inside the cloud, leaders through the build, the strike on the drop.
// Views: 0 wide, 1 on the water, 2 under the storm, 3 over the cloud tops.
in vec2 vUv; out vec4 oCol;
// ---- the world, the same lines in scene, sim, points.vert ---- 1 = one km. The sea is y = 0, the storm stands at C.
const vec3 C = vec3(0.0, 0.0, 5.0);
vec4 gS1; float sA = 99.0, sK = 0.0;           // seconds since the last big strike, how big it was (1 = the drop)
vec3 gO; float gF, gH, gA;                       // eye, lens, height of the horizon in the picture, heading
void cam() {
  gS1 = texelFetch(uSim, ivec2(1, 0), 0); sA = gS1.x; sK = gS1.z;
  float s = hash(uViewSeed) - 0.5, d = sin(uTime * 0.043) * 0.5 + sin(uTime * 0.027 + 2.0) * 0.5;
  gO = vec3(0.10 * d, 0.010, 0.0); gF = 1.0; gH = -0.31; gA = 0.10 * s + 0.05;
  if (uView > 0.5) { gO = vec3(1.35 + 0.04 * d, 0.0035, 1.55); gF = 1.15; gH = -0.15; gA = -0.50 + 0.12 * s; }
  if (uView > 1.5) { gO = vec3(-0.5 + 0.12 * d, 0.012, 2.15); gF = 0.66; gH = -0.43; gA = 0.14 + 0.2 * s; }
  if (uView > 2.5) { gO = vec3(0.3 * d, 4.75, -1.6); gF = 1.05; gH = 0.10; gA = 0.12 * s + 0.03 * d; }
}
vec3 ray(vec2 p) { vec3 r = normalize(vec3(p.x, p.y - gH, gF)); r.xz = rot(gA) * r.xz; return r; }
vec3 toP(vec3 w) { vec3 r = w - gO; r.xz = r.xz * rot(gA); return vec3(r.x / r.z * gF, r.y / r.z * gF + gH, r.z); }
vec2 inBuf(vec2 p) { float lo = uView > 2.5 ? -0.56 : gH + 0.002; return vec2(p.x / 1.95 + 0.5, (p.y - lo) / (0.62 - lo)); }   // where the low-resolution sky holds this spot of the picture
// The strike: 1 at the hit, a held second with two weaker strokes in it, then a long fall.
float strike() { float a = sA, b = sK > 0.9 ? a : a * 2.6; return a > 30.0 ? 0.0 : sK * (exp(-a * 7.0) + 0.62 * smoothstep(1.35, 0.7, b) * (0.86 + 0.14 * cos(a * 17.0)) + 0.16 * exp(-a * 0.9)); }
// Party colours: three of these four at a time, another three every 32 beats. Neighbouring numbers never give the same one.
vec3 neon(float i) { i = mod(i, 4.0); return i < 0.5 ? vec3(0.30, 0.035, 1.0) : i < 1.5 ? vec3(1.0, 0.025, 0.42) : i < 2.5 ? vec3(0.015, 0.24, 1.0) : vec3(0.20, 0.90, 0.03); }
float sect() { return floor(uBeat / 32.0) + floor(uNight * 5.0); }
vec3 kickCol(float n) { return neon(mod(n + floor(n / 8.0), 3.0) + sect()); }
vec3 snareAt(vec4 s, float u) { float x = (s.y - 2.5) * 1.15, d = s.z; vec3 a = uView > 2.5 ? vec3(x, 3.5, 4.0) : vec3(x, 1.50, C.z - 1.6), b = a + vec3(d * 3.0, 0.05, uView > 2.5 ? 1.0 : 0.35); return mix(a, b, u); }   // the thin bolt of the snare, along the foot of the cloud

vec3 jag(float s, float sd, int n) { vec3 v = vec3(0.0); float f = 3.0, a = 1.0; for (int i = 0; i < n; i++) { float x = s * f, k = floor(x); v += a * (mix(hash3(k + sd), hash3(k + 1.0 + sd), x - k) - 0.5); f *= 2.13; a *= 0.56; sd += 37.7; } return v; }
void ends(float t, float sd, out vec3 a, out vec3 b) {       // where lightning tree t starts and where it wants to go
  vec3 h = hash3(sd + t * 7.0) - 0.5, k = hash3(sd + t * 11.0 + 3.0) - 0.5;
  a = vec3(C.x + 0.9 * h.x, 2.0, C.z - 1.1 + 0.4 * h.y); b = vec3(a.x + 0.9 * k.x, 0.0, C.z - 1.35 + 0.4 * h.z);
  a.x += gS1.w; b.x += gS1.w;
  if (t > 0.5) { a = vec3(C.x + 0.6 * gS1.w + 0.8 * h.x, 1.95, C.z - 1.0); b = vec3((mod(t, 2.0) < 0.5 ? -1.0 : 1.0) * (t < 2.5 ? 4.4 : 2.0) + h.x, 2.15 + 0.3 * h.y, (t < 2.5 ? 2.9 : 1.2) + 0.8 * h.z); }
  if (uView > 2.5) { if (t < 0.5) { a = vec3(0.3 * h.x, 4.1, C.z); b = vec3(1.6 * k.x, 7.4, C.z); } else { a.y = 3.9; a.z = C.z - 0.4; b.y = 3.3; b.x *= 0.95; } }   // from above it climbs out of the tower towards the stars
}
vec3 trunk(float t, float sd, float s, int n) { vec3 a, b; ends(t, sd, a, b); float L = length(b - a); return mix(a, b, s) + jag(s, sd + t * 91.0, n) * vec3(1.0, 0.45, 1.0) * L * 0.17 * smoothstep(0.0, 0.1, s) * (t < 0.5 ? smoothstep(1.04, 0.85, s) : 1.0); }
const vec3 LAMP = vec3(0.52, 0.62, 1.0), BOLT = vec3(0.80, 0.86, 1.0), TIDE0 = vec3(0.02, 0.36, 1.0), MOON = vec3(0.78, 0.88, 1.0);
vec4 st; vec3 moonD, cA, cB, TIDE; float E, gRel, P;
vec4 buf(vec2 uv) {                               // smooth reading; the last number holds two (see sim.frag), so it is taken apart before it is mixed
  vec2 x = clamp(uv, vec2(0.002, 0.006), vec2(0.998)) * vec2(1280.0, 720.0), i = floor(x), f = x - i; vec2 w[3]; w[0] = 0.5 * (1.0 - f) * (1.0 - f); w[1] = 0.75 - (f - 0.5) * (f - 0.5); w[2] = 0.5 * f * f; vec4 o = vec4(0.0); gRel = 0.0;
  for (int k = 0; k < 9; k++) { vec4 t = texelFetch(uSim, ivec2(i) + ivec2(k % 3 - 1, k / 3 - 1), 0); float a = w[k % 3].x * w[k / 3].y; o += a * vec4(t.rgb, floor(t.a) / 4095.0); gRel += a * fract(t.a) * 2.0; }
  return o;
}
vec3 hz(float x) { float s = sect(); return mix(neon(s), neon(s + 1.0), smoothstep(-0.7, 0.7, sin(x * 1.7 + uTime * 0.07 + s))); }   // the steady colour of this part of the song, left and right differ
vec3 sky(vec3 rd, bool see) {
  vec3 r = rd; r.xz = r.xz * rot(gA); r /= max(r.z, 0.05); bool up = uView > 2.5; vec4 c = buf(inBuf(vec2(r.x * gF, (up ? r.y : max(r.y, 0.0)) * gF + gH)));
  float m = max(dot(rd, moonD), 0.0), y = abs(rd.y), M = st.z * st.z;
  vec3 hc = hz(rd.x), o = 0.75 * (1.0 - 0.65 * sat(E)) * (cA * c.r / (1.0 + 0.35 * P * c.r) + cB * c.b / (1.0 + 0.35 * P * c.b)) + mix(up ? vec3(0.22, 0.26, 1.0) : vec3(0.44, 0.56, 1.0), up ? vec3(0.62, 0.66, 1.0) : BOLT, sat(c.g * (up ? 0.5 : 1.2))) * c.g / (1.0 + (up ? 0.9 : 0.45) * c.g) + hc * P * gRel * gRel * 0.075 + vec3(0.020, 0.030, 0.048) * min(gRel, 1.0) * (0.35 + 1.1 * st.z) * (up ? 1.9 : 1.0);
  o += c.a * (vec3(0.010, 0.022, 0.045) * exp(-y * (rd.y < 0.0 ? 26.0 : 9.0)) * (0.5 + 1.3 * M) + vec3(0.4, 0.55, 1.0) * 0.014 * E * exp(-y * 5.0) + LAMP * 0.05 * uBack * exp(-y * 12.0) + hc * P * (0.14 + 0.16 * uLevel) * (exp(-y * 30.0) + 0.12 * exp(-y * 7.0)));
  if (up && rd.y < 0.0) o = mix(o, vec3(0.010, 0.022, 0.045) * (0.5 + 1.3 * M) + 1.12 * hc * P * (0.14 + 0.16 * uLevel) + vec3(0.4, 0.55, 1.0) * 0.014 * E + LAMP * 0.05 * uBack, exp(-y * 22.0));   // far cloud sinks into the glow of the horizon
  o += M * MOON * (c.a * 0.10 * exp(-(1.0 - m) * 60.0) + 0.30 * c.a * (1.0 - c.a) * exp(-(1.0 - m) * 26.0));
  if (see && rd.y > 0.0) {
    float d = sqrt(max(2.0 - 2.0 * m, 0.0)); o += M * MOON * c.a * c.a * smoothstep(0.024, 0.022, d) * 1.5 * (0.35 + 0.65 * smoothstep(0.25, 0.65, fbm(rd.xy * 75.0))) * (0.25 + 0.75 * smoothstep(0.35, 0.62, fbm(vec2(rd.x * 9.0 + uTime * 0.012, rd.y * 60.0))));
    for (float k = 0.0; k < 2.0; k++) { vec2 g = r.xy * (190.0 + 110.0 * k), f = floor(g); vec2 h = hash2(f + 40.0 * k); o += (up ? 0.9 : 0.35) * c.a * c.a * step(0.985, hash(f + 7.0)) * smoothstep(0.30, 0.0, length(fract(g) - 0.3 - 0.4 * h)) * (0.2 + 0.8 * h.x * h.x) * smoothstep(0.03, 0.25, y) * (1.0 - 0.8 * sat(E)); }
  }
  return o;
}
// The sea, in metres.
float seaA;
vec3 wav(vec2 p, int n) {                         // height, slope
  float a = 1.0, f = 0.055, sp = 0.62, sum = 0.0, h = 0.0; vec2 d, g = vec2(0.0); float an = 0.4;
  for (int i = 0; i < n; i++) { d = vec2(sin(an), cos(an)); float x = dot(d, p) * f + uTime * sp + float(i) * 1.7, w = exp(sin(x) - 1.0), dx = -w * cos(x); g -= d * dx * a * f; h += w * a; sum += a; p += d * dx * a * 0.35 / f * 0.5; a *= 0.80; f *= 1.21; sp *= 1.09; an = 0.4 + 1.5 * sin(float(i) * 2.4) * (0.35 + 0.065 * float(i)); }
  return vec3(h, g) / sum * seaA;
}
// What the music touches: rings that run out from a new place on every beat, and the sound itself, rolling away over the crests.
float touch(vec2 p, float far, float across) {
  float spb = 60.0 / (uBpm > 40.0 ? uBpm : 80.0), o = 0.0;
  float size = uView > 0.5 && uView < 1.5 ? 0.45 : 2.2;
  for (int i = 0; i < 7; i++) { float b = floor(uBeat) - float(i), age = uBeatAge + float(i) * spb; vec3 h = hash3(b + 11.0); vec2 c = gO.xz * 1000.0 + rot(gA) * vec2((h.x - 0.5) * 1.5, 1.0) * (uView > 0.5 && uView < 1.5 ? 12.0 + 50.0 * h.y : 60.0 + 260.0 * h.y);
    float r = length(p - c), R = age * 26.0 * size * (0.7 + 0.6 * h.z), w = (1.5 + R * 0.16) ; float ring = exp(-pow((r - R) / w, 2.0)) + 0.35 * exp(-r * r / (w * w * 4.0 + 30.0)) * exp(-age * 2.0); o += ring * exp(-age * 1.15) * (0.35 + 0.65 * h.z) * smoothstep(0.0, 0.09, age); }
  o *= (0.25 + 0.75 * uLevel) * (1.0 - uQuiet) * (0.55 + 0.9 * uFlash);
  float s = spec(clamp(across, 0.02, 0.98), far * 2.4); return o + 1.3 * s * s * s * exp(-far * 1.2);
}
void main() {
  cam(); st = texelFetch(uSim, ivec2(0, 0), 0); E = strike(); P = 1.0 - st.z;
  vec4 kk = texelFetch(uSim, ivec2(3, 0), 0), sn = texelFetch(uSim, ivec2(4, 0), 0); float od = mod(kk.x, 2.0); cA = mix(kickCol(kk.x - od), LAMP * 0.8, st.z * st.z); cB = mix(kickCol(kk.x - 1.0 + od), LAMP * 0.8, st.z * st.z); TIDE = TIDE0;
  vec2 p = (vUv - 0.5) * vec2(uRes.x / uRes.y, 1.0); bool low = uView > 0.5 && uView < 1.5; seaA = low ? 4.6 : mix(3.4, 2.6, st.z);
  moonD = normalize(uView > 2.5 ? vec3(0.52, 0.24, 1.0) : uView > 1.5 ? vec3(-0.62, 0.13, 1.0) : low ? vec3(-0.80, 0.11, 1.0) : vec3(-0.40, 0.125, 1.0));
  vec3 rd = ray(p), c;
  if (rd.y >= 0.0 || uView > 2.5) c = sky(rd, true);
  else {
    float hc = low ? 3.9 : gO.y * 1000.0, H = seaA, t = hc / -rd.y; vec2 o = gO.xz * 1000.0; if (!low) hc = max(hc, wav(o, 7).x + 1.6);
    if (t < 900.0) { float a = max((hc - H) / -rd.y, 0.0), z = t, x0 = a, e0 = 1.0; t = a; for (int i = 0; i < 40; i++) { float e = hc + rd.y * t - wav(o + rd.xz * t, 8).x; if (e < 0.0) { t = mix(x0, t, e0 / (e0 - e)); break; } x0 = t; e0 = e; t += max(e * 0.9 / (0.25 - rd.y), (z - a) * 0.012); if (t > z) { t = z; break; } } }
    vec2 q = o + rd.xz * t; vec3 w = wav(q, t < 250.0 ? 22 : 12); vec2 g = w.yz * 1.5 * (0.25 + 0.75 * exp(-t / 1500.0));
    float rip = 1.0 / (1.0 + t * 0.02), rp = exp(-t * 0.05); g += rip * 0.16 * (vec2(noise(q * 1.7 + uTime), noise(q * 1.7 + 40.0 - uTime)) - 0.5) + rip * 0.14 * (vec2(noise(q * 5.3 - uTime * 1.6), noise(q * 5.3 + 90.0 + uTime)) - 0.5) + rp * 0.20 * (vec2(noise(q * 14.0 + uTime * 2.6), noise(q * 14.0 + 50.0 - uTime * 2.2)) - 0.5);
    vec3 n = normalize(vec3(-g.x, 1.0, -g.y)), r = reflect(rd, n); r.y = abs(r.y); float cs = max(dot(-rd, n), 0.0), F = 0.02 + 0.98 * pow(1.0 - cs, 5.0);
    vec3 up1 = sky(r, false); float gl = P * (0.02 + 0.06 * rip); c = up1 * (F + gl) + MOON * st.z * st.z * pow(max(dot(r, moonD), 0.0), 420.0) * 5.0 * (F + 0.05);
    float hgt = w.x / seaA, crest = smoothstep(0.42, 0.95, hgt * 1.55), foam = crest * smoothstep(0.35, 0.75, noise(q * 0.9) * 0.6 + noise(q * 2.9 + 7.0) * 0.4 + 0.25 * crest);
    // the strike lights the water: its picture in the waves, and white light on every slope that looks at it
    vec2 hit = trunk(0.0, st.y, 1.0, 2).xz, to = hit * 1000.0 - q; float dl = length(to), k = dot(n.xz, to / dl), az = abs(p.x - toP(vec3(hit.x, 0.0, hit.y)).x), near = gH - p.y;
    c += BOLT * E * (F * 5.0 * exp(-az * az * 30.0 / (0.2 + 2.0 * near)) * smoothstep(0.05, 0.5, g.x * g.x * 9.0 + 0.5 * hgt) + 0.17 * max(k * 4.0 + 0.04, 0.0) * exp(-az * 1.5) + 0.08 * foam * exp(-az) + 2.0 * exp(-dl * dl / 9000.0));
    // The snare's bolt runs over the water as a broken streak of its colour.
    float sx = p.x - toP(snareAt(sn, sat(uSnareAge * 6.0))).x; c += kickCol(sn.x + 1.0) * P * uDrums * exp(-uSnareAge * 7.0) * exp(-sx * sx * 40.0 / (0.3 + 2.0 * near)) * (F * 1.5 + 0.5 * smoothstep(0.02, 0.4, g.x * g.x * 9.0 + 0.4 * hgt)) * 0.45;
    // The tide. Living light sits in threads: two layers of folded noise, bent by the waves, and near the eye single sparks.
    float far = sat(log(1.0 + t / 14.0) / 5.0), tch = touch(q, far, noise(q * 0.02 + 9.0)), hr = sA * 420.0, dd = dl;
    float wake = sA < 14.0 ? sK * (exp(-pow((dd - hr) / (30.0 + hr * 0.18), 2.0)) * exp(-sA * 0.20) * smoothstep(0.1, 0.5, sA) * 1.8 + 0.6 * smoothstep(hr, hr * 0.5, dd) * exp(-sA * 0.45)) : 0.0;
    float hold = uHold * exp(-pow((p.y - gH + 0.12 + 0.03 * sin(p.x * 3.0 + uTime * 0.3)) * 14.0, 2.0));
    vec2 u = q * (low ? 0.30 : 0.16) + w.yz * 2.5; u += 1.3 * vec2(noise(u * 0.7 + 3.0), noise(u * 0.7 + 31.0)); float r1 = 1.0 - abs(2.0 * noise(u + 0.05 * uTime) - 1.0), r2 = 1.0 - abs(2.0 * noise(u * 2.7 + 13.0 - 0.09 * uTime) - 1.0), web = pow(r1, 9.0) + 0.7 * pow(r2, 8.0) * r1; web = mix(0.25, web, exp(-t / 260.0));
    vec2 sg = q * 9.0, sf = floor(sg); float spark = step(0.90, hash(sf)) * smoothstep(0.4, 0.0, length(fract(sg) - 0.5)) * exp(-t * 0.03) * (0.5 + 0.5 * sin(uTime * 3.0 + 40.0 * hash(sf + 3.0)));
    float glow = (tch * mix(0.65, 1.0, st.z) + wake + hold) * (0.03 + 0.45 * crest * crest + 1.5 * web * (0.25 + 0.9 * crest) + 0.9 * foam + 1.6 * spark * (0.3 + crest));
    c += (hz(rd.x) * (0.12 + 0.35 * uLevel) + kickCol(kk.x) * 0.45 * uFlash) * P * (1.1 * crest * crest * crest * (0.3 + 0.7 * web) + 0.8 * foam * crest + 0.35 * web * crest) * (0.35 + 0.65 * exp(-t / 500.0)) * (low ? 0.45 : 1.0);      // while drums play every crest glows
    c += TIDE * glow * 0.95 + vec3(0.45, 0.8, 1.0) * min(glow * glow, 4.0) * 0.16;
    c += vec3(0.0005, 0.0014, 0.0028) * (1.0 + 3.0 * hgt);
    c = mix(c, sky(normalize(vec3(rd.x, 0.004, rd.z)), false), 0.75 * smoothstep(1500.0, 9000.0, t));
  }
  if ((rd.y >= 0.0 || uView > 2.5) && E > 0.003) {                  // the air round the channel, and the rain in it
    float z = toP(trunk(0.0, st.y, 0.5, 2)).z, wy = (p.y - gH) * z / gF + (uView > 2.5 ? gO.y : 0.0); vec3 a, b; ends(0.0, st.y, a, b); float s = (wy - a.y) / (b.y - a.y);
    if (s > -0.1 && s < 1.0) { float d = abs(p.x - toP(trunk(0.0, st.y, sat(s), 4)).x), w = (0.0013 / (d * d + 0.006) + 0.03 * exp(-d * 3.5)) * smoothstep(-0.1, 0.2, s) * (uView > 2.5 ? 0.5 * (1.0 - s) : 1.0);
      c += mix(LAMP, BOLT, 0.5) * w * E * (0.55 + 0.9 * noise(vec2(p.x * 26.0 + p.y * 3.0, p.y * 1.5 + uTime * 1.6)) * noise(vec2(p.x * 5.0, 3.0))); }
  }
  oCol = vec4(c, 0.0);
}
