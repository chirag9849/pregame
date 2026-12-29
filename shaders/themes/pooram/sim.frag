// The memory of the festival, 32 x 9 numbers. Row 0, red: 0 colour of row A, 1 its age, 2 colour of row B, 3 its age, 4 camera travel, 5 6 lamp of row A and B with afterglow, 7 back light, 8 tiers, 9 how open,
// 10 turn of the parasols, 11 held note, 12 13 last kick and snare age, 14 last beat clock, 16 17 the colours before, 18 19 how long a change takes, 20 speed of the turn.
// Rows 1 2: middle of the rim of every parasol and its radius. Rows 3 4: lean x z, light, tiers. Rows 5 6: colour, pattern, angle, how flat the dome is. Rows 7 8: feet of every elephant and a random number.
in vec2 vUv; out vec4 oCol;
// ---- the same block stands in scene.frag, points.vert and sim.frag: memory, camera, where the elephants stand, the fireworks ----
float st(int i) { return texelFetch(uSim, ivec2(i, 0), 0).r; }
const int N = 9;                                                        // elephants in a row
void camera(out vec3 ro, out mat3 M, out float fo) {
  float a = st(4) * 0.5 + uViewSeed; vec2 s = vec2(sin(a), sin(a * 0.73 + 2.0)); vec3 ta; float roll = 0.0;
  if (uView < 0.5) { ro = vec3(0.7 * s.x, 3.25 + 0.3 * s.y, -1.2 + 0.5 * s.y); ta = vec3(0.4 * s.x, 6.7, 20.0); fo = 1.70 + 0.012 * uKick; }
  else if (uView < 1.5) { ro = vec3(-0.9 + 1.5 * s.x, 1.55, -0.3); ta = vec3(0.5 * s.x, 6.2 + 0.25 * s.y, 5.6); fo = 1.42 + 0.012 * uKick; roll = 0.035 * s.y; }
  else { ro = vec3(-0.9 + 0.3 * s.x, 4.55 + 0.3 * s.y, -0.7); ta = vec3(-1.0, 6.25, 14.0); fo = 1.45 + 0.012 * uKick; roll = -0.05; }
  vec3 f = normalize(ta - ro), r = normalize(cross(vec3(sin(roll), cos(roll), 0.0), f)); M = mat3(r, cross(f, r), f);
}
vec3 place(int row, int i) {                                            // feet of an elephant
  float k = float(i), s = k / 8.0, sg = row == 0 ? -1.0 : 1.0;
  if (uView < 0.5) return vec3(sg * mix(5.0, 1.75, pow(s, 0.7)), 0.0, mix(5.6, 31.0, s));
  if (uView < 1.5) return row == 0 ? vec3((k - 4.0) * 3.5, 0.0, 5.2 + 0.10 * (k - 4.0) * (k - 4.0) * 0.4) : vec3((k - 4.0) * 3.7 + 1.8, 0.0, 14.0);
  return row == 0 ? vec3(1.75 - 0.05 * k, 0.0, 4.0 + 3.3 * k) : vec3(-4.7 + 0.20 * k, 0.0, 4.9 + 3.5 * k);
}
const int NB = 8;                                                       // six bursts belong to the drop, two to the groove. xy: place in the picture (half height = 1), z: age, w: strength
vec4 burst(int j, out float size) {
  float fj = float(j), sd, age, g; size = 1.0;
  if (j < 6) { float t = uDropAge - (fj < 1.0 ? 0.0 : fj < 2.0 ? 0.16 : fj < 3.0 ? 0.30 : 0.35 + 0.62 * (fj - 2.0)), c = floor(max(t, 0.0) / 5.2); age = t < 0.0 ? -1.0 : t - c * 5.2; sd = fj * 7.3 + c * 31.0 + floor(uBeat / 512.0); g = (c > 2.5 ? 0.0 : 1.0 - 0.27 * c) * (1.0 - smoothstep(0.55, 0.85, uGentle)) * (1.0 - uQuiet); size = j < 1 ? 1.6 : 0.75 + 0.35 * hash(sd + 5.0); }
  else { float b = uBeatPhase + 8.0 * (fj - 6.0), c = floor(b / 16.0); age = (b - 16.0 * c) * 60.0 / max(uBpm, 80.0); sd = c * 3.7 + fj * 17.0; g = 0.42 * smoothstep(0.35, 0.7, uEnergy) * uDrums * (1.0 - uSlow) * (1.0 - uQuiet) * step(8.0, uDropAge) * (1.0 - 0.7 * uBuild); size = 0.62 + 0.25 * hash(sd + 2.0); }
  vec2 h = hash2(vec2(sd, fj + 2.0)); float col = j < 6 ? (fj < 1.0 ? 0.0 : (mod(fj, 2.0) < 0.5 ? 1.0 : -1.0) * (0.38 + 0.21 * fj)) : (h.x - 0.5) * 2.2; vec2 p = vec2(col + 0.30 * (h.x - 0.5), 0.60 + 0.30 * (h.y - 0.5) + (j < 1 ? 0.06 : 0.0));
  if (uView > 2.5) p = (vec2(h.x, fract(h.y + fj * 0.37)) - 0.5) * vec2(3.2, 1.7); else if (uView > 1.5) p.x -= 0.25;
  return vec4(p, age, age < 0.0 || age > 5.0 ? 0.0 : g);
}
// ---- end of the block ----
float ease(float now, float to, float up, float down) { return now + (to - now) * (1.0 - exp(-min(uDt, 0.05) / (to > now ? up : down))); }
void main() {
  ivec2 q = ivec2(gl_FragCoord.xy); float dt = min(uDt, 0.05), s[21]; for (int i = 0; i < 21; i++) s[i] = st(i);
  bool party = uSlow < 0.5 && uDrums > 0.4 && uQuiet < 0.5 && uGentle < 0.85, drop = uDropAge < 0.12 && s[1] > 0.13;
  s[1] = min(s[1] + dt, 99.0); s[3] = min(s[3] + dt, 99.0);
  bool a = party && uKickAge < s[12] - 0.001 && uKickAge < 0.12 && s[1] > 0.24, b = party && uSnareAge < s[13] - 0.001 && uSnareAge < 0.12 && s[3] > 0.24;
  if (!party && uQuiet < 0.5) { a = floor(uBeatPhase / 16.0) != floor(s[14] / 16.0); b = floor((uBeatPhase + 8.0) / 16.0) != floor((s[14] + 8.0) / 16.0); }
  a = a || drop; b = b || drop; float dur = party || drop ? 0.30 : 1.9;
  if (a) { s[16] = s[0]; s[0] = mod(s[0] + 1.0, 240.0); if (mod(s[0], 4.0) == mod(s[2], 4.0)) s[0] += 1.0; s[1] = uKickAge < 0.12 && party ? uKickAge : 0.0; s[18] = dur; }
  if (b) { s[17] = s[2]; s[2] = mod(s[2] + 1.0, 240.0); if (mod(s[0], 4.0) == mod(s[2], 4.0)) s[2] += 1.0; s[3] = 0.0; s[19] = dur; }
  s[12] = uKickAge; s[13] = uSnareAge; s[14] = uBeatPhase; s[4] = mod(s[4] + dt * mix(0.34, 0.16, uSlow), 6283.185);
  s[5] = max(max(uStage, 0.8 * uLeft), s[5] * exp(-dt / 0.20)); s[6] = max(max(0.85 * uStage, max(0.8 * uRight, uTop)), s[6] * exp(-dt / 0.20)); s[7] = max(max(uBack, 0.8 * uStreak), s[7] * exp(-dt / 0.22));
  float tight = smoothstep(0.60, 0.95, uBuild) * step(1.0, uDropAge), up = uDropAge < 17.0 && uGentle < 0.8 && (uDrums > 0.3 || uDropAge < 5.0) ? 4.0 : 1.0 + 1.6 * smoothstep(0.18, 0.55, uBuild);
  s[8] = ease(s[8] < 0.5 ? 1.0 : s[8], up, uDropAge < 2.0 ? 0.16 : 0.5, 1.2); s[9] = ease(s[9], 1.0 - 0.42 * tight, uDropAge < 1.5 ? 0.09 : 0.4, 0.5);
  s[20] = mix(0.22, 0.30, uSlow) + 0.25 * uEnergy * (1.0 - uSlow) + 1.6 * tight + (uGentle < 0.8 ? 11.0 * exp(-1.25 * uDropAge) : 0.0); s[10] = mod(s[10] + dt * s[20], 628.3185); s[11] = ease(s[11], uHold, 0.9, 0.9);
  if (q.y == 0) { oCol = vec4(q.x < 21 ? s[q.x] : 0.0, 0, 0, 1); return; }
  if (q.y > 6) { oCol = vec4(place(q.y - 7, q.x), hash(float(q.x) * 3.7 + float(q.y - 7) * 41.0)); return; }
  oCol = vec4(0); if (q.x >= N) return;
  int row = (q.y - 1) % 2, i = q.x; float k = float(i), age = row == 0 ? s[1] : s[3], c = row == 0 ? s[0] : s[2], c0 = row == 0 ? s[16] : s[17], du = row == 0 ? s[18] : s[19]; du = max(du, 0.2);
  float dir = mod(floor(c), 3.0), from = dir < 0.5 ? 0.0 : dir < 1.5 ? 2.0 + floor(4.99 * hash(floor(c) * 1.3 + 5.0)) : 8.0; if (row == 1) from = 8.0 - from; float x = abs(k - from) / max(from, 8.0 - from),     // left, somewhere in the middle, right: the count moves by one or two, so never the same start twice
    u = (age - x * du * (du > 1.0 ? 2.2 : 0.85) * (uDropAge < 1.0 ? 0.0 : 1.0)) / du, dip = u > 0.0 && u < 1.0 ? sin(PI * pow(u, 0.7)) : 0.0, bounce = u > 1.0 ? 0.20 * exp(-2.2 * (u - 1.0)) * sin(6.0 * (u - 1.0)) : 0.0;
  if (u < 0.36) c = c0; if (du > 1.0) dip *= 0.75;
  vec3 h = hash3(k * 3.1 + float(row) * 57.0 + 2.0), P = place(row, i); float R = (uView > 0.5 && uView < 1.5 ? 1.76 : 1.92) * (0.97 + 0.06 * h.x), op = s[9] * (1.0 - 0.45 * dip);
  float t = uTime * mix(0.8, 0.45, uSlow) + 6.28 * h.y; vec2 lean = vec2(sin(t), cos(t * 0.83 + h.z * 5.0)) * 0.055 + (h.zy - 0.5) * 0.08 + dip * 0.22 * vec2(h.x - 0.5, -0.4);
  float y = 6.85 + 0.36 * (mod(k, 2.0) - 0.5) + 0.30 * (h.z - 0.5) + 0.05 * sin(t * 1.7) - 1.15 * dip + bounce + 0.9 * s[11] + 0.10 * uKick * uDrums * (1.0 - uSlow) + 0.35 * exp(-2.0 * uDropAge) - 0.5 * uQuiet;
  if (q.y < 3) { oCol = vec4(P.x + 0.9 * lean.x, y, P.z + 0.9 * lean.y - 0.15, R * op); return; }
  float few = mix(1.0, smoothstep(0.45, 0.60, hash(k * 1.7 + float(row) * 9.0 + floor(uBeatPhase / 32.0) * 5.0)), uSlow), li = (row == 0 ? s[5] : s[6]); li *= 1.0 + 0.8 * dip;
  float tn = clamp(s[8] + (s[8] > 1.4 && s[8] < 3.2 ? 0.9 * step(0.5, mod(k, 2.0)) - 0.45 : 0.0), 1.0, 4.0) - 0.85 * dip * step(1.5, s[8]);
  if (q.y < 5) oCol = vec4(lean, li * mix(1.0, 0.10 + 0.90 * few, uSlow) + 0.45 * few * uSlow + 0.30 * dip, max(tn, 1.0));
  else oCol = vec4(mod(c, 4.0), mod(floor(c * 1.0 + float(row) * 2.0), 5.0), s[10] * (mod(k, 2.0) < 0.5 ? 1.0 : -1.0) + 6.28 * h.x, 0.40 + 0.75 * (1.0 - op));
}
