// name: Starter
// views: 2
in vec2 vUv; out vec4 oCol;
void main() {
  vec2 p = (vUv - 0.5) * vec2(uRes.x / uRes.y, 1.0); if (uView > 0.5) p = p.yx * 0.6;
  float bar = spec(clamp(p.x * 0.55 + 0.5, 0.0, 1.0), 0.0), h = smoothstep(0.004, 0.0, abs(p.y) - 0.3 * bar), w = smoothstep(0.004, 0.0, abs(p.y - 0.2 * wave(vUv.x)) - 0.002);
  oCol = vec4(vec3(0.9, 0.95, 1.0) * (0.25 * h * uSub + w + uStage * exp(-8.0 * abs(p.y + 0.4))), 0.0);
}
