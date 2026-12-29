// name: Gauze tunnel
// views: 4
// sim: 384 66
// points: 1677312
// mode: triangles
// Only what is behind the cloth is drawn here: the one lamp at the far end and its glow. The cloth itself is in points.vert and points.frag, its movement in sim.frag.
in vec2 vUv; out vec4 oCol; vec4 S0;
void camera(out vec3 C, out vec3 F, out vec3 R, out vec3 U, out float fo) {
  float t = uTime, r = uViewSeed; vec3 T; float roll = 0.0, w = S0.z;
  if (uView < 0.5) { C = vec3(0.7 * sin(t * 0.07 + r), 1.7 + 0.2 * sin(t * 0.05), 0.0); T = C + vec3(-0.10 * sin(t * 0.07 + r), 0.17, 1.0); fo = 1.25; }
  else if (uView < 1.5) { float yw = 1.08 + 0.10 * sin(t * 0.05 + r); C = vec3(-8.6, 2.0 + 0.4 * sin(t * 0.06), 5.0); T = C + vec3(sin(yw), 0.20, cos(yw)); fo = 1.35; }
  else if (uView < 2.5) { C = vec3(0.5 * sin(t * 0.06), 0.25, 0.5); T = C + vec3(0.12 * sin(t * 0.05), 0.80, 0.85); fo = 1.0; roll = 0.12 * sin(t * 0.07); }
  else { C = vec3(-2.6 + 0.8 * sin(t * 0.04 + r), 2.3, 0.0); T = vec3(0.3, 2.9, 14.0); fo = 3.0 - 1.7 * w; C = mix(C, vec3(1.7, 2.4, 0.0), w); T = mix(T, C + vec3(-0.62, 0.22, 1.0), w); }
  if (uView < 0.5) { C = mix(C, vec3(0.5 * sin(t * 0.3), 2.8, 0.0), w); T = mix(T, C + vec3(0.0, 0.05, 1.0), w); roll += 0.5 * w * sin(t * 0.4); }
  if (uView > 0.5 && uView < 1.5) {      // the tunnel from outside: three quarters in front of its mouth, slowly round it. A slow song or silence: in front of the one sheet
    float o = 0.62 + 0.16 * sin(t * 0.11 + r); C = mix(C, vec3(-13.6 * sin(o), 1.75, 2.6 - 13.6 * cos(o)), w); T = mix(T, vec3(-0.3, 4.1, 2.0), w); vec4 Q = texelFetch(uSim, ivec2(1, 64), 0); float k = max(Q.y, Q.w) * (1.0 - w); C = mix(C, vec3(-4.6, 1.9, -0.5), k); T = mix(T, vec3(-0.4, 3.3, 7.0), k); }
  F = normalize(T - C); R = normalize(vec3(F.z, 0.0, -F.x)); U = cross(F, R); vec2 q = vec2(cos(roll), sin(roll)); vec3 R1 = R * q.x + U * q.y; U = U * q.x - R * q.y; R = R1;
}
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
void main() {
  S0 = texelFetch(uSim, ivec2(0, 64), 0); vec4 S1 = texelFetch(uSim, ivec2(1, 64), 0); vec3 C, F, R, U; float fo; camera(C, F, R, U, fo); vec2 p = (vUv * 2.0 - 1.0) * vec2(uRes.x / uRes.y, 1.0) / fo; vec3 d = normalize(F + R * p.x + U * p.y);
  float a = acos(clamp(dot(d, normalize(vec3(0.0, 3.0, 44.0) - C)), -1.0, 1.0)), ro = smoothstep(0.15, 0.4, uBuild), lamp = 0.05 + (1.0 * texelFetch(uSim, ivec2(5, 64), 0).w + 0.4 * texelFetch(uSim, ivec2(2, 64), 0).z) * (1.0 - ro) + 0.8 * S1.x + 1.2 * uBuild;
  oCol = vec4(vec3(1.0, 0.98, 0.95) * lamp * (2.5 * smoothstep(0.022, 0.016, a) + 0.10 * exp(-a * 16.0)) * (1.0 - 0.9 * S1.y) * S0.z * (uView > 0.5 && uView < 1.5 ? 0.0 : 1.0), 0.0);
  if (uView > 0.5 && uView < 1.5 && S0.z > 0.05) {      // the tunnel from outside stands in a room: light from its mouth on the black floor, and somebody of light who walks up to it, 1.8 high
    vec3 col = texelFetch(uSim, ivec2(3, 64), 0).rgb; float k = S0.z * (1.0 - S1.y);
    if (d.y < -0.001) { vec3 g = C - d * (C.y / d.y); float m = exp(-dot(g.xz - vec2(0.0, -1.5), (g.xz - vec2(0.0, -1.5)) * vec2(0.05, 0.03))); oCol.rgb += col * col * m * (0.05 + 0.10 * lamp) * k * (0.7 + 0.6 * noise(g.xz * vec2(1.3, 0.5))); }
    else { float tz = (30.0 - C.z) / d.z, tx = (13.0 - C.x) / d.x, side = tx > 0.0 && tx < tz ? 1.0 : 0.0; vec3 h = C + d * (side > 0.5 ? tx : tz); float x = side > 0.5 ? h.z : h.x, f = 0.5 + 0.5 * sin(x * 1.9 + 3.0 * noise(vec2(x * 0.35, h.y * 0.05 + uTime * 0.04)));      // dark curtains round the room
      oCol.rgb += col * col * (0.15 + f * f) * (0.010 + 0.045 * lamp) * exp(-max(h.y, 0.0) * 0.13) * k; }
    float wk = (mod(uBeat, 32.0) + uPhase) / 32.0; vec3 fp = vec3(mix(7.6, 1.6, wk), 0.0, -3.4), n = normalize(vec3(C.x - fp.x, 0.0, C.z - fp.z)), sx = vec3(-n.z, 0.0, n.x); float tt = dot(fp - C, n) / dot(d, n); vec3 h = C + d * tt; float yy = h.y, px = tt * 1.6 / (fo * uRes.y), sd = walker(vec2(dot(h - fp, sx), abs(yy)), uBeatPhase, 1.0);
    if (tt > 0.0) oCol.rgb += (vec3(1.0, 0.98, 0.95) * 1.1 * smoothstep(px, -px, sd) + col * 0.16 * exp(-max(sd, 0.0) * 5.0)) * k * (yy > 0.0 ? 1.0 : 0.28 * exp(yy * 0.6)); }
}
