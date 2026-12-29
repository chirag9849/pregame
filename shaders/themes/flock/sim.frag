// One column and row = one bird. Lower half of the picture: place (xyz) and a fixed random number (w). Upper half: speed (xyz) and wing beat (w).
// The world: the sun stands exactly behind 0,0,0 in every view, so a ball of birds at 0,0,0 swallows it.
in vec2 vUv; out vec4 oCol;

// Three bodies the flock can take. b: this bird's own seat, evenly spread in a ball of radius 1.
vec3 cloud(vec3 b, float t) {
  vec3 p = b * vec3(4.7, 1.05, 1.9); float th = mix(0.22, 1.3, smoothstep(-4.4, 1.8, p.x)) * mix(1.0, 0.40, smoothstep(2.4, 4.7, p.x)); p.yz *= th;
  p.yz *= rot(p.x * 0.34 + t * 0.55);
  p.y += 1.15 * sin(p.x * 0.52 + t * 0.62) + 0.4 * sin(p.x * 1.15 - t * 0.9); p.z += 1.3 * cos(p.x * 0.45 + t * 0.5);
  p += 0.55 * sin(p.yzx * vec3(1.1, 0.95, 1.2) + t * vec3(0.7, 0.9, 0.6)); p += 0.26 * sin(p.zxy * 2.3 + t * vec3(1.1, 0.8, 1.3) + 1.7); p += 0.11 * sin(p.yzx * 5.1 - t * 1.4);
  p.xz *= rot(0.5 * sin(t * 0.21)); p.xy *= rot(0.28 * sin(t * 0.33 + 1.0)); return p + vec3(1.3 * sin(t * 0.27), 0.5 * sin(t * 0.41), 0.0);
}
vec3 funnel(vec3 b, vec3 h, float t) {
  float y = h.x * 2.0 - 1.0, r = 0.42 + 2.7 * pow(abs(y + 0.35), 1.7) + 0.35 * sin(y * 5.0 + t), a = 6.2832 * h.y + t * 1.1 + y * 2.4; r *= 0.80 + 0.35 * h.z + 0.16 * sin(3.0 * a + t);
  vec3 p = vec3(cos(a) * r, y * 3.3, sin(a) * r * 0.8); p.x += 0.8 * sin(y * 2.2 + t * 0.6); p += 0.2 * sin(p.yzx * 2.0 + t); return p;
}
vec3 wings(vec3 b, vec3 h, float t) {   // one huge bird made of birds, beating slowly
  float s = h.x * 2.0 - 1.0, a = abs(s), c = h.y, f = sin(t * 1.5708 - a * 1.1); vec3 p;
  if (h.z < 0.14) p = vec3(b.x * 0.55, b.y * 0.45, b.z * 2.3 + 0.2);
  else { float len = 2.5 * pow(1.0 - a, 0.55) + 0.25 + 0.35 * sin(a * 26.0) * smoothstep(0.55, 1.0, a); p = vec3(sign(s) * (0.2 + 6.6 * a * (1.0 - 0.12 * f * f)), 2.3 * f * pow(a, 1.35) + 0.9 * sin(a * 2.6) + 0.12 * b.y, 1.0 + 0.9 * sin(a * 3.1) - 1.6 * a * a - c * len); }
  p.yz *= rot(-0.95); p.xy *= rot(0.16 * sin(t * 0.2)); return p + 0.10 * sin(p.yzx * 3.0 + t);
}
vec3 ring(vec3 b, vec3 h, float t) {
  float a = 6.2832 * h.x + t * 0.8, w = 0.52 + 0.34 * sin(2.0 * a - t * 2.0), rr = 3.2 + b.x * w + 0.13 * sin(3.0 * a + t); return vec3(cos(a) * rr, sin(a) * rr, b.z * 0.7 + 0.9 * sin(a + t * 0.5));
}
vec3 heart(vec3 b, vec3 h) {
  float a = 6.2832 * h.x, s = h.z < 0.88 ? mix(0.74, 1.0, sqrt(h.y)) : sqrt(h.y); vec2 p = vec2(16.0 * pow(sin(a), 3.0), 13.0 * cos(a) - 5.0 * cos(2.0 * a) - 2.0 * cos(3.0 * a) - cos(4.0 * a) + 2.0) / 16.0;
  return vec3(p * s * 3.1 * (1.0 + 0.10 * uKick), b.z * 0.5);
}
vec3 whale(vec3 b, vec3 h, float turn) {   // side view, head to the right, leaping over the lake once in sixteen beats
  float u = h.x, th = 1.15 * pow(max(1.0 - u, 0.0), 0.75) * smoothstep(-0.10, 0.22, u) + 0.10; vec2 e = b.xy; vec3 p = vec3(3.4 - 6.6 * u, e.y * th * (e.y < 0.0 ? 1.15 : 0.8), b.z * th);
  if (h.z > 0.90) { float s = h.y; p = vec3(1.3 - 1.9 * s + (e.x) * 0.42 * (1.0 - s), -0.75 - 1.7 * s, 0.6); }                                                            // the long fin
  else if (h.z > 0.76) { float s = h.y * 2.0 - 1.0, k = abs(s); p = vec3(-2.95 - 1.0 * k + 0.62 * e.x * (1.0 - k * k), 0.95 * s + 0.25 * k, 0.0); }                                   // the tail
  p.y += -0.085 * p.x * p.x + 0.35 * sin(p.x * 0.7 + turn * 12.0) * smoothstep(1.0, -3.0, p.x); float x = turn * 2.0 - 1.0; p.xy = rot(1.1 * x) * p.xy; return p * 1.12 + vec3(3.6 * x, 1.3 - 2.6 * x * x, 0.0);
}
// After a drop: five rings of birds racing round the sun. vel: how fast this seat moves
vec3 race(vec3 b, vec3 h, float s, out vec3 vel) {
  float n = floor(h.z * 5.0), r = s * (1.45 + 0.62 * n) + 0.20 * b.x, om = (n == 2.0 ? -1.0 : 1.0) * 4.6 / sqrt(r), a = 6.2832 * h.x + 0.22 * sin(6.2832 * h.x * 3.0) + om * uDropAge; vec3 p = vec3(cos(a) * r, 0.16 * b.y, sin(a) * r); vel = vec3(-sin(a), 0.0, cos(a)) * r * om;
  float tx = 0.42 + 0.16 * sin(n * 2.1 + uDropAge * 0.35), tz = 0.55 * sin(n * 2.4 + 0.6 + uDropAge * 0.22); p.yz = rot(-tx) * p.yz; vel.yz = rot(-tx) * vel.yz; p.xy = rot(tz) * p.xy; vel.xy = rot(tz) * vel.xy; return p;
}
// Memory of the look in four birds that are never drawn: 0 sky (from, to, blend, age), 1 tear now (place x y, age, zone + strength), 2 tear before, 3 lamp (open, age, last drop age, last kick age)
float newSky(float old, float s) { float k = mod(old + 1.0 + floor(3.0 * hash(s)), 4.0); return old > 3.5 ? floor(4.0 * hash(s + 2.0)) : hash(s + 5.0) > 0.92 ? 4.0 : k; }
vec4 memory(int n) {
  vec4 s = texelFetch(uSim, ivec2(0), 0), g = texelFetch(uSim, ivec2(1, 0), 0), o = texelFetch(uSim, ivec2(2, 0), 0), l = texelFetch(uSim, ivec2(3, 0), 0); float r = uTime * 1.37 + uViewSeed;
  if (n == 0) {
    if (s.w == 0.0) { float k = floor(4.0 * hash(uViewSeed + 0.5)); return vec4(k, k, 1.0, 0.01); }
    bool drop = uDropAge < 0.3 && l.z > uDropAge + 0.5; if (drop) return vec4(s.y, newSky(s.y, r), 0.0, 0.01); if (s.w > 34.0 && uBuild < 0.3 && uDropAge > 20.0) return vec4(s.y, newSky(s.y, r), 0.0, 0.01);
    return vec4(s.xy, min(1.0, s.z + uDt / (uDropAge < 3.0 ? 0.12 : 10.0)), s.w + uDt);
  }
  bool hit = uKickAge < l.w && uKick > 0.25 && g.z > 0.2 || g.w == 0.0;
  if (n == 1) { if (!hit) return vec4(g.xy, g.z + uDt * mix(1.0, 0.55, uSlow), g.w); float z = mod(floor(g.w) + 1.0 + step(0.5, hash(r)), 3.0), j = hash(r + 3.0) - 0.5, sx = 0.0; vec2 m = vec2(0.0), S = uView < 0.5 ? vec2(0.10, -0.075) : uView < 1.5 ? vec2(0.05, 0.02) : uView < 2.5 ? vec2(-0.16, 0.05) : vec2(0.0, 0.015);
    // where is the flock in the picture? ask 64 birds, then tear its left, its far right or its middle
    for (int i = 0; i < 64; i++) { vec3 p = texelFetch(uSim, ivec2(i * 7 + 9, (i * 37) % 250 + 2), 0).xyz; if (uView > 0.5 && uView < 1.5) p.yz *= rot(1.35); m += p.xy / 64.0; sx += p.x * p.x / 64.0; }
    float f = uView < 1.5 ? 0.100 : uView < 2.5 ? 0.135 : 0.196; sx = sqrt(max(sx - m.x * m.x, 0.2)); m.x += sx * ((z < 0.5 ? -1.0 : z < 1.5 ? 1.15 : 0.05) + 0.4 * j); return vec4(clamp(S + f * m, vec2(-0.75, -0.25), vec2(0.75, 0.4)), 0.0, z + 0.05 + 0.9 * sat(uKick) * uDrums); }
  if (n == 2) return hit ? g : vec4(o.xy, o.z + uDt, o.w);
  float open = l.x, age = l.y + uDt; if (uFlash < 0.2) open = 0.0; else if (open < 0.5 && age > 0.38) { open = 1.0; age = 0.0; } return vec4(open, age, uDropAge, uKickAge);     // the lamp may open at most 2.6 times a second
}
void main() {
  if (gl_FragCoord.x < 4.0 && gl_FragCoord.y < 1.0) { oCol = memory(int(gl_FragCoord.x)); return; }
  ivec2 c = ivec2(gl_FragCoord.xy), sz = textureSize(uSim, 0), i = ivec2(c.x, c.y % (sz.y / 2)); bool isPos = c.y < sz.y / 2;
  vec4 P = texelFetch(uSim, i, 0), V = texelFetch(uSim, i + ivec2(0, sz.y / 2), 0); float id = float(i.x + i.y * sz.x), dt = clamp(uDt, 0.001, 0.033);
  vec3 h = hash3(id + 1.0), h2 = hash3(id * 1.7 + 91.0), d = vec3(0.0); float ca = h2.x * 2.0 - 1.0, an = 6.2832 * h2.y; d = vec3(sqrt(1.0 - ca * ca) * vec2(cos(an), sin(an)), ca);
  vec3 b = d * pow(h2.z, 0.3333) * (h.y > 0.94 ? 1.35 : 1.0);
  float calm = max(uSlow, 1.0 - uDrums), t = uTime * mix(0.55, 0.30, uSlow) + uBeatPhase * 0.10 * uDrums;

  // where this bird wants to be
  float pick = floor(uBeat / (uSlow > 0.5 ? 32.0 : 16.0)), six = floor(pick / 6.0), k = mod((pick - six * 6.0) * (hash(six + 3.0) < 0.5 ? 1.0 : 5.0) + 1.0 + floor(6.0 * hash(six + 11.0)), 6.0); if (uDrums < 0.5 && uSlow < 0.5) k = 0.0;     // six bodies, a new one every four bars
  bool flat_ = k > 1.5; vec3 T = k < 0.5 ? cloud(b, t) * vec3(1.15, 1.2, 1.0) : k < 1.5 ? funnel(b, h, t) : k < 2.5 ? wings(b, h, uBeatPhase * 0.5) : k < 3.5 ? ring(b, h, t) : k < 4.5 ? heart(b, h) : whale(b, h, fract(uBeatPhase / 16.0));
  if (flat_ && uView > 0.5 && uView < 1.5) T.yz = rot(1.35) * T.yz; if (flat_ && uView > 1.5) T *= 0.85;
  float past = clamp(0.5 - 0.5 * b.x, 0.0, 1.0), w0 = spec(0.06, past * 1.1);                                  // the bass of the last second runs from head to tail
  T += d * 0.55 * w0; T *= 1.0 + 0.3 * uDrop * (1.0 - 0.5 * calm);
  float sing = max(0.6 * uMid * (1.0 - uBuild), max(uHold, uHoldLead)); T.x *= 1.0 + (flat_ ? 0.18 : 0.45) * sing; T.y *= 1.0 - 0.15 * sing; T.y += uHold * 0.9 * sin(T.x * 0.35 + uTime * 0.5);
  T += uView < 0.5 ? vec3(flat_ ? 0.0 : -0.6, 2.3, 0.0) : uView < 1.5 ? vec3(0.0, 0.0, 0.0) : uView < 2.5 ? vec3(0.6, 0.2, flat_ ? 0.5 : 2.6) : vec3(0.0, 0.4, 0.0);
  float beats = uDropAge * (uBpm > 1.0 ? uBpm : 125.0) / 60.0, go = smoothstep(2.0, 5.0, beats) * smoothstep(35.0, 31.0, beats) * uDrums; vec3 Tv = vec3(0.0), rv, rp = race(b, h, uView < 0.5 ? 1.45 : 1.15, rv); T = mix(T, rp, go); Tv = rv * go;
  float g = smoothstep(0.05, 0.85, uBuild); vec3 ball = b * (1.62 - 0.12 * uKick) * (uView < 0.5 ? 1.58 : 1.0); ball.xz *= rot(uTime * 1.2 + 6.0 * uBuild * uBuild); ball.xy *= rot(0.4);
  vec3 orbit = T * (1.0 - 0.45 * g); orbit.xy *= rot(2.2 * g * (1.0 - g) * 2.0); T = mix(orbit, ball, g * g * (3.0 - 2.0 * g));
  float w = mix(2.4, 5.2, h.z) * mix(1.0, 0.55, calm); if (flat_) w = mix(3.6, 6.0, h.z) * mix(1.0, 0.7, calm); w = mix(w, 7.0, go); w = mix(w, 10.0, g * g); Tv *= 1.0 - g;
  if (uQuiet > 0.5) {   // silence: some birds sit down on the wires of view 0 (the same curve is drawn in scene.frag), the rest sink below the horizon
    if (h.y < 0.0045 && uView < 0.5) { float x = (h.x * 2.0 - 1.0) * 0.9, n = floor(h2.x * 4.0); x = floor(x * 90.0 + 0.5) / 90.0 + 0.003 * h2.y; T = vec3(x, 0.062 + 0.062 * n + 0.10 * (x - 0.15) * (x - 0.15) * (1.0 + 0.12 * n) + 0.004, 0.0) * 10.0; T.xz = rot(0.22 * sin(uTime * 0.11 + uViewSeed)) * T.xz; }     // undo the slow turn of the camera in points.vert
    else T = uView < 0.5 ? vec3(b.x * 9.0, -7.0 + b.y, b.z * 2.0) : vec3((b.x < 0.0 ? -20.0 : 20.0) + b.x * 4.0, 2.0 + b.y * 3.0, b.z * 2.0);     // elsewhere they leave to both sides
    w = mix(0.9, 1.6, h.z);
  }

  vec3 p = P.xyz, v = V.xyz;
  if (P.w == 0.0) { p = T; v = vec3(1.0, 0.0, 0.0); }
  float loose = smoothstep(0.25, 2.0, uDropAge); w *= mix(0.12, 1.0, loose);
  vec3 a = w * w * (T - p) - 1.7 * w * (v - Tv) - (1.0 - loose) * 1.5 * v;
  vec3 q = p * 0.55 + uTime * 0.25; vec3 curl = vec3(sin(q.z) + cos(q.y * 1.3), sin(q.x * 1.1) + cos(q.z * 1.2), sin(q.y) + cos(q.x * 1.4));     // swirls without sinks
  a += curl * (flat_ ? 0.45 : 1.0) * (1.0 - 0.6 * go) * (1.6 + 3.0 * uDrop * (1.0 - g) + 3.0 * uHigh * (1.0 - g)) * (1.0 - 0.6 * calm) * (1.0 - uQuiet);
  a += (hash3(id + floor(uTime * 9.0) * 7.0) - 0.5) * 9.0 * (1.0 - uQuiet) * (1.0 - 0.5 * g);
  // the kick tears the flock in two along a new line every bar, the springs join it again
  float pa = hash(floor(uBeat / 4.0) + 3.0) * 3.1416; vec3 ax = vec3(cos(pa), 0.55 * sin(pa), 0.3 * sin(pa * 3.0)); float side = sign(dot(b, ax) + 0.12 * (h.x - 0.5));
  a += (ax * side * 1.1 + normalize(p + 0.001) * 0.7 * uDrop) * step(uKickAge, 0.07) * step(0.5, uDropAge) * uKick * (1.0 - g) * (1.0 - 0.8 * uSlow) * (1.0 - 0.8 * go) * (flat_ ? 50.0 : 170.0) * (1.0 + 0.8 * uDrop);
  // the drop: everything flies apart, some of it right past the camera
  if (uDropAge < 0.10) a += normalize(p + d * 0.9 + 0.001) * (0.10 + 0.90 * fract(h.x * 7.31 + h.z * 3.17)) * 620.0 * mix(1.0, 0.35, uSlow);
  v += a * dt; float sp = length(v); v *= min(1.0, 90.0 / max(sp, 0.001)); p += v * dt;
  float flap = V.w + dt * (5.0 + 5.0 * h.x + 0.5 * min(sp, 12.0)) * (1.0 - 0.97 * uQuiet * smoothstep(1.0, 0.2, sp));
  oCol = isPos ? vec4(p, 0.5 + 0.5 * h.y) : vec4(v, mod(flap, 628.3185));
}
