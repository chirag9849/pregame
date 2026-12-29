// The cloth moves like cloth: every length is 6 strands of 64 beads hanging from the top, pulled straight by the weight below them, so a push runs down it, slows and whips the hem.
// x: strand (6 a length, 4 lengths a layer, 16 layers in a ring), y: bead from the top. rgba = forward place, forward speed, sideways place, sideways speed.
// Row 64 keeps the show's own slow values, see the names in points.vert.
out vec4 oCol;
const float SP = 2.6;
vec4 at(int x, int y) { return texelFetch(uSim, ivec2(x, clamp(y, 0, 63)), 0); }
// how far the push of air of the last bass drum has passed a place, in widths. o: where it came from (0 far end, 1 left, 2 right, 3 above, 4 behind us), a: seconds since
float gust(float o, vec3 p, float a) { return o < 0.5 ? (p.z - 32.0 + 75.0 * a) / 4.0 : o < 1.5 ? (-10.0 + 36.0 * a - p.x) / 2.2 : o < 2.5 ? (p.x - 10.0 + 36.0 * a) / 2.2 : o < 3.5 ? (p.y - 11.0 + 28.0 * a) / 1.8 : (-3.0 + 75.0 * a - p.z) / 4.0; }
void main() {
  ivec2 c = ivec2(gl_FragCoord.xy); float dt = min(uDt, 1.0 / 60.0);
  vec4 s0 = texelFetch(uSim, ivec2(0, 64), 0), s1 = texelFetch(uSim, ivec2(1, 64), 0);
  if (c.y == 64) {
    float da = uDropAge, fly = da < 60.0 ? exp(-max(da - 1.9, 0.0) * 1.1) : 0.0, run = uEnergy * uDrums * (1.0 - uSlow) * (da < 60.0 ? smoothstep(26.0, 12.0, da) : 0.0);
    float db = da * max(uBpm, 60.0) / 60.0, sq = mod(floor(db / 8.0), 4.0), tun = da < 60.0 && db < 128.0 && uDrums > 0.5 && uSlow < 0.5 && uEnergy > 0.5 && (sq < 0.5 || sq > 2.5) || da < 1.0 ? 1.0 : 0.0;      // a drop flies 8 beats through the tunnel, 16 through hanging cloth, 8 through the tunnel
    if (c.x == 0) {      // travel, speed, how far wound into the tunnel, how far the tunnel has turned
      float want = 0.30 + 0.35 * uDrums * uEnergy * (1.0 - uSlow) + 3.2 * uBuild * uBuild + (3.6 + 5.0 * s0.z) * run; want *= (1.0 - uQuiet) * (1.0 - uSlow); want = mix(want, 21.0, fly);
      float sp = mix(s0.y, want, 1.0 - exp(-uDt * (want > s0.y ? 5.0 : 1.6)));
      float wt = max(smoothstep(0.04, 0.80, uBuild), tun), w = mix(s0.z, wt, 1.0 - exp(-uDt * (wt > s0.z ? 2.6 : 4.5)));
      oCol = vec4(mod(s0.x + sp * uDt, SP * 1024.0), sp, w, mod(s0.w + uDt * (0.10 + 1.3 * uBuild * uBuild + 3.0 * fly + 0.5 * run), 2.0 * PI * 64.0));
    } else if (c.x == 1) // long note, silence, drop section, slow song: all eased
      oCol = vec4(mix(s1.x, uHold, 1.0 - exp(-uDt * 2.0)), mix(s1.y, uQuiet, 1.0 - exp(-uDt * 1.2)), mix(s1.z, run, 1.0 - exp(-uDt * 3.0)), mix(s1.w, uSlow, 1.0 - exp(-uDt * 0.8)));
    else if (c.x == 2) { // the flash with a tail, and the flash with its corners taken off for the roll before a drop, when the lamps fire too often for the whole picture
      // z: the flash for everything big, let through at most once in 0.36 s however fast the lamps fire. w: seconds since the last one
      vec4 m = texelFetch(uSim, c, 0); bool go = uFlash > m.z + 0.12 && m.w > 0.36; float t = go ? 0.0 : min(m.w + uDt, 9.0), f = t < 0.05 ? max(m.z, uFlash) : uFlash < m.z ? mix(m.z, uFlash, 1.0 - exp(-uDt * 8.0)) : min(uFlash, m.z + uDt * 0.5);
      oCol = vec4(max(f, m.x * exp(-uDt * 3.2)), mix(m.y, uFlash, 1.0 - exp(-uDt * 1.6)), f, t);
    } else if (c.x == 3) { // the one soft colour, another every 64 beats
      vec4 m = texelFetch(uSim, c, 0); float hue = mod(floor(uBeat / 64.0) + floor(uNight * 40.0), 3.0); vec3 k = hue < 0.5 ? vec3(0.56, 0.50, 1.0) : hue < 1.5 ? vec3(1.0, 0.44, 0.56) : vec3(0.34, 0.64, 1.0);
      oCol = m.a < 0.5 ? vec4(k, 1.0) : vec4(mix(m.rgb, k, 1.0 - exp(-uDt * 1.5)), 1.0);
    } else if (c.x == 4) { // which lamps that flash belongs to: stage, left, right, top
      vec4 m = texelFetch(uSim, c, 0), f = texelFetch(uSim, ivec2(2, 64), 0); bool go = uFlash > f.z + 0.12 && f.w > 0.36; vec4 n = vec4(uStage, uLeft, uRight, uTop) / max(uFlash, 0.25); oCol = go ? n : f.w < 0.04 ? max(m, n) : m;
    } else if (c.x == 5) { // where the last kick came from (never the same place twice running), its age, long note: seconds it has swelled, back lamp
      vec4 m = texelFetch(uSim, c, 0); bool k = uKickAge < m.y - 0.05; oCol = vec4(k ? mod(m.x + 1.0 + floor(hash(vec2(uBeat, uTime)) * 3.99), 5.0) : m.x, uKickAge, uHold > 0.3 ? min(m.z + uDt, 12.0) : m.z * exp(-uDt * 2.5), mix(m.w, uBack, 1.0 - exp(-uDt * 6.0)));
    } else oCol = vec4(0.0);
    return;
  }
  if (c.y > 64 || c.y == 0) { oCol = vec4(0.0); return; }
  int st = c.x % 6, pan = (c.x / 6) % 4, ring = c.x / 24; float v = (float(c.y) + 0.5) / 64.0, L = 9.0, ds = L / 64.0;
  float base = floor(s0.x / SP), k = mod(float(ring) - base, 16.0), z = (k - 1.0) * SP - (s0.x - base * SP);        // how far this layer is from the camera
  vec4 m = at(c.x, c.y); float g = 5.2 / (ds * ds);
  vec4 up = at(c.x, c.y - 1), dn = at(c.x, c.y + 1); vec4 l = at(st > 0 ? c.x - 1 : c.x, c.y), r = at(st < 5 ? c.x + 1 : c.x, c.y);
  float tu = L * (1.0 - v) + ds * 0.5, td = c.y == 63 ? 0.0 : L * (1.0 - v) - ds * 0.5;
  vec2 vel = m.yw, a = g * (tu * (up.xz - m.xz) + td * (dn.xz - m.xz)) / L * 0.8 * L + 26.0 * (l.xz + r.xz - 2.0 * m.xz);
  a += 6.0 * (up.yw + dn.yw - 2.0 * vel) - 0.60 * vel - 1.6 * m.xz;                                                              // stiff against sharp kinks, and air drag
  float id = float(ring * 4 + pan), x = float(st) / 5.0; vec2 n = vec2(noise(vec2(uTime * 0.23 + x * 0.7, id * 7.3)), noise(vec2(uTime * 0.19 + x * 0.4 + 40.0, id * 5.1))) - 0.5;
  a += n * vec2(1.6, 0.9) * (1.0 - 0.8 * uQuiet) * (1.0 + 1.2 * uSlow);                                                // draught
  float o = texelFetch(uSim, ivec2(5, 64), 0).x, li = mod(base + k, 1024.0), px = (pan == 0 ? -3.7 : pan == 1 ? 3.7 : pan == 2 ? (hash(vec2(li, 2.5)) < 0.5 ? -7.6 : 7.6) : 0.0) + (x - 0.5) * 3.3, sg = hash(id + 3.0) - 0.5;
  float hf = gust(o, vec3(px, 10.0 * (1.0 - v), z), min(uKickAge, 3.0)), hit = -2.2 * hf * exp(-hf * hf); vec2 go = o < 0.5 ? vec2(-1.0, 0.4 * sg) : o < 1.5 ? vec2(0.6, 1.0) : o < 2.5 ? vec2(0.6, -1.0) : o < 3.5 ? vec2(-1.0, sg) : vec2(1.0, 0.4 * sg);      // the bass drum is a push of air that runs through the room, each time from another place, and pulls back behind itself
  a += go * hit * uKick * (13.0 + 11.0 * uEnergy) * (0.5 + noise(vec2(x * 2.0 + id, floor(uBeat) * 1.7 + v * 2.0))) * smoothstep(0.02, 0.4, v) * (1.0 - 0.7 * uSlow);
  a += vec2(n.x, 0.6 * n.y) * 14.0 * uSub * smoothstep(0.1, 0.8, v);
  a.x -= s0.y * abs(s0.y) * 0.014 * smoothstep(9.0, 0.0, abs(z)) * v;                                                   // and flying past drags it along
  vel = clamp(vel + a * dt, -9.0, 9.0); vec2 p = clamp(m.xz + vel * dt, -3.2, 3.2);
  oCol = vec4(p.x, vel.x, p.y, vel.y);
}
