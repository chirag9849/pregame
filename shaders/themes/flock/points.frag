flat in vec2 vHead, vWingA, vWingB; flat in vec3 vK; out vec4 oCol;
float wing(vec2 q, vec2 w, vec2 h, float e) {   // a swept wing: t runs out along the wing, s along the bird
  vec2 n = vec2(-w.y, w.x) / max(length(w), 0.02); float dh = dot(h, n); if (abs(dh) < 0.16) h += n * ((dh < 0.0 ? -0.16 : 0.16) - dh);   // never quite edge-on
  float det = w.x * h.y - w.y * h.x, k = max(abs(det), 0.003) * (det < 0.0 ? -1.0 : 1.0), t = (q.x * h.y - q.y * h.x) / k, s = (w.x * q.y - w.y * q.x) / k;
  float lead = 0.10 + 0.52 * t - 0.95 * t * t, half_ = 0.5 * (0.36 * pow(clamp(1.0 - t, 0.0, 1.0), 0.65) + 0.02), m = half_ - abs(s - lead + half_), ee = e / max(abs(k), 0.15);
  return smoothstep(-ee, ee, m) * smoothstep(-e, e, t + 0.02) * smoothstep(-e, e, 1.0 - t);
}
void main() {
  vec2 q = vec2(gl_PointCoord.x, 1.0 - gl_PointCoord.y) * 2.0 - 1.0; float a;
  if (vK.z < 5.0) a = smoothstep(1.0, 0.15, length(q));
  else { q *= 1.0 + vK.y; float e = 1.5 / vK.z + 0.32 * vK.y, l = length(vHead) + 0.001; vec2 h = vHead / l; float u = dot(q, h) / max(l, 0.25), x = abs(dot(q, vec2(-h.y, h.x)));
    float wd = 0.085 * sqrt(max(1.0 - pow((u - 0.02) / 0.42, 2.0), 0.0)) + 0.05 * smoothstep(-0.2, -0.5, u) * smoothstep(-0.56, -0.5, u);
    float body = smoothstep(-e, e, wd - x) * smoothstep(0.6 + e, 0.5, abs(u)); a = max(body, max(wing(q, vWingA, vHead, e), wing(q, vWingB, vHead, e))); a *= smoothstep(1.0 + vK.y, 0.9, length(q)); }
  if (a * vK.x < 0.004) discard; oCol = vec4(0.0, 0.0, 0.0, a * vK.x);
}
