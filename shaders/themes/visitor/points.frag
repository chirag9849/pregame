in vec3 vC; out vec4 oCol;
void main() { vec2 q = gl_PointCoord * 2.0 - 1.0; float a = exp(-dot(q, q) * 2.6) - 0.07; if (a <= 0.0) discard; oCol = vec4(vC * a, 0.0); }
