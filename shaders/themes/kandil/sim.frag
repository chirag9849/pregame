// Thinks once a frame: camera, curtain, how high the lanterns have climbed, and how bright each of the eight groups of lanterns is. One row of texels:
// 0 camera place, tan(half lens) | 1 looks towards, focus distance | 2 right, lens opening | 3 up, distance of the curtain | 4 curtain at the top: open, speed; at the bottom: open, speed
// 5 lift in metres, petal clock, sway clock, turn clock | 6 big lantern: place, size | 7 mean light, drop glow, number of petals, star patterns on the walls | 8..14 the seven parts of the courtyard | 16 slow surface light, its age, white, snare sparkle | 17 where the last kick lit, how strongly | 18 seconds since, part, count | 19 big star | 20 beats since the drop, -, middle of the view, snare count
in vec2 vUv; out vec4 oCol;
vec4 S(int i) { return texelFetch(uSim, ivec2(i, 0), 0); }
void main() {
  int c = int(gl_FragCoord.x); bool fresh = S(0).w == 0.0; float dt = min(uDt, 0.05), age = uViewAge, sd = hash(uViewSeed * 1.37), sd2 = hash(uViewSeed * 2.71 + 4.0), side = sd > 0.5 ? 1.0 : -1.0;
  float party = uDrums * (1.0 - uSlow), dropFresh = step(uDropAge, 0.12);
  // --- the beat: every kick wakes another part of the courtyard. 0 left near, 1 left far, 2 right near, 3 right far, 4 the far end, 5 above, 6 low in the middle ---
  vec4 e8 = fresh ? vec4(9, 4, 0, 9) : S(18); float lamp = max(uFlash, 0.8 * max(max(uStage, uTop), max(uBack, max(uLeft, uRight)))); bool ev = e8.x > 0.27 && (uKickAge < e8.w - 0.001 || uFlash > S(16).x + 0.4), sn = uSnareAge < S(19).w - 0.001;
  float num = mod(e8.z + (ev ? 1.0 : 0.0), 4096.0), ea = ev ? 0.0 : min(e8.x + dt, 99.0); int ord[8] = int[8](0, 4, 2, 5, 1, 6, 3, 4), grp = ord[int(num) % 8]; if (hash(floor(num / 8.0) + 5.0) > 0.5 && grp < 4) grp ^= 1; if (uView > 1.5 && uView < 2.5 && grp == 6) grp = 4;
  float anchor = uView < 0.5 ? 0.0 : uView < 1.5 ? 4.5 + 3.0 * sd : uView < 2.5 ? 3.0 + 4.0 * sd2 : 5.0 + 5.0 * sd2;
  // --- camera ---
  vec3 P, T; float lens, focus, open, cur; int v = int(uView + 0.5); vec4 hero = vec4(0.0);
  float slowMove = age / (1.0 + age * 0.012);
  if (v == 0) { P = vec3(0.25 * sin(uTime * 0.05), 1.95, 0.022 * slowMove); T = P + vec3(0.02 * sin(uTime * 0.037), 0.045, 1.0); lens = 0.42; focus = 8.0; open = 34.0; cur = 2.7; }
  else if (v == 1) { P = vec3(side * (0.6 + 1.6 * sd2) + 0.5 * sin(age * 0.09), 3.2 + 0.5 * sd2 + 0.2 * sin(age * 0.13), 0.5 + 3.0 * sd + 6.5 * (1.0 - exp(-age * 0.05))); T = P + vec3(-side * (0.24 - 0.10 * sin(age * 0.07)), -0.03 + 0.03 * sin(age * 0.1), 1.0); lens = 0.45; focus = 5.2; open = 70.0; cur = 2.2; }
  else if (v == 2) { P = vec3(side * 0.8, 1.2, 3.0 + 4.0 * sd2 + 0.10 * slowMove); T = P + vec3(-side * 0.10 + 0.05 * sin(age * 0.06), 0.80, 1.0); lens = 0.56; focus = 7.0; open = 44.0; cur = 2.4; }
  else { P = vec3(side * 0.5, 4.3, 5.0 + 5.0 * sd2); float o = side * (0.22 + 0.10 * sin(age * 0.08)); hero = vec4(P + vec3(sin(o) * 1.5 + side * 0.26, 0.03, 1.5 * cos(o)), 0.44); T = P + vec3(sin(o) * 1.5, 0.0, 1.5 * cos(o)); lens = 0.40; focus = 1.35; open = 30.0; cur = 2.8; }
  vec4 k = S(4); float shut = clamp(1.0 - k.x, 0.0, 1.0);
  if (v != 3) focus = mix(focus, cur, smoothstep(0.35, 0.95, shut));                                       // the lens finds the flowers when they close
  vec3 F = normalize(T - P), R = normalize(cross(vec3(0, 1, 0), F)), U = cross(F, R); vec3 o = vec3(0.0);
  if (c == 0) oCol = vec4(P, lens);
  else if (c == 1) { float f = S(1).w; f = fresh || age < 0.1 ? focus : mix(f, focus, 1.0 - exp(-dt * 7.0)); oCol = vec4(F, f); }
  else if (c == 2) oCol = vec4(R, open);
  else if (c == 3) oCol = vec4(U, cur);
  else if (c == 4) {                                                                                       // the curtain: a spring for its top, a lazier one for its hem
    float want = 1.0 - smoothstep(0.35, 0.85, uBuild) + 0.15 * uDrop + 0.02 * uKick; float w = uDropAge < 3.0 ? 9.0 : 4.0;
    if (fresh) k = vec4(1, 0, 1, 0);
    k.y += dt * (w * w * (want - k.x) - 1.5 * w * k.y); k.x += dt * k.y; w *= 0.62; k.w += dt * (w * w * (want - k.z) - 1.1 * w * k.w); k.z += dt * k.w; oCol = k; }
  else if (c == 5) { vec4 s = S(5); if (fresh) s = vec4(0.0);
    float up = uBuild > 0.02 ? 1.0 : 0.0; if (dropFresh > 0.5) s.x = 0.0; else if (up > 0.5) s.x += dt * (0.25 + 9.0 * uBuild * uBuild); else s.x *= exp(-dt * 0.9);
    s.y += dt * (1.0 + 0.5 * uEnergy * party - 0.8 * uBuild); s.z += dt * (0.5 + 0.7 * party * uEnergy) ; s.w += dt * (0.22 + 0.25 * party + 2.2 * uBuild * uBuild + 0.9 * uDrop); oCol = s; }
  else if (c == 6) oCol = hero;
  else if (c == 7) { float m = 0.0; for (int i = 8; i < 15; i++) m += S(i).x / 7.0; vec4 s = S(7); if (fresh) s = vec4(0.0);
    float pet = mix(0.16, 0.34, party) * (1.0 - 0.6 * uQuiet) + 0.15 * uBuild + 0.4 * uDrop; oCol = vec4(m, max(uDrop, s.y * exp(-dt * 0.5)), mix(s.z, pet, 1.0 - exp(-dt * 2.0)), mix(s.w, uDrop * (1.0 - uSlow), 1.0 - exp(-dt * 6.0))); }
  else if (c < 16) {                                                                                       // one part of the courtyard: light, its slow part, seconds since its last push, how hard
    int g = c - 8; vec4 s = fresh ? vec4(0, 0, 9, 0) : S(c); float fg = float(g); bool act = g == grp;
    float breath = pow(0.5 + 0.5 * sin(uBeatPhase * PI / 8.0 + fg * 2.4), 3.0) * (g % 3 == 0 ? 1.0 : 0.25) * (1.0 - 0.7 * uQuiet);
    float rest = mix(0.42 * breath, 0.015 + 0.04 * breath, party) + (S(20).x > 3.0 && S(20).x < 36.0 ? 0.16 * party : 0.0) + uDrop * (0.16 + 0.95 * exp(-0.6 * uDropAge)) + 0.6 * uHold * (g % 2 == 0 ? 1.0 : 0.35) * (0.4 + 0.6 * uGentle);
    s.y = mix(s.y, rest, 1.0 - exp(-dt * 3.0)); float hit = act && ea < 0.17 ? lamp * mix(0.7, 2.6, party) : 0.0; s.x = max(hit + s.y, mix(s.y, s.x, exp(-dt * mix(1.2, 4.2, party))));
    s.z = act && ev ? 0.0 : s.z + dt; if (act && ev) s.w = max(lamp, 0.4) * (g % 2 == 0 ? 1.0 : -1.0); oCol = s; }
  else if (c == 16) {                                                                                      // light for whole surfaces: rises at most every 0.36 s, so walls never flash more than 3 times a second; white the same; sparkle of the snare
    vec4 s = fresh ? vec4(0, 9, 0, 0) : S(16); s.y += dt; s.x *= exp(-dt * 3.0); s.z *= exp(-dt * 7.0); if (max(lamp, uWhite) > s.x + 0.2 && s.y > 0.36) s.y = 0.0; if (s.y < 0.07) { s.x = max(s.x, lamp); s.z = max(s.z, uWhite); }
    s.w = sn ? party * sat(0.5 + uFlash + uTop + uStreak) : s.w * exp(-dt * 7.0); oCol = s; }
  else if (c == 17) { vec4 s = S(17); if (ev) { float a = grp == 0 || grp == 1 ? -6.0 : grp == 2 || grp == 3 ? 6.0 : 0.0, z = grp == 4 ? 15.0 : grp == 1 || grp == 3 ? 13.0 : 4.0; s = vec4(a, grp == 5 ? 9.0 : 7.0, min(anchor + z, 21.0), 0.0); } if (ea < 0.17) s.w = max(s.w, lamp * party); oCol = s; }
  else if (c == 18) oCol = vec4(ea, float(grp), num, uKickAge);
  else if (c == 19) {                                                                                      // the big star: turns one step on every kick, and breathes
    vec4 s = fresh ? vec4(0) : S(19); if (ev) { s.y += 1.0; } s.x += (s.y - s.x) * (1.0 - exp(-dt * mix(1.5, 11.0, party))); s.z = max(ea < 0.17 ? lamp : 0.0, s.z * exp(-dt * mix(1.5, 4.0, party))); s.w = uSnareAge; oCol = s; }
  else if (c == 20) { vec4 s = fresh ? vec4(99, 0, 0, 0) : S(20); s.x = dropFresh > 0.5 ? 0.0 : min(s.x + dt * (uBpm > 40.0 ? uBpm : 120.0) / 60.0, 99.0); s.z = anchor; if (sn) s.w = mod(s.w + 1.0, 512.0); oCol = s; }
  else oCol = vec4(0.0);
}
