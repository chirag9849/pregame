
// One row of numbers that the other files read, so the camera, the colours and the waves exist once.
// 0 travel, colour front 0..1, colour number, last kick age | 1 camera, focal | 2 forward, focus m | 3 right | 4 up | 5 heart of the waves, one-lantern 0..1
// 6 colour A | 7 colour B | 8 energy, held, clock, the flash with a soft tail | 9..13 shells: radius, strength, 0, 0
// 14 seconds since the last flash let through, still riding on it, the spiral after the drop 0..1, its angle
in vec2 vUv; out vec4 oCol;
vec4 S(int i) { return texelFetch(uSim, ivec2(i, 0), 0); }
vec3 pal(float n) {
  int k = int(mod(n, 6.0));
  return k == 0 ? vec3(1.0, 0.33, 0.045) : k == 1 ? vec3(1.0, 0.07, 0.17) : k == 2 ? vec3(1.0, 0.40, 0.07) : k == 3 ? vec3(0.02, 0.55, 0.50) : k == 4 ? vec3(1.0, 0.27, 0.05) : vec3(0.42, 0.10, 1.0);
}
void main() {
  int i = int(gl_FragCoord.x); vec4 a = S(0), m = S(8); float dt = min(uDt, 0.05), t = uTime, v = uViewSeed;
  float party = (1.0 - uSlow) * (1.0 - uQuiet);
  // camera
  float z0 = v * 7.0; vec3 c, f, o; float fl = 1.0, focus = 9.0, roll = 0.0;
  if (uView < 0.5) { float push = 5.0 * (1.0 - exp(-uViewAge / 30.0)); c = vec3(0.5 * sin(t * 0.07), 1.55, z0 + push); f = vec3(0.03 * sin(t * 0.05), 0.20, 1.0); fl = 0.92; focus = 11.0; o = vec3(0.0, 5.2, z0 + 19.0); }
  else if (uView < 1.5) { float h = v * 2.4 + 0.10 * sin(t * 0.06); f = vec3(sin(h), 0.05 + 0.10 * sin(t * 0.09), cos(h)); c = vec3(sin(v * 2.4), 0.0, cos(v * 2.4)) * a.x + vec3(v, 5.6 + 0.8 * sin(t * 0.11), v * 3.0); fl = 1.05; focus = 7.5; o = c + normalize(f) * 11.0; roll = 0.05 * sin(t * 0.08); }
  else if (uView < 2.5) { c = vec3(v * 3.0 + 0.4 * sin(t * 0.1), 0.5, z0 + 0.4 * cos(t * 0.1)); f = vec3(0.10 * sin(t * 0.07), 1.0, 0.12 * cos(t * 0.06)); fl = 0.72; focus = 10.0; o = c + vec3(0.0, 9.5, 0.0); roll = t * 0.035 + v; }
  else { float h = v * 1.7 + 0.12 * sin(t * 0.05); f = vec3(sin(h), -0.42, cos(h)); c = vec3(sin(v * 1.7), 0.0, cos(v * 1.7)) * a.x * 1.3 + vec3(v * 2.0, 14.5 + 0.7 * sin(t * 0.13), v); fl = 1.05; focus = 17.0; o = c + normalize(f) * 21.0; o.y = 7.0; }
  f = normalize(f); vec3 r = normalize(cross(abs(f.y) > 0.9 ? vec3(0.0, 0.0, -1.0) : vec3(0.0, 1.0, 0.0), f)), u = cross(f, r); vec3 r2 = cos(roll) * r + sin(roll) * u; u = cross(f, r2); r = r2;
  // the colour front: walks slowly on its own, a held note pushes it
  float fr = a.y + dt * (0.012 + 0.016 * m.x * party + 0.085 * m.y), n = a.z; if (fr >= 1.0) { fr = 0.0; n += 1.0; }
  bool kick = uKickAge < a.w - 0.02;
  // the flight keeps time: one gate (12.5 m) every two bars, every bar in a build and a drop, every four in a slow song, always reached on the bar line
  float bpm = uBpm > 30.0 ? uBpm : 110.0, go = dt * (0.35 + 1.1 * m.x * party + 2.2 * uBuild + 2.0 * uDrop), tr = a.x + go;
  if (uView > 0.5 && uView < 1.5) { float M = uSlow > 0.5 ? 16.0 : uBuild > 0.3 || uDropAge < 12.0 ? 4.0 : 8.0, P = fract((uBeat + uPhase) / M), er = P - fract(a.x / 12.5), pr = 12.5 * bpm / 60.0 / M; er -= floor(er + 0.5);
    tr = uViewAge < 0.06 ? (floor(a.x / 12.5) + P) * 12.5 : a.x + dt * clamp(pr + er * 20.0, 0.2 * pr, 2.5 * pr); }
  // whole-wall light: at most one flash in three quarters of a beat, never more than 2.8 a second, whatever the strobe does
  vec4 w = S(14); bool ready = w.x > max(0.36, 45.0 / bpm) && uFlash > max(0.12, m.w + 0.08), open = ready || w.x < 0.06; float ride = open ? 1.0 : w.y * step(0.12, uFlash), fade = m.w * exp(-dt * 5.0), fl2 = open ? max(uFlash, fade) : max(fade, ride * min(uFlash, m.w));
  float bt = uDropAge * bpm / 60.0;
  if (i == 0) oCol = vec4(mod(tr, 4000.0), fr, n, uKickAge);
  else if (i == 14) oCol = vec4(ready ? 0.0 : min(w.x + dt, 9.0), ride, smoothstep(3.0, 7.0, bt) * (1.0 - smoothstep(35.0, 39.0, bt)) * party * (1.0 - uBuild), (floor(uBeatPhase) + smoothstep(0.0, 0.6, fract(uBeatPhase))) * PI / 6.0);
  else if (i == 1) oCol = vec4(c, fl); else if (i == 2) oCol = vec4(f, focus); else if (i == 3) oCol = vec4(r, 0.0); else if (i == 4) oCol = vec4(u, 0.0);
  else if (i == 5) oCol = vec4(o, smoothstep(0.72, 0.96, uBuild));
  else if (i == 6) oCol = vec4(pal(n), 1.0); else if (i == 7) oCol = vec4(pal(n + 1.0), 1.0);
  else if (i == 8) oCol = vec4(mix(m.x, uEnergy, 1.0 - exp(-dt * 0.9)), mix(m.y, uHold, 1.0 - exp(-dt * (uHold > m.y ? 2.5 : 0.8))), mod(m.z + dt * (0.10 + 0.25 * m.x * party + 0.5 * uBuild), 4096.0), fl2);
  else { // shells: a new kick moves every shell one place on
    vec4 s = i == 9 ? (kick ? vec4(0.0, 0.55 + 0.45 * uKick, 0.0, 0.0) : S(9)) : (kick ? S(i - 1) : S(i));
    s.x += dt * mix(23.0, 5.0, uSlow); s.y *= exp(-dt * mix(2.6, 0.5, uSlow)); oCol = s;
  }
}
