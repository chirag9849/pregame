// Shadows of people in the fog. Walks from this pixel to the lamp behind the crowd through the finished picture and collects what is bright on the way.
in vec2 vUv; out vec4 oCol;
uniform sampler2D uTex;
uniform vec2 uRes;
uniform float uCut, uShakeX, uShakeY, uRoll, uZoom, uSeed;
void main() {
  if (uCut < 1.5 || uCut > 2.5) { oCol = vec4(0.0); return; }               // the long shot of the stage only: from inside the crowd it would draw lines over the nearest heads
  vec2 q = vec2(0.0, 0.300) - vec2(uShakeX, uShakeY) * 0.8;                 // the lamp, in the units of stage.frag; keep in step with it
  float cr = cos(uRoll), sr = sin(uRoll), asp = uRes.x / uRes.y; q.y -= 0.5; q = mat2(cr, -sr, sr, cr) * q * max(uZoom, 0.5);
  vec2 lamp = q / vec2(asp, 1.0) + 0.5, st = (lamp - vUv) * 0.60 / 28.0, p = vUv + st * fract(52.9829189 * fract(dot(gl_FragCoord.xy + 5.588238 * floor(64.0 * uSeed), vec2(0.06711056, 0.00583715))));
  vec3 s = vec3(0.0); float w = 1.0, n = 0.0;
  for (int i = 0; i < 28; i++) { vec3 c = min(texture(uTex, p).rgb, 0.8); s += w * c; n += w; w *= 0.965; p += st; }
  oCol = vec4(s / n, 1.0);
}
