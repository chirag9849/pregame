// Long memory of the ground, one texel each: 0 = last beat clock, extra ring speed, extra spin, blur into discs; 1 = rings that are lit, skirt opening, drop strength, build pull; 2..10 = turning angle of each ring. The spare numbers of 2..5: 2 = the wave of the last kick (age, way it runs: 0 out 1 in, +2 along the arms, light), 3 = the clash of the last snare (age, ring, light), 4 = beats since the drop, -, drums; 5 = lamps of the drop with a slow fall, so its strobe moves things and does not blink the wall
// 11 = formations, each 0..1: flower, spiral arms, opening and closing, partners; 12 = clothes (changed under a cut), twirl after a drop, petals, turning of the flower; 13 = the kick before the last one; 14 = the flames (rare, or slow songs), beat of the last change of clothes
in vec2 vUv; out vec4 oCol;
float go(float b) { float n = mod(floor(b), 8.0), f = fract(b), w = n < 3.0 ? 1.0 : n < 4.0 ? 0.25 : n < 5.0 ? 0.5 : 0.7, t = sat(f / 0.62); return w * 6.0 * t * (1.0 - t) / 0.62; }   // metres a beat: a step, then the weight settles
float home(float x, float v, float back) { float n = x + max(v, x > 0.0 ? back : 0.0); return n >= 6.2831853 ? (v > 0.0 ? n - 6.2831853 : 0.0) : n; }   // a turn that has begun is finished, then everybody faces the right way again
float ramp(float x, float to, float s) { return x + clamp(to - x, -s, s); }
void main() {
  int i = int(gl_FragCoord.x); vec4 o = texelFetch(uSim, ivec2(i, 0), 0), a = texelFetch(uSim, ivec2(0, 0), 0), b = texelFetch(uSim, ivec2(1, 0), 0);
  float db = uBeatPhase - a.x; if (db < 0.0 || db > 0.5) db = 0.0;
  vec4 kk = texelFetch(uSim, ivec2(2, 0), 0), pt = texelFetch(uSim, ivec2(4, 0), 0), fo = texelFetch(uSim, ivec2(11, 0), 0); float beat = 60.0 / (uBpm < 1.0 ? 120.0 : uBpm);
  float fresh = step(uDropAge, 0.12), party = (1.0 - uQuiet) * mix(1.0, 0.45, uSlow); bool tick = uBeatAge <= uDt * 0.5 && kk.y > 0.12 * beat, kick = tick || uKickAge <= uDt * 1.5 && kk.y > 0.42 * beat; float ka = tick ? uBeatAge : uKickAge;   // the beat clock counts too: a build or the bar after a drop has beats with no drum hit of their own
  float want = smoothstep(0.12, 0.85, uBuild), sp = fresh > 0.5 ? 0.0 : mix(a.y, 15.0 * want * want, 1.0 - exp(-uDt * (want > 0.0 ? 5.0 : 2.0)));
  if (i == 0) o = vec4(uBeatPhase, sp, fresh > 0.5 ? 0.0 : home(a.z, sp > 0.3 ? uDt * sp * 1.1 : 0.0, uDt * 3.0), fresh > 0.5 ? 0.0 : mix(a.w, smoothstep(0.30, 0.80, uBuild), 1.0 - exp(-uDt * 6.0)));
  else if (i == 1) {
    float big = (1.0 - smoothstep(32.0, 38.0, pt.y)) * mix(1.0 - smoothstep(9.0, 16.0, uDropAge), 1.0, pt.w) * step(uDropAge, 60.0) * (1.0 - uQuiet), L = mix(2.4 + 3.2 * uEnergy * uDrums, 3.0, uSlow) + 2.0 * uHold + 0.8 * uNight; L = mix(L, 9.6, max(big, 0.0)); L = mix(L, 3.4, smoothstep(0.5, 1.0, uBuild) * (1.0 - big)); L = mix(L, 3.4, uQuiet);
    o = vec4(mix(o.x, L, 1.0 - exp(-uDt * (uDropAge < 1.0 ? 11.0 : 1.2))), mix(o.y, uHold, 1.0 - exp(-uDt * 2.0)), mix(o.z, big, 1.0 - exp(-uDt * (uDropAge < 1.0 ? 30.0 : 2.0))), mix(o.w, uBuild, 1.0 - exp(-uDt * 5.0)));
  } else if (i < 11) { float k = float(i - 2), R = 5.2 + 2.85 * k, dir = mod(k, 2.0) < 0.5 ? 1.0 : -1.0; o.x = mod(o.x + dir * (go(uBeatPhase) * db * 0.85 * party + sp * (0.75 + 0.5 * hash(k + 3.0)) * uDt) / R, 6.2831853);
    if (i == 2) { if (kick) { o.y = ka; o.z = 1.0 - mod(o.z, 2.0) + (fo.y > 0.5 ? 2.0 : 0.0); o.w = 0.0; } else o.y = min(o.y + uDt, 99.0); if (fresh > 0.5) { o.y = uDropAge; o.z = 0.0; } if (o.y < 0.1) o.w = max(o.w, min(uFlash, 1.0)); }
    if (i == 3) { if (uSnareAge <= uDt * 1.5 && o.y > 0.55 * beat) { o.y = uSnareAge; float n = floor(clamp(b.x, 3.0, 6.0)); o.z = 1.0 + mod(max(o.z, 1.0) + floor(hash(uBeat + 5.0) * (n - 2.0)), n - 1.0); if (uView > 1.5 && o.z > 2.5) o.z = 1.0; if (uView > 2.5) o.z = 2.0; o.w = 0.0; } else o.y = min(o.y + uDt, 99.0); if (o.y < 0.1) o.w = max(o.w, min(uFlash, 1.0)); }
    if (i == 4) { o.y = fresh > 0.5 ? 0.0 : min(o.y + (uBpm < 1.0 ? uDt * 2.0 : db), 999.0); if (uDropAge > 60.0) o.y = 999.0; o.w = mix(o.w, uDrums, 1.0 - exp(-uDt * 1.5)); }
    if (i == 5) { float fall = exp(-uDt * 1.1); o.y = max(uStage, o.y * fall); o.z = max(uTop, o.z * fall); o.w = max(max(uLeft, uRight), o.w * fall); }
  } else {
    float slot = floor(uBeat / 32.0), form = mod(slot * 2.0 + floor(slot / 5.0), 5.0); if (b.z > 0.5) form = 1.0; if (uBuild > 0.5) form = 0.0; if (uSlow > 0.5 && form > 3.5) form = 1.0;   // eight bars each: rings, flower, arms, opening, partners; the drop is always the flower
    vec4 mi = texelFetch(uSim, ivec2(12, 0), 0);
    if (i == 11) { float s = uDt * (b.z > 0.5 ? 0.9 : 0.4); o = vec4(ramp(o.x, form == 1.0 ? 1.0 : 0.0, s), ramp(o.y, form == 2.0 ? 1.0 : 0.0, s), ramp(o.z, form == 3.0 ? 1.0 : 0.0, s), ramp(o.w, form == 4.0 ? 1.0 : 0.0, s)); }
    if (i == 12) { vec4 e = texelFetch(uSim, ivec2(14, 0), 0); if (uViewAge < 0.05 && abs(uBeat - e.y) > 40.0) o.x = mod(o.x + 1.0 + floor(hash(uBeat) * 3.0), 5.0); o.y = fresh > 0.5 ? 0.0 : home(o.y, b.z > 0.3 ? db * 1.5708 : 0.0, uDt * 3.0); if (fo.x <= 0.0 || fresh > 0.5) o.z = b.z > 0.5 || fresh > 0.5 ? 6.0 : 5.0 + 3.0 * mod(slot, 2.0); o.w = mod(o.w + db * 0.035 * (mod(slot, 2.0) < 0.5 ? 1.0 : -1.0), 6.2831853); }
    if (i == 13 && kick) o = vec4(0.0, ka + kk.y, kk.z, kk.w); else if (i == 13) o.y = min(o.y + uDt, 99.0);
    if (i == 14) { o.x = ramp(o.x, mod(slot, 9.0) == 6.0 && mod(uBeat, 32.0) < 24.0 && uBuild < 0.4 && uQuiet < 0.5 ? 1.0 : 0.0, uDt * 0.6); if (uViewAge < 0.05 && abs(uBeat - o.y) > 40.0) o.y = uBeat; }
  }
  oCol = o;
}
