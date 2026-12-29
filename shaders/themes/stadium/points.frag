flat in vec4 vC; flat in float vS; out vec4 oCol;
void main() {
  vec2 q = gl_PointCoord * 2.0 - 1.0; float r = length(q), a;
  if (vS < 0.5) a = max(exp(-2.6 * r * r) - 0.075, 0.0) * 1.9; else if (vS < 1.5) a = smoothstep(1.0, 0.72, r) * (0.7 + 0.5 * r * r); else a = (0.06 / (0.05 + r * r) - 0.057) * smoothstep(1.0, 0.7, r);
  oCol = vec4(max(vC.rgb * a, 0.0), 0.0);
}
