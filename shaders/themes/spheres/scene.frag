// name: Thousand spheres
// views: 4
// sim: 64 40
// points: 40320
// mode: triangles
// 1680 glass spheres on winches, 56 x 30 wires. Every sphere stays on its own wire, so a ray only has to walk through the squares of the grid and meets each wire and sphere exactly.
// sim.frag moves them and holds the camera (row 36); points.vert draws the beams between neighbours after a drop.
in vec2 vUv; out vec4 oCol;
const ivec2 N = ivec2(56, 30); const float HC = 13.0;
vec4 G(int i) { return texelFetch(uSim, ivec2(i, 36), 0); }
float P, R, pxk, ap, fo; vec3 cA, cB, avg; 
vec3 hue(float a) { return mix(cA, cB, smoothstep(0.25, 0.75, a)); }
vec3 tone(vec4 s) { return hue(s.a) * s.b / (1.0 + 0.20 * s.b); }
// Light and what is left of the way through. px0: size of a pixel where the ray starts, far: blur that grows on the way (the floor is not a perfect mirror)
vec4 grid(vec3 o, vec3 d, float px0, float rough, float tmax, bool fine) {
  vec3 col = vec3(0.0); float tr = 1.0; vec2 dz = vec2(abs(d.x) < 1e-5 ? 1e-5 : d.x, abs(d.z) < 1e-5 ? 1e-5 : d.z), H = 0.5 * P * vec2(N), iv = 1.0 / dz;
  vec2 a = (-H - o.xz) * iv, b = (H - o.xz) * iv, lo = min(a, b), hi = max(a, b); float t0 = max(max(lo.x, lo.y), 0.0), t1 = min(min(hi.x, hi.y), tmax); if (d.y > 0.0) t1 = min(t1, (HC - o.y) / d.y);
  if (t1 <= t0) return vec4(col, tr);
  vec2 g = (o.xz + dz * (t0 + 1e-4)) / P + 0.5 * vec2(N); ivec2 c = clamp(ivec2(floor(g)), ivec2(0), N - 1), st = ivec2(sign(dz)); vec2 dl = P * abs(iv), nx = ((vec2(c) + step(0.0, dz) - 0.5 * vec2(N)) * P - o.xz) * iv; float dd = dot(dz, dz), id = 1.0 / sqrt(dd), room = 0.5 * P - R;
  for (int i = 0; i < 88; i++) {
    vec4 S = texelFetch(uSim, c, 0); vec2 q = (vec2(c) + 0.5 - 0.5 * vec2(N)) * P - o.xz; float tw = dot(q, dz) / dd, yw = o.y + d.y * tw;
    // a slight swing: the wire is a long pendulum
    vec2 sw = 0.05 * vec2(sin(uTime * 1.1 + float(c.x) * 0.7 + float(c.y)), cos(uTime * 0.9 + float(c.y) * 0.9)) * min(0.35 + 0.25 * abs(S.g), 1.0) * room * 8.0 * min(room, 0.12); q += sw * sat((HC - yw) / (HC - S.r)); tw = dot(q, dz) / dd; yw = o.y + d.y * tw;
    if (tw > 0.0 && tw < tmax) {
      float px = px0 + pxk * tw + rough * tw, dw = abs(q.x * dz.y - q.y * dz.x) * id;
      if (yw > S.r && yw < HC) { float bl = px + ap * abs(1.0 - tw / fo), cv = max(0.0, 1.0 - dw / max(1.2 * bl, 0.004)) * min(1.0, 0.0045 / bl) * smoothstep(0.3, 1.0, tw); col += tr * cv * (tone(S) * (0.07 + 0.8 * exp(-(yw - S.r) * 1.6)) + 0.02 * avg + 0.010); }
    }
    vec3 oc = vec3(q.x, S.r - o.y, q.y); float hl = min(abs(S.g) * 0.007, 0.32); oc.y += clamp(yw - S.r, -hl, hl); float tb = dot(oc, d);
    if (tb > 0.0 && tb < tmax + R) {
      vec3 m = d * tb - oc; float b2 = dot(m, m), hr = 0.5 * P, near = smoothstep(0.30, 1.1, tb);
      if (b2 < hr * hr) {
        float px = px0 + (pxk + rough) * tb, bl = min(px + ap * abs(1.0 - tb / fo), room), bb = sqrt(b2), cv = smoothstep(R + bl, max(R - bl, 0.0), bb) * near * (bl > R ? R * R / (bl * bl) : 1.0), u = min(bb / R, 1.0); vec3 L = tone(S) * (1.0 / (1.0 + 1.5 * hl)); float fog = exp(-tb * 0.010);
        if (cv > 0.002) {
          float core = exp(-u * u * (fine ? 12.0 : 8.0)), k = max(L.r, max(L.g, L.b)); vec3 s = mix(L, vec3(k), 0.45) * 3.6 * core + L * (0.16 + 0.38 * (1.0 - u * u)) + (L * 0.75 + 0.05 * avg + 0.006) * pow(u, 5.0);
          vec3 n = normalize(m - d * sqrt(max(R * R - b2, 0.0))); s += 0.10 * avg * pow(sat(-n.y), 2.0) + 0.35 * (avg + 0.05) * pow(sat(dot(n, normalize(vec3(-0.35, 0.85, -0.4)))), 60.0);
          if (R > 7.0 * px && fine) {              // near enough to see its neighbours: small in its skin, and upside down inside the glass
            vec3 r1 = reflect(d, n), r2 = normalize(d - 1.5 * m / R); for (int j = 0; j < 8; j++) { ivec2 e = ivec2(j < 3 ? -1 : j < 5 ? 0 : 1, j < 3 ? j - 1 : j == 3 ? -1 : j == 4 ? 1 : j - 6), cc = clamp(c + e, ivec2(0), N - 1); vec4 Q = texelFetch(uSim, cc, 0); vec3 w = vec3(float(e.x) * P, Q.r - S.r, float(e.y) * P); float l = length(w); w /= l; float z = min(1.0, P * P / (l * l)) ; vec3 z3 = tone(Q) * z; s += z3 * (1.6 * pow(sat(dot(r1, w)), 90.0) * (0.3 + 0.7 * u) + 0.9 * pow(sat(dot(r2, w)), 50.0) * (1.0 - core)); }
          }
          col += tr * cv * s * fog; tr *= 1.0 - cv * 0.93;
        }
        float ha = 1.0 - b2 / (hr * hr); col += tr * L * 0.10 * ha * ha * fog * near;
      }
    }
    if (tr < 0.02) break;
    if (nx.x < nx.y) { if (nx.x > t1) break; nx.x += dl.x; c.x += st.x; if (c.x < 0 || c.x >= N.x) break; } else { if (nx.y > t1) break; nx.y += dl.y; c.y += st.y; if (c.y < 0 || c.y >= N.y) break; }
  }
  if (d.y > 0.0 && tr > 0.02) { float t = (HC - o.y) / d.y; vec2 w = (o.xz + d.xz * t) / P + 0.5 * vec2(N); if (all(greaterThan(w, vec2(0.0))) && all(lessThan(w, vec2(N)))) { vec2 z = (fract(w) - 0.5) * P; float px = px0 + pxk * t, e = length(z); col += tr * (avg * 0.05 + 0.010) * smoothstep(px, -px, abs(e - 0.06) - 0.016) * min(1.0, 0.03 / px); } }   // the winches
  return vec4(col, tr);
}
float cap(vec2 p, vec2 a, vec2 b, float r0, float r1) { vec2 q = p - a, e = b - a; float h = sat(dot(q, e) / dot(e, e)); return length(q - e * h) - mix(r0, r1, h); }
float un(float a, float b, float k) { float h = max(k - abs(a - b), 0.0) / k; return min(a, b) - h * h * k * 0.25; }
// People, 1.6 to 1.85 m tall, always outside the wires. y below 0 is their mirror image. They stand at ease, weight on one leg; now and then somebody lifts one arm.
vec2 crowd(vec3 o, vec3 d, vec3 rt) {
  const vec3 W[9] = vec3[9](vec3(-8.6, -8.9, 1.0), vec3(-7.95, -9.1, 0.93), vec3(-2.4, -10.4, 1.03), vec3(3.9, -8.7, 0.95), vec3(4.55, -8.9, 1.02), vec3(10.6, -9.6, 0.97), vec3(-14.6, -11.8, 1.0), vec3(14.3, -11.9, 0.96), vec3(-16.5, -7.0, 1.0)); vec2 res = vec2(0.0);
  vec3 fw = normalize(vec3(-rt.z, 0.0, rt.x)); float dance = uDrums * uEnergy * (1.0 - uSlow);
  for (int i = 0; i < 9; i++) {
    vec3 c = vec3(W[i].x, 0.0, W[i].y); float k = float(i), t = dot(c - o, fw) / dot(d, fw); if (t < 0.5) continue; vec3 h = o + d * t; vec2 p = vec2(dot(h - c, rt), abs(h.y)) / W[i].z; if (abs(p.x) > 0.8 || p.y > 2.2) continue;
    float px = pxk * t, a = hash(k * 3.7 + 1.0), b = hash(k * 5.3 + 2.0), ph = uBeatPhase * PI + k * 1.7, sway = 0.030 * sin(ph) * dance + 0.010 * sin(uTime * 0.6 + k), wom = mod(k, 3.0) < 1.5 && k != 3.0 ? 1.0 : 0.0; if (a > 0.5) p.x = -p.x;
    p.y += 0.025 * abs(sin(ph)) * dance * smoothstep(0.2, 0.9, p.y); p.x -= sway * p.y; float hip = 0.030 * smoothstep(0.0, 0.9, p.y) * smoothstep(1.5, 0.9, p.y); p.x -= hip;
    float f = un(cap(p, vec2(0.050, 0.06), vec2(0.060, 0.50), 0.040, 0.056), cap(p, vec2(0.060, 0.50), vec2(0.062, 0.88), 0.056, 0.088), 0.04);          // the leg that carries
    f = min(f, un(cap(p, vec2(-0.145, 0.06), vec2(-0.115, 0.49), 0.038, 0.052), cap(p, vec2(-0.115, 0.49), vec2(-0.060, 0.87), 0.052, 0.085), 0.04)); f = min(f, min(cap(p, vec2(0.05, 0.03), vec2(0.10, 0.025), 0.032, 0.024), cap(p, vec2(-0.145, 0.03), vec2(-0.21, 0.025), 0.032, 0.024)));
    f = un(f, cap(p, vec2(0.0, 0.93), vec2(0.0, 1.10), 0.128 + 0.012 * wom, 0.108 - 0.012 * wom), 0.08); f = un(f, cap(p, vec2(0.0, 1.10), vec2(0.0, 1.30), 0.108 - 0.012 * wom, 0.142 - 0.012 * wom), 0.10); f = un(f, cap(p, vec2(-0.125, 1.385), vec2(0.125, 1.385), 0.058, 0.058), 0.09);
    vec2 hd = vec2(0.02 * (b - 0.5), 1.655); f = un(f, cap(p, vec2(0.0, 1.42), vec2(0.0, 1.56), 0.052, 0.046), 0.07); f = un(f, length((p - hd) * vec2(1.20, 0.95)) - 0.106, 0.04); if (wom > 0.5) f = un(f, cap(p, hd + vec2(0.0, 0.02), vec2(0.015, 1.40), 0.090, 0.070), 0.05);      // long hair
    if (wom > 0.5 && b > 0.35) f = un(f, max(abs(p.x) - 0.115 - 0.11 * smoothstep(1.1, 0.45, p.y), abs(p.y - 0.77) - 0.32), 0.03);          // a skirt
    float up = smoothstep(0.45, 0.55, dance) * step(0.62, hash(k + 3.0 + floor(uBeat / 32.0)));
    vec2 el = vec2(0.215, 1.115), ha = b < 0.4 ? vec2(0.115, 0.985) : vec2(0.205, 0.855); el = mix(el, vec2(0.285, 1.52), up); ha = mix(ha, vec2(0.215 + 0.035 * sin(ph), 1.80), up); vec2 q = vec2(-p.x, p.y);      // one arm hangs, the other hangs, rests on the hip or goes up
    f = un(f, un(cap(p, vec2(0.150, 1.385), el, 0.050, 0.038), cap(p, el, ha, 0.038, 0.029), 0.03), 0.03); f = un(f, un(cap(q, vec2(0.150, 1.385), vec2(0.195, 1.115), 0.050, 0.038), cap(q, vec2(0.195, 1.115), vec2(0.180 + 0.02 * a, 0.850), 0.038, 0.029), 0.03), 0.02);
    float cv = smoothstep(px, -px, f * W[i].z); res.y = mix(res.y, smoothstep(-0.030, 0.0, f) * smoothstep(0.6, 1.8, p.y), cv); res.x = max(res.x, cv);
  }
  return res;
}
void main() {
  vec4 g0 = G(0), e = G(1), f = G(2), r = G(3); vec3 o = e.xyz, D = f.xyz, X = r.xyz, U = cross(D, X); P = max(g0.x, 0.2); R = max(mix(0.30, 0.38, G(10).y) * P, 0.118); ap = r.w; fo = G(6).w; cA = G(7).rgb; cB = G(8).rgb; vec4 g4 = G(4); avg = g4.rgb;
  vec2 p = (vUv - 0.5) * vec2(uRes.x / uRes.y, 1.0); vec3 d = normalize(D * e.w + X * p.x + U * (p.y - f.w)); pxk = 0.75 / (uRes.y * e.w); bool upw = uView > 0.5 && uView < 1.5;
  float tf = d.y < -1e-4 ? -o.y / d.y : 1e5; vec4 c = grid(o, d, 0.0, 0.0, tf, true);
  // air: a faint breath of the light around the form, and more of it low over the floor behind the people
  vec3 m = vec3(0.0, g4.w, 0.0) - o; float tb = max(dot(m, d), 0.0); vec3 q = d * tb - m; float air = 0.045 * exp(-dot(q * vec3(0.6, 1.0, 0.6), q) / 30.0) + (upw ? 0.0 : 0.085 * exp(-abs(d.y) * 8.0) * exp(-dot(q.xz, q.xz) / 200.0));
  c.rgb += c.a * avg / (1.0 + 0.6 * lum(avg)) * air;
  if (tf < 1e4) {
    vec3 h = o + d * tf, n; float px = pxk * tf, fr = 0.30 + 0.60 * pow(1.0 - abs(d.y), 5.0);
    vec2 wv = (vec2(noise(h.xz * 1.7), noise(h.xz * 1.7 + 31.0)) - 0.5) * 0.006; n = normalize(vec3(wv.x, 1.0, wv.y)); vec4 b = grid(h, reflect(d, n), px, 0.0022, 1e5, false);
    vec3 pool = vec3(0.0); vec2 w = h.xz / P + 0.5 * vec2(N); for (int i = 0; i < 9; i++) { vec2 z = clamp(w + vec2(i % 3 - 1, i / 3 - 1) * 3.0, vec2(0.5), vec2(N) - 0.5); vec4 s = texture(uSim, z / vec2(64.0, 40.0)); vec2 a = (z - 0.5 * vec2(N)) * P - h.xz; float y = max(s.r, 0.8); pool += tone(s) * y / pow(dot(a, a) + y * y, 1.5); }
    c.rgb += c.a * (b.rgb * fr + pool * 0.55 * (0.8 + 0.4 * noise(h.xz * 0.6)));
  }
  vec2 k = vec2(0.0); if (!upw && uView != 2.0) { k = crowd(o, d, X); c.rgb = mix(c.rgb, min(avg, 0.8) * 0.14 * k.y + 0.001, k.x); }
  oCol = vec4(min(c.rgb, vec3(9.0)), k.x);   // alpha: the people, so the beams stay behind them
}
