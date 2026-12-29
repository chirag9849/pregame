// r = light x weight, g = shadow, b = glow of what flies, a = weight. final.frag turns this into the picture.
flat in vec3 vC; flat in vec4 vA; flat in vec4 vB; flat in int vK; out vec4 oCol;
void main() {
  vec2 q = (gl_FragCoord.xy - vC.xy) / vC.z; float r = length(q), e = 1.4 / vC.z;
  if (vK == 1) { oCol = vec4(0, vA.z * smoothstep(1.0, 0.2, r), 0, 0); return; }
  float L = vA.x, m;
  if (vC.z > 3.0 && vA.w < 0.75) {                                                                                          // near: a broken bit of quartz with flat faces
    float an = atan(q.y, q.x) + vB.x, ed = 0.80 + 0.10 * sin(an * 3.0 + vB.y) + 0.08 * sin(an * 5.0 + 2.0 * vB.y); m = smoothstep(ed + max(e, vA.w) * 0.5, ed - max(e, vA.w) * 0.5, r);
    vec3 n = vec3(q / ed, sqrt(max(1.0 - r * r / (ed * ed), 0.0))); vec2 fc = rot(vB.x) * n.xy; fc = mix(fc, (floor(fc * 2.5) + 0.5) / 2.5, 0.75); fc = fc * rot(vB.x); n = normalize(vec3(fc, max(n.z, 0.15)));
    vec3 l = normalize(vec3(vB.w * 0.85, 0.35, 0.30)); float di = sat(dot(n, l)), sp = pow(sat(dot(n, normalize(l + vec3(0, 0, 1)))), 30.0), tr = 0.25 * sat(-dot(n.xy, l.xy)) * (1.0 - n.z);
    L *= mix(0.10 + 1.5 * di + 3.0 * sp + tr, 1.0, sat(vA.w * 1.3)) * (0.7 + 0.5 * hash(floor(fc * 2.5) + vB.x));
  } else m = vA.w > 0.6 ? smoothstep(1.0, 0.72, r) * (0.75 + 0.35 * r) : smoothstep(1.0, 0.25, r) * 1.2;
  m *= vA.z; if (m < 0.002) discard; float w = vA.y; oCol = vec4(L * w * m, 0.0, vK == 0 ? L * m * vB.z : 0.0, w * m);
}
