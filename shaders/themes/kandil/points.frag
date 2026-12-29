flat in vec4 vA; flat in vec3 vC; out vec4 oCol;
void main() {
  float front = texelFetch(uPrev, ivec2(gl_FragCoord.xy), 0).a; if (front < vA.w - 0.12) discard;       // something nearer stands here (last picture's distances)
  vec2 p = gl_PointCoord * 2.0 - 1.0; if (vA.x > 0.5) { p = rot(vA.y) * p; p.y /= vA.z; p.y += 0.25 * p.x * p.x * (1.0 - vA.z); } float r = length(p), w = fwidth(r) + 0.04, a = smoothstep(1.0, 1.0 - 2.0 * w, r);
  if (vA.x < 0.5) a *= 0.7 + 0.5 * r * r; oCol = vec4(vC * a, 0.0);
}
