// Memory of the look, 7 pixels. Everything that must glide, count or stay is kept here.
// 0: steps counted (one on every kick), the same but gliding (moves, then locks), last uBeat, how far the drop has opened
// 1: slow turning, slow time (both stand still in silence), how far everything is lit, number of drops
// 2: held note, build, light of the beat, lid (1 = no drums: the line lies down)
// 3: last uDropAge, slow time of the lid, the step the other side comes from
// 4: the step the other side goes to (taken over from the kick side on a snare), how far it is on the way (0 to 1), punch of the kick, punch of the snare
// 5: colour (1 from the drop until 8 bars later), which pair of colours, last uKickAge, last uSnareAge
// 6: ghost of the kick side, ghost of the other side, seconds since the last step, how bright the music sounds
in vec2 vUv; out vec4 oCol;
vec4 S(int i) { return texelFetch(uSim, ivec2(i, 0), 0); }
float to(float a, float b, float up, float down) { return mix(b, a, exp(-uDt * (b > a ? up : down))); }
void main() {
  int i = int(gl_FragCoord.x); vec4 a = S(0), b = S(1), c = S(2), d = S(3), e = S(4), k = S(5), g = S(6);
  float go = 1.0 - uQuiet, live = uDropAge < 34.0 && uDrums > 0.5 && uQuiet < 0.5 ? 1.0 : 0.0; bool dance = uDrums * go > 0.5;
  // a kick moves the picture, never twice within 0.24 s; when no kick can be heard the beat does it
  bool step = dance && g.z > 0.24 && (uKickAge < k.z - 0.001 || uKickAge > 1.3 && uBeat != a.z), quietSnare = uSnareAge > 2.2;
  bool answer = dance && e.w < 0.35 && (quietSnare ? step && mod(a.x, 2.0) > 0.5 : uSnareAge < k.w - 0.001), dropped = uDropAge < d.x - 0.05 && uDropAge < 0.5;
  float glide = mix(13.0, 1.8, max(uSlow, 0.6 * uGentle));
  if (i == 0) {
    if (step) a.x = floor(a.x) + 1.0; else if (!dance) a.x += uDt * 0.22 * go;
    a.y = to(a.y, a.x, glide, glide); a.z = uBeat; a.w = to(a.w, live, mix(7.0, 1.2, uGentle), 0.9); oCol = a;
  } else if (i == 1) {
    float v = mix(0.05, 0.13, uEnergy) + 0.10 * uBuild + 0.20 * a.w;
    b.x += uDt * v * go; b.y += uDt * go * mix(1.0, 0.6, uSlow); b.z = to(b.z, mix(1.0, 0.08, uQuiet), 0.9, 0.8); if (dropped) b.w += 1.0; oCol = b;
  } else if (i == 2) {
    float l = max(max(uStage, uFlash), 0.7 * max(uTop, uBack));
    c.x = to(c.x, uHold, 5.0, 2.2); c.y = to(c.y, uBuild, 6.0, 9.0); c.z = to(c.z, min(l, 1.2), 60.0, uDropAge < 2.5 ? 1.8 : 9.0); c.w = to(c.w, uDrums > 0.5 || uBuild > 0.05 ? 0.0 : 1.0, 0.75, 2.5); oCol = c;
  } else if (i == 3) { if (answer) d.z = e.x; if (!dance) d.z = ceil(a.x) - 1.0; d.x = uDropAge; d.y = c.w < 0.02 ? 0.0 : d.y + uDt * go; oCol = d; }
  else if (i == 4) {
    if (answer) e.x = floor(a.x + (step ? 1.0 : 0.0) + 0.5); e.y = answer ? 0.0 : to(e.y, 1.0, glide, glide); if (!dance) { e.x = ceil(a.x); e.y = a.x - e.x + 1.0; }
    float soft = (1.0 - 0.75 * max(uSlow, uGentle)) * go; e.z = step ? soft : e.z * exp(-6.0 * uDt); e.w = answer ? soft * (1.0 - 0.6 * uBuild) : e.w * exp(-6.0 * uDt); oCol = e;
  } else if (i == 5) {
    float bars8 = 32.0 * 60.0 / clamp(uBpm > 0.0 ? uBpm : 120.0, 70.0, 180.0); k.x = to(k.x, uDropAge < bars8 && uDrums > 0.5 && uQuiet < 0.5 ? 1.0 : 0.0, 9.0, 0.7);
    if (dropped) k.y = mod(b.w + (g.w > 0.5 ? 1.0 : 0.0), 3.0); k.z = uKickAge; k.w = uSnareAge; oCol = k;   // every drop has the next pair, a bright song starts one further
  } else { g.x = step ? 1.0 : g.x * exp(-2.4 * uDt); g.y = answer ? 1.0 : g.y * exp(-2.4 * uDt); g.z = step ? 0.0 : min(g.z + uDt, 9.0); g.w = mix(sat(uHigh / max(uHigh + uBass, 0.05) * 1.2), g.w, exp(-0.25 * uDt)); oCol = g; }
}
