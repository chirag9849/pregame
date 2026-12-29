
vec4 S(int i) { return texelFetch(uSim, ivec2(i, 0), 0); }
// The winding way of the flight (view 1), sideways from the straight line, z metres ahead.
vec3 way(float z) { float T = S(0).x; return S(3).xyz * 2.0 * (sin((z + T) * 0.085) - sin(T * 0.085) - z * 0.085 * cos(T * 0.085) * exp(-z * 0.1)) + S(4).xyz * 1.2 * (sin((z + T) * 0.06 + 1.0) - sin(T * 0.06 + 1.0)); }
// The light in the room at p: rgb. The same lines are in points.vert and scene.frag.
vec3 field(vec3 p) {
  vec4 a = S(0), m = S(8), o = S(5); vec3 d = p - o.xyz, R = S(3).xyz, F = S(2).xyz; float r = length(d), sx = dot(d, R), sz = dot(d, F);
  float wob = 3.5 * sin(p.y * 0.33 + p.z * 0.21 + uTime * 0.13) + 2.0 * sin(p.x * 0.4 - p.z * 0.17), at = mix(-46.0, 46.0, a.y) , e = (at - sx - 0.5 * sz + wob);
  vec3 cA = S(6).rgb, cB = S(7).rgb, c = mix(cA, cB, smoothstep(-1.5, 1.5, e)), cC = mix(c, cB, smoothstep(0.0, 0.2, a.y));   // cC: the other colour, without a jump when the front starts again
  float cl = noise(p * vec3(0.13, 0.17, 0.13) + vec3(0.0, -m.z * 0.7, m.z * 0.5)); cl = smoothstep(0.50, 0.82, cl);
  float party = 1.0 - uSlow, swell = uSlow * (0.5 + 0.5 * sin(uBeatPhase * PI / 8.0 - r * 0.22));
  float L = cl * (0.05 + 0.30 * m.x + 0.10 * uLevel) * (1.0 - 0.75 * uQuiet) + 0.55 * swell * (0.3 + cl);
  vec3 q = c * L; float hit = m.w * (1.0 - uSlow);
  q *= mix(1.0, 0.35 + 1.25 * m.w, (1.0 - uSlow) * uDrums * (1.0 - 0.6 * uBuild));   // between the beats the standing light sinks
  // lamp groups are places in the room
  float mid = exp(-r * r / 26.0), lamp = (1.0 - 0.65 * uBuild) * (1.0 - 0.6 * uSlow) * (1.0 - 0.88 * max(uDrop, smoothstep(9.0, 5.0, uDropAge)));   // builds, slow songs and the strobe of the drop must not flicker
  q += mix(c, vec3(1.0, 0.62, 0.30), 0.5) * mid * (uStage * lamp * 1.2 + hit * 0.9);
  q += c * smoothstep(1.5, 5.0, d.y) * uTop * lamp * 0.35;
  q += c * smoothstep(2.0, 9.0, -sx) * uLeft * lamp * 0.7 + cC * smoothstep(2.0, 9.0, sx) * uRight * lamp * 0.7;
  q += cC * smoothstep(3.0, 11.0, sz) * uBack * lamp * 0.7;
  vec3 pd = normalize(hash3(uStreakSeed + 3.0) - 0.5); q += mix(c, vec3(1.0, 0.8, 0.6), 0.4) * pow(0.5 + 0.5 * cos((dot(p, pd) - uTime * 5.0) * 0.55), 14.0) * uStreak * lamp * 1.1;
  // the shells of the kick
  float sh = 0.0; for (int i = 9; i < 14; i++) { vec4 s = S(i); float w = 0.9 + 0.06 * s.x; sh += s.y * exp(-0.05 * s.x) * exp(-(r - s.x) * (r - s.x) / (w * w)); }
  q += mix(c, vec3(1.0, 0.72, 0.45), 0.35) * sh * mix(1.7, 0.45, uSlow) * (1.0 - uQuiet);
  // a held note lights the edge of the colour front
  q += mix(cC, vec3(1.0, 0.8, 0.6), 0.35) * exp(-e * e / 9.0) * m.y * 1.5;
  q += mix(c, vec3(1.0, 0.62, 0.30), 0.4) * m.y * (0.11 + 0.32 * exp(-r * r / 160.0));   // and the whole room swells with it
  // build: light rises like water and turns white, then everything goes out from the rim to the heart
  float rise = smoothstep(0.05, 0.7, uBuild) * 15.0; q += mix(c, vec3(1.0, 0.78, 0.55), uBuild) * smoothstep(1.6, 0.0, abs(p.y - rise)) * 1.6 * step(0.03, uBuild); q = mix(q, vec3(1.0, 0.74, 0.5) * lum(q) * 1.6, 0.8 * uBuild * smoothstep(rise + 1.0, rise - 1.0, p.y));
  q *= smoothstep(-3.0, 3.0, mix(48.0, -4.0, o.w) - r);
  // drop: the fire runs out from the one lantern
  float fw = uDropAge * 34.0 - r; if (uDropAge < 6.0) { q *= smoothstep(-0.5, 0.5, fw); q += (mix(vec3(1.0, 0.70, 0.42), c, smoothstep(0.0, 6.0, fw)) * 1.6 * exp(-max(fw, 0.0) * 0.26) + c * 0.50 * exp(-uDropAge * 0.6)) * smoothstep(-0.5, 0.5, fw); }
  q *= 1.0 - 0.62 * S(14).z;   // while the spiral turns the rest stands back
  return q * mix(1.0, 0.55, uSlow);
}
out vec4 vC; out vec3 vS;
const int NX = 48, NZ = 48, NY = 32, N = NX * NZ * NY; const float W = 60.0;
// where the strands of this view begin and end
vec2 span(vec2 x) {
  vec4 m = S(8); float w = sin(x.x * 0.31 + m.z * 1.3) * cos(x.y * 0.27 - m.z * 1.1), b = 0.5 + 0.9 * uBass * (1.0 - uSlow);
  if (uView < 0.5) { float k = x.x / 5.2; return vec2(0.7 + 7.2 * exp(-k * k * k * k) + 0.7 * w * b, 14.0); }
  if (uView < 1.5) return vec2(0.8 + 1.2 * w, 13.5);
  if (uView < 2.5) { vec2 k = (x - S(1).xz) / 4.2; return vec2(1.5 + 5.5 * exp(-dot(k, k)) + 1.0 * w * b, 17.0); }
  float h = 6.0 + 1.3 * w * (0.7 + b) + 1.7 * sin(x.x * 0.13 - x.y * 0.17 + m.z * 0.9); return vec2(h - 1.0, h);
}
// One lantern of the spiral after the drop: h 0..1 along the string, k = which of the three strings.
vec3 wind(float h, float k, vec3 j) {
  vec3 cam = S(1).xyz, o = S(5).xyz; float T = S(0).x, t = k * 2.0 * PI / 3.0 - S(14).w;
  if (uView > 0.5 && uView < 1.5) { float z = mod(h * 40.0 - T, 40.0); t += (z + T) * 0.42; return cam + S(2).xyz * z + way(z) + (S(3).xyz * cos(t) + S(4).xyz * sin(t)) * 3.1 + j; }
  float r, y; h = pow(h, 0.7);
  if (uView < 0.5) { r = 2.0 + 6.5 * h * h; y = 0.4 + 11.5 * h; t += h * 11.0; } else if (uView < 2.5) { r = 4.6; y = 1.5 + 17.0 * h; t += h * 14.0; } else { r = 1.0 + 12.0 * h; y = 6.6 + 6.0 * exp(-r * 0.28); t += 2.6 * log(r); }
  return vec3(o.x + cos(t) * r, y, o.z + sin(t) * r) + j;
}
void main() {
  int id = gl_VertexID; bool ring = false, one = id == 2 * N, mir = id >= N; if (mir) id -= N; vec4 cam = S(1), o = S(5); vec3 F = S(2).xyz, c, p; float s = hash(float(gl_VertexID % N) * 0.0137 + 1.7);
  if (one) { p = o.xyz; c = vec3(1.0, 0.50, 0.17) * o.w * (5.0 + 3.0 * uFlash); mir = false; s = 0.5; }
  else if (id < 360 && uView > 0.5 && uView < 1.5) {   // the gates of the flight: three open rings of lanterns, the next, one waiting, one far off
    int n = id / 120, e = id % 120; bool big = e < 48; float z = (float(n + 1) - fract(S(0).x / 12.5)) * 12.5, t = (big ? float(e) / 48.0 : float(e - 48) / 72.0) * 2.0 * PI + (big ? 0.05 : -0.08) * uTime, rr = big ? 2.25 : 2.62 + 0.10 * sin(t * 12.0 + uTime); s = big ? 1.0 : 0.0;
    p = cam.xyz + F * (z + (big ? 0.0 : 0.2)) + way(z) + (S(3).xyz * cos(t) + S(4).xyz * sin(t)) * rr;
    c = (big ? 1.5 : 0.8) * (big ? vec3(1.0, 0.56, 0.22) : mix(S(6).rgb, S(7).rgb, S(0).y)) * (0.35 + 1.0 * smoothstep(26.0, 3.0, z) + 0.9 * S(8).w * (1.0 - uSlow)) * (1.0 - o.w) * (1.0 - 0.75 * uQuiet) * mix(1.0, 0.6, uSlow); ring = true; }
  else {
    ivec3 g = ivec3(id % NX, (id / NX) % NZ, id / (NX * NZ)); vec2 at = cam.xz + normalize(F.xz + 1e-4) * (abs(F.y) > 0.9 ? 0.0 : 23.0), st = vec2(W / float(NX));
    vec2 cell = vec2(g.xy) + vec2(NX, NZ) * floor((at / st - vec2(g.xy)) / vec2(NX, NZ) + 0.5); vec2 h = hash2(cell + 7.0); p.xz = (cell + 0.5 + 0.62 * (h - 0.5)) * st;
    if (uView > 2.5) p.xz += (hash2(cell + float(g.z) * 5.7) - 0.5) * st * 2.0;
    vec2 sp = span(p.xz); float k = (float(g.z) + 0.8 * hash(cell * 1.7 + float(g.z) * 3.1)) / float(NY); p.y = mix(sp.x, sp.y, k); s = hash(cell + float(g.z) * 17.3);
    p.xz += 0.10 * (14.0 - p.y) * 0.12 * vec2(sin(uTime * 0.7 + cell.x * 0.5), cos(uTime * 0.6 + cell.y * 0.4)) * (1.0 + 3.0 * uBuild);
    vec3 d = p - o.xyz; float r = length(d); c = field(p);
    float gl = 0.7 + 0.6 * s, fl = 0.9 + 0.1 * sin(uTime * (3.0 + 5.0 * s) + s * 50.0); c *= gl * fl;
    // a slow song: only one lantern in eight, warm, each breathing over four bars; a held note wakes the others
    c = mix(c, mix(c, vec3(1.0, 0.52, 0.20) * (lum(c) + 0.05), 0.7) * (s > 0.88 ? 3.4 * (0.6 + 0.4 * sin(uBeatPhase * PI / 8.0 + s * 260.0)) : 0.10), uSlow * (1.0 - 0.75 * S(8).y)); c *= 1.0 - 0.85 * uQuiet;
    c += vec3(0.004, 0.012, 0.045) * (1.0 - o.w) * (1.0 - 0.6 * uQuiet) * (1.0 - 0.45 * uSlow) + vec3(1.0, 0.8, 0.6) * step(0.98, hash(s * 91.0 + floor(uBeat * 2.0))) * uHat * 1.2 * (1.0 - o.w) * (1.0 - uSlow);
    c += vec3(1.0, 0.33, 0.07) * smoothstep(0.965, 0.99, s) * uQuiet * (0.55 + 0.45 * sin(uTime * 0.7 + s * 900.0)) * 1.1;
    for (int i = 9; i < 14; i++) { vec4 q = S(i); float x = (r - q.x) / 1.6; p += d / r * 0.45 * q.y * exp(-x * x) * (1.0 - uSlow); }
    float t = uDropAge - r / 34.0; if (t > 0.0 && t < 5.0) { vec3 k3 = hash3(s * 917.0) - 0.5; p += (d / r + 0.9 * k3) * (3.5 + 6.0 * s) * exp(-1.5 * t) * sin(3.1 * t); p.y = max(p.y, 0.15); }
  }
  if (uView > 0.5 && uView < 1.5 && !one && !ring) {   // the flight goes through a winding tunnel cut into the lattice
    vec3 e = p - cam.xyz; float z = dot(e, F), zz = max(z, 0.0); vec3 ax = way(zz);
    vec3 k = e - F * z - ax; float w = length(k) + 1e-3, n = pow(pow(w, 4.0) + 60.0 + 25.0 * uBass * (1.0 - uSlow), 0.25); p += k * (n / w - 1.0); c *= 0.40 + 1.3 * exp(-(n - 2.9) * (n - 2.9) * 0.5); }
  float sp = S(14).z, s2 = hash(s * 313.7 + 0.31); if (sp > 0.0 && !one && !ring && s2 < 0.16) {   // after the drop one lantern in six climbs onto three strings that wind up and turn on the beat
    float h = hash(s * 771.3 + 2.0), k = floor(s2 / 0.16 * 3.0), u = smoothstep(0.0, 1.0, sp * 1.6 - 0.6 * h), run = pow(0.5 + 0.5 * cos(2.0 * PI * (h * 3.0 - uBeatPhase * 0.5)), 4.0);
    if (mir && uView > 2.5) c *= 1.0 - u; p = mix(p, wind(h, k, (hash3(s * 517.0) - 0.5) * 0.35), u); vec3 sc = k < 0.5 ? vec3(1.0, 0.50, 0.16) : k < 1.5 ? mix(S(6).rgb, S(7).rgb, S(0).y) : vec3(1.0, 0.74, 0.50);
    if (!mir || uView < 2.5) c = mix(c, sc * (0.30 + 0.80 * run + 0.30 * S(8).w) * (0.55 + 0.45 * S(8).x), u); }
  if (mir) { p.y = -p.y; p.x += 0.05 * sin(p.z * 3.0 + p.x + uTime * 1.3); c *= 0.42; }
  vec3 e = p - cam.xyz; float z = dot(e, F), f = cam.w * 1.7; vec2 a = vec2(uRes.y / uRes.x, 1.0); gl_Position = vec4(vec2(dot(e, S(3).xyz), dot(e, S(4).xyz)) * f * a, 0.0, z);
  float px = 0.5 * uRes.y * f / max(z, 0.1), rad = (one ? 0.13 : 0.075 + 0.03 * s) * px, coc = min(abs(1.0 / max(z, 0.4) - 1.0 / S(2).w) * 95.0 * uRes.y / 1080.0, 80.0);
  float R = sqrt(rad * rad + coc * coc), full = max(R, 0.9); c *= mix(1.0, rad * rad / (full * full), 0.86) * exp(-max(z, 0.0) * 0.038) * smoothstep(0.5, 1.4, z) * smoothstep(52.0, 40.0, z);
  float blur = smoothstep(0.6, 1.6, coc / rad); vS = vec3(blur, mir ? 1.0 : 0.0, rad); vC = vec4(c, z); gl_PointSize = 2.0 * full * mix(3.0, 1.08, blur) * (mir ? 1.5 : 1.0);
  if (z < 0.5 || lum(c) < 0.0006) gl_Position = vec4(9.0, 9.0, 9.0, 1.0);
}
