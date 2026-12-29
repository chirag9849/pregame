flat in vec4 vA; flat in vec4 vC; in vec2 vE; out vec4 oCol;
float er(float x) { return tanh(1.2 * x); }
void main() {
  float d = texelFetch(uPrev, ivec2(gl_FragCoord.xy), 0).a, ad = abs(d); vec3 c = vec3(0);                 // the picture before keeps how far each pixel is; below zero: wet ground or water
  if (vA.x < 0.5) { if (ad < vA.w - 2.5 - 0.02 * vA.w) discard; float w = vA.y, x = vE.x, h = 0.5 * vA.z; c = vC.rgb * exp(-1.4 * vE.y * vE.y / (w * w)) * 0.75 * w / max(vA.z, 0.02) * (er((x + h) / w) - er((x - h) / w)); }
  else if (vA.x < 1.5) { if (ad < vA.w - 2.5 - 0.02 * vA.w) discard; float q = length(vE) / vA.y; c = vC.rgb * (0.7 * exp(-q * q * 9.0) + 0.3 * exp(-q * 3.2)) * smoothstep(1.0, 0.6, q) * 1.4; }
  else { if (d > 0.0) discard;
    if (vA.x > 3.5) { c = vC.rgb * exp(-1.2 * vE.y * vE.y / (vA.y * vA.y)); }
    else { float y = vE.y / vA.z, n = noise(vec2(vE.x / vA.y * 0.7 + vC.a * 40.0, vE.y * mix(0.35, 0.12, smoothstep(10.0, 200.0, vA.z)) + uTime * 1.5 * (0.3 + uEnergy) + vC.a * 90.0));
      c = vC.rgb * exp(-1.2 * vE.x * vE.x / (vA.y * vA.y) * (1.2 - 0.5 * n)) * (exp(-3.0 * (y - 1.0) * (y - 1.0)) + 0.35 * exp(-y)) * smoothstep(0.0, 0.12, y) * smoothstep(2.0, 1.2, y) * (0.35 + 1.1 * n); } }
  oCol = vec4(min(c, vec3(9.0)), 0.0);
}
