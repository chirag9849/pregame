// Every point is one bird. It writes how much light it takes away into the alpha channel; scene.frag reads that one frame later.
flat out vec2 vHead, vWingA, vWingB; flat out vec3 vK;   // vK: darkness, softness, size in pixels
// a kick tears the flock open along a slanted line (sim.frag, memory 1 and 2) and folds the two sides past each other
vec2 tear(vec2 q, vec4 g) {
  float A = 0.155 * (1.0 - 0.4 * uSlow) * fract(g.w) * smoothstep(0.0, 0.05, g.z) * smoothstep(0.62, 0.15, g.z) * (1.0 - smoothstep(0.1, 0.6, uBuild)) * (1.0 - uQuiet) * smoothstep(0.4, 1.0, uDropAge); vec2 n = normalize(vec2(1.0, 1.1 * hash(g.x * 91.7) - 0.55)), c = q - g.xy; float al = dot(c, vec2(-n.y, n.x)), d = dot(c, n) + 0.018 * sin(al * 17.0 + g.x * 40.0) + 0.010 * sin(al * 41.0 + g.y * 60.0) + 0.030 * (fract(float(gl_VertexID) * 0.618) - 0.5), s = d < 0.0 ? -1.0 : 1.0; A *= exp(-al * al * 5.0);     // an eye, not a ruler line
  return q + n * s * (sqrt(d * d + A * A) - abs(d)) + vec2(0.0, 0.55 * A * s * exp(-abs(d) * 3.5));
}
void main() {
  ivec2 sz = textureSize(uSim, 0), i = ivec2(gl_VertexID % sz.x, gl_VertexID / sz.x); vec4 P = texelFetch(uSim, i, 0), V = texelFetch(uSim, i + ivec2(0, sz.y / 2), 0);
  // the same cameras stand in scene.frag: S = place of the sun in the picture, F = lens, D = distance
  vec2 S = vec2(0.10, -0.075); float F = 1.4, D = 14.0; vec3 p = P.xyz, v = V.xyz, up = vec3(0, 1, 0);
  float keep = 1.0, big = 0.82; float sway = sin(uTime * 0.11 + uViewSeed);
  if (uView > 2.5) { S = vec2(0.0, 0.015); F = 4.5; D = 23.0; keep = 0.55; big = 0.62; }
  else if (uView > 1.5) { S = vec2(-0.16, 0.05); F = 0.62; D = 4.6; keep = 0.16; }
  else if (uView > 0.5) { S = vec2(0.05, 0.02); F = 1.2; D = 12.0; keep = 0.38; big = 0.8; p.yz *= rot(1.35); v.yz *= rot(1.35); up.yz *= rot(1.35); }
  float ya = 0.22 * sway + (uView > 1.5 && uView < 2.5 ? 0.05 * uViewAge : 0.0); mat2 r = rot(ya); p.xz *= r; v.xz *= r; up.xz *= r;
  float z = D - p.z; vec2 q = S + F * p.xy / max(z, 0.05); float asp = uRes.x / uRes.y; q = tear(tear(q, texelFetch(uSim, ivec2(2, 0), 0)), texelFetch(uSim, ivec2(1, 0), 0));
  float seat = fract(P.w * 977.0), wave = spec(0.06, 0.55 * fract(P.w * 131.0) * 0.12 + 0.55 * clamp(0.5 - p.x / 14.0, 0.0, 1.0));
  keep = mix(keep, 1.0, smoothstep(0.45, 0.9, uBuild)); float size = 0.052 * big * (0.8 + 0.5 * seat) * F / max(z, 0.05) * uRes.y, px = max(size, 2.2);      // half the wing span in pixels
  vec3 fw = normalize(v + vec3(0.001, 0.0, 0.0)), ri = normalize(cross(fw, up) + 0.0001), u2 = cross(ri, fw); float a = 0.25 + 0.95 * sin(V.w);
  if (uQuiet > 0.5 && dot(v, v) < 0.3) { px *= 1.7; size *= 1.7; fw = vec3(0.0, 0.9, 0.3); ri = vec3(0.25, 0.0, 0.1); u2 = vec3(0.0); }           // sitting: wings folded, upright
  vHead = fw.xy; vWingA = (ri * cos(a) + u2 * sin(a)).xy; vWingB = (-ri * cos(a) + u2 * sin(a)).xy;
  float focus = uView > 1.5 && uView < 2.5 ? smoothstep(2.4, 0.4, z) : uView > 2.5 ? 0.0 : smoothstep(5.0, 1.0, z) * 0.6;
  float air = exp(-max(z - D, 0.0) * 0.05), cover = min(1.0, size * size / (px * px));
  vK = vec3((size < 5.0 ? 0.55 : 9.0) * cover * air * (0.55 + 1.5 * wave), focus, px);
  gl_PointSize = min(px * 2.0 * (1.0 + focus), 900.0);
  bool off = gl_VertexID < 4 || fract(P.w * 5171.0) > keep || z < 0.25 || size > 420.0 || abs(q.x) > 0.5 * asp + 0.3 || abs(q.y) > 0.8; gl_Position = off ? vec4(9.0, 9.0, 9.0, 1.0) : vec4(q.x * 2.0 / asp, q.y * 2.0, 0.0, 1.0);
}
