// Five tap dual filter downsample. Karis weights stop single hot pixels from shimmering.
in vec2 vUv; out vec4 oCol;
uniform sampler2D uTex;
uniform vec2 uTexel;
vec4 tap(vec2 o, float w) {
  vec3 c = clamp(texture(uTex, vUv + o * uTexel).rgb, 0.0, 30.0);
  w /= 1.0 + 0.35 * max(c.r, max(c.g, c.b));
  return vec4(c * w, w);
}
void main() {
  vec4 s = tap(vec2(0.0), 4.0) + tap(vec2(1.0, 1.0), 1.0) + tap(vec2(-1.0, 1.0), 1.0) + tap(vec2(1.0, -1.0), 1.0) + tap(vec2(-1.0), 1.0);
  oCol = vec4(s.rgb / s.a, 1.0);
}
