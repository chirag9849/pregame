in vec3 vC; out vec4 oCol;
void main() { vec2 p = gl_PointCoord * 2.0 - 1.0; float d = dot(p, p); if (d > 1.0) discard; oCol = vec4(vC * (exp(-7.0 * d) + 0.25 * (1.0 - d) * (1.0 - d)), 0.0); }
