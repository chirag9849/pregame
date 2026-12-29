// Powder. 0..449 soft clouds and 450..31999 grains thrown out by the drop; 32000..33599 a puff at every kick, the rest a small splash at every snare. The camera is the one of scene.frag.
out vec4 vCol; out float vKind; out float vSeed;
const vec2 AT = vec2(1280.0, 1620.0), DOM = vec2(3.84, 2.16);
vec4 mem(int i) { return texelFetch(uSim, ivec2(400 + i, 1500), 0); }
vec4 at(vec2 p, float y) { return textureLod(uSim, (vec2(0, y) + clamp((p / DOM + 0.5) * vec2(1280, 720), vec2(0.5), vec2(1279.5, 719.5))) / AT, 0.0); }
void cam(vec4 m0, out vec3 ro, out vec3 ta, out vec3 up, out float fov) {
  float a = uViewAge, sd = uViewSeed, side = hash(sd) < 0.5 ? -1.0 : 1.0, drift = sin(uTime * 0.07), push = 0.02 * exp(-uKickAge * 7.0) * uKick, back = smoothstep(0.0, 0.8, max(max(m0.x, m0.y), 0.45 * mem(1).w)); up = vec3(0, 1, 0);
  if (uView < 0.5) { ro = vec3(0.55 * sin(uTime * 0.05 + 0.8), 0.20 * drift, 3.55 - 0.25 * m0.z); ta = vec3(0.04 * drift, 0, -0.1); fov = 0.262; }
  else if (uView < 1.5) { ro = mix(vec3(-1.32 * side, -0.35 + 0.5 * hash(sd + 3.0) + 0.05 * drift, 0.46 + 0.05 * drift), vec3(-2.25 * side, -0.55, 1.95), back); ta = mix(vec3(0.35 * side, 0.10 * drift, -0.42), vec3(0.05 * side, 0.0, 0.15), back); up = vec3(0, 0, 1); fov = mix(0.50, 0.44, back); }
  else if (uView < 2.5) { vec2 c = (hash2(vec2(sd, 4.0)) - 0.5) * vec2(1.5, 0.6); c += 0.05 * vec2(a * 0.15, sin(a * 0.1)); ro = vec3(c + vec2(-0.30 * side, -0.42), 0.75 + 0.85 * m0.x + 0.4 * m0.z); ta = vec3(c, -0.32); fov = 0.36; }
  else { ro = vec3(1.95 * side, -1.05, 1.05 + 0.1 * drift); ta = vec3(0.50 * side, -0.02, -0.12); up = normalize(vec3(0.12 * side, 1, 0.25)); fov = 0.40; }
  ro.z -= push * (uView > 0.5 && uView < 2.5 ? -0.5 : 1.0);
}
void main() {
  int id = gl_VertexID; float n = float(id); vec3 h = hash3(n + 0.5), g = hash3(n * 1.7 + 311.0); vec4 m0 = mem(0), m2 = mem(2); vCol = vec4(0.0); vSeed = h.x * 91.0; vKind = id < 450 ? 1.0 : 0.0;
  gl_Position = vec4(9.0, 9.0, 9.0, 1.0); gl_PointSize = 1.0; bool puff = id >= 32000, snare = id >= 33600; float age = snare ? uSnareAge : puff ? uKickAge : uDropAge, big = mix(1.0, 0.35, uSlow);
  if (age > (puff ? 0.9 : 9.0) || puff && uDrums < 0.5) return;
  // bursts, hangs in the air for a moment, then goes on and sinks
  vec3 p, v; float tau, life;
  if (puff) { float r = sqrt(h.x) * 0.16, a = 6.2832 * h.y; vec2 o = vec2(cos(a), sin(a)); p.xy = (snare ? mem(15).xy : m2.xy) + o * (snare ? 0.05 * sqrt(-2.0 * log(max(h.x, 1e-3))) * (0.4 + 1.2 * noise(o * 2.5 + m2.xy * 9.0)) : r); p.z = at(p.xy, 720.0).x; v = vec3(o * (0.25 + 0.5 * g.x), 0.5 + 1.1 * g.y * g.y) * (0.3 + 0.7 * uEnergy); tau = age; if (snare) { v *= vec3(1.9, 1.9, 1.5) * (0.5 + noise(o * 2.0 + m2.yx * 7.0)); tau += 0.05; } life = smoothstep(0.9, 0.2, age) * uEnergy * (snare ? 1.6 : 1.0) * (1.0 - 0.7 * uSlow); }
  else {
    float e = sqrt(-2.0 * log(max(h.x, 1e-3))), a = 6.2832 * h.y; p = vec3(0.62 * e * cos(a), 0.36 * e * sin(a), 0.25); p.xy = clamp(p.xy, vec2(-1.45, -0.75), vec2(1.45, 0.75)); vec3 d = normalize(vec3(p.xy * vec2(1.0, 1.3) + 0.5 * (g.xy - 0.5), 0.55 + 0.6 * g.z));
    v = d * (0.8 + 3.4 * g.x * g.x) * big; tau = 0.42 * (1.0 - exp(-age * 5.5)) + 0.035 * age + 0.10 * max(age - 1.1, 0.0); life = smoothstep(0.0, 0.05, age) * (1.0 - smoothstep(2.0 + 5.0 * h.z, 3.0 + 6.0 * h.z, age)) * big;
    if (id < 450) { v *= 0.55; life *= smoothstep(0.0, 0.25, age) * (1.0 - smoothstep(1.5, 6.0, age)); }
  }
  p += v * (1.0 - exp(-2.2 * tau)) / 2.2 + vec3(0, -0.22 * tau * tau * (puff ? 1.0 : 1.6), 0); float w = 1.5 * tau; p += 0.10 * tau * vec3(sin(p.y * 5.0 + n + uTime * 0.4), cos(p.x * 4.0 + uTime * 0.3), sin(p.x * 3.0 + 1.0));
  vec3 ro, ta, up; float fov; cam(m0, ro, ta, up, fov); vec3 f = normalize(ta - ro), rt = normalize(cross(f, up)), u = cross(rt, f), q = p - ro; float z = dot(q, f); if (z < 0.12) return;
  vec2 s = vec2(dot(q, rt), dot(q, u)) / (z * fov); gl_Position = vec4(s.x * uRes.y / uRes.x, s.y, 0.0, 1.0);
  float px = uRes.y * 0.5 / (z * fov); vec2 src = puff ? p.xy : p.xy * 0.0 + vec2(0.62 * cos(6.2832 * h.y), 0.36 * sin(6.2832 * h.y)) * sqrt(-2.0 * log(max(h.x, 1e-3)));
  float pick = noise(src * 1.6 + 40.0 + floor(uBeat / 64.0)) * 3.6 - 0.3 + 0.5 * (h.z - 0.5); int c = int(clamp(pick, 0.0, 2.99)); vec3 col = mix(mem(4 + c).rgb, mem(7 + c).rgb, g.z * 0.7);
  if (puff) { float kk = mod(uBeat * 3.0 + floor(uBeat / 4.0), 4.0); col = kk > 2.5 ? mem(4).rgb : mem(4 + int(kk)).rgb; if (snare) col = mix(mem(7 + int(mod(kk, 3.0))).rgb, vec3(1.0), 0.18); }
  vec4 lp = mem(11); float lamp = 0.10 + 0.7 * lp.x + 0.4 * max(lp.y, lp.z) + 0.3 * lp.w + 0.3 * mem(12).y + 0.5 * uHold;
  if (id < 450) { gl_PointSize = clamp(px * (0.22 + 0.30 * h.z) * (0.5 + 1.2 * tau), 4.0, 900.0); vCol = vec4(col * lamp * 0.065, 1.0) * life; }
  else { float r = 0.0022 + 0.0060 * h.z * h.z * h.z, d = px * r * 2.0; gl_PointSize = clamp(d, 1.6, 26.0); float fade = min(1.0, d * d / 2.6) / max(1.0, d * d / 200.0); vCol = vec4((col + 0.015) * lamp * 1.15 * fade, 1.0) * life; }
}
