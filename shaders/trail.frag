// Shutter persistence: longer while things move. Alpha carries how far out of focus each pixel is.
in vec2 vUv; out vec4 oCol;
uniform sampler2D uTex, uPrev;
uniform vec2 uRes;
uniform float uTime, uDt, uKick, uCalm, uMotion;
float lum(vec3 c) { return dot(c, vec3(0.25, 0.6, 0.15)); }
vec3 safe(vec3 c) { float s = c.r + c.g + c.b; return (s >= 0.0 && s < 1000.0) ? clamp(c, 0.0, 30.0) : vec3(0.0); } // NaN and Inf fail the test
void main() {
  vec2 px = 1.0 / uRes, p = vUv - 0.5;
  vec2 q = 0.5 + p * (1.0 - 0.006 * uKick);      // old image creeps outwards on a kick
  vec4 ca = texture(uTex, vUv);
  vec3 cur = safe(ca.rgb);
  vec4 pa = texture(uPrev, q);
  vec3 old = safe(pa.rgb), far = safe(texture(uPrev, q + 9.0 * uRes.y / 540.0 * px * vec2(cos(uTime * 150.0), sin(uTime * 150.0))).rgb);
  float dt = clamp(uDt, 0.002, 0.1), lo = lum(old), lc = lum(cur);
  float small = smoothstep(0.25, 0.8, (lo - lum(far)) / (lo + 0.02));           // far tap spins per frame: lights score 1, edges about half, flat wash 0
  float keep = exp2(-dt / mix(0.006 + 0.024 * uMotion, 0.020, small));          // half-life in seconds
  keep *= mix(1.0, 0.3, smoothstep(0.0, 0.6, (lc - lo) / (lc + lo + 0.01)));    // a rising strobe lands at once
  keep *= mix(mix(0.12, 1.0, small), 1.0, smoothstep(0.02, 0.35, lc / (lo + 0.01)));   // a lamp that goes out is out
  oCol = vec4(mix(cur, max(old, cur * 0.6), keep), mix(clamp(ca.a, 0.0, 1.0), clamp(pa.a, 0.0, 1.0), min(keep, 0.7)));
}
