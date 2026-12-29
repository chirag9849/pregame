// The head is carved here, once a frame, into a map of how far the skin is from the middle of the head in every direction (one half, the other is its mirror).
// r = distance, g = what it is (0 skin, -1 eye ball, 1 lips, up to 0.5 eyebrows), ba = slope of the skin. The scene and the points only read this map, so the face may be as fine as we like.
// Row 0 keeps a few slow numbers (see STATE).
in vec2 vUv; out vec4 oCol;
float smin(float a, float b, float k) { float h = max(k - abs(a - b), 0.0) / k; return min(a, b) - h * h * k * 0.25; }
float smax(float a, float b, float k) { return -smin(-a, -b, k); }
float ell(vec3 p, vec3 r) { float a = length(p / r), b = length(p / (r * r)); return a * (a - 1.0) / max(b, 1e-4); }
float cone(vec3 p, vec3 a, vec3 b, float ra, float rb) { vec3 d = b - a; float h = clamp(dot(p - a, d) / dot(d, d), 0.0, 1.0); return length(p - a - h * d) - mix(ra, rb, h); }
float gau(float x, float w) { x /= w; return exp(-x * x); }
float eyeOpen, mouth, sing;
float mat;
float head(vec3 p) {
  p.x = abs(p.x); mat = 0.0; float jaw = 0.090 * sing, below = p.y + 0.55; vec3 p0 = p; p.y += jaw * smoothstep(0.02, -0.10 - jaw, below) * smoothstep(-0.25, 0.25, p.z);   // singing: the jaw goes down and takes the chin along
  vec3 b3 = vec3(sqrt(p.x * p.x + 0.012), p.yz);   // b3: the wide forms meet softly in the middle
  float d = ell(p - vec3(0.0, 0.40, -0.12), vec3(0.70, 0.88, 0.93));                                  // skull
  d = smin(d, ell(p - vec3(0.0, -0.10, 0.20), vec3(0.59, 0.86, 0.61)), 0.30);                         // face
  d = smin(d, cone(b3, vec3(0.42, -0.27, 0.02), vec3(0.07, -0.86, 0.58), 0.13, 0.11), 0.26);            // jaw line
  d = smin(d, ell(p - vec3(0.40, 0.02, -0.03), vec3(0.235, 0.52, 0.48)), 0.20);                             // side of the head
  d = smin(d, ell(p - vec3(0.0, -0.86, 0.68), vec3(0.15, 0.11, 0.15)), 0.24);                          // chin
  d = smin(d, ell(b3 - vec3(0.38, -0.05, 0.47), vec3(0.21, 0.15, 0.25)), 0.22);                         // cheek bone
  d = smin(d, ell(b3 - vec3(0.28, -0.36, 0.44), vec3(0.22, 0.24, 0.26)), 0.20);                         // cheek
  d = smin(d, ell(p - vec3(0.0, -0.50, 0.52), vec3(0.30, 0.24, 0.33)), 0.18);                          // over the teeth
  d = smax(d, -ell(p - vec3(0.27, 0.135, 0.93), vec3(0.20, 0.105, 0.20)), 0.16);                       // eye sockets
  d = smin(d, cone(b3, vec3(0.16, 0.32, 0.72), vec3(0.44, 0.33, 0.50), 0.03, 0.03), 0.24);              // brow
  // nose
  float n = cone(p, vec3(0.0, 0.27, 0.755), vec3(0.0, -0.165, 0.965), 0.046, 0.052);
  n = smin(n, length(p - vec3(0.0, -0.175, 0.975)) - 0.068, 0.07);
  n = smin(n, ell(p - vec3(0.080, -0.212, 0.875), vec3(0.046, 0.050, 0.085)), 0.07);
  d = smin(d, n, 0.13);
  d = smax(d, -ell(p - vec3(0.044, -0.268, 0.925), vec3(0.024, 0.022, 0.046)), 0.03);
  // lips, as a swelling of the skin
  p = p0; float s = p.x / (0.222 - 0.030 * sing), e = max(1.0 - s * s, 0.0), ym = -0.540 + 0.010 * s * s + 0.007 * gau(s - 0.30, 0.22) - 0.006 * gau(s, 0.16);
  float up = 0.068 * pow(e, 0.75) * (1.0 - 0.20 * gau(s, 0.17)), lo = 0.084 * pow(e, 0.60), front = smoothstep(0.45, 0.6, p.z);
  float gap = mouth * 0.05 * e + 0.115 * sing * pow(e, 0.7), y = p.y - ym, tu = y / max(up, 1e-3), tl = -(y + gap) / max(lo, 1e-3);
  if (front > 0.0) {
    if (sing > 0.02 && s < 1.0) { float hollow = smoothstep(0.0, 0.03, -y) * smoothstep(0.0, 0.03, y + gap); d += front * 0.13 * hollow; }
    float b = 0.0;
    if (tu > 0.0) b = 0.042 * sqrt(e) * smoothstep(-0.12, 0.42, tu) * smoothstep(1.35, 0.25, tu);
    if (tl > 0.0) b = 0.050 * sqrt(e) * smoothstep(-0.12, 0.48, tl) * smoothstep(1.40, 0.35, tl);
    d -= b * front; d += front * 0.014 * gau(y + 0.004, 0.014) * smoothstep(1.12, 0.9, s);
    d += front * 0.007 * gau(p.x, 0.034) * smoothstep(-0.46, -0.42, p.y) * smoothstep(-0.29, -0.34, p.y);          // the groove under the nose
    d -= front * 0.004 * gau(p.x - 0.052, 0.026) * smoothstep(-0.47, -0.42, p.y) * smoothstep(-0.30, -0.36, p.y);
    d += front * 0.007 * gau(length(vec2((p.x - 0.235) / 1.2, p.y + 0.535)), 0.032);                                 // corners
    if (s < 1.0) { if (tu > 0.0 && tu < 1.0) mat = 1.0; if (tl > 0.0 && tl < 1.0) mat = 1.0; }
  }
  // eyes
  vec3 q = p - vec3(0.283, 0.125, 0.600); float w = 0.150, t = q.x / w, a = max(1.0 - t * t, 0.0), tilt = 0.016 * t;
  float lowY = -0.040 * pow(a, 0.8) + tilt - 0.008, topY = 0.066 * pow(a, 0.62) + tilt - 0.008, edge = mix(lowY, topY, eyeOpen);
  float r = length(q), lid = r - 0.170, ball = r - 0.151;
  float in1 = smoothstep(0.004, -0.004, q.y - edge) * smoothstep(-0.004, 0.004, q.y - lowY) * step(abs(t), 1.0) * smoothstep(0.02, 0.10, eyeOpen);
  lid += 0.010 * gau(q.y - edge, 0.007) * smoothstep(1.10, 0.85, abs(t));                                          // lash line
  lid -= 0.006 * gau(q.y - edge - 0.016, 0.012) * smoothstep(1.0, 0.6, abs(t));
  float lids = smin(d, lid, 0.055);
  float fold = topY + 0.030 + 0.012 * a; lids += 0.012 * gau(q.y - fold, 0.012) * smoothstep(1.25, 0.6, abs(t)) * smoothstep(0.3, 0.6, p.z);
  float bx = (p.x - 0.12) / 0.36, by = 0.325 + 0.085 * bx * (1.6 - 1.25 * bx * bx);                                       // eyebrows, only as a mark in g
  if (bx > -0.1 && bx < 1.1 && p.z > 0.3) mat = max(mat, 0.5 * gau(p.y - by, mix(0.026, 0.012, sat(bx))) * smoothstep(-0.1, 0.1, bx) * smoothstep(1.1, 0.8, bx));
  if (in1 > 0.5) mat = -1.0;
  d = mix(lids, ball, in1);
  return d;
}
// STATE, in row 0. 0: eyes open, morph 0..1, shape before, shape after (0 face, 1 hand, 2 planet, 3 two clapping hands). 1: turn, nod, section number, light behind the closed lids.
// 2: camera place, zoom. 3: camera aim, roll. 4: voice, afterglow of the drop, cloud of the build, how far the mouth is open. 5: last drop age, last drums, seconds in this shape, breath.
// 6: lamps flash, stage, left, right. 7: lamps top, back, streak, where the eyes look. 8: kicks so far, last kick age, how far the slices stand apart, height of the scan ring (9 = none).
// The lamps are the show's own, except in the first two seconds of a drop: there they come up once and sink slowly instead of blinking.
vec4 S(int i) { return texelFetch(uSim, ivec2(i, 0), 0); }
float ease(float a, float b, float rate) { return mix(a, b, 1.0 - exp(-uDt * rate)); }
vec4 state(int i) {
  vec4 a = S(0), b = S(1), e = S(4), f = S(5); bool cut = uViewAge < uDt * 1.5 || S(2).w == 0.0, drop = uDropAge < f.x - 0.05 && uDropAge < 0.5, high = uDrums > 0.5 && uDropAge < 34.0;
  float side = hash(uViewSeed) > 0.5 ? 1.0 : -1.0, sec = b.z; if (f.y > 0.5 && uDrums < 0.5) sec += 1.0;
  vec4 k = S(8); if (uKickAge < k.y - 0.02 || (uKickAge < uDt * 0.5 && k.y > 0.12)) k.x = mod(k.x + 1.0, 4096.0); k.y = uKickAge;
  float dance = uDrums * (1.0 - uSlow), four = mod(k.x, 4.0);
  k.z = dance * (mod(floor(k.x / 8.0), 2.0) > 0.5 || four > 2.5 ? 1.0 : 0.0) * smoothstep(0.0, 0.03, uKickAge + uDt) * smoothstep(0.30, 0.09, uKickAge) * (high ? 0.5 : 1.0);
  k.w = dance > 0.5 && uKickAge < 0.36 ? mix(-1.45, 1.50, pow(sat(uKickAge / 0.36), 0.8)) : 9.0;
  float keep = exp(-uDt * mix(0.8, 60.0, smoothstep(1.9, 2.8, uDropAge))) * step(0.02, uDropAge);
  // which shape
  float want = 0.0, clock = floor(uBeat / 32.0);
  if (uDrums < 0.5 && uQuiet < 0.5 && uDropAge < 900.0 && uDropAge > 4.0) want = 1.0 + mod(sec + 2.0, 3.0);
  if (uSlow > 0.5 && uQuiet < 0.5) { want = mod(clock, 4.0); want = want == 1.0 ? 2.0 : want == 3.0 ? 1.0 : 0.0; }
  if (uView > 2.5) want = uDrums > 0.5 || uSlow > 0.5 ? 3.0 : want == 0.0 ? 3.0 : want;
  if (drop || (high && uDropAge < 16.0)) want = 0.0;   // every drop opens the eyes, from the floor too; the hands come back later
  if (cut) { a.y = 1.0; a.z = a.w = want; f.z = 0.0; } else if (a.y >= 1.0 && want != a.w) { a.z = a.w; a.w = want; a.y = 0.0; f.z = 0.0; }
  a.y = min(a.y + uDt / (drop || high ? 0.38 : 4.5), 1.0); f.z += uDt;
  float bar = floor(uBeatPhase / 4.0), shut = smoothstep(0.075, 0.03, abs(fract(uBeatPhase / 4.0) - 0.62)) * step(0.45, hash(bar * 0.71)) * step(3.0, uDropAge), open = high ? 1.0 - 0.9 * shut : 0.0;
  a.x = ease(a.x, open, open > a.x ? 9.0 : high ? 14.0 : 0.9);
  b.w = ease(b.w, uBuild * uBuild, 6.0);
  float w = uTime * 0.11 + uViewSeed, yaw = side * (0.50 + 0.22 * sin(w)), nod = 0.03 * sin(uTime * 0.23) + 0.018 * uEnergy * (1.0 - uSlow) * cos(uBeatPhase * PI);
  if (uView > 0.5) yaw = side * (1.32 + 0.12 * sin(w)); if (uView > 1.5) yaw = side * (0.46 + 0.10 * sin(w)); if (uView > 2.5) yaw = side * 0.35 * sin(w * 0.6);
  if (dance > 0.5 && !high) { if (uView < 0.5) yaw = side * (0.24 + 0.17 * four); else if (uView < 1.5) yaw = side * (1.02 + 0.13 * four); else if (uView < 2.5) yaw = side * (0.34 + 0.09 * four); }   // one clear step on every kick, and on the one the whole way back
  if (high && uView < 0.5) yaw = side * 0.16 * sin(uTime * 0.21); if (dance > 0.5) nod += 0.05 * exp(-uKickAge * 7.0);
  if (cut) { b.x = yaw; b.y = nod; } b.x = ease(b.x, yaw, high ? 5.0 : dance > 0.5 ? 15.0 : 0.8); b.y = ease(b.y, nod, dance > 0.5 ? 18.0 : 6.0); b.z = sec;
  e.x = ease(e.x, max(uMid * (1.0 - uQuiet), uHoldLead), 14.0); e.y = max(e.y * exp(-uDt * 0.35), smoothstep(0.6, 0.0, uDropAge)); e.z = ease(e.z, smoothstep(0.02, 0.30, uBuild) * (1.0 - smoothstep(0.55, 0.92, uBuild)) * (1.0 - uSlow) * (uView > 1.5 && uView < 2.5 ? 0.45 : 1.0), 5.0);   // close by, half a cloud is enough
  e.w = ease(e.w, high || uDropAge < 60.0 && uHoldLead > 0.2 ? smoothstep(0.12, 0.62, max(uMid, 0.9 * uHoldLead)) * (1.0 - uQuiet) * smoothstep(0.5, 1.5, uDropAge) : 0.0, 13.0);   // after the drop it sings
  f.x = uDropAge; f.y = uDrums; f.w = sin(uTime * 1.05);
  // cameras. The head is 2.3 high and stands for 16 m; the floor is at -2.2.
  float push = min(uViewAge, 40.0) * 0.012, gone = a.w > 0.5 ? smoothstep(0.0, 1.0, a.y) : 0.0; vec4 c = vec4(side * 0.5 * sin(uTime * 0.05), -2.04, 6.2 - push, 0.283), t = vec4(0.0, -0.36, 0.0, 0.0);
  if (uView > 0.5) { c = vec4(-side * 0.5, -2.02, 5.6 - push, 0.290); t = vec4(side * 0.45, -0.32, 0.0, 0.0); }
  if (uView > 1.5) { c = vec4(side * 0.5, -0.35, 4.0 - push, 0.155); t = vec4(side * 0.12, 0.04, 0.5, 0.05 * side); if (a.w > 0.5) { c = vec4(side * 1.6, -1.5, 3.6 - push, 0.34); t = vec4(0.0, 0.0, 0.0, 0.0); } }
  if (uView > 2.5) { c = vec4(side * 0.9, -1.98, 4.6 - push, 0.375); t = vec4(side * 0.12, -0.42, 0.0, -0.02 * side); }
  c.w *= 1.0 - 0.10 * b.w + 0.10 * exp(-uDropAge * 2.5) - 0.012 * uKick * (1.0 - uSlow);
  if (i == 6) return max(vec4(uFlash, uStage, uLeft, uRight), S(6) * keep); if (i == 7) return vec4(max(vec3(uTop, uBack, uStreak), S(7).xyz * keep), 0.20 * sin(uTime * 0.55) * smoothstep(1.0, 3.0, uDropAge)); if (i == 8) return k;
  return i == 0 ? a : i == 1 ? b : i == 2 ? c : i == 3 ? t : i == 4 ? e : f;
}
vec3 dirOf(vec2 uv) { float u = uv.x, th = PI * (0.45 * u + 0.55 * u * u), ph = mix(-1.35, 1.5, uv.y); return vec3(sin(th) * cos(ph), sin(ph), cos(th) * cos(ph)); }
void main() {
  vec2 px = gl_FragCoord.xy - 0.5; if (px.y < 1.0) { oCol = px.x < 9.0 ? state(int(px.x)) : vec4(0.0); return; }
  eyeOpen = S(0).x; mouth = 0.55 * S(4).x; sing = S(4).w;
  vec3 D = dirOf(vUv), C = vec3(0.0, 0.1, 0.0); vec4 old = texelFetch(uSim, ivec2(px), 0); float R = old.r;
  int n = R < 0.3 ? 40 : 6; R = n > 9 ? 1.6 : R + 0.03; for (int i = 0; i < n; i++) R = clamp(R - 0.7 * head(C + D * R), 0.35, 1.7);
  vec3 P = C + D * R; float m; head(P); m = mat; const vec2 h = vec2(0.004, 0.0);
  vec3 g = normalize(vec3(head(P + h.xyy) - head(P - h.xyy), head(P + h.yxy) - head(P - h.yxy), head(P + h.yyx) - head(P - h.yyx)));
  vec3 T = normalize(vec3(D.z, 0.0, -D.x) + vec3(1e-5, 0, 0)), B = cross(D, T);
  oCol = vec4(R, m, dot(g, T), dot(g, B));
}
