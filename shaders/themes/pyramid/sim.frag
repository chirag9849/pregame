// Memory of the song. Texel 0: layers shown, lattice open, red climb, hands up. Texel 1: palette, last uDropAge, running clock in beats, beats spent with every layer on.
in vec2 vUv; out vec4 oCol;
void main() {
  vec4 a = texelFetch(uSim, ivec2(0), 0), b = texelFetch(uSim, ivec2(1, 0), 0);
  float beats = uDt * (uBpm > 0.0 ? uBpm : 100.0) / 60.0, on = uDrums * (1.0 - uQuiet);
  bool drop = b.y > 2.0 && uDropAge < 0.5;
  // layers: one more every 8 beats while drums play, all at a drop, back to the bare edges without drums
  if (on > 0.5) a.x = min(a.x + beats / mix(7.0, 16.0, uSlow), 4.0); else a.x += (mix(0.6, 0.0, uQuiet) - a.x) * (1.0 - exp(-uDt * 0.9));
  b.w = a.x > 3.99 ? b.w + beats : 0.0; if (b.w > 72.0) a.x = 1.2;
  bool open = uDropAge * max(uBpm, 60.0) / 60.0 < 40.0 && on > 0.5 && uDropAge < 60.0;
  // later the wall opens part of the way in some of the 8-bar parts, so the picture keeps moving on for minutes
  float ajar = b.x > 0.5 && on > 0.5 && uSlow < 0.5 && uBuild < 0.3 ? 0.62 * step(0.5, hash(floor(uBeat / 32.0) + 9.0)) : 0.0;
  a.y += ((open ? 1.0 : ajar) - a.y) * (1.0 - exp(-uDt * (open ? 6.5 : 1.1)));
  a.z += (uBuild - a.z) * (1.0 - exp(-uDt * (uBuild > a.z ? 5.0 : 0.7)));
  float h = mix(mix(0.16, 0.38, uEnergy), 0.80, max(a.y * 0.9, uBuild * 0.9)); h = mix(h, 0.12, max(uSlow, 1.0 - on)); a.w += (h - a.w) * (1.0 - exp(-uDt * (h > a.w ? 4.0 : 1.0)));
  if (drop) { a.x = 4.0; a.z = 0.0; b.x = mod(b.x + 1.0, 60.0); b.w = 0.0; }
  b.y = uDropAge; b.z = mod(b.z + beats * (0.5 + 0.5 * uEnergy + 1.2 * a.y * exp(-uDropAge * 0.12)) * mix(1.0, 0.3, uSlow) * mix(0.25, 1.0, on), 4096.0);
  // Texel 2: lamps (all, stage, top, back) that let go slowly, so the fast flashes of a drop melt together
  vec4 g = max(vec4(uFlash, uStage, uTop, uBack), texelFetch(uSim, ivec2(2, 0), 0) * exp(-uDt * 5.0));
  // Texel 3: the beat as one clean hit: count, light, low mark, age. Follows the lamps, takes at most 3 hits a second
  vec4 h3 = texelFetch(uSim, ivec2(3, 0), 0); h3.w += uDt; h3.z = min(h3.z + uDt * 0.8, uFlash);
  if (uFlash > h3.z + 0.12 && h3.w > 0.335) { h3.x = mod(h3.x + 1.0, 4200.0); h3.w = 0.0; }
  if (h3.w < 0.09) h3.z = uFlash;
  float up = h3.w < 0.09 ? smoothstep(0.0, 0.6, uFlash) * (1.0 - uSlow) * (1.0 - 0.5 * uGentle) : 0.0; h3.y = max(up, h3.y * exp(-uDt * 6.5));
  oCol = gl_FragCoord.x < 1.0 ? a : gl_FragCoord.x < 2.0 ? b : gl_FragCoord.x < 3.0 ? g : h3;
}
