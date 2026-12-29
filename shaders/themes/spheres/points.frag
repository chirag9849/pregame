in float vS; flat in vec3 vC; out vec4 oCol;
void main() { oCol = vec4(vC * exp(-vS * vS * 1.6) * (1.0 - texelFetch(uPrev, ivec2(gl_FragCoord.xy), 0).a), 0.0); }
