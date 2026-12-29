in vec2 vQ; in vec3 vC; flat in vec3 vK; out vec4 oCol;
void main() {
  float a = texelFetch(uPrev, ivec2(gl_FragCoord.xy), 0).a; if (a > vK.z) discard;   // behind somebody
  float y = max(abs(vQ.y) * vK.x - (vK.x - 1.0), 0.0); vec2 p = vec2(vQ.x, y) * 1.8; float d2 = dot(p, p), line = exp(-d2 * 1.5) * mix(1.0, 0.55 + 0.45 * vQ.y, 0.5);
  vec2 b = vec2(vQ.x, vQ.y) * 1.8; float r = length(b), ring = smoothstep(1.05, 0.80, r) * (0.30 + 0.70 * smoothstep(0.35, 1.0, r) * sat(0.25 - 0.9 * b.y)), spot = exp(-dot(b - vec2(-0.22, 0.30), b - vec2(-0.22, 0.30)) * 7.0) * 1.3;   // a hanging bead: glass with light gathered at the bottom and one hot spot
  oCol = vec4(vC * mix(line, ring + spot, vK.y), 0.0);
}
