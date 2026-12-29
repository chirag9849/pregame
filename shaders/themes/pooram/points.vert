out vec2 vQ; out vec3 vC; flat out vec2 vK;     // vK: 1 / depth, length over width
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
void main() {
  int id = gl_VertexID / 6, cv = gl_VertexID % 6; vec2 q = vec2(cv == 1 || cv == 2 || cv == 4 ? 1.0 : -1.0, cv == 2 || cv == 4 || cv == 5 ? 1.0 : -1.0);
  gl_Position = vec4(9.0, 9.0, 9.0, 1.0); vQ = q; vC = vec3(0); vK = vec2(0, 1); vec2 asp = vec2(uRes.x / uRes.y, 1.0), a, b; float w, px = 1.0 / uRes.y; vec3 c; bool top = uView > 2.5;
  if (id < 8 * 120 * 24) {                      // golden willows: every spark draws its own hanging thread
    int j = id / 2880, tr = (id % 2880) / 24, sg = id % 24; float size; vec4 B = burst(j, size); if (B.w < 0.02) return; float age = B.z, life = 5.0;
    vec3 h = hash3(float(tr) * 1.31 + float(j) * 211.0 + 0.5), d; float cz = h.x * 2.0 - 1.0, an = 6.2832 * h.y; d = vec3(sqrt(1.0 - cz * cz) * vec2(cos(an), sin(an)), cz); float V = (0.80 + 0.30 * h.z) * size, k = 1.75, lim = min(age, mix(2.8, 4.6, h.z)), from = max(age - 2.3, 0.0); if (from >= lim) return;
    float t0 = mix(from, lim, float(sg) / 24.0), t1 = mix(from, lim, float(sg + 1) / 24.0), g = top ? 0.0 : 0.50;
    float e0 = (1.0 - exp(-k * t0)) / k, e1 = (1.0 - exp(-k * t1)) / k; a = d.xy * V * e0 * 1.25; b = d.xy * V * e1 * 1.25; a.y -= g * (t0 - e0) / k; b.y -= g * (t1 - e1) / k; a += B.xy + 0.010 * sin(t0 * 3.0 + h.xy * 40.0) * t0; b += B.xy + 0.010 * sin(t1 * 3.0 + h.xy * 40.0) * t1;
    float tq = q.y > 0.0 ? t1 : t0, old = age - tq, tip = exp(-old * 8.0), glit = 0.45 + 1.1 * step(0.55, hash(vec2(float(id), floor(uTime * 14.0 + h.x * 9.0)))); float I = (3.4 * tip + 1.25 * exp(-old * 1.15) * mix(1.0, glit, smoothstep(0.4, 1.4, age))) * exp(-0.42 * tq) * smoothstep(life, life - 1.4, age);
    c = mix(vec3(1.0, 0.36, 0.07), vec3(1.0, 0.70, 0.34), sat(tip + 0.6 * exp(-age * 2.5))) * I * B.w * (top ? 0.75 : 1.15); w = 0.0017 + 0.0007 * tip; vK.x = 0.001;
  } else {                                      // embers from the lamps, and the golden rain of the drop
    float n = float(id - 23040); if (n > 2499.0) return; vec3 h = hash3(n + 0.7), k = hash3(n * 1.7 + 400.0); vec3 ro; mat3 M; float fo; camera(ro, M, fo); float t = uTime * (0.10 + 0.08 * h.x) + 13.0 * h.y, c0 = floor(t), f = fract(t); vec3 r = hash3(n * 2.3 + c0 * 7.7); vec3 P, v; float gain, rain = exp(-0.28 * uDropAge) * (1.0 - smoothstep(0.55, 0.85, uGentle)) * step(uDropAge, 14.0);
    if (n < 700.0) { if (h.z > 0.45 + 0.55 * uEnergy) return; if (top) { P = vec3((r.xy - 0.5) * vec2(3.8, 2.2) + 0.12 * f * (k.xy - 0.5), 0.0); v = vec3(0.004); } else { vec3 L = place(int(k.x * 2.0), int(k.y * 5.0) * 2); L = mix(L, place(int(k.x * 2.0), int(k.y * 5.0) * 2 + 1), 0.5); P = L + vec3(0.5 * (r.x - 0.5) + 1.2 * sin(f * 4.0 + 9.0 * h.y) * f, 2.9 + 5.5 * f, 0.9 * (r.y - 0.5) * 2.0); v = vec3(0.012 * sin(9.0 * f + h.y), 0.016, 0.0); } gain = 1.6 * sin(PI * f) * (0.5 + 0.5 * sin(uTime * (5.0 + 9.0 * k.z) + 40.0 * h.x)); }
    else { if (rain < 0.03 || h.z > rain * 1.3 || uDropAge > 14.0) return; f = fract(uTime * (0.22 + 0.15 * h.x) + h.y); if (top) { float rr = pow(f, 0.7) * 2.3; vec2 dd = vec2(cos(6.2832 * r.x), sin(6.2832 * r.x)); P = vec3(dd * rr, 0.0); v = vec3(dd * 0.016 * (0.4 + rr), 0.0); } else { P = ro + M * vec3((r.x - 0.5) * 22.0, 0.0, 4.0 + 16.0 * r.y); P.y = 12.0 - 13.0 * f; v = vec3(0.02 * sin(9.0 * f + 20.0 * h.y), -0.055, 0.0) * (0.6 + 0.8 * k.x); } gain = 2.2 * rain * smoothstep(0.0, 0.1, f) * smoothstep(1.0, 0.7, f) * (0.3 + 1.9 * k.z * k.z * k.z) * (0.55 + 0.45 * sin(uTime * (9.0 + 14.0 * k.x) + 40.0 * h.x)); }
    if (top) { a = P.xy - v.xy; b = P.xy + v.xy; vK.x = 9.0; w = 0.0030; } else { vec3 A = (P - v - ro) * M, C = (P + v - ro) * M; if (min(A.z, C.z) < 0.5) return; a = A.xy / A.z * fo; b = C.xy / C.z * fo; vK.x = 1.0 / C.z; w = 0.011 / C.z * fo; }
    c = vec3(1.0, 0.42, 0.09) * gain * min(w / (1.6 * px), 1.0) * (0.25 + 0.75 * (1.0 - uQuiet));
  }
  w = max(w, 1.5 * px); vec2 d = b - a; float l = length(d); d = l > 1e-5 ? d / l : vec2(0, 1); float hw = w * 1.7, hl = 0.5 * l + hw; vec2 s = 0.5 * (a + b) + d * q.y * hl + vec2(d.y, -d.x) * q.x * hw; vK.y = hl / hw; vC = c; gl_Position = vec4(s / asp, 0.0, 1.0);
}
