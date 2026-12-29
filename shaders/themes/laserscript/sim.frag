// The memory of the writer. Row 1: 64 signs, a ring: age in seconds, seed, number (0 = empty), seconds the beam took. Row 0: the state below.
// 0: last beat, signs written, last sixteenth, beats    1: colour, colour before, age of the colour, last drop age    2: space on, beats of space left, calm, silence
// 3: smooth sign count, travel, spin, curve clock       4: last wiped sign, wipe age, drops, held note               5: smooth row, build, age of space, kick push    6: smooth column, kicks, answers, kick clock before
// 7: age of the answer, travel to reach, age of the kick, spin to reach     8: snare clock before
in vec2 vUv; out vec4 oCol;
vec4 S(int i) { return texelFetch(uSim, ivec2(i, 0), 0); }
float ease(float v, float to, float up, float down) { return v + (to - v) * (1.0 - exp(-uDt / (to > v ? up : down))); }
void main() {
  ivec2 q = ivec2(gl_FragCoord.xy); vec4 s0 = S(0), s1 = S(1), s2 = S(2), s3 = S(3), s4 = S(4), s5 = S(5), s6 = S(6), s7 = S(7);
  bool tick = uBeat != s0.x, drop = uDropAge < s1.w - 0.05 && uDropAge < 0.5 && s0.w > 0.0; float cell = floor(uPhase * 4.0);
  float on = max(uDrums, step(0.08, uBuild)); bool fast = cell != s0.z && !tick && on > 0.5 && s2.x < 0.5 && (uBuild > 0.72 || uBuild > 0.25 && cell == 2.0);
  bool write = (tick && (uSlow < 0.5 || mod(uBeat, 2.0) < 0.5)) || fast; float n = s0.y + (write ? 1.0 : 0.0), beats = s0.w + (tick || s0.w == 0.0 ? 1.0 : 0.0);
  bool phrase = tick && mod(beats, 64.0) == 0.0 && s2.x < 0.5 && uBuild < 0.1;
  float left = drop ? 40.0 : max(0.0, s2.y - (tick ? 1.0 : 0.0)); if (uBuild > 0.15 && s5.z > 3.0 && !drop || uQuiet > 0.5 || uDrums < 0.5 && s5.z > 5.0 && !drop) left = 0.0;
  // The kick that moves things: never more than 3 a second. The snare answers it; while no snare is heard, every second kick does.
  float party = (1.0 - uSlow) * (1.0 - 0.75 * uGentle) * (1.0 - uQuiet);
  bool kick = s7.z > 0.33 && (uKickAge < s6.w - 0.001 || tick && uDrums > 0.5 && s7.z > 0.8), answer = s7.x > 0.33 && (uSnareAge < S(8).x - 0.001 || kick && uSnareAge > 3.0 && mod(s6.y, 2.0) > 0.5);
  float go = s7.y + uDt * (0.25 + 0.45 * uEnergy + 5.0 * exp(-2.0 * uDropAge)) + (kick ? 0.52 * party : 0.0), turn = s7.w + uDt * (0.07 + 0.08 * uEnergy + 2.0 * exp(-2.5 * uDropAge)) + (kick ? 0.36 * party : 0.0);
  bool over = s2.y > 0.0 && left <= 0.0;
  if (q.y == 0) {
    if (q.x == 0) oCol = vec4(uBeat, n, cell, beats);
    else if (q.x == 1) oCol = drop || phrase || over ? vec4(mod(s1.x + (uSub + uBass > uMid + uHigh ? 1.0 : 2.0), 6.0), s1.x, 0.0, uDropAge) : vec4(s1.xy, s1.z + uDt, uDropAge);
    else if (q.x == 2) oCol = vec4(left > 0.0 ? 1.0 : ease(s2.x, 0.0, 0.1, 0.5), left, ease(s2.z, 1.0 - on, 1.6, 0.35), ease(s2.w, uQuiet, 1.5, 0.8));
    else if (q.x == 3) oCol = vec4(ease(s3.x, n, 0.07, 0.07), ease(s3.y, go, 0.03, 0.03), ease(s3.z, turn, 0.03, 0.03), s3.w + uDt * (0.10 + 0.12 * uMid + 0.10 * uHold));
    else if (q.x == 4) oCol = phrase || over ? vec4(n - (phrase ? 1.0 : 0.0), 0.0, s4.z, s4.w) : vec4(s4.x, s4.y + uDt, s4.z + (drop ? 1.0 : 0.0), ease(s4.w, uHold, 0.4, 1.0));
    else if (q.x == 5) oCol = vec4(ease(s5.x, floor(max(n - 1.0, 0.0) / 8.0), 0.22, 0.22), ease(s5.y, uBuild, 0.3, 0.15), drop ? 0.0 : s5.z + uDt, ease(s5.w, uKick, 0.02, 0.14));
    else if (q.x == 6) oCol = vec4(ease(S(6).x, mod(max(n - 1.0, 0.0), 8.0), 0.45, 0.45), s6.y + (kick ? 1.0 : 0.0), s6.z + (answer ? 1.0 : 0.0), uKickAge);
    else if (q.x == 7) oCol = vec4(answer ? 0.0 : s7.x + uDt, go, kick ? 0.0 : s7.z + uDt, turn);
    else if (q.x == 8) oCol = vec4(uSnareAge, 0.0, 0.0, 0.0);
    else oCol = vec4(0.0);
  } else {
    vec4 g = texelFetch(uSim, q, 0); g.x += uDt;
    if (write && int(mod(n - 1.0, 64.0)) == q.x) g = vec4(0.0, hash(n * 0.731 + floor(uTime) * 0.017 + 3.0), n, uSlow > 0.5 ? 1.6 : fast ? 0.13 : uDrums > 0.5 && uGentle < 0.6 ? 0.02 : 0.34);
    oCol = g;
  }
}
