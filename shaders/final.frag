// Lens and film: depth of field from the focus in uTex.a, motion blur from the camera's own movement. Neutral grey unless uRed or uBlue is on.
in vec2 vUv; out vec4 oCol;
uniform sampler2D uTex, uBloom, uShaft;   // uShaft: light arriving from the stage lamp past the people, only in the long shot of the stage
uniform vec2 uRes;
uniform float uTime, uFlash, uKick, uDrop, uHue, uColorAmt, uBlur, uGrain, uSeed, uCalm, uRed, uBlue, uSat, uMoveX, uMoveY, uSpin, uWhite, uCA, uTint, uTintR, uTintG, uTintB, uCut, uLeft, uRight, uDye, uDyeAR, uDyeAG, uDyeAB, uDyeBR, uDyeBG, uDyeBB, uDyeCR, uDyeCG, uDyeCB;
float lum(vec3 c) { return dot(c, vec3(0.25, 0.6, 0.15)); }
float hash(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
const float COC = 0.019;   // widest blur disc, as a fraction of picture height
vec3 tone(vec3 grey, vec3 red, vec3 blue) { return mix(mix(grey, red, uRed), blue, uBlue); }
void main() {
  vec2 asp = vec2(uRes.y / uRes.x, 1.0), p = vUv - 0.5;
  float r2 = dot(p, p) * 2.0;                                                    // 0 centre, 1 corner
  vec2 vib = vec2(sin(uTime * 1.9), sin(uTime * 1.4 + 2.0)) * 0.0012;            // slow sway; the real footage has no buzz
  vec2 uv = 0.5 + p * 0.99 + vib * asp;
  // Each tap sits on a spiral over the lens and at a moment while the shutter is open. A near, soft pixel spreads over a sharp one, never the other way.
  vec2 sq = p / asp, mv = (vec2(uMoveX, uMoveY) + uSpin * vec2(-sq.y, sq.x)) * asp;
  float base = 0.0002 + 0.0080 * uBlur + r2 * 0.0004, own; vec4 mid = texture(uTex, uv); own = mid.a;
  float rad = base + COC * max(own, max(texture(uTex, uv + vec2(0.0, 0.014)).a, texture(uTex, uv - vec2(0.0, 0.014)).a));
  // Every pixel turns its spiral and opens its shutter a little differently, new in every frame, so motion smears instead of showing copies.
  // The moments run in another order than the angles (0.755 a step, not 0.618), or each direction would be seen at one moment only.
  float turn = hash(gl_FragCoord.xy + 91.0 * uSeed), open = hash(gl_FragCoord.yx + 53.0 * uSeed + 19.0);
  vec4 s = vec4(0.0);
  for (int i = 0; i < 48; i++) {
    float f = float(i) + 0.5, a = f * 2.39996 + turn * 1.2, rr = f / 48.0 * rad;              // more taps near the middle, each worth less, so a sharp pixel sees many moments too
    vec4 t = texture(uTex, uv + vec2(cos(a), sin(a)) * rr * asp + mv * (fract(f * 0.75488 + open * 0.15) - 0.5));
    float reach = base + COC * min(t.a, max(own, 0.15) * 4.0), w = f * (1.0 + 5.0 * min(lum(t.rgb), 3.0)) * smoothstep(reach + 0.0012, reach - 0.0006, rr);
    s += vec4(t.rgb * w, w);
  }
  vec3 c = s.a > 0.0 ? s.rgb / s.a : texture(uTex, uv).rgb;
  // Bloom, then halation just outside the highlights.
  vec3 b = texture(uBloom, uv).rgb;
  c = c * 0.90 + b * (0.10 + 0.08 * uFlash);
  c += max(lum(b) - lum(c), 0.0) * tone(vec3(0.12), vec3(0.28, 0.08, 0.05), vec3(0.05, 0.09, 0.26));
  float tc = max(uRed, uBlue), lc = lum(c), spot = smoothstep(0.35, 0.95, (lc - lum(b)) / (lc + 0.01));
  c = max(mix(vec3(lc), c, mix(0.90 * max(tc, uSat), 0.12 + 0.75 * tc, spot)), 0.0);                       // black and white; colour only where a drop or the decks bring it, small lights keep a trace
  // A cheap wide lens splits hard edges into a thin red and blue line towards the corners, most on kicks and drops.
  vec2 fd = p * (0.10 + r2) * 0.010 * uCA; float lm = lum(mid.rgb);
  c = max(c + vec3(lum(texture(uTex, uv - fd).rgb) - lm, 0.0, lum(texture(uTex, uv + fd).rgb) - lm) * 0.55 * smoothstep(0.0, 0.5, uCA) * (1.0 - min(own * 3.0, 1.0)), 0.0);
  // Shadows in the fog: light and air behind somebody, seen from the lamp, get darker, the gaps between people brighter. Black stays black.
  if (uCut > 1.5 && uCut < 2.5) c *= mix(1.0, clamp(lum(texture(uShaft, uv).rgb) / (lum(b) + 0.004), 0.40, 1.7), 0.80);
  c *= 1.0 - 0.52 * smoothstep(0.15, 1.05, r2) * (1.0 - 0.45 * uFlash);
  // Film curve with a toe that sinks haze to black and a slow creamy shoulder.
  float fl = uFlash * uFlash;
  c *= 0.88 + 0.02 * uCalm - 0.16 * uDrop + (mix(6.20, 4.90, uWhite) + 4.50 * uSat) * fl * uFlash;                    // exposure rides the strobe, so its tail collapses to black
  c *= c / (c + mix(3.40, 2.00, uWhite) * fl * uFlash);                                               // the white burns out behind the people; they stay dark shapes in front of it
  c *= c / (c + 0.006 + 0.030 * uDrop * (1.0 - uFlash));                           // deeper blacks between drop strobes
  c = c * (2.2 * c + 0.06) / (c * (2.1 * c + 0.75) + 0.13);
  c = pow(clamp(c, 0.0, 1.0), vec3(0.4545));
  // Split tone: the room takes the hue, highlights stay cream.
  float l = lum(c);
  vec3 h = 0.5 + 0.5 * cos(6.28318 * (uHue + vec3(0.0, 0.667, 0.333)));
  h = mix(vec3(1.0), h / max(lum(h), 0.2), 0.6);
  c *= mix(vec3(1.0), h, uColorAmt * (1.0 - 0.6 * uFlash) * (1.0 - smoothstep(0.35, 0.95, l)));
  c *= mix(vec3(1.0), vec3(1.004, 1.0, 0.99), smoothstep(0.5, 1.0, l));
  c += tone(vec3(0.116), vec3(0.130, 0.060, 0.055), vec3(0.044, 0.078, 0.130)) * mix(0.12, 1.1, uWhite) * fl * fl * (1.0 - c);   // washed out only while a drop floods the lens; an ordinary beat keeps its blacks
  c = mix(c, vec3(0.995, 0.980, 0.955) * pow(clamp(c + 0.02, 0.0, 1.0), vec3(0.38)), uWhite);   // the lens is flooded: everything lifts towards white, the nearest people last
  // The colours of a drop: the left lamps, the right lamps, and those above. Where they meet, the border drifts like smoke, and a flash from one side pushes its colour over the room.
  if (uDye > 0.001) {
    float yd = lum(c), sx = p.x * 2.2 + 0.30 * sin(uTime * 0.23 + p.y * 3.1) + 0.14 * sin(uTime * 0.41 - p.y * 6.7 + p.x * 4.0) + 0.8 * (clamp(uRight, 0.0, 1.0) - clamp(uLeft, 0.0, 1.0));
    vec3 dc = mix(vec3(uDyeAR, uDyeAG, uDyeAB), vec3(uDyeBR, uDyeBG, uDyeBB), smoothstep(-0.55, 0.55, sx));
    dc = mix(dc, vec3(uDyeCR, uDyeCG, uDyeCB), 0.85 * smoothstep(0.12, 0.50, p.y + 0.10 * sin(uTime * 0.31 + p.x * 5.0)));
    dc = min(dc * yd * mix(1.0, 0.62 / max(lum(dc), 0.2), 0.55), 1.0);
    c = mix(c, mix(dc, vec3(1.0), mix(0.45 + 0.40 * uWhite, 0.92, smoothstep(0.84, 0.97, yd)) * smoothstep(0.62, 0.97, yd)), uDye);
  }
  // A hue picked by hand: the whole picture in one colour, with the brightest light still close to white.
  float y = lum(c); c = mix(c, mix(min(vec3(uTintR, uTintG, uTintB) * y * 1.45, 1.0), vec3(1.0), 0.82 * smoothstep(0.50, 1.0, y)), uTint);
  // Grain lives in the mids; triangular dither hides banding.
  float n1 = hash(gl_FragCoord.xy + 317.0 * uSeed), n2 = hash(gl_FragCoord.yx + 171.0 * uSeed + 57.0);
  float g = n1 + n2 - 1.0;
  c += g * (uGrain * 0.11 * sqrt(max(l, 0.0)) * (1.1 - l) + 1.0 / 255.0);
  oCol = vec4(clamp(c, 0.0, 1.0), 1.0);
}
