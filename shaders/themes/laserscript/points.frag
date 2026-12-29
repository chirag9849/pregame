// One stroke of the beam: a hard white-hot core, a short halo in the laser colour, and a knot where the beam stops or turns.
flat in vec4 vAB; flat in vec4 vW; flat in vec4 vCore; flat in vec3 vHalo; out vec4 oCol;
void main() {
  vec2 p = gl_FragCoord.xy - vAB.xy, ab = vAB.zw - vAB.xy; float L = max(length(ab), 1e-3); vec2 d = L > 0.01 ? ab / L : vec2(1.0, 0.0); float t = dot(p, d), w = mix(vW.x, vW.y, clamp(t / L, 0.0, 1.0)), h = abs(dot(p, vec2(-d.y, d.x)));
  float ea = vW.z > 0.5 ? 1.0 : clamp(t + 0.5, 0.0, 1.0), eb = vW.w > 0.5 ? 1.0 : clamp(L - t + 0.5, 0.0, 1.0), r = length(vec2(max(max(-t, t - L), 0.0), h));
  float s = min(L, 12.0), ha = vW.z > 0.5 ? 1.0 : clamp(t / s + 0.5, 0.0, 1.0), hb = vW.w > 0.5 ? 1.0 : clamp((L - t) / s + 0.5, 0.0, 1.0);   // the halo of two joined strokes melts together
  float core = (1.0 - smoothstep(w - 0.8, w + 0.8, r)) * ea * eb, halo = max(exp(-r / (w * 1.5)) - 0.035, 0.0) * ha * hb;
  float knot = (vW.z > 0.5 ? exp(-dot(p, p) / (w * w * 2.6)) : 0.0) + (vW.w > 0.5 ? exp(-dot(p - ab, p - ab) / (w * w * 2.6)) : 0.0);
  oCol = vec4(vCore.rgb * (core + vCore.a * knot) + vHalo * halo, 0.0);
}
