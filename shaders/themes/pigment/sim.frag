// One float texture holds the whole sea. World: x -1.92..1.92, y -1.08..1.08 on the wall, z out of the wall; the box opening is BOX, 0.85 deep.
//   y    0..720   paint : amounts of pigment 1, 2, 3 (what is missing is black pigment), and a slow number that draws streaks
//   y  720..1440  relief: height, shadow from the left lamp, shadow from the right lamp, open sky (1 = nothing around it)
//   y 1440..1620  flow  : speed x, speed y, wave height (320 wide)      x >= 400 there: a few numbers that are remembered
in vec2 vUv; out vec4 oCol;
const vec2 AT = vec2(1280.0, 1620.0), DOM = vec2(3.84, 2.16), BOX = vec2(1.50, 0.80);
vec4 paint(vec2 p) { return texture(uSim, clamp((p / DOM + 0.5) * vec2(1280, 720), vec2(0.5), vec2(1279.5, 719.5)) / AT); }
vec4 relief(vec2 p) { return texture(uSim, (vec2(0, 720) + clamp((p / DOM + 0.5) * vec2(1280, 720), vec2(0.5), vec2(1279.5, 719.5))) / AT); }
vec4 flowAt(vec2 t) { return texture(uSim, (vec2(0, 1440) + clamp(t, vec2(0.5), vec2(319.5, 179.5))) / AT); }
vec4 flow(vec2 p) { return flowAt((p / DOM + 0.5) * vec2(320, 180)); }
vec4 mem(int i) { return texelFetch(uSim, ivec2(400 + i, 1500), 0); }
float edge(vec2 p) { vec2 q = abs(p) - BOX; return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0); }
// smooth (cubic) read of the coarse flow
vec4 flowSoft(vec2 p) {
  vec2 t = (p / DOM + 0.5) * vec2(320, 180) - 0.5, i = floor(t), f = t - i, a = (1.0 - f) * (1.0 - f) * (1.0 - f) / 6.0, d = f * f * f / 6.0, b = (4.0 - 6.0 * f * f + 3.0 * f * f * f) / 6.0, c = 1.0 - a - b - d;
  vec2 g0 = a + b, g1 = c + d, h0 = i - 0.5 + b / g0, h1 = i + 1.5 + d / g1;
  return g0.y * (g0.x * flowAt(vec2(h0.x, h0.y)) + g1.x * flowAt(vec2(h1.x, h0.y))) + g1.y * (g0.x * flowAt(vec2(h0.x, h1.y)) + g1.x * flowAt(vec2(h1.x, h1.y)));
}
// sharp (Catmull-Rom) read of the paint, so colours fold instead of turning to mud
vec4 paintSharp(vec2 p) {
  vec2 t = clamp((p / DOM + 0.5) * vec2(1280, 720), vec2(2.5), vec2(1277.5, 717.5)), c = floor(t - 0.5) + 0.5, f = t - c;
  vec2 w0 = f * (-0.5 + f * (1.0 - 0.5 * f)), w1 = 1.0 + f * f * (-2.5 + 1.5 * f), w2 = f * (0.5 + f * (2.0 - 1.5 * f)), w3 = f * f * (-0.5 + 0.5 * f), w12 = w1 + w2;
  vec2 a = (c - 1.0) / AT, b = (c + w2 / w12) / AT, d = (c + 2.0) / AT;
  vec4 s = texture(uSim, vec2(b.x, b.y)) * w12.x * w12.y + texture(uSim, vec2(b.x, a.y)) * w12.x * w0.y + texture(uSim, vec2(a.x, b.y)) * w0.x * w12.y + texture(uSim, vec2(d.x, b.y)) * w3.x * w12.y + texture(uSim, vec2(b.x, d.y)) * w12.x * w3.y;
  return s / (w12.x * w12.y + w12.x * w0.y + w0.x * w12.y + w3.x * w12.y + w12.x * w3.y);
}
float ridgeX(float y, float ph) { return 0.25 * sin(floor(uBeat / 32.0) * 2.1) + 0.16 * sin(2.3 * y + ph * 0.7) + 0.05 * sin(6.0 * y - ph); }
vec3 hexc(float r, float g, float b) { return pow(vec3(r, g, b) / 255.0, vec3(2.2)); }
// three pigments, each with a second tone. The set follows the sound of the song (dark or bright) and the clock; one pigment changes at a time
const float SET = 0.0;
vec3 tone(int set, int i) {
  if (set == 0) return i == 0 ? hexc(255., 14., 120.) : i == 1 ? hexc(255., 176., 0.) : i == 2 ? hexc(0., 70., 235.) : i == 3 ? hexc(190., 0., 60.) : i == 4 ? hexc(255., 90., 0.) : hexc(0., 190., 220.);
  if (set == 1) return i == 0 ? hexc(0., 165., 160.) : i == 1 ? hexc(245., 232., 205.) : i == 2 ? hexc(235., 40., 20.) : i == 3 ? hexc(0., 50., 160.) : i == 4 ? hexc(255., 170., 90.) : hexc(150., 0., 40.);
  if (set == 2) return i == 0 ? hexc(120., 20., 225.) : i == 1 ? hexc(255., 120., 150.) : i == 2 ? hexc(0., 185., 95.) : i == 3 ? hexc(235., 20., 170.) : i == 4 ? hexc(255., 205., 120.) : hexc(0., 90., 130.);
  if (set == 4) return i == 0 ? hexc(0., 150., 90.) : i == 1 ? hexc(255., 190., 40.) : i == 2 ? hexc(70., 25., 215.) : i == 3 ? hexc(0., 215., 160.) : i == 4 ? hexc(255., 110., 15.) : hexc(20., 120., 255.);
  if (set == 5) return i == 0 ? hexc(45., 30., 200.) : i == 1 ? hexc(20., 205., 200.) : i == 2 ? hexc(255., 75., 55.) : i == 3 ? hexc(130., 60., 240.) : i == 4 ? hexc(165., 240., 215.) : hexc(255., 155., 90.);
  return i == 0 ? hexc(225., 25., 0.) : i == 1 ? hexc(255., 200., 30.) : i == 2 ? hexc(95., 0., 160.) : i == 3 ? hexc(255., 95., 0.) : i == 4 ? hexc(255., 245., 215.) : hexc(230., 0., 100.);
}
// the splash of a drop: a crown of petals that opens from the middle. x = how high here, y = number that differs from petal to petal
vec2 crown(vec2 p) {
  vec2 q = p * vec2(0.80, 1.15); float r = length(q), a = atan(q.y, q.x) + 0.35 * noise(p * 2.0) + 0.5 * r, k = floor(uBeat / 32.0) * 1.7, at = 0.10 + 0.72 * (1.0 - exp(-1.3 * min(uDropAge, 20.0)));
  float s1 = 0.5 + 0.5 * cos(a * 9.0 + k), s2 = 0.5 + 0.5 * cos(a * 14.0 - k * 2.0), z = (r - at) / (0.16 + 0.22 * at);
  return vec2(exp(-z * z) * (0.25 + 0.95 * s1 * sqrt(s1) + 0.45 * s2) + 0.45 * exp(-r * r / 0.03), floor((a * 9.0 + k) / 6.2832 + 0.5) * 1.7 + 0.6 * r);
}
// a thick fold punched up from below: long, bent, lying at its own angle. t = seconds since the hit
float punch(vec2 p, vec2 c, float ang, float t) { vec2 r = rot(ang) * (p - c); r.y += 0.7 * r.x * r.x; return exp(-r.x * r.x / 0.13 - r.y * r.y / 0.026) * smoothstep(0.0, 0.07, t) * exp(-2.8 * max(t - 0.07, 0.0)); }
float top4(vec4 v) { return max(max(v.x, v.y), max(v.z, v.w)); }
void main() {
  vec2 px = gl_FragCoord.xy; float dt = clamp(uDt, 0.001, 0.034); vec4 m0 = mem(0), m1 = mem(1), m2 = mem(2), m3 = mem(3); bool fresh = m0.w < 1.5;   // the buffer starts with alpha 1
  float surge = m0.x, over = m0.y, build = m0.z;
  if (px.y > 1440.0 && px.x > 320.0) {
    oCol = vec4(0.0); int i = int(px.x) - 400; if (int(px.y) != 1500 || i < 0 || i > 16) return;
    bool now = uKickAge < m3.x; float next = fresh ? 0.0 : mod(m3.z + 1.0 + step(0.5, hash(uBeat * 1.37 + 3.0)), 3.0);   // left, middle or right, never the same twice in a row and never a fixed order
    // the lamps with a short afterglow, so a hit is seen on the paint. A new hit passes at most three times a second, and while drums play only on the drum
    vec4 L = vec4(uStage, uLeft, uRight, uTop), m11 = mem(11), m12 = mem(12); float peak = max(top4(L), max(uBack, uWhite)), had = max(top4(m11), max(m12.y, m12.z)), since = m12.x + dt, k6 = exp(-dt * mix(2.5, 6.0, smoothstep(0.6, 3.0, uDropAge)));
    bool rise = peak > had + 0.12, go = rise && since > (uKickAge < 0.10 ? 0.335 : uDrums > 0.5 ? 0.7 : 0.40), pass = !rise || go || since < 0.07;
    if (i == 0) {
      float a = uDropAge, big = mix(1.0, 0.45, uSlow), s = a < 25.0 ? smoothstep(0.0, 0.32, a) * (0.45 + 0.55 * exp(-max(a - 0.6, 0.0) / 1.8)) * (1.0 - smoothstep(9.0, 16.0, a)) * big : 0.0, o = a < 25.0 ? (1.0 - exp(-a * 2.6)) * (1.0 - smoothstep(12.0, 19.0, a)) * big : 0.0;
      s *= mix(0.35, 1.0, max(uDrums, exp(-a)));
      oCol = vec4(mix(m0.x, s, 1.0 - exp(-dt * (s > m0.x ? 16.0 : 2.5))), mix(m0.y, o * (1.0 - uBuild), 1.0 - exp(-dt * (o > m0.y ? 9.0 : 1.2))), mix(m0.z, uDropAge < 1.0 ? 0.0 : smoothstep(0.05, 0.95, uBuild), 1.0 - exp(-dt * (uDropAge < 1.0 ? 9.0 : 3.5))), 2.0);
    } else if (i == 1) oCol = vec4(m1.x + dt * mix(0.25, 1.5, m1.z) * (1.0 - 0.97 * uQuiet), m1.y + dt * mix(0.25, 1.0, m1.z) * (1.0 - 0.97 * uQuiet), mix(m1.z, uEnergy * (1.0 - 0.6 * uSlow), 1.0 - exp(-dt * 1.5)), mix(m1.w, max(max(uHold, uHoldLow), max(uHoldBody, uHoldLead)), 1.0 - exp(-dt * 0.8)));
    else if (i == 2) { vec2 g = hash2(vec2(uBeat, 5.0)) - 0.5; oCol = vec4(now || fresh ? vec2((next - 1.0) * 0.98 + 0.34 * g.x, 0.80 * g.y) : m2.xy, uKickAge < 0.11 ? uKick : 0.0, mix(m2.w, max(uBass, uSub), 1.0 - exp(-dt * 5.0))); }
    else if (i == 3) oCol = vec4(uKickAge, 1.0 - m3.y, now || fresh ? next : m3.z, now || fresh ? (hash(uBeat + 0.7) - 0.5) * 2.4 : m3.w);
    else if (i == 11) oCol = max(pass ? L : vec4(0.0), m11 * k6);
    else if (i == 12) oCol = vec4(go ? 0.0 : min(since, 9.0), max(pass ? uBack : 0.0, m12.y * k6), max(pass ? uWhite : 0.0, m12.z * k6), 1.0);
    else if (i == 13) oCol = now ? vec4(m2.xy, m3.w, min(m3.x, 9.0)) : mem(13);   // the fold before this one, still sinking
    else if (i == 14) { float a = 0.0, b = 1e-3; for (int k = 0; k < 24; k++) { float x = (float(k) + 0.5) / 24.0, v = spec(x, 0.0); a += v * x; b += v; } oCol = vec4(fresh ? 0.42 : mix(mem(14).x, a / b, (1.0 - exp(-dt / 40.0)) * (1.0 - uQuiet) * step(0.3, b)), 0.0, 0.0, 1.0); }   // how bright the song sounds, over 40 seconds
    else if (i == 15) { vec4 o = mem(15); bool sn = uSnareAge < o.z; vec2 g = hash2(vec2(uBeat * 3.1 + 8.0 * uPhase, 9.0)) - 0.5; oCol = vec4(sn || fresh ? vec2(m2.x > 0.3 ? -0.75 : m2.x < -0.3 ? 0.75 : 1.0 * sign(g.y), 0.0) + g * vec2(0.8, 1.1) : o.xy, uSnareAge, 1.0); }
    else if (i == 16) oCol = vec4(max(uFlash, mem(16).x * exp(-dt * 11.0)), 0.0, 0.0, 1.0);   // the beat burst: up with the lamps at once, gone before the next beat
    else if (i == 10) { vec3 c = vec3(0.0); for (int k = 0; k < 48; k++) c += paint((hash2(vec2(float(k), uSeed * 77.0)) - 0.5) * 2.0 * BOX).xyz / 48.0; vec4 f = vec4(c, 1.0 - c.x - c.y - c.z); oCol = mix(mem(10), f, fresh ? 1.0 : 0.05); }
    else { int set = int(mod(floor(SET + uTime / 120.0 + mem(14).x * 3.0 * step(1.5, m0.w) + uNight * 5.0 + 0.33 * float((i - 4) % 3)), 6.0)); vec3 c = tone(set, i - 4); c = mix(c, 0.85 * mix(c / max(max(c.r, c.g), c.b), vec3(1.0, 0.94, 0.88), 0.34), uSlow); oCol = vec4(fresh ? c : mix(mem(i).rgb, c, 1.0 - exp(-dt * 1.2 * (1.0 - uQuiet))), 1.0); }
    return;
  }
  float ph = m1.y, en = m1.z;
  if (px.y > 1440.0) {   // ---- flow: a thin heavy liquid (shallow water) that is stirred, sucked together and kicked
    vec2 t = px - vec2(0, 1440), p = (t / vec2(320, 180) - 0.5) * DOM; const float DX = 0.012;
    vec4 c = flowAt(t), b = flowAt(t - c.xy * dt / DX), l = flowAt(t - vec2(1, 0)), r = flowAt(t + vec2(1, 0)), d = flowAt(t - vec2(0, 1)), u = flowAt(t + vec2(0, 1));
    vec2 v = mix(b.xy, 0.25 * (l.xy + r.xy + d.xy + u.xy), 0.35) - dt * 0.45 * vec2(r.z - l.z, u.z - d.z) / (2.0 * DX);
    float h = mix(b.z, 0.25 * (l.z + r.z + d.z + u.z), 0.45) - dt * 0.15 * (r.x - l.x + u.y - d.y) / (2.0 * DX);
    vec3 q = vec3(p * 1.15 + 7.0 * hash(floor(uBeat / 64.0)), ph * 0.16); float e = 0.02, n0 = noise(q) + 0.5 * noise(q * 2.1), nx = noise(q + vec3(e, 0, 0)) + 0.5 * noise((q + vec3(e, 0, 0)) * 2.1), ny = noise(q + vec3(0, e, 0)) + 0.5 * noise((q + vec3(0, e, 0)) * 2.1);
    vec2 stir = vec2(ny - n0, n0 - nx) / e * mix(0.055, 0.30, en) * (1.0 - uQuiet);
    v += (stir - v) * (1.0 - exp(-dt * 0.9));
    float away = p.x - ridgeX(p.y, ph); v.x -= sign(away) * smoothstep(0.02, 0.25, abs(away)) * build * dt * 0.9;
    v += (0.45 * vec2(sign(away) * exp(-abs(away) * 1.2), 0.35 * p.y) + 0.9 * p / (length(p) + 0.15) * exp(-length(p))) * surge * step(uDropAge, 0.5) * dt * 9.0;
    vec2 k = p - m2.xy; float kr = dot(k, k); v += k / 0.16 * exp(-kr / 0.045) * m2.z * dt * 13.0 * (0.4 + 0.6 * en); h += exp(-kr / 0.035) * m2.z * dt * 2.2;
    h *= exp(-dt * 0.9); v *= exp(-dt * (0.25 + 2.5 * uQuiet));
    vec2 w = smoothstep(vec2(0.0), vec2(0.10), (over > 0.3 ? DOM * 0.5 : BOX) - abs(p)); if (v.x * p.x > 0.0) v.x *= w.x; if (v.y * p.y > 0.0) v.y *= w.y;
    oCol = vec4(clamp(v, -1.6, 1.6), clamp(h, -0.6, 0.8), 0.0); if (fresh) oCol = vec4(stir, 0.0, 0.0); return;
  }
  vec2 t = px.y < 720.0 ? px : px - vec2(0, 720), p = (t / vec2(1280, 720) - 0.5) * DOM;
  if (px.y < 720.0) {    // ---- paint: carried by the flow; the strongest colour in every place slowly wins, so borders stay clean
    vec4 c = paintSharp(p - flow(p).xy * dt), w; float s = clamp(c.w, 0.0, 1.0); c.xyz = max(c.xyz, 0.0); w = vec4(c.xyz, max(1.0 - c.x - c.y - c.z, 0.0));
    if (fresh) { vec2 q = p * 1.3 + 1.6 * vec2(fbm(p * 1.2 + 3.0), fbm(p * 1.2 + 9.0)); vec4 n = vec4(fbm(q), fbm(q + 21.0), fbm(q + 43.0), fbm(q + 77.0)); w = pow(n * vec4(1.0, 1.0, 1.0, 1.10), vec4(12.0)); s = fbm(p * 2.0 + 5.0); }
    w /= dot(w, vec4(1.0)) + 1e-6; w += 0.07 * w * (w - dot(w, w)); w = max(w, 0.0);
    float rough = 0.05 * (noise(p * 13.0 + ph) - 0.5);
    vec4 want = clamp((vec4(0.185, 0.185, 0.185, 0.445) - mem(10)) * 12.0 + 0.6, 0.0, 2.5);   // what is missing pours most: nearly half stays black, no colour ever takes over
    for (int i = 0; i < 8; i++) {   // slow taps that never stop pouring
      float f = float(i), a = ph * (0.09 + 0.017 * f) + f * 1.7; vec2 q = p - vec2(1.30 * sin(a * 1.3 + f), 0.66 * sin(a * 1.9 + 2.0 * f)); vec4 k = vec4(i % 4 == 0, i % 4 == 1, i % 4 == 2, i % 4 == 3);
      float g = smoothstep(0.11, 0.05, length(q) + rough) * dt * 5.0 * dot(k, want); w = mix(w, k, min(g, 1.0)); s = mix(s, fract(f * 0.37 + ph * 0.05), min(g, 1.0) * 0.6);
    }
    float kk = mod(uBeat * 2.0 + floor(uBeat / 4.0), 3.0), g = smoothstep(0.30, 0.45, punch(p, m2.xy, m3.w, 0.07) - 2.0 * rough) * step(0.01, m2.z) * dt * 22.0 * (0.3 + 0.7 * en); w = mix(w, vec4(kk < 0.5, kk > 0.5 && kk < 1.5, kk > 1.5, 0.0), min(g, 1.0));
    float rx = abs(p.x - ridgeX(p.y, ph)), band = noise(vec2(p.y * 3.2 + ph * 0.25, rx * 2.0 + ph * 0.5)) * 4.6 - 0.8, rl = smoothstep(0.42, 0.15, rx) * build * dt * 1.6;   // the standing wave of a build is all colour
    w = mix(w, vec4(band < 0.95, band >= 0.95 && band < 1.85, band >= 1.85, 0.0), min(rl, 1.0));
    if (uDropAge < 0.7) { vec2 cr = crown(p); float hue = fract(cr.y * 0.381966) * 3.0; w = mix(w, vec4(hue < 1.0, hue >= 1.0 && hue < 2.0, hue >= 2.0, 0.0), min(smoothstep(0.35, 0.8, cr.x) * surge * dt * 14.0, 1.0)); }
    s += (fbm(p * 2.2 + vec2(ph * 0.05, 3.0)) - s) * dt * 0.10;
    oCol = vec4(w.xyz / dot(w, vec4(1.0)), s); return;
  }
  // ---- relief: how far the paint stands out of the wall, and what shades it
  vec4 c = paint(p), f = flowSoft(p), av = vec4(0.0), av2 = vec4(0.0); float d = edge(p), sky = 0.0;
  float tw = 0.0;
  for (int i = 0; i < 8; i++) { float fi = float(i) + 0.5, a = fi * 2.39996 + tw; vec2 o = vec2(cos(a), sin(a)) * sqrt(fi / 8.0); av += paint(p + o * 0.045) / 8.0; av2 += paint(p + o * 0.13) / 8.0; }
  vec4 w = vec4(c.xyz, 1.0 - c.x - c.y - c.z), wa = vec4(av.xyz, 1.0 - av.x - av.y - av.z), wb = vec4(av2.xyz, 1.0 - av2.x - av2.y - av2.z);
  vec2 sg = vec2(paint(p + vec2(0.009, 0)).w - paint(p - vec2(0.009, 0)).w, paint(p + vec2(0, 0.009)).w - paint(p - vec2(0, 0.009)).w) / 0.018;
  float fold = sin(av.w * 24.0), body = 0.030 * fold + 0.045 * smoothstep(0.4, 1.0, dot(wa, wa)) + 0.09 * smoothstep(0.3, 0.9, dot(wb, wb)) - 0.05 * wb.w, streak = 0.0030 * sin(c.w * 70.0) * smoothstep(2.2, 0.8, length(sg)) * (1.0 - 0.7 * w.w);
  vec2 q = p + 0.12 * vec2(noise(p * 1.7 + ph * 0.10), noise(p * 1.7 + 9.0 - ph * 0.08));
  float amp = mix(0.045, 0.10, en) + 0.12 * m2.w * en, s1 = 0.5 + 0.5 * sin(dot(q, vec2(3.1, 1.5)) - m1.x * 1.3), s2 = 0.5 + 0.5 * sin(dot(q, vec2(-2.2, 3.9)) - m1.x * 1.05 + 1.0), s3 = 0.5 + 0.5 * sin(dot(q, vec2(5.3, -4.1)) - m1.x * 1.9);
  float swell = (1.0 - 0.6 * m1.w) * amp * (1.7 * s1 * s1 + 1.1 * s2 * s2 + 0.5 * s3 * s3 * s3 - 1.0);
  float h = -0.40 + body + streak + swell + 0.4 * tanh(2.6 * f.z), x = p.x - ridgeX(p.y, ph), rg = exp(-x * x / 0.055) + 0.35 * exp(-abs(x) * 3.0);
  h = mix(h, -0.66 + 0.6 * body + streak + 0.35 * (swell + f.z), build) + build * rg * (1.05 + 0.10 * sin(5.0 * p.y + 2.0 * ph) + 0.5 * f.z);
  float lx = dot(p, vec2(0.75, 0.66)) - 0.25 * sin(ph * 0.4); h += m1.w * (1.0 - build) * 0.72 * exp(-lx * lx / 0.060);
  float n = noise(p * 2.4 + 5.0 + ph * 0.3) + 0.5 * noise(p * 5.0 - ph * 0.3); vec2 wq = p * 3.1 + 1.3 * vec2(av.w, wb.x - wb.z) * 1.6 + f.xy * 0.7 + vec2(0.0, ph * 0.07); float n1 = 2.0 * noise(wq) - 1.0, r1 = 1.0 - n1 * n1, n2 = 2.0 * noise(wq.yx * 1.9 + 1.6 * r1) - 1.0, r2 = 1.0 - n2 * n2, crest = r1 * r1 + 0.32 * r2 * r2 - 0.75;   // folds in the thick of the paint
  h += crest * (0.085 + 0.05 * en) * (1.0 - 0.5 * wb.w) * (1.0 - 0.6 * uQuiet) + surge * (0.55 * crown(p).x + 0.22 * crest);
  float kd = length(p - m2.xy), kt = uKickAge, rr = kd - 0.12 - 1.35 * kt; vec4 m13 = mem(13);   // every kick: a fold from inside, then a ring that runs out from it
  float kh = (1.0 - 0.8 * build) * (0.35 + 0.65 * en) * uDrums * (0.74 * max(punch(p, m2.xy, m3.w, kt), punch(p, m13.xy, m13.z, m13.w + kt)) + (0.24 * exp(-rr * rr / 0.007) - 0.13 * exp(-(rr + 0.15) * (rr + 0.15) / 0.010)) * exp(-kt * 2.6) * smoothstep(0.0, 0.08, kt)); h += kh;
  h += 0.6 * surge * (0.20 + 0.55 * exp(-dot(p, p) / 0.8)) * (0.40 + 0.75 * n + 0.75 * wb.x + 0.10 * wb.y + 0.45 * wb.z - 0.25 * wb.w + 0.28 * fold);
  float drip = pow(noise(vec2(p.x * 9.0, 3.0 + floor(uBeat / 64.0))), 3.0) * smoothstep(0.0, -0.75, p.y) * (0.10 + 0.05 * min(uDropAge, 9.0));
  float reach = over * (0.10 + 0.22 * n + drip) - max(d, 0.0) - 0.03 * (1.0 - over), lip = reach > 0.0 ? 0.15 * sqrt(sat(reach / 0.11)) * (0.8 + 0.4 * n) + sat(reach / 0.11) * (streak + 0.9 * body + 0.10 * max(crest + 0.5, -0.3) + 0.5 * kh) : 0.0;   // the paint that ran over has the same folds
  if (d > 0.0) h = max(reach > 0.0 ? mix(max(h, lip), lip, smoothstep(0.0, 0.16, d)) * sqrt(sat(reach / 0.11)) : 0.0, d < 0.04 ? 0.045 : 0.0); else h = mix(h, max(h, mix(h, lip, smoothstep(-0.30, 0.0, d))), sat(over * 1.5));
  vec4 old = relief(p); bool odd = mem(3).y > 0.5; vec3 Ld = odd ? vec3(-0.86, 0.50, 0.62) : vec3(0.93, 0.36, 0.55); float sh = 1.0, j = hash(px + 61.0 * uSeed);
  for (int i = 0; i < 12; i++) { float a = (float(i) + j) / 12.0; a = 0.012 + 0.95 * a * a; sh = min(sh, 1.0 - (relief(p + Ld.xy * a).x - h - Ld.z * a) / (0.11 * a + 0.006)); }   // each lamp every second frame
  for (int i = 0; i < 7; i++) { float a = (float(i) + j) * 0.8976, r = i % 2 == 0 ? 0.05 : 0.14; sky += clamp((relief(p + vec2(cos(a), sin(a)) * r).x - h) / r, 0.0, 1.6) / 7.0; }
  oCol = vec4(fresh || abs(d) < 0.006 && over < 0.5 ? h : mix(old.x, h, 0.36), mix(old.yzw, vec3(odd ? sat(sh) : old.y, odd ? old.z : sat(sh), exp(-1.6 * sky)), fresh ? 1.0 : 0.45));
}
