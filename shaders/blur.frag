// Thirteen tap gaussian in seven linear reads.
in vec2 vUv; out vec4 oCol;
uniform sampler2D uTex;
uniform vec2 uDir, uTexel;
vec3 two(vec2 d) { return texture(uTex, vUv + d).rgb + texture(uTex, vUv - d).rgb; }
void main() {
  vec2 d = uDir * uTexel;
  vec3 c = texture(uTex, vUv).rgb * 0.1610 + two(d * 1.4584) * 0.2606 + two(d * 3.4040) * 0.1202 + two(d * 5.3518) * 0.0387;
  oCol = vec4(c, 1.0);
}
