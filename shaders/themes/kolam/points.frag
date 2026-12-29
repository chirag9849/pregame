in vec3 vQ; in vec3 vC; out vec4 oCol;
void main() {
  float x = vQ.x, core = exp(-x * x * 0.9), halo = exp(-abs(x) * 0.8) * (1.0 - smoothstep(2.0, 3.4, abs(x)));
  float i = vQ.z > 0.5 ? core * 5.0 * vQ.y * (1.0 - vQ.y) * (0.6 + vQ.y) * 1.6 : mix(core * 1.6 + halo * 0.12, core * 0.55 + halo * 0.35, vQ.y); oCol = vec4(vC * i + vec3(0.9, 0.95, 1.0) * lum(vC) * core * 0.12 * (1.0 - vQ.y * (1.0 - vQ.z)), 0.0);
}
