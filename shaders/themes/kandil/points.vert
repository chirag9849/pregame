// Everything small that floats: petals that fall, petals the curtain throws out on the drop, and the fairy lights over the courtyard.
flat out vec4 vA; flat out vec3 vC;   // vA: shape (0 lamp, 1 petal), angle, how flat, distance
vec4 S(int i) { return texelFetch(uSim, ivec2(i, 0), 0); }
const int NF = 9000, NB = 5020, NM = 1980;
void main() {
  int i = gl_VertexID; float f = float(i); vec3 h = hash3(f + 17.0), g = hash3(f * 1.7 + 911.0); vec4 cam = S(0), F = S(1), R = S(2), U = S(3), mv = S(5), gl = S(7); vec3 p, c; vec4 sp = S(16), src = S(17), ev = S(18), cn = S(20); float mt = 1.0, size, shape = 1.0, on = 1.0, flat_ = 1.0, ang = 0.0;
  vec3 pc = h.z < 0.58 ? vec3(1.0, 0.20, 0.010) : h.z < 0.80 ? vec3(1.0, 0.36, 0.02) : vec3(0.95, 0.06, 0.13); float light = 0.025 + 0.22 * gl.x;
  if (i < NF) {                                                                   // falling: the box of air goes along with the camera
    vec3 B = vec3(11.0, 9.5, 15.0); float v = 0.45 + 0.4 * g.x, t = mv.y; p = vec3(h.x * B.x, g.y * B.y - v * t, h.y * B.z); p.x += 0.35 * sin(t * (0.7 + g.z) + f); p.z += 0.25 * cos(t * (0.6 + g.x) + f); vec3 o = vec3(cam.x - B.x * 0.5, 0.0, cam.z + 0.45); p = o + mod(p - o, B);
    on = step(fract(f * 0.61803), gl.z); size = 0.020 + 0.016 * g.z; flat_ = 0.35 + 0.65 * abs(sin(t * (1.5 + 2.0 * g.y) + f)); ang = f + t * (g.x - 0.5) * 3.0; c = pc * light * (0.35 + 0.65 * flat_);
  } else if (i < NF + NB) {                                                       // thrown out by the curtain as it parts
    float t = uDropAge - 0.02 * h.x, k = 1.6 + g.x; if (t < 0.0 || t > 9.0 || fract(f * 0.618) > 0.58) on = 0.0; float ang0 = 6.2832 * h.y, x0 = (h.x - 0.5) * 3.6; vec3 v = vec3(x0 * 1.4 + 2.6 * cos(ang0) * g.y, 1.6 + 3.4 * g.z * g.z + 1.8 * sin(ang0), 3.0 - 7.5 * g.x * g.y); 
    p = vec3(cam.x + x0 * 0.7, cam.y + (g.z - 0.45) * 2.8, cam.z + U.w) + v * (1.0 - exp(-k * max(t, 0.0))) / k * 1.5; p.y -= 0.55 * max(t - 0.25, 0.0) * (0.7 + 0.6 * h.x); p.x += 0.2 * sin(t * 2.0 + f) * sat(t); if (p.y < 0.02) on = 0.0;
    size = 0.022 + 0.018 * g.y; flat_ = 0.3 + 0.7 * abs(sin(t * (3.0 + 4.0 * g.y) + f)); ang = f + t * (h.y - 0.5) * 9.0; c = pc * (light * 1.2 + 0.10 * exp(-t * 1.5)) * (0.35 + 0.65 * flat_) * smoothstep(9.0, 6.0, t);
  } else {                                                                        // fairy lights: sagging lines from wall to wall, and strings down the two walls
    int q = i - NF - NB; bool mir = q < NM; if (!mir) q -= NM; g = hash3(float(q) * 1.7 + 911.0); shape = 0.0; size = 0.022; c = vec3(1.0, 0.58, 0.25);
    if (q < 1980) { float s = float(q / 90), u = float(q % 90) / 89.0, z = 0.8 + s * 1.25; float a = mod(s, 2.0) < 0.5 ? 1.0 : -1.0; p = vec3(mix(-7.9, 7.9, u), 9.1 - 1.9 * 4.0 * u * (1.0 - u) + 0.05 * sin(mv.z * 1.2 + s + u * 6.0), z + a * (u - 0.5) * 2.4); float run = fract(u * 1.0 + s * 0.09 - uBeatPhase * 0.25); c *= 0.30 + 0.5 * gl.x + 0.5 * sp.x * smoothstep(0.55, 1.0, run) + 1.6 * sp.w * step(0.82, hash(float(q) + cn.w * 3.1)); vec3 e = p - src.xyz; float far = length(e * vec3(1.0, 0.6, 1.0)) - 15.0 * ev.x; c *= 1.0 + 12.0 * src.w * exp(-far * far * 0.35) * exp(-1.0 * ev.x); if (mir) { p.y = -p.y / 1.9; vec3 v = p - cam.xyz; mt = cam.y / (cam.y - p.y); vec3 w = cam.xyz + v * mt; p.x += 0.10 * sin(w.z * 7.0 + uTime * 1.7); on = abs(w.x) < 5.3 && w.z > 2.6 && mt > 0.0 ? 1.0 : 0.0; c *= 0.42; } }
    else { int w = q - 1980; float s = float(w / 34), u = float(w % 34) / 33.0; p = vec3(mod(s, 2.0) < 0.5 ? -7.85 : 7.85, 8.6 - 3.6 * u, 2.6 + floor(s * 0.5) * 1.6); c *= 0.22 + 0.5 * gl.x ; vec3 e = p - src.xyz; float far = length(e) - 15.0 * ev.x; c *= 1.0 + 11.0 * src.w * exp(-far * far * 0.35) * exp(-1.0 * ev.x); on = s < 30.0 ? 1.0 : 0.0; }
    c *= 3.2 * (1.0 - 0.8 * uBuild) * (0.75 + 0.5 * g.y);
  }
  vec3 d = p - cam.xyz; float z = dot(d, F.xyz); vec2 s = vec2(dot(d, R.xyz) * uRes.y / uRes.x, dot(d, U.xyz)) / (max(z, 0.01) * cam.w); if (z < 0.35) on = 0.0;
  float r = size / (z * cam.w) * uRes.y * 0.5, coc = min(abs(1.0 / z - 1.0 / F.w) * R.w * uRes.y / 1080.0, 60.0), back = min(abs(1.0 / z - 1.0 / F.w) * R.w, 9.0); if (shape < 0.5) coc = coc > 9.0 ? coc : 0.0;
  float rr = max(length(vec2(r, coc)), 1.1); c *= r * r / (rr * rr) * (shape > 0.5 ? 1.0 : 1.0); if (coc > r) flat_ = mix(flat_, 1.0, sat((coc - r) / r));
  if (rr > 90.0 || max(c.r, c.g) < 0.0008) on = 0.0; gl_PointSize = on > 0.5 ? rr * 2.0 + 2.0 : 0.0; gl_Position = on > 0.5 ? vec4(s, 0.0, 1.0) : vec4(9.0, 9.0, 0.0, 1.0); vA = vec4(shape, ang, flat_, z * mt); vC = c;
}
