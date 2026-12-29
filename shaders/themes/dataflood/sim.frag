// The paper roll. Row 0 = state, row 1 = slow average of every band, rows 2..1023 = the printout as a ring: one row per 10 cm of paper.
// Printed row: r = band is on (hard), g = loudness of the wave form, b = layout number + density, a = band level.
in vec2 vUv; out vec4 oCol;
#define RN 1022.0
void main() {
  ivec2 q = ivec2(gl_FragCoord.xy); vec4 s0 = texelFetch(uSim, ivec2(0, 0), 0), me = texelFetch(uSim, q, 0); float dt = min(uDt, 0.05);
  bool fresh = s0.w < 0.5; float party = 1.0 - uSlow;
  float want = mix(11.0, mix(16.0, 42.0, uDrums) + 70.0 * uBuild * uBuild, party) + 55.0 * s0.z; want *= mix(1.0, 0.70 + 0.75 * uKick, party) * (1.0 - 0.6 * uHold * (1.0 - s0.z)) * (1.0 - 0.96 * uQuiet);
  float sp = fresh ? 20.0 : mix(s0.y, want, 1.0 - exp(-dt * 9.0)), S = mod(s0.x, RN * 64.0) + sp * dt;
  if (q.y == 0) {
    float open = uDropAge < 14.0 ? (1.0 - uSlow) * (0.25 + 0.75 * max(uDrums, exp(-uDropAge * 0.4))) : 0.0;
    vec4 s1 = me;
    if (q.x == 0) oCol = vec4(S, sp, mix(s0.z, open, 1.0 - exp(-dt * (open > s0.z ? 7.0 : 0.9))), 1.0);
    else if (q.x == 1) { float pk = 0.0; for (int i = 0; i < 32; i++) pk = max(pk, abs(wave((float(i) + 0.5) / 32.0)));
      s1.x = max(max(pk, s1.x * exp(-dt * 0.12)), 0.05); s1.y = max(pk / s1.x, s1.y * exp(-dt * 14.0)); s1.z += dt * (0.05 + 0.32 * s0.z); s1.w = mix(s1.w, uHold, 1.0 - exp(-dt * 2.5)); oCol = s1; }
    else {   // Lamps with a short afterglow. At most one full flash every 0.34 s, on the beat when there is one; between them light may only rise slowly. The drop's strobe turns into movement instead.
      vec4 f = texelFetch(uSim, ivec2(4, 0), 0); float since = f.x + dt, any = max(uFlash, uWhite); bool beat = uBpm < 1.0 || uPhase < 0.2 || uPhase > 0.92;
      if (any > 0.25 && since > 0.34 && (beat || since > 0.62) || uDropAge < 0.03) since = 0.0;
      vec4 old = me * exp(-dt * mix(8.5, 3.0, uSlow)), cap = since < 0.07 ? vec4(9.0) : me + dt * 0.9;
      if (q.x == 2) oCol = max(old, min(vec4(uStage, uTop, uBack, uFlash), cap));
      else if (q.x == 3) oCol = max(old, min(vec4(uLeft, uRight, uStreak, 0.0), max(cap, vec4(0.0, 0.0, 0.5 * uStreak, 0.0))));
      else if (q.x == 4) oCol = vec4(since, 0.0, mix(me.z, uKick, 1.0 - exp(-dt * (uKick > me.z ? 35.0 : 7.0))), max(old.w, min(uWhite, cap.w)));   // z = kick, smoothed, for movement
      else oCol = vec4(0.0);
    }
    return;
  }
  float band = (float(q.x) + 0.5) / uRes.x, now = spec(band, 0.0);
  if (q.y == 1) { oCol = vec4(fresh ? 0.3 : mix(me.r, now, 1.0 - exp(-dt * 0.8)), 0.0, 0.0, 0.0); return; }
  float back = mod(S - (float(q.y) - 2.0), RN), n = S - mod(s0.x, RN * 64.0);   // rows since this one was under the print head
  if (fresh) { oCol = vec4(0.0); return; }
  if (back < n + 1.0) { float v = spec(band, clamp(back / max(sp, 1.0), 0.0, 0.1)), av = texelFetch(uSim, ivec2(q.x, 1), 0).r;
    float dens = clamp(0.52 + 0.12 * uEnergy + 0.26 * uBuild + 0.10 * s0.z - 0.20 * uSlow, 0.0, 0.95);
    oCol = vec4(step(av * mix(0.85, 1.02, uDrums) + 0.03, v), texelFetch(uSim, ivec2(1, 0), 0).y, mod(uSlow > 0.5 ? floor(uBeat / 32.0) * 4.0 : floor(uBeat / 8.0), 512.0) + dens, v); return; }
  oCol = me;
}
