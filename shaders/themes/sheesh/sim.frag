// The memory of the lamps. Column = frames ago, so light can leave a lamp and travel over the mirrors at a real speed.
// row 0: stage left right top   row 1: back streak flash kick   row 2: vault glow, turn, flame clock, flames lit in a build
in vec2 vUv; out vec4 oCol;
void main() {
  ivec2 g = ivec2(gl_FragCoord.xy);
  if (g.y < 2) {
    if (g.x > 0) { oCol = texelFetch(uSim, g - ivec2(1, 0), 0); return; }
    vec4 now = g.y == 0 ? vec4(uStage, uLeft, uRight, uTop) : vec4(uBack, uStreak, uFlash, uKick);
    oCol = max(now, texelFetch(uSim, g, 0) * exp(-uDt / mix(0.17, 0.5, uSlow))); return;
  }
  float dt = min(uDt, 0.05);
  // row 2, columns 1-4: the kick's wave (last kick age, origin, age, strength), its colour + snare count + kick count + groove light, the dancer's spin, the dancer's arms
  // columns 5-7: her skirt (twist against the waist, own turning speed), her figure (first beat, beats in it, way round), the way walked + the petals (age, wait)
  if (g.x > 0) {
    vec4 w = texelFetch(uSim, ivec2(1, 2), 0), c = texelFetch(uSim, ivec2(2, 2), 0), d = texelFetch(uSim, ivec2(3, 2), 0), a = texelFetch(uSim, ivec2(4, 2), 0); bool hit = uKickAge < w.x - 0.001 && w.z > 0.2 && uQuiet < 0.5;
    if (g.x == 1) { oCol = hit ? vec4(uKickAge, mod(w.y + 1.0 + floor(2.0 * hash(c.z + 0.37)), 3.0), 0.0, mix(0.55, 1.0, uEnergy) * (1.0 - 0.6 * uSlow)) : vec4(uKickAge, w.y, min(w.z + dt, 9.0), w.w); return; }
    if (g.x == 2) { oCol = vec4(hit ? mod(c.x + 1.0 + floor(4.0 * hash(c.z + 7.7)), 5.0) : c.x, uSnareAge < 0.02 ? mod(c.y + 1.0, 512.0) : c.y, hit ? mod(c.z + 1.0, 997.0) : c.z, mix(c.w, uDrums * smoothstep(0.2, 0.5, uEnergy) * (1.0 - 0.6 * uSlow) * (1.0 - uQuiet), 1.0 - exp(-dt / 0.6))); return; }
    float vault = texelFetch(uSim, ivec2(0, 2), 0).x, play = uDrums * (1.0 - uQuiet); bool slow = uSlow > 0.5;
    vec4 k = texelFetch(uSim, ivec2(5, 2), 0), f = texelFetch(uSim, ivec2(6, 2), 0), w7 = texelFetch(uSim, ivec2(7, 2), 0); float spb = uBpm > 1.0 ? 60.0 / uBpm : 0.5; bool dance = !slow && play > 0.5 && uBpm > 1.0;
    float cy = max(f.y, 4.0), at = mod(uBeat - f.x, cy) + uPhase;     // where she is in her figure, in beats
    if (g.x == 3) {                                          // one turn in three beats, wound up before it and landing on the fourth; between turns she shows one side, then the other. Slow songs: one long slow turn that breathes
      float a = at + 0.07 / spb; a -= a >= cy ? cy : 0.0; float yaw = a < 3.0 ? 2.0 * PI * smoothstep(0.0, 3.0, a) : (cy > 5.0 ? 0.55 : 0.12) * sin(PI * (a - 3.0) / (cy - 3.0)) - (cy > 5.0 ? 0.30 : 0.0) * smoothstep(cy - 1.4, cy - 0.5, a) * smoothstep(cy, cy - 0.5, a);
      float to = dance ? clamp((mod(f.z * yaw - d.x + PI, 2.0 * PI) - PI) / 0.07, -11.0, 11.0) : slow ? 0.42 + 0.26 * sin(0.5 * uTime) : clamp(-1.5 * d.x, -1.2, 1.2);
      d.y = mix(d.y, to, 1.0 - exp(-dt / (dance ? 0.05 : 0.5))); d.x = mod(d.x + d.y * dt + PI, 2.0 * PI) - PI; float op = sat(abs(k.y) / 6.5); d.z = mix(d.z, op, 1.0 - exp(-dt / (op > d.z ? 0.16 : 0.60))); oCol = d; return;
    }
    if (g.x == 4) {                                          // arms: they leave early and arrive on the beat. a = figure before, figure now, age, how long the change takes
      float nx = mod(uBeat + 1.0 - f.x, slow ? 8.0 : cy); bool go = a.z > (slow ? 4.0 : 0.8) * spb && uPhase > 0.25 && (slow ? nx < 0.5 : dance && (nx < 0.5 || nx == 3.0 || nx == 5.0));
      if (uDropAge < 0.03 && a.z > 0.1 && !slow) { oCol = vec4(a.y, 0.0, 0.0, 0.22); return; }
      float nw = nx < 0.5 && !slow ? floor(3.0 * hash(uBeat + 3.3)) : mod(a.y + 1.0 + floor(9.0 * hash(uBeat + 3.3)), 10.0); oCol = go ? vec4(a.y, nw, 0.0, (slow ? 3.5 : 1.0 - uPhase) * spb) : vec4(a.xy, a.z + dt, a.w); return;
    }
    if (g.x == 5) { k.y += dt * (-55.0 * k.x - 5.5 * (k.y - d.y)); k.x = clamp(k.x + dt * (k.y - d.y), -1.3, 1.3); oCol = k; return; }   // cloth: a soft spring, so the hem follows late and swings past when she stops
    if (g.x == 6) {
      if (uDropAge < 0.05) f = vec4(uBeat, 4.0, f.z == 0.0 ? 1.0 : f.z, uBeat); else if (uBeat != f.w) { if (mod(uBeat - f.x, 4.0) < 0.5) { f.y = vault > 0.8 ? 4.0 : 8.0; if (mod(uBeat - f.x, f.y) < 0.5) f.z = hash(uBeat + 0.7) < 0.3 ? -1.0 : 1.0; } f.w = uBeat; }
      oCol = f; return;
    }
    if (g.x == 7) {
      w7.x += dt * (0.32 + (0.30 * uEnergy + 1.3 * vault * vault * vault) * (1.0 - uSlow)) * (1.0 - 0.7 * uQuiet); if (uViewAge < 0.05 && w7.x > 300.0) w7.x -= 300.0;
      bool rain = uDropAge < 0.05 && w7.z <= 0.0 && !slow; w7.y = rain ? 0.001 : w7.y > 0.0 && w7.y < 22.0 ? w7.y + dt : 0.0; w7.z = rain ? 90.0 : max(w7.z - dt, 0.0); oCol = w7; return;
    }
    oCol = vec4(0); return;
  }
  vec4 s = texelFetch(uSim, ivec2(0, 2), 0);
  s.x = uDropAge < 2.0 && uSlow > 0.5 ? mix(s.x, 0.55, 1.0 - exp(-dt / 0.9)) : uDropAge < 0.12 ? 1.0 : mix(s.x, uDrums > 0.5 && uQuiet < 0.5 ? 0.58 * step(uDropAge, 60.0) * smoothstep(0.2, 0.6, uEnergy) * (1.0 - 0.6 * uSlow) * (1.0 - 0.85 * smoothstep(0.1, 0.6, uBuild)) : 0.0, 1.0 - exp(-dt / (uDrums > 0.5 && uBuild < 0.3 ? 8.0 : 1.4)));   // a build takes the light away, the drop gives it back
  s.y += dt * (0.025 + 0.22 * s.x * s.x + 0.05 * uBuild);
  s.z += dt * (0.35 + 0.75 * uEnergy + 1.6 * uBuild + 0.5 * s.x) * (1.0 - 0.75 * uQuiet) * (1.0 - 0.45 * uSlow);
  s.w = mix(s.w, uBuild, 1.0 - exp(-dt / 0.25));
  oCol = s;
}
