// 0 and 1: slow states. 2: the last snare. 3 to 5: three waves that run through the crowd.
in vec2 vUv; out vec4 oCol;
void main() {
  ivec2 c = ivec2(gl_FragCoord.xy);
  vec4 a = texelFetch(uSim, ivec2(0, 0), 0), b = texelFetch(uSim, ivec2(1, 0), 0), s = texelFetch(uSim, ivec2(2, 0), 0), m = texelFetch(uSim, ivec2(6, 0), 0);
  if (b.w < 0.5) { a = vec4(180.0, 400.0, 0.0, 0.0); b = vec4(0.0, 0.0, 0.0, 1.0); }
  // a: how much of the bowl is still lit in a build (180 all, 0 one light), how far the light has spread since the drop, the big part after a drop, long voice
  float up = min(uBuild / 0.95, 1.0), aim = 180.0 * pow(1.0 - up, 0.85);
  if (uDropAge < 1.6) { a.x = 180.0; a.y = 760.0 * pow(uDropAge, 1.5); a.z = 1.0; }
  else { a.y = 400.0; if (up > 0.02) a.x += (aim - a.x) * (1.0 - exp(-7.0 * uDt)); else a.x = min(180.0, a.x + 55.0 * uDt); a.z *= exp(-uDt * (uDrums > 0.5 ? (uDropAge < 16.0 ? 0.0 : 0.08) : 0.9)); }
  a.w += (max(uHold, max(uSlow, 0.75 * (1.0 - uDrums) * (1.0 - step(0.02, uBuild)))) - a.w) * (1.0 - exp(-uDt * 1.6));
  // b: how many have their light on, build (soft), the camera push
  float n = mix(0.55, 0.92, uDrums); n = mix(n, 1.0, max(a.z, uHold)); n = mix(n, 0.10, uQuiet); b.x += (n - b.x) * (1.0 - exp(-uDt * (uQuiet > 0.5 ? 1.2 : 0.8)));
  b.y += (up - b.y) * (1.0 - exp(-uDt * (up > b.y ? 5.0 : 9.0))); if (uDropAge < 0.1) b.y = 0.0;
  b.z += (uHold * step(0.02, 1.0 - up) - b.z) * (1.0 - exp(-uDt * 2.5));
  // s: section of the snare, its age. m: age of the wave before the next one, how many waves
  if (uSnareAge < 0.05 && s.y > 0.20) s = vec4(fract(s.x + 0.31 + 0.38 * hash(uTime)), 0.0, 0.0, 0.0); else s.y = min(s.y + uDt, 9.0);
  bool go = uKickAge < 0.05 && m.x > 0.24 && uDrums > 0.5; m.x = go ? 0.0 : min(m.x + uDt, 9.0); if (go) m.y = mod(m.y + 1.0, 240.0);
  vec4 w = texelFetch(uSim, c, 0); if (c.x > 2 && c.x < 6) { if (go && int(mod(m.y, 3.0)) == c.x - 3) w = vec4(PI + 2.18 * m.y + 0.25 * sin(m.y * 1.7), 0.0, 1.0 - 0.6 * uSlow, 0.0); else { w.y += uDt * mix(1.0, 0.45, uSlow); if (w.y > 1.6) w.z = 0.0; } }   // each start lies 125 degrees on: left, far right, near right ...
  if (c.x == 7) { oCol = vec4(uFlash, uStage, uTop, uBack); if (uDropAge < 3.0) oCol = max(oCol, w * exp(-uDt * 2.2)); return; }   // the lamps; after a drop their flicker becomes one long glow
  oCol = c.x == 2 ? s : c.x == 6 ? m : c.x > 2 && c.x < 6 ? w : c.x == 0 ? a : c.x == 1 ? b : vec4(0.0);
}
