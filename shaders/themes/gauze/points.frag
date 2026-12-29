// Light on sheer cloth. A thread layer seen at a slant is thicker, so every fold draws itself with a bright edge. Lines and circles stand in space as planes and tubes of light and show only where cloth cuts them.
in vec3 vP; in vec3 vN; in vec2 vS; in vec4 vI; flat in vec4 vC; flat in vec4 vA; flat in vec2 vC2; flat in float vH1; out vec4 oCol;
const float SP = 2.6;
float gPx;      // one pixel in metres at this distance
float line(float d, float w) { float r = max(w, gPx), a = abs(d); return smoothstep(r * 1.6, r * 0.4, a) * w / r + 0.10 * exp(-a / (w * 7.0)); }
float cap(vec2 p, vec2 a, vec2 b, float ra, float rb) { vec2 d = b - a; float t = clamp(dot(p - a, d) / dot(d, d), 0.0, 1.0); return length(p - a - d * t) - mix(ra, rb, t); }
float smin(float a, float b, float k) { float h = max(k - abs(a - b), 0.0) / k; return min(a, b) - h * h * k * 0.25; }
// Somebody walking towards us, 1.8 high, feet at 0. g: the step, one leg per beat
float walker(vec2 p, float g, float go) {      // go 0: stands still
  float s = sin(g * PI) * go, c = cos(g * PI) * go; p.x -= 0.035 * s * smoothstep(0.0, 0.9, p.y); float d = length((p - vec2(0.0, 1.675)) * vec2(1.28, 1.0)) - 0.112;
  d = smin(d, cap(p, vec2(0.0, 1.57), vec2(0.0, 1.46), 0.042, 0.050), 0.03);
  float t = cap(p, vec2(-0.155, 1.405 + 0.012 * s), vec2(0.155, 1.405 - 0.012 * s), 0.062, 0.062); t = smin(t, cap(p, vec2(0.0, 1.47), vec2(0.0, 1.40), 0.05, 0.10), 0.08);
  t = smin(t, cap(p, vec2(0.0, 1.33), vec2(0.0, 1.08), 0.150, 0.108), 0.07); t = smin(t, cap(p, vec2(-0.045, 0.93 - 0.010 * s), vec2(0.045, 0.93 + 0.010 * s), 0.112, 0.112), 0.10); d = smin(d, t, 0.03);
  for (int i = 0; i < 2; i++) { float e = i == 0 ? 1.0 : -1.0, l = max(e * c, 0.0), hx = e * 0.088; vec2 kn = vec2(hx * 0.95, 0.49 + 0.06 * l), an = vec2(hx * 0.62, 0.085 + 0.15 * l);
    d = smin(d, cap(p, vec2(hx, 0.86), kn, 0.082, 0.052), 0.02); d = smin(d, cap(p, kn, an, 0.052, 0.031), 0.02); d = smin(d, cap(p, an, an + vec2(0.022 * e, -0.045), 0.034, 0.042), 0.02);
    float as = -e * s; vec2 el = vec2(e * 0.262, 1.12 + 0.015 * as), ha = vec2(e * (0.268 - 0.035 * max(as, 0.0)), 0.86 + 0.09 * max(as, 0.0));
    d = min(d, cap(p, vec2(e * 0.190, 1.385), el, 0.050, 0.037)); d = smin(d, cap(p, el, ha, 0.036, 0.027), 0.015); d = min(d, length((p - ha - vec2(0.0, -0.045)) * vec2(1.4, 1.0)) - 0.045); }
  return d;
}
// how far the push of air of the last bass drum has passed a place, in widths. o: where it came from (0 far end, 1 left, 2 right, 3 above, 4 behind us), a: seconds since
float gust(float o, vec3 p, float a) { return o < 0.5 ? (p.z - 32.0 + 75.0 * a) / 4.0 : o < 1.5 ? (-10.0 + 36.0 * a - p.x) / 2.2 : o < 2.5 ? (p.x - 10.0 + 36.0 * a) / 2.2 : o < 3.5 ? (p.y - 11.0 + 28.0 * a) / 1.8 : (-3.0 + 75.0 * a - p.z) / 4.0; }
void main() {
  vec4 S0 = texelFetch(uSim, ivec2(0, 64), 0), S1 = texelFetch(uSim, ivec2(1, 64), 0); vec3 C = vC.xyz, D = C - vP; float dist = length(D); vec3 V = D / dist, N = normalize(vN), P = vP; gPx = dist * 1.6 / (vC.w * uRes.y);
  float w = S0.z, z = vI.x, run = S1.z, slow = S1.w, hold = S1.x, quiet = S1.y, live = 1.0 - quiet, lay = floor(vA.x + 0.5), x = vS.x * vI.z, LL = abs(vI.w), y = vS.y * LL, id = vA.x * 4.0 + vA.w * 9.0;
  // the stuff itself: long soft creases between the folds and threads that lie closer in some places
  float c1 = noise(vec2(x * 5.0 + id, y * 0.35)), c2 = noise(vec2(x * 5.0 + 0.22 + id, y * 0.35)), thr = mix(1.0, 0.72 + 0.56 * noise(vec2(x * 46.0, y * 0.9 + id)), smoothstep(0.020, 0.004, gPx)); vec3 tx = normalize(cross(N, vec3(0.0, 1.0, 0.0)) + 1e-4); N = normalize(N + tx * (c1 - c2) * 1.3);
  float nv = abs(dot(N, V)), side = min(vS.x, 1.0 - vS.x) * vI.y, hem = (1.0 - vS.y) * LL, tau = (0.10 + 0.09 * vA.y) * thr * (0.8 + 0.5 * c1); tau *= (1.0 + 0.9 * vC2.x) * (1.0 + 0.8 * vC2.y); tau *= 1.0 + 1.2 * smoothstep(0.030 + gPx, 0.015, side) + 1.6 * smoothstep(0.10 + gPx, 0.07, hem);
  float th = 1.0 - exp(-1.25 * tau / (nv + 0.10)); th *= smoothstep(0.0, gPx * 1.5 + 0.004, side) * smoothstep(0.0, gPx * 1.5 + 0.002, hem) * mix(1.0, smoothstep(0.0, 0.16, vS.y) * smoothstep(1.0, 0.84, vS.y), w);    // more thread on a slant, twice in the hems
  float bt = uBeatPhase, ph = floor(uBeat / 32.0), ty = mod(ph + floor(uViewSeed * 0.013), 4.0), own = 0.10 + 1.45 * vH1 * vH1;
  vec3 col = texelFetch(uSim, ivec2(3, 64), 0).rgb, white = vec3(1.0, 0.98, 0.95), L = vec3(0.0);
  // drawn light. Solid shapes of light stand in the room and show only where cloth cuts them: a tube, a row of walls, a square shaft that turns, a slope that crosses all layers
  vec2 q = P.xy - vec2(0.0, 3.0); float r = length(q), sf = 0.012 + gPx + 0.10 * smoothstep(5.0, 1.0, dist), m = 0.0, e = 9.0, d;
  if (ty < 0.5) { float R = 2.25 + 0.55 * sin(z * 0.35 - bt * PI * 0.25); d = abs(r - R + 0.28) - 0.28; }
  else if (ty < 1.5) { float X = P.x + 0.22 * z + bt * 0.12; d = abs((fract(X / 2.6) - 0.5) * 2.6) - 0.26; }
  else if (ty < 2.5) { vec2 a = abs(rot(z * 0.055 + bt * 0.05) * q); d = abs(max(a.x, a.y) - 2.15) - 0.24; }
  else { float Y = P.y - 3.2 - 3.4 * sin(z * 0.17 - bt * PI * 0.125); d = abs(Y) - 0.42; }
  if (run > 0.05) d = min(d, abs(r - 5.0 * fract(bt * 0.25 - z / 21.0)) - 0.16 * run + 0.4 * (1.0 - run));                                                      // in a drop rings fly out of the far end as well
  if (w > 0.02) { float zz = P.z + S0.x * 0.35, sp = fract(zz / 7.8 + atan(q.y, q.x) / (2.0 * PI)), dt = (abs(sp - 0.5) - 0.085) * 7.8; d = mix(d, dt, smoothstep(0.25, 0.6, w)); }      // in the tunnel the light itself is a spiral, and the flight runs along it
  m = smoothstep(sf, -sf, d); e = line(d, 0.014);
  vec3 lp = normalize(vec3(-3.0, 7.0, z - 6.0) - P); float fp0 = abs(dot(N, lp)), body = 0.18 + 1.25 * fp0 * fp0;                                    // the projector hangs high in front, so every fold has a light and a dark flank
  // on the beat everything lights a little and a front of light runs through the cloth together with the push of air of the bass drum. In the roll before a drop only that front still flashes
  vec4 S2 = texelFetch(uSim, ivec2(2, 64), 0), LA = texelFetch(uSim, ivec2(4, 64), 0) * S2.z, S5 = texelFetch(uSim, ivec2(5, 64), 0); float ro = smoothstep(0.15, 0.4, uBuild), hit = 1.0 - ro, fl = mix(S2.z, S2.y, ro), gu = gust(S5.x, vec3(P.xy, z), min(uKickAge, 3.0)), front = exp(-gu * gu) * smoothstep(0.7, 0.3, uKickAge) * uDrums;
  float bp = mod(uBeat, 32.0) + uPhase, env = mix(smoothstep(0.0, 2.0, bp) * smoothstep(32.0, 30.0, bp), 1.0, uDrums), one = vC2.y, lamp = (0.20 + (0.7 + 0.3 * run) * LA.x * hit + 0.40 * fl + (1.0 + 0.5 * run) * front + 0.9 * uBuild + 0.10 * run) * env * (1.0 - one) * (1.0 - hold * (1.0 - w));
  vec3 deep = col * col * 0.9;      // what stays in the shadow of a fold is the colour, not grey
  L += (mix(deep, white, smoothstep(0.15, 0.95, body)) * m * (1.6 - 1.05 * w) * (0.12 + body) + white * e * (0.6 + 0.8 * uHat * uDrums) * (1.0 - 0.6 * w) + deep * 0.30 * exp(-max(d, 0.0) * 1.6) * body) * lamp * live;
  L += mix(deep, col, 0.5) * own * front * (0.25 + 1.1 * body) * 0.55 * live * (1.0 - 0.6 * slow) * (1.0 - 0.35 * w);
  if (uView > 0.5 && uView < 1.5) L += deep * w * live * (0.04 + 0.42 * body * body) * (0.35 + 0.5 * uBuild + 0.35 * fl);
  // lamps far out on both sides rake across the folds, one from above, one straight behind everything
  vec3 l1 = vec3(-9.0, 3.5, z + 4.0) - P, l2 = vec3(9.0, 3.5, z - 3.0) - P; float k1 = dot(l1, l1), k2 = dot(l2, l2); l1 /= sqrt(k1); l2 /= sqrt(k2);
  float f1 = abs(dot(N, l1)), f2 = abs(dot(N, l2)); f1 *= f1 * f1; f2 *= f2 * f2; float cut = 1.0 / (1.0 + 4.0 * w);
  L += own * cut * (white * f1 * 20.0 / (14.0 + k1) * (LA.y * hit * 2.0 + fl * 0.30) + mix(white, col, 0.6) * f2 * 20.0 / (14.0 + k2) * (LA.z * hit * 2.0 + fl * 0.30));
  L += mix(white, col, 0.7) * exp(-y * 0.40) * smoothstep(0.0, 2.5, y) * LA.w * hit * 0.8 * (0.25 + 0.75 * abs(N.x)) * cut;
  vec3 sun = vec3(0.0, 3.2, 44.0) - P; float mu = max(dot(normalize(sun), -V), 0.0);
  L += mix(col, white, 0.35) * (pow(mu, 90.0) * 1.2 + pow(mu, 12.0) * 0.22) * (0.14 + 1.2 * S5.w * hit + 0.3 * fl + 0.3 * slow) * (1.0 - 0.8 * quiet) * cut;
  // what is always there: a breath of the soft colour, more on some lengths than on others
  L += col * own * (0.06 + 0.10 * slow + 0.05 * uLevel) * (0.10 + 1.5 * f2) * smoothstep(9.5, 1.0, P.y) * cut * (1.0 - 0.7 * quiet);
  L *= mix(1.0, 0.22, hold * (1.0 - w));
  // a long note: one ball of light in the cloth that swells as long as the note stands
  if (hold > 0.01 && w < 0.9) { vec3 hc = uView < 0.5 ? vec3(0.0, 3.3, 11.0) : uView < 1.5 ? vec3(0.4, 3.6, 9.6) : uView < 2.5 ? vec3(0.0, 5.6, 6.5) : vec3(0.2, 2.9, 14.0); if (one > 0.5) hc = vec3(0.0, 3.6, uView > 2.5 ? 13.0 : 7.0);
    float R = 0.9 + 2.5 * (1.0 - exp(-S5.z / 3.5)) + 0.10 * sin(uTime * 1.3), sd = length((P - hc) * vec3(1.0, 1.0, 0.8)) - R; L += (white * smoothstep(0.05 + gPx, -0.05 - gPx, sd) * (0.25 + 0.8 * body) * (0.55 + 0.6 * exp(sd * 1.6)) + col * 0.35 * exp(-max(sd, 0.0) * 1.1)) * hold * (1.0 - w) * 1.25; }
  // a slow song: the one sheet, lit from the side and through its middle, breathes once in 16 beats
  if (one > 0.01) { float br = 0.5 + 0.5 * sin(uBeatPhase * PI * 0.125), mid = exp(-dot(P.xy - vec2(0.0, 3.4), P.xy - vec2(0.0, 3.4)) / mix(5.0, 16.0, br)); L *= 1.0 - one * 0.85; if (vA.z > 0.5) L += one * slow * live * (1.0 - 0.7 * hold) * (0.45 + 0.75 * br + 0.8 * fl) * (white * (0.10 + 1.6 * f1) * (0.12 + mid) + col * (0.16 + 1.2 * f2) * (0.35 + 0.65 * mid)); }
  // somebody made of light walks from the far end to us, once every 32 beats, and stays for a moment on the cloth already passed
  float wk = (mod(uBeat, 32.0) + uPhase) / 32.0, zf = mix(33.0, -1.0, wk), dz = z - zf, on = exp(-dz * dz / 1.7) + (dz < 0.0 ? 0.0 : 0.16 * exp(-dz / 4.0));
  on *= 1.0 - one; if (quiet > 0.01 && vA.z > 0.5) on = max(on, one * quiet);
  if (on > 0.01 && w < 0.6) { vec2 fp = (P.xy - vec2(0.35, 0.05)) / 1.7; float sd = walker(fp, bt, live) * 1.7, in1 = smoothstep(0.02 + gPx, -0.02 - gPx, sd);
    L *= 1.0 - 0.7 * on * smoothstep(0.5, 0.0, sd); L += (white * in1 * (0.35 + 1.0 * body) + col * exp(-max(sd, 0.0) * 6.0) * 0.25) * on * 1.5 * (1.0 - w * 1.6) * mix(1.0, 0.22, quiet) * (1.0 - run) * (1.0 - hold * 0.7); }
  float air = exp(-dist * 0.034), far = smoothstep(12.2 * SP, 9.0 * SP, z), near = uView > 2.5 ? mix(smoothstep(6.0, 9.0, dist), smoothstep(0.3, 3.2, dist), w) : smoothstep(0.3, 3.2, dist), flo = vI.w > 0.0 ? 1.0 : 0.34 * exp(-max(P.y, 0.0) * 0.45) * (uView > 0.5 && uView < 1.5 ? 1.0 : 1.0 - w); if (uView > 0.5 && uView < 1.5) near *= mix(1.0, smoothstep(-2.6, -0.6, z) * (0.42 + 1.1 * smoothstep(14.0, 1.0, z)), w); near *= uView > 2.5 ? mix(0.58, 0.75, w) : mix(0.78 + 0.22 * run, 1.0, max(w, vC2.y)); if (uView > 2.5 && vA.z > 0.5) near = mix(near, 1.0, vC2.y);
  oCol = vec4(L * th * air * far * near * flo * 1.7, 0.0);
}
