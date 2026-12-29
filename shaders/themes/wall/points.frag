in float vA; in float vSoft; out vec4 oCol;
void main() { float r = length(gl_PointCoord - 0.5) * 2.0, s = max(1.0 - r * r, 0.0); oCol = vec4(vec3(1.0, 0.86, 0.66) * vA * mix(smoothstep(1.0, 0.3, r), s * s, vSoft), 0.0); }
