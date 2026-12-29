// name: The visitor
// views: 4
// sim: 1024 768
// points: 400000
// A head of light, as tall as a building, floats in a dark hall in front of a crowd. sim.frag carves it into a map and keeps the camera; this file draws the skin,
// the light from the eyes, the hall and the people; points.vert adds the dots, the hair and the other shapes (hand, planet, two clapping hands).
in vec2 vUv; out vec4 oCol;
vec4 S(int i) { return texelFetch(uSim, ivec2(i, 0), 0); }
const vec3 C = vec3(0.0, 0.1, 0.0), ICE = vec3(0.70, 0.92, 1.0), BLUE = vec3(0.05, 0.22, 1.0), ROSE = vec3(1.0, 0.16, 0.55);
vec3 holo(float i) { return i * mix(vec3(0.04, 0.30, 1.0), ICE, smoothstep(0.0, 0.9, i)); }        // dim light is blue, strong light is ice
vec2 uvOf(vec3 d) { float th = atan(abs(d.x), d.z) / PI, ph = asin(clamp(d.y, -1.0, 1.0)); return vec2((-0.45 + sqrt(0.2025 + 2.2 * th)) / 1.1, clamp((ph + 1.35) / 2.85, 0.003, 1.0)); }
mat3 turn; vec3 mid; vec4 L0, L1, K8;
float cutN(float y) { return floor((y + 1.5) * 4.6); }
float cut(float y) { float h = hash(cutN(y) * 3.7 + K8.x * 0.173); return K8.z * (h < 0.5 ? -1.0 : 1.0) * (0.05 + 0.25 * abs(h - 0.5)) * smoothstep(-1.45, -1.0, y); }   // on some kicks the head stands apart in slices
float smin(float a, float b, float k) { float h = max(k - abs(a - b), 0.0) / k; return min(a, b) - h * h * k * 0.25; }
float neck(vec3 p) { vec3 a = vec3(0.0, -0.50, -0.20), b = vec3(0.0, -2.0, -0.36), d = b - a; float h = clamp(dot(p - a, d) / dot(d, d), 0.0, 1.0); return length((p - a - h * d) * vec3(1.0, 1.0, 0.95)) - 0.30 - 0.30 * smoothstep(0.45, 1.0, h); }
float map(vec3 p) { vec3 q = p - C; float l = length(q); l -= texture(uSim, uvOf(q / l)).r; return p.y < -0.3 ? smin(l, neck(p), 0.17) : l; }
vec3 normal(vec3 p, out float mat) {
  vec3 D = normalize(p - C); vec4 m = texture(uSim, uvOf(D)); float s = D.x < 0.0 ? -1.0 : 1.0; D.x *= s; vec3 T = normalize(vec3(D.z, 0.0, -D.x) + vec3(1e-5, 0, 0)), B = cross(D, T);
  vec3 n = D * sqrt(max(1.0 - dot(m.ba, m.ba), 0.0)) + T * m.b + B * m.a; n.x *= s; mat = m.g; return normalize(n);
}
vec3 skin(vec3 p, out float mat) { vec3 n = normal(p, mat); float w = smoothstep(-0.55, -0.62, p.y) * smoothstep(0.22, 0.08, neck(p) - map(p)); if (w > 0.0) { vec2 e = vec2(0.012, 0.0); vec3 g = normalize(vec3(map(p + e.xyy) - map(p - e.xyy), map(p + e.yxy) - map(p - e.yxy), map(p + e.yyx) - map(p - e.yyx))); n = normalize(mix(n, g, w)); mat *= 1.0 - w; } return n; }
float scalp(vec3 p) { return smoothstep(-0.125, -0.075, dot(p - C, vec3(0.0, 0.62, -0.785)) + 0.05 * smoothstep(0.35, 0.0, abs(p.x)) - 0.02 + 0.20 * smoothstep(0.42, 0.66, abs(p.x))); }
// light of a straight beam seen from ro along rd: from o along d, starting r0 wide and opening by k
float beam(vec3 ro, vec3 rd, vec3 o, vec3 d, float r0, float k, float len, float stop) {
  vec3 w = ro - o; float b = dot(rd, d), e = dot(d, w), a = dot(rd, w), q = max(1.0 - b * b, 1e-3), t = clamp((b * e - a) / q, 0.0, stop), s = clamp(e + b * t, 0.0, len);
  t = clamp(dot(o + d * s - ro, rd), 0.0, stop); float r = r0 + k * s, x = length(ro + rd * t - o - d * s) / r;
  return exp(-x * x) * smoothstep(len, len * 0.2, s) * r0 / r / max(sqrt(q), 0.25);
}
// one person from behind, feet at 0, 1 high. x is sideways
float person(vec2 p, float id, float dance) {
  float h = hash(id * 1.7); p.y *= 0.97 + 0.06 * h; float arm = step(0.93 - 0.30 * dance, hash(id * 3.1)), side = h > 0.5 ? 1.0 : -1.0; p.x *= side; p.x += 0.03 * sin(id + uBeatPhase * PI) * (0.3 + dance);
  float d = length((p - vec2(0.012 * (h - 0.5), 0.925)) * vec2(1.22, 0.92)) - 0.060 - 0.012 * h; d = smin(d, max(abs(p.x) - 0.026, abs(p.y - 0.84) - 0.05), 0.03);
  vec2 q = vec2(abs(p.x), p.y); d = smin(d, length(q - vec2(min(q.x, 0.118), 0.755 - 0.45 * min(q.x, 0.118))) - 0.052, 0.05);
  d = smin(d, max(q.x - 0.150 + 0.03 * smoothstep(0.65, 0.3, q.y), q.y - 0.70), 0.04);
  if (arm > 0.5) { vec2 s = vec2(0.145, 0.70), e = vec2(0.215 + 0.04 * h, 0.90), w = vec2(0.15 + 0.12 * h, 1.10 + 0.08 * dance), pa = p - s, ba = e - s; d = min(d, length(pa - ba * sat(dot(pa, ba) / dot(ba, ba))) - 0.034); pa = p - e; ba = w - e; d = min(d, length(pa - ba * sat(dot(pa, ba) / dot(ba, ba))) - 0.024); }
  return d;
}
void main() {
  vec4 s0 = S(0), s1 = S(1), cam = S(2), aim = S(3), s4 = S(4), s5 = S(5); L0 = S(6); L1 = S(7); K8 = S(8); vec2 p = (vUv - 0.5) * vec2(uRes.x / uRes.y, 1.0) * 2.0;
  vec3 f = normalize(aim.xyz - cam.xyz), r = normalize(cross(f, vec3(0, 1, 0))), u = cross(r, f); p *= rot(aim.w); vec3 ro = cam.xyz, rd = normalize(f + (r * p.x + u * p.y) * cam.w);
  float side = hash(uViewSeed) > 0.5 ? 1.0 : -1.0, ks = uView > 0.5 && uView < 1.5 ? -side : side, dance = uDrums * (1.0 - uSlow), face = s0.z < 0.5 ? (s0.w < 0.5 ? 1.0 : 1.0 - smoothstep(0.0, 0.30, s0.y)) : (s0.w < 0.5 ? smoothstep(0.55, 1.0, s0.y) : 0.0);
  float held = max(uHold, max(uHoldLead, uHoldBody)), life = (0.40 + 0.25 * uLevel + 0.45 * held) * (1.0 - 0.55 * uQuiet) * (1.0 - 0.45 * s1.w), glow = s4.y, open = s0.x;
  // the head, floating and breathing
  mid = vec3(0.0, 0.03 * sin(uTime * 0.5), 0.0); float cy = cos(s1.x), sy = sin(s1.x), cx = cos(s1.y), sx = sin(s1.y), big = 1.0 + 0.006 * s5.w;
  turn = mat3(cy, 0.0, -sy, 0.0, 1.0, 0.0, sy, 0.0, cy) * mat3(1.0, 0.0, 0.0, 0.0, cx, sx, 0.0, -sx, cx);
  vec3 o = (ro - mid) * turn / big, d = rd * turn; float hit = 1e3; vec3 col = vec3(0.0);
  float bb = dot(o - vec3(0.0, 0.1, 0.0), d), cc = dot(o - vec3(0.0, 0.1, 0.0), o - vec3(0.0, 0.1, 0.0)) - 3.2, dd = bb * bb - cc;
  if (dd > 0.0 && face > 0.0) {
    float t = -bb - sqrt(dd), end = -bb + sqrt(dd), face1 = 0.0; bool in1 = false; vec3 ax = r * turn, sl = vec3(0.0);
    if (K8.z < 0.01) for (int i = 0; i < 90; i++) { float h = map(o + d * t); if (h < 0.0012) { in1 = true; break; } t += h * 0.42; if (t > end) break; }
    else for (int i = 0; i < 110; i++) { vec3 g = o + d * t; float n = cutN(g.y), e = ((n + (d.y > 0.0 ? 1.0 : 0.0)) / 4.6 - 1.5 - g.y) / d.y; sl = ax * cut(g.y); float h = map(g + sl); if (h < 0.0012) { in1 = true; break; } face1 = step(e, h * 0.42); t += face1 > 0.5 ? e + 0.0008 : h * 0.42; if (t > end) break; }
    if (in1) {
      vec3 P = o + d * t + sl, V = -d; float m; vec3 n = skin(P, m); float sc = scalp(P + vec3(0.0, 0.0, 0.07 * (noise(vec2(atan(P.x, P.y) * 38.0, 1.0)) - 0.5))) * smoothstep(-0.95, -0.55, P.y), pix = t * cam.w * 2.0 / uRes.y;
      vec3 K = normalize(vec3(-0.80 * ks, 0.55, 0.45)) * turn, R = normalize(vec3(0.92 * ks, 0.25, -0.22)) * turn;
      float sh = 1.0, q = 0.05; for (int i = 0; i < 12; i++) { float h = map(P + n * 0.012 + K * q); sh = min(sh, 9.0 * h / q); q += 0.07; } sh = sat(sh);
      float key = pow(sat(dot(n, K) * 0.88 + 0.12), 1.7) * sh, rim = pow(sat(dot(n, R) * 0.9 + 0.1), 2.0), edge = pow(1.0 - sat(dot(n, V)), 3.0), top = sat(n.y * 0.7 + 0.3) * 0.5;
      float ao = P.y < -0.5 ? smoothstep(0.15, 0.85, map(P + n * 0.10) / 0.10) : 1.0; key *= ao; edge *= ao; rim *= ao;
      float lampK = ks > 0.0 ? L0.z : L0.w, lampR = ks > 0.0 ? L0.w : L0.z;
      float lit = key * (life * (0.62 + 0.80 * dance) + 0.80 * lampK + 0.40 * L0.y + 0.18 * L0.x) + top * 0.7 * L1.x + 0.03 * life + edge * (0.35 * life + 0.8 * L1.y);
      float rs = 1.0; q = 0.06; for (int i = 0; i < 8; i++) { float h = map(P + n * 0.015 + R * q); rs = min(rs, 7.0 * h / q); q += 0.08; } rim *= sat(rs) * (P.z > 0.5 ? smoothstep(0.07, 0.17, length(vec2(P.x, max(abs(P.y + 0.36) - 0.06, 0.0)))) : 1.0); float sn = exp(-uSnareAge * 6.0) * dance; rim = max(rim, sn * 0.8 * pow(sat(dot(n, R) * 0.75 + 0.25), 1.4) * sat(rs) * ao); float rose = rim * (0.55 * life + 0.9 * lampR + 0.6 * L1.y + 1.5 * sn);   // the snare answers from the other side
      // scan lines that follow the skin; the voice bends them
      float y = P.y + 0.010 * s4.x * sin(P.x * 34.0 + uTime * 9.0) * exp(-3.0 * length((P - vec3(0.0, -0.54, 0.85)) * vec3(1.0, 1.4, 0.6))) * 2.0 + 0.004 * uMid * wave(fract(P.x * 0.5 + 0.5));
      float N = uView > 1.5 ? 120.0 : 64.0, l = abs(fract(y * N) - 0.5), wd = clamp(pix * N * 1.3, 0.04, 0.5), line = smoothstep(0.22 + wd, 0.22 - wd * 0.6, l) / (0.44) ; line = mix(line, 1.0, smoothstep(0.30, 0.6, pix * N));
      float skin = mix(0.34, 1.0, 0.0) + 0.66 * line;
      float br = m > 0.0 && m < 0.55 ? m * 2.0 : 0.0, lip = smoothstep(0.75, 0.95, m);
      lit *= 1.0 - 0.55 * br; rose += lip * (0.22 + 0.5 * s4.x) * (lit + 0.08 * life); lit *= 1.0 - 0.45 * lip;
      float lit0 = 1.0 - (uView > 1.5 ? 0.62 : 0.45) * open * max(glow, L0.x); lit *= lit0; rose *= mix(lit0, 1.0, 0.3); lit = 0.80 * (1.0 - exp(-lit / 0.80));   // when the eyes open the face goes dark around them
      vec3 c = lit * skin * mix(vec3(0.03, 0.24, 1.0), vec3(0.52, 0.86, 1.0), smoothstep(0.05, 0.95, lit)) + ROSE * rose * skin * 0.9;
      // hair, combed back: fine strands around the axis from the forehead to the back of the head
      if (sc > 0.0) { vec3 H = normalize(P - C); float ps = atan(H.x, H.y * 0.8 + H.z * 0.25 + 0.15), al = acos(clamp(dot(H, normalize(vec3(0.0, 0.1, -1.0))), -1.0, 1.0)), st = noise(vec2(ps * 60.0, al * 2.0)) * 0.6 + noise(vec2(ps * 150.0, al * 3.0)) * 0.5;
        st = smoothstep(0.45, 0.95, st); float sheen = pow(sat(1.0 - abs(dot(normalize(cross(cross(H, vec3(0.0, 0.1, -1.0)), H)), normalize(K + V)))), 6.0); vec3 hc = holo((0.05 + 0.30 * key + 0.8 * sheen) * (0.10 + 1.5 * st) * (life * 0.7 + 0.8 * lampK + 0.6 * L0.y + 0.6 * L1.x) * (0.25 + 0.75 * sh)) + ROSE * st * rim * (0.4 * life + 0.8 * lampR + 0.6 * L1.y); c = mix(c, hc, sc); }
      // the eyes: a pale iris under the lid, then nothing but light
      if (P.z > 0.35 && open > 0.03) { vec3 E = vec3(abs(P.x), P.yz) - vec3(0.283, 0.125, 0.600); float t1 = E.x / 0.150, a1 = max(1.0 - t1 * t1, 0.0), lw = -0.040 * pow(a1, 0.8) + 0.016 * t1 - 0.008, tp = mix(lw, 0.066 * pow(a1, 0.62) + 0.016 * t1 - 0.008, open), eg = max(pix * 1.2, 0.004), eye = smoothstep(-eg, eg, E.y - lw + 0.003) * smoothstep(-eg, eg, tp + 0.003 - E.y) * step(abs(t1), 1.0); vec2 g = E.xy / 0.151 - vec2(L1.w * sign(P.x) * 1.0, 0.0); float rr = length(g - vec2(0.0, 0.05)), iris = smoothstep(0.52, 0.46, rr), pup = smoothstep(0.20, 0.16, rr), fib = 0.6 + 0.4 * noise(vec2(atan(g.y, g.x) * 14.0, rr * 4.0));
        vec3 ec = holo(0.10 + 0.3 * key * life) * (1.0 - iris) + (uView > 1.5 && uView < 2.5 ? vec3(0.06, 0.26, 0.60) * iris * (0.10 + 1.3 * fib * fib) * smoothstep(0.54, 0.34, rr) * (1.0 - 0.8 * pup) + ICE * 0.55 * exp(-rr * rr * 160.0) : ICE * iris * (1.0 - pup) * fib * 1.4 + ICE * 0.5 * pup); ec = mix(ec, vec3(1.0, 0.97, 0.93) * (2.2 + 2.5 * L0.x) * (uView > 1.5 && uView < 2.5 ? mix(vec3(0.012, 0.035, 0.10) * (1.0 - 0.5 * t1 * t1), vec3(0.10, 0.36, 0.75) * (0.10 + 1.3 * fib * fib) * smoothstep(0.52, 0.36, rr) + 1.2 * exp(-rr * rr * 60.0), iris) * (0.35 + 0.65 * smoothstep(0.0, 0.028, tp - E.y)) : mix(mix(vec3(0.05, 0.11, 0.26) * (1.0 - 0.6 * t1 * t1), vec3(1.0), smoothstep(0.50, 0.24, rr)), vec3(1.0), sat(2.0 * exp(-uDropAge * 0.9) + max(L0.y, L0.x) - 0.3))), sat(1.4 * exp(-uDropAge * 0.7) + 0.8 * max(L0.y, L0.x))); c = mix(c, ec, eye); }
      if (s4.w > 0.02 && P.z > 0.45) { float s1x = P.x / (0.222 - 0.030 * s4.w), e1 = max(1.0 - s1x * s1x, 0.0), gp = 0.115 * s4.w * pow(e1, 0.7), yy = P.y + 0.540 - 0.010 * s1x * s1x; float in2 = smoothstep(0.0, 0.016, -yy) * smoothstep(0.0, 0.016, yy + gp) * step(abs(s1x), 1.0); c = mix(c, vec3(0.001, 0.004, 0.018) + ROSE * 0.035 * s4.w * exp(-pow((yy + gp * 0.8) * 22.0, 2.0)), in2); }   // the dark inside the singing mouth
      // light behind the closed lids before the drop
      { vec3 E = vec3(abs(P.x), P.yz) - vec3(0.283, 0.125, 0.600); float t1 = E.x / 0.15, ln = -0.040 * pow(max(1.0 - t1 * t1, 0.0), 0.8) + 0.016 * t1 - 0.008, dy = E.y - ln; if (P.z > 0.4) c += vec3(1.0, 0.93, 0.86) * s1.w * (1.0 - open) * smoothstep(1.2, 0.7, abs(t1)) * (5.0 * exp(-dy * dy / 0.00005) + 0.16 * exp(-dot(E.xy, E.xy) / 0.010)); }
      // it is made of light: it dissolves at the neck and while it changes shape
      float row = floor(y * N + 0.5), grain = 0.55 * hash(row * 0.37) + 0.45 * noise(vec2(P.x * 7.0 + uTime * 0.8 + row * 5.3, row * 3.1)), alive = min(face, 1.0 - (uView > 1.5 ? 0.0 : 0.85) * s4.z); alive = smoothstep(grain - 0.15, grain + 0.15, alive * 1.3 - 0.15);
      alive *= smoothstep(-1.62, -1.02, P.y + 0.12 * (noise(P * 60.0) - 0.5));
      float sweep = exp(-pow((P.y - 1.5 + 2.9 * fract(uBeatPhase / 8.0)) * 38.0, 2.0)) * (1.0 - uQuiet) * (0.35 + 0.3 * uEnergy) * (1.0 - dance); c += holo(0.55) * sweep * skin * (0.3 + key);
      float up1 = K8.w - P.y; c += (ICE * 2.6 * exp(-up1 * up1 * 2200.0) + holo(0.85) * (0.35 + key) * skin * exp(-max(up1, 0.0) * 5.0) * step(0.0, up1)) * step(K8.w, 5.0) * smoothstep(1.55, 1.2, K8.w);   // on the kick a scan ring races up the head
      if (face1 > 0.5) c = mix(c, vec3(0.05, 0.22, 0.85) * (0.35 + 0.9 * smoothstep(0.35, 0.65, length(P.xz - vec2(0.0, 0.05)))) + vec3(0.20, 0.55, 1.0) * 0.5 * smoothstep(0.30, 0.42, abs(fract(length(P.xz) * 9.0) - 0.5)), 0.85 * sat(K8.z * 2.0));
      col = c * alive; if (alive > 0.35) hit = t * big;
    }
  }
  // the hall: haze that the hologram lights, a shaft from the floor that carries it, a few lamps
  vec3 air = vec3(0.0); float haze = 0.55 + 0.45 * fbm(vec3(rd.xy * 5.0 + vec2(uTime * 0.03, 0.0), uTime * 0.05)); vec3 c0 = mid - ro; float tc = max(dot(c0, rd), 0.0), off = length(ro + rd * tc - mid);
  if (hit > 100.0) {   // the hall itself: ribs of the walls and the roof, lit only by the hologram
    float tx = (sign(rd.x) * 5.2 - ro.x) / rd.x, ty = rd.y > 0.0 ? (4.3 - ro.y) / rd.y : 1e3, t = min(tx, ty); vec3 g = ro + rd * t; float ribs = tx < ty ? g.z : g.z, w = abs(fract(ribs / 1.5) - 0.5), rib = smoothstep(0.17, 0.12, w), side1 = smoothstep(0.10, 0.17, w) * rib; vec3 to = mid - g; float l2 = dot(to, to);
    float wall = (0.10 + 0.9 * rib + 1.6 * side1) * exp(-0.13 * t) / (1.0 + 0.10 * l2) * smoothstep(-11.0, -2.0, g.z); air += mix(BLUE, ICE, 0.18) * wall * (0.09 * life + 0.30 * L0.x + 0.12 * glow + 0.35 * L1.y) * (0.6 + 0.4 * noise(g * 2.0)); }
  float behind = hit < 100.0 ? 0.25 : 1.0, power = life * 0.5 + L0.x * 0.55 + glow * 0.35;
  air += BLUE * 0.11 * power * exp(-off * off * 0.34) * haze * behind; air += ICE * 0.035 * power * exp(-off * 0.9) * haze * behind;
  { vec3 g = ro + rd * (-ro.z / rd.z); if (rd.z < 0.0) { float w = 0.18 + 0.36 * smoothstep(-2.2, -0.8, g.y), x = g.x / w; air += holo(0.5) * (0.35 * power + 0.06) * exp(-x * x) * smoothstep(-0.9, -1.5, g.y) * step(-2.2, g.y) * (0.55 + 0.45 * noise(vec2(x * 7.0, uTime * 0.4))) * haze; } }
  for (int i = 0; i < 8; i++) { float k = (float(i) + 0.5) / 8.0 * 2.0 - 1.0, sw = 0.22 * sin(uBeatPhase * PI / 8.0 + k * 2.5 + uStreakSeed); vec3 a = vec3(k * 5.2, 4.6, -2.9), b = normalize(vec3(-k * 0.55 + sw, -1.0, 0.42 + 0.2 * sin(k * 5.0 + uStreakSeed)));
    float on = 0.9 * L1.x * step(0.35, hash(float(i) + uStreakSeed)) + 0.8 * L1.z * step(0.5, hash(float(i) * 3.0 + uStreakSeed)) + 0.05 * life; if (on > 0.02) air += (i % 3 == 1 ? mix(BLUE, ROSE, 0.7) : mix(BLUE, ICE, 0.55)) * on * 0.42 * beam(ro, rd, a, b, 0.045, 0.026, 10.0, hit) * haze; }
  if (uView > 1.5 && uView < 2.5) air *= hit < 100.0 ? 0.35 : 0.6;
  // the ring of the kick around the head, and the snare's light from the other side
  if (K8.w < 5.0 && face > 0.5 && !(uView > 1.5 && uView < 2.5)) { float t = (K8.w + mid.y - ro.y) / rd.y; if (t > 0.0 && t < hit) { vec3 g = ro + rd * t; float rad = length(g.xz - mid.xz) - 1.28, w = 0.012 + t * cam.w * 2.0 / uRes.y / max(abs(rd.y), 0.05); air += (ICE * 1.3 * exp(-rad * rad / (w * w)) + BLUE * 0.35 * exp(-abs(rad) * 9.0)) * smoothstep(1.5, 1.1, K8.w); } }
  { float sn = exp(-uSnareAge * 6.0) * dance; vec3 a = vec3(ks * 5.0, 1.6, -1.6); if (sn > 0.03) for (int i = 0; i < 3; i++) air += ROSE * sn * 0.55 * beam(ro, rd, a, normalize(vec3(-ks, -0.40 - 0.10 * float(i), 0.25 - 0.18 * float(i))), 0.05, 0.03, 7.0, hit) * haze; }
  // the light held between the two hands; the clap throws it out as a ring
  if (max(s0.z, s0.w) > 2.5) { float on = s0.w > 2.5 ? s0.y : 1.0 - s0.y, q = fract(uBeatPhase / 2.0), age = q > 0.5 ? q - 0.5 : 9.0, slow = 1.0 - dance; vec3 w = vec3(0.0, 0.12, 0.10) - ro; vec2 sp = vec2(dot(w, r) - dot(w, f) * dot(rd, r) / dot(rd, f), dot(w, u) - dot(w, f) * dot(rd, u) / dot(rd, f)); float l = length(sp), core = mix(0.10 + 0.25 * smoothstep(0.30, 0.50, q) + 0.9 * exp(-age * 5.0), 0.30 + 0.5 * held, slow) * on * (1.0 - 0.8 * uQuiet);
    air += (ICE * 0.030 / (l * l + 0.012) + BLUE * 0.9 * exp(-l * 2.2)) * core * 0.55; float rg = age * 5.5; air += mix(ICE, ROSE, sat(age * 2.6)) * 1.3 * exp(-pow((l - rg) * (26.0 - 30.0 * age), 2.0)) * exp(-age * 6.0) * on * dance; }
  // light from the eyes
  if (open > 0.02 && face > 0.3) {
    float pw = (uView > 1.5 && uView < 2.5 ? 0.30 : 1.0) * open * (0.10 * glow + 0.07 + 0.62 * max(L0.y, L0.x) + 0.35 * held); vec3 el = vec3(1.0, 0.95, 0.90);
    for (int e = 0; e < 2; e++) { vec3 E = turn * (vec3(e == 0 ? -0.283 : 0.283, 0.115, 0.76) * big) + mid; vec3 z = turn * normalize(vec3(L1.w * 1.2, 0.0, 1.0)); float see = smoothstep(-0.05, 0.25, dot(z, -rd));
      vec3 w = E - ro; float td = dot(w, rd); vec3 sp = w - rd * td; vec2 q = vec2(dot(sp, r), dot(sp, u)); float l = length(q), an = atan(q.y, q.x), far = td - 0.12;
      if (hit > far - 0.5) { float ray = pow(noise(vec2(an * 5.0 + float(e) * 7.0, uTime * 0.25)), 3.0) + 0.7 * pow(noise(vec2(an * 13.0, uTime * 0.4 + 5.0)), 4.0); air += el * pw * see * mix(vec3(0.22, 0.48, 1.0), vec3(1.0), exp(-l * 1.8)) * (0.020 / (l * l + 0.012) * (uView > 1.5 && uView < 2.5 ? 0.08 : 0.45) + ray * 0.42 * exp(-l * 1.15) / (l + 0.18) * (uView > 1.5 && uView < 2.5 ? smoothstep(0.06, 0.20, l) * 1.3 : 1.0)); }
      for (int i = 0; i < 5; i++) { float a = (float(i) - 2.0) * (0.13 + 0.05 * sin(uBeatPhase * PI / 4.0)), b = 0.10 * sin(uBeatPhase * PI / 8.0 + float(i) * 1.9 + float(e)); vec3 g = normalize(turn * vec3(a + L1.w * 1.2, b, 1.0)); float bm = beam(ro, rd, E, g, 0.030, 0.035, 9.0, hit + 0.05); air += mix(el, i % 2 == 0 ? vec3(0.35, 0.70, 1.0) : mix(vec3(0.35, 0.70, 1.0), ROSE, 0.6), 0.75) * pw * bm * (0.6 + 0.4 * haze) * (i == 2 ? 1.0 : 0.6) * mix(1.0, 0.3, see); }
    }
  }
  col *= uView > 1.5 && uView < 2.5 ? 0.52 : 1.0; col += air;
  // people, far to near. Only their outline is lit
  float dust = noise(vec3(rd.xy * 9.0, uTime * 0.1)); vec3 rimc = holo(0.35 + 0.65 * power) * (0.25 + 1.1 * power) + ROSE * 0.0;
  if (rd.y < 0.25) for (int i = 0; i < 7; i++) {
    float z = i == 0 ? 0.35 : 0.6 + 0.50 * float(i) + 0.03 * float(i * i); z = min(z, ro.z - 1.15); float t = (z - ro.z) / rd.z; if (rd.z > -0.01 || t < 0.3) continue; vec3 g = ro + rd * t; float H = i == 0 ? 0.24 : 0.20, base = i == 0 ? -2.03 : -2.2;
    float px = t * cam.w * 2.0 / uRes.y / H, best = 9.0; float X = g.x / H / 0.25 + float(i) * 0.37, id = floor(X), hop = 0.0;
    if (i == 0) { vec2 h = vec2(abs(g.x / H + 0.02 * sin(uBeatPhase * PI)), (g.y - base) / H - 0.02 * abs(sin(uBeatPhase * PI * 0.5)) * dance) / 1.25; best = min(1.25 * smin(length((h - vec2(0.0, 0.755)) * vec2(1.10, 0.90)) - 0.078, smin(length(h - vec2(min(h.x, 0.13), 0.60 - 0.25 * min(h.x, 0.13))) - 0.065, max(h.x - 0.16, h.y - 0.60), 0.04), 0.05), max(abs(g.x / H) - 0.75, (g.y - base) / H - 0.50)); best = min(best, max(abs(g.x / H) - 2.6, (g.y - base) / H - 0.02)); }
    else for (int k = -1; k <= 1; k++) { float n = id + float(k), rn = hash(n * 0.731 + float(i) * 17.3), size = 0.92 + 0.16 * hash(rn * 91.0); hop = 0.05 * dance * abs(sin(uBeatPhase * PI * 0.5 + rn * 1.2)) * step(0.35, rn);
      if (rn < 0.07) continue; best = min(best, person(vec2((X - n - 0.5) * 0.25 + (rn - 0.5) * 0.12, (g.y - base) / H / size - hop), n + float(i) * 100.0, dance)); }
    float cov = smoothstep(px, -px, best), lo = smoothstep(-0.1, 1.0, (g.y - base) / H); vec3 body = rimc * exp(-best * best / max(px * px * 5.0, 1.5e-4)) * (i == 0 ? 0.10 : 0.0) * exp(-abs(g.x) * 0.5) + mix(BLUE, ICE, 0.10) * 0.034 * (power + 0.10) * pow(float(7 - i) / 6.0, 2.0) * exp(-abs(g.x) * 0.22) * (0.4 + 0.6 * lo);
    col = mix(col, body, cov); col += mix(BLUE, ICE, 0.12) * 0.050 * (power + 0.10) * (0.35 + 0.65 * dust) * exp(-abs(g.x) * 0.3) * smoothstep(0.6, 0.0, g.y - base);
  }
  oCol = vec4(min(col, vec3(8.0)), 0.0);
}
