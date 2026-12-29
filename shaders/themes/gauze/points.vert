// The cloth: 14 layers across the way, 4 lengths in each, every one a grid of 84 x 48 squares worked out here, and once more upside down and coarser as the picture in the black floor. Drawn adding light, so black stays black and layers shine through each other.
const float SP = 2.6; const int NU = 84, NV = 48, MU = 48, MV = 20, PAN = 4;
out vec3 vP; out vec3 vN; out vec2 vS; out vec4 vI; flat out vec4 vC; flat out vec4 vA; flat out vec2 vC2; flat out float vH1;
vec4 S0, S1;
vec4 bead(float strand, float v) {      // place of the hanging strands, smooth in both directions
  float y = clamp(v * 64.0 - 0.5, 0.0, 62.999); int b = int(floor(gl_VertexID < 0 ? 0.0 : strand / 6.0)) * 6; float x = clamp(strand - float(b), 0.0, 4.999); int xi = int(x), yi = int(y); float fx = x - float(xi), fy = y - float(yi); fx = fx * fx * (3.0 - 2.0 * fx);
  return mix(mix(texelFetch(uSim, ivec2(b + xi, yi), 0), texelFetch(uSim, ivec2(b + xi + 1, yi), 0), fx), mix(texelFetch(uSim, ivec2(b + xi, yi + 1), 0), texelFetch(uSim, ivec2(b + xi + 1, yi + 1), 0), fx), fy);
}
float gFar, gOne, gId, gX, gW, gL, gTop, gN, gZ, gStr, gGath, gHand;
vec3 cloth(float u, float v) {
  vec4 b = bead(gStr + clamp(u, 0.0, 1.0) * 5.0, v); float h = gId * 3.7, t = uTime;
  // deep folds that start narrow at the rail, wander, join and open on the way down. The grid wanders with them, so a fold's edge always runs along a grid line and never cuts across in steps
  float wan = ((noise(vec2(u * 1.7 + h, v * 1.2 + t * 0.05)) - 0.5) * 1.5 + (noise(vec2(u * 4.0 + h + 9.0, v * 1.0 - t * 0.03)) - 0.5) * 0.35) * smoothstep(0.0, 0.7, v) * smoothstep(0.0, 0.25, u) * smoothstep(1.0, 0.75, u), f = 2.0 * PI * gN * u;
  float am = (gW > 5.0 ? 1.0 - 0.85 * S1.y : 1.0) * min(gW / gN, 1.3) * mix(0.18, 0.42, smoothstep(0.0, 0.7, v)) * (0.15 + 1.6 * noise(vec2(u * 2.7 + h + 50.0, v * 1.6 + 5.0))), fz = am * (sin(f) + 0.24 * sin(2.0 * f + h)), fx = am * 0.42 * cos(f + 0.4);
  float open = mix(gGath, 1.0, smoothstep(0.0, 0.75, sqrt(v))), x = (u - 0.5 - wan / gN) * gW * open, br = gOne * (gW > 5.0 ? 1.0 : 0.0) * sin(uBeatPhase * PI * 0.125) * sin(PI * clamp(u, 0.0, 1.0)) * sin(PI * 0.5 * v) * 1.3 * (1.0 - S1.y);
  vec3 hang = vec3(gX + x + fx * open + b.z * 0.8 + 0.35 * sin(v * 2.2 + h + t * 0.21) * v, gTop - gL * v + 0.10 * sin(u * 3.0 + h), gZ + fz + b.x + br);
  float w = S0.z, lag = smoothstep(0.0, 1.0, clamp(w * 1.9 - 0.9 * (1.0 - v), 0.0, 1.0));
  if (lag > 0.001) {      // wound round the way into one long silk spiral, hems first
    float th = gHand + S0.w + v * 3.3 + gZ * 0.16, fl = uView > 0.5 && uView < 1.5 ? 1.7 * pow(smoothstep(15.0, -2.0, gZ), 2.0) : 0.0, R = 2.75 + fl + 0.35 * sin(gId * 1.7 + v * 4.0) + fz * 0.9 + 0.5 * b.x; vec3 hel = vec3(cos(th) * R, 3.0 + 1.05 * fl + sin(th) * R, gZ + (u - 0.5) * SP * 1.25 + (v - 0.5) * 1.5 + fx);
    hang = mix(hang, hel, lag);
  }
  return hang;
}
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
void main() {
  S0 = texelFetch(uSim, ivec2(0, 64), 0); S1 = texelFetch(uSim, ivec2(1, 64), 0); gl_Position = vec4(9.0, 9.0, 9.0, 1.0); vP = vN = vec3(0.0); vS = vec2(0.0); vI = vC = vA = vec4(0.0);
  int per = NU * NV * 6, p = gl_VertexID / per, q = gl_VertexID % per, nu = NU, nv = NV; float mir = 0.0;
  if (p >= 14 * PAN) { q = gl_VertexID - 14 * PAN * per; nu = MU; nv = MV; per = MU * MV * 6; p = q / per; q = q % per; mir = 1.0; } int cell = q / 6, k = q % 6, lay = p / PAN, pan = p % PAN; if (lay > 13 || mir > 0.5 && (uView > 1.5 && uView < 2.5 || S0.z > 0.9 && (uView < 0.5 || uView > 1.5))) return;
  float base = floor(S0.x / SP), id = mod(base + float(lay), 1024.0), h0 = hash(vec2(id, float(pan) + 0.5)), h1 = hash(vec2(id + 0.3, float(pan) + 7.5)), h2 = hash(vec2(id + 0.6, float(pan) + 13.5)); vec3 h3 = hash3(id * 4.0 + float(pan) + 31.0);
  gId = id * 4.0 + float(pan); gStr = float((int(mod(id, 16.0)) * 4 + pan) * 6) + 0.0001; gZ = (float(lay) - 1.0) * SP - (S0.x - base * SP) + (h3.x - 0.5) * 1.0;
  float w = S0.z; if (pan == 3 && lay != 3 && h0 < 0.35 * (1.0 - w)) return;
  gX = pan == 0 ? -3.3 - 0.9 * h1 : pan == 1 ? 3.3 + 0.9 * h1 : pan == 2 ? (uView > 0.5 && uView < 1.5 ? 1.0 : h0 < 0.5 ? -1.0 : 1.0) * 7.6 + h1 - 0.5 : (h1 - 0.5) * 1.6;
  gW = pan == 3 ? 1.9 + 0.9 * h2 : 2.7 + 1.3 * h2; gL = 9.0 + 3.0 * h3.y; gTop = gL + 0.10 + (pan == 3 ? 0.0 : 1.0) * h3.z * h3.z; gN = 2.4 + 2.0 * h2 + 1.0 * h0; gGath = 0.35 + 0.6 * h3.y; gHand = float(pan) * PI * 0.5;
  gFar = smoothstep(7.0, 22.0, gZ) * (1.0 - w); gW *= 1.0 + 0.40 * gFar;
  gOne = max(S1.y, S1.w) * (1.0 - w); float one = pan == 3 && lay == 3 ? 1.0 : 0.0; if (gOne > 0.99 && one < 0.5) return;      // a slow song or silence: only one wide sheet stays
  // near the camera the cloth is drawn aside, like a curtain one walks through
  float part = (1.0 - w) * smoothstep(4.5, 0.3, gZ) * (uView < 0.5 || uView > 1.5 ? 1.0 : 0.0); gX += (gX < 0.0 ? -1.0 : 1.0) * part * (pan == 3 ? 2.6 : 0.5); gW *= 1.0 - 0.45 * part * (pan == 3 ? 1.0 : 0.0);
  if (one > 0.5 && gOne > 0.0) { float k = smoothstep(0.0, 1.0, gOne); gX *= 1.0 - k; gW = mix(gW, 11.5, k); gN = mix(gN, 7.0, k); gGath = mix(gGath, 0.92, k); gZ = mix(gZ, uView > 2.5 ? 13.0 : 7.0, k); gL = mix(gL, 9.6, k); gTop = mix(gTop, 9.75, k); }
  vec2 g = vec2(float(cell % nu), float(cell / nu)) + (k == 0 ? vec2(0, 0) : k == 1 || k == 3 ? vec2(1, 0) : k == 2 || k == 5 ? vec2(0, 1) : vec2(1, 1)); g /= vec2(float(nu), float(nv));
  vec3 C, F, R, U; float fo; camera(C, F, R, U, fo);
  vec3 P = cloth(g.x, g.y), a = cloth(g.x + 0.006, g.y) - P, b = cloth(g.x, g.y + 0.012) - P; vN = cross(a, b); vP = P; vS = g; if (mir > 0.5) P.y = -P.y;
  vec3 d = P - C; float z = dot(d, F); gl_Position = vec4(dot(d, R) * fo * uRes.y / uRes.x, dot(d, U) * fo, z * 0.98 - 0.1, z);
  vI = vec4(gZ, length(a) / 0.006, gW, gL * (mir > 0.5 ? -1.0 : 1.0)); vC = vec4(C, fo); vA = vec4(id, h0, one, h2); vC2 = vec2(gFar, gOne); vH1 = h1;
}
