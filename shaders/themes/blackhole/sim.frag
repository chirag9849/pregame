// The disc of the black hole, unrolled: x = angle, y = radius (log). r knots thrown in by kicks, g and a streaks of gas, b waves running outwards.
// The lowest row holds slow values: 0 = camera angle, build, sky open after a drop, drops so far; 1 = held note, calm, last drop age, disc clock; 2 = kicks so far, last kick age, silence, wave clock;
// 3 = which plasma, how long, how long calm, the last one that was not amber; 4 to 7 = its colours (deep, middle, hot, sky) as they glide; 8 = the flash, never more than three a second
in vec2 vUv; out vec4 oCol;
const float RIN = 2.7, ROUT = 15.0, SPIN = 9.0;
float pn(vec2 p, float P) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); float a = mod(i.x, P), b = mod(i.x + 1.0, P); return mix(mix(hash(vec2(a, i.y)), hash(vec2(b, i.y)), f.x), mix(hash(vec2(a, i.y + 1.0)), hash(vec2(b, i.y + 1.0)), f.x), f.y); }
vec2 gas(float u, float v) {
  float big = pn(vec2(u * 5.0, v * 7.0 + 3.0), 5.0) * 0.6 + pn(vec2(u * 11.0, v * 17.0), 11.0) * 0.4;
  float s = pn(vec2(u * 7.0, v * 46.0), 7.0) * 0.45 + pn(vec2(u * 17.0, v * 105.0 + 9.0), 17.0) * 0.33 + pn(vec2(u * 43.0, v * 215.0), 43.0) * 0.22;
  float w = pn(vec2(u * 29.0, v * 34.0 + 50.0), 29.0) * 0.55 + pn(vec2(u * 71.0, v * 83.0), 71.0) * 0.45;
  return vec2(s * (0.45 + 1.1 * big), w * 0.6 + 0.4 * s);
}
vec3 plasma(float id, int k) {                                                             // amber, blue-white, violet-magenta, teal, crimson
  int i = int(id + 0.5);
  if (k == 0) return i == 0 ? vec3(1.0, 0.27, 0.055) : i == 1 ? vec3(0.07, 0.24, 1.25) : i == 2 ? vec3(0.42, 0.05, 1.25) : i == 3 ? vec3(0.01, 0.48, 0.52) : vec3(1.15, 0.045, 0.03);
  if (k == 1) return i == 0 ? vec3(1.0, 0.56, 0.22) : i == 1 ? vec3(0.34, 0.62, 1.30) : i == 2 ? vec3(1.10, 0.24, 0.70) : i == 3 ? vec3(0.12, 0.96, 0.80) : vec3(1.2, 0.20, 0.11);
  if (k == 2) return i == 0 ? vec3(1.0, 0.90, 0.76) : i == 1 ? vec3(0.84, 0.94, 1.12) : i == 2 ? vec3(1.10, 0.78, 1.0) : i == 3 ? vec3(0.80, 1.04, 0.96) : vec3(1.1, 0.80, 0.66);
  return i == 0 ? vec3(1.0, 0.66, 0.48) : i == 1 ? vec3(0.95, 0.62, 0.42) : i == 2 ? vec3(0.22, 0.52, 1.2) : i == 3 ? vec3(0.80, 0.34, 1.1) : vec3(0.35, 0.55, 1.0);   // the sky answers in another colour
}
void main() {
  ivec2 q = ivec2(gl_FragCoord.xy); vec4 a = texelFetch(uSim, ivec2(0, 0), 0), b = texelFetch(uSim, ivec2(1, 0), 0), c = texelFetch(uSim, ivec2(2, 0), 0);
  float dt = min(uDt, 0.05), kicked = step(uKickAge + 0.02, c.y) * step(uKickAge, 0.2), speed = mix(1.0, 0.35, max(uSlow, uQuiet)) * (0.7 + 0.5 * uEnergy + 1.2 * a.y);
  if (q.y == 0) {
    bool drop = uDropAge < b.z - 0.05 && uDropAge < 0.5;
    if (q.x == 0) oCol = vec4(a.x + dt * 0.022 * mix(1.0, 0.5, uSlow), mix(a.y, uBuild, 1.0 - exp(-dt * (uBuild > a.y ? 5.0 : 1.6))), drop ? 1.0 : a.z * exp(-dt * (uBuild > 0.25 || uDrums < 0.5 ? 0.5 : 0.012)), a.w + (drop ? 1.0 : 0.0));
    else if (q.x == 1) oCol = vec4(mix(b.x, uHold, 1.0 - exp(-dt * (uHold > b.x ? 2.5 : 1.0))), mix(b.y, max(uCalm, 1.0 - uDrums), 1.0 - exp(-dt * 0.9)), uDropAge, b.w + dt * speed);
    else if (q.x == 2) oCol = vec4(c.x + kicked, uKickAge, mix(c.z, uQuiet, 1.0 - exp(-dt * 1.2)), c.w + dt * (0.4 + uEnergy));
    else if (q.x >= 3 && q.x <= 7) {
      vec4 d = texelFetch(uSim, ivec2(3, 0), 0); if (texelFetch(uSim, ivec2(4, 0), 0).a < 1.5) d = vec4(0.0); float id = d.x, quiet = uCalm > 0.5 || uDrums < 0.5 || uQuiet > 0.5 ? d.z + dt : 0.0, next = 1.0 + mod(d.w, 3.0);
      if (drop) id = uRed > 0.1 && d.x != 4.0 ? 4.0 : uBlue > 0.1 && d.x != 1.0 ? 1.0 : next;
      else if (quiet > 14.0) id = 0.0;
      else if (quiet == 0.0 && uBuild < 0.1 && d.y > (d.x < 0.5 ? mix(0.5, 25.0, uSlow) : mix(45.0, 75.0, uSlow))) id = next;
      if (q.x == 3) oCol = vec4(id, id == d.x && !drop ? d.y + dt : 0.0, quiet, id > 0.5 ? id : d.w);
      else { vec4 o = texelFetch(uSim, q, 0); vec3 to = plasma(id, q.x - 4); oCol = o.a < 1.5 ? vec4(to, 2.0) : vec4(mix(o.rgb, to, 1.0 - exp(-dt * (uDropAge < 6.0 ? 0.9 : quiet > 0.0 || uSlow > 0.5 ? 0.3 : 0.8))), 2.0); }
    }
    else if (q.x == 8) {
      vec4 f = texelFetch(uSim, q, 0); float since = f.y + dt; bool hit = uFlash > f.x + 0.08 && since > 0.34 && (uDropAge > 3.0 || uDropAge < 0.1 || uBeatAge < 0.12); if (hit) since = 0.0;
      oCol = vec4(hit || since < 0.05 ? max(uFlash, f.x) : f.x > uFlash ? mix(uFlash, f.x, exp(-dt * 7.0)) : f.x * exp(-dt * 2.5), since, 0.0, 0.0);
    }
    else oCol = vec4(0.0);
    return;
  }
  float u = vUv.x, v = (gl_FragCoord.y - 1.5) / 510.0, r = RIN * pow(ROUT / RIN, v), om = SPIN * pow(r, -1.5) / 6.28318;
  float back = fract(u - om * dt * speed), knots = texture(uSim, vec2(back, vUv.y)).r * exp(-dt * 0.42);
  float wv = v - dt * 0.62; float wav = wv < 0.0 ? 0.0 : texture(uSim, vec2(u, (wv * 510.0 + 1.5) / 512.0)).b * exp(-dt * 1.1);
  if (kicked > 0.5) {
    float n = c.x, at = fract(a.x / 6.28318 + 0.12 + 0.5 * mod(n, 2.0) + 0.09 * (hash(n) - 0.5)), du = abs(fract(u - at + 0.5) - 0.5), dv = v - 0.20 - 0.22 * hash(n + 7.0);
    knots += (0.6 + 0.8 * uKick) * exp(-du * du / 0.0011 - dv * dv / 0.0022) * (1.0 - 0.7 * uSlow); wav += (0.5 + 0.5 * uKick) * exp(-pow((v - 0.03) / 0.030, 2.0)) * (1.0 - 0.6 * uSlow);
  }
  // Two copies of the gas, each sheared by the rotation for 14 s and then swapped while the other one is seen: it winds up for ever without ever tearing.
  float T = 14.0, k0 = b.w / T, f0 = fract(k0), f1 = fract(k0 + 0.5); vec2 g0 = gas(fract(u - om * (f0 * T) + hash(floor(k0))), v + 40.0 * hash(floor(k0) + 0.3)), g1 = gas(fract(u - om * (f1 * T) + hash(floor(k0 + 0.5) + 9.0)), v + 40.0 * hash(floor(k0 + 0.5) + 5.0));
  vec2 g = mix(g0, g1, abs(2.0 * f0 - 1.0));
  oCol = vec4(knots, g.x, wav, g.y);
}
