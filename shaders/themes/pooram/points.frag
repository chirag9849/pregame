in vec2 vQ; in vec3 vC; flat in vec2 vK; out vec4 oCol;
void main() {
  float a = texelFetch(uPrev, ivec2(gl_FragCoord.xy), 0).a; if (a > vK.x * 1.02) discard;     // behind silk, an elephant or somebody
  float y = max(abs(vQ.y) * vK.y - (vK.y - 1.0), 0.0); vec2 p = vec2(vQ.x, y) * 1.8; oCol = vec4(vC * exp(-dot(p, p) * 1.4), 0.0);
}
