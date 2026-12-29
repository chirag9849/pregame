# Making a look

A look is one folder here. The app finds it by itself; key T goes to the next look, V to its next view. Files (GLSL 330, no `#version` line, it is added):

| File | Needed | What |
|---|---|---|
| `scene.frag` | yes | draws the picture into an HDR buffer. `in vec2 vUv; out vec4 oCol;` rgb = linear light, 0..about 8 (above 1 blooms). alpha = lens blur 0..1, keep 0 when unsure |
| `points.vert` + `points.frag` | no | drawn over the scene, additive, no buffers: place everything from `gl_VertexID` (`gl_PointSize` works; `out` names of the vert are the `in` names of the frag; points.frag has `out vec4 oCol;`) |
| `sim.frag` | no | runs once a frame into a 32-bit float RGBA buffer and reads its own last frame from `uSim`. scene, points and final read the result from `uSim` too. Starts as 0, 0, 0, 1 (alpha is 1, not 0) |
| `final.frag` | no | replaces `shaders/theme_final.frag` (bloom, film curve, grain, hue key, blackout white). `uTex` = scene, `uBloom` = its glow |

The first lines of `scene.frag` are comments that set the look up:
```
// name: Laser hall
// views: 4                (camera pictures; uView is 0..3)
// sim: 512 512            (only with sim.frag)
// points: 60000           (only with points.vert)
// mode: points            (points, lines or triangles)
```
Put in front of every file: all uniforms below plus the helpers in `shaders/theme_head.glsl` (hash, noise, fbm, rot, sat, lum, spec, wave). Do not declare them again. `uPrev` is the last scene picture (for trails), `uRes` the size, `uDt` seconds.

## What the music sends (all floats)
- **Light on the beat, already timed, capped and shaped:** `uFlash` overall lamp level, `uStage uTop uLeft uRight uBack uStreak` lamp groups 0..1.4 (`uStreakSeed` changes with every streak). ANYTHING THAT FLASHES MUST BE DRIVEN BY THESE, never by your own maths on the beat clock: they hold his flash limit, the held light of long notes and the calm of slow songs.
- **Single lamps:** `uRoof0`..`uRoof8` above the cloth, `uWall0`..`uWall5` on the side walls, 0..1: small local flickers between and on the beats. Use them for one part of the picture, never for all of it.
- **Movement:** `uKick uDrop uBass uSub uMid uHigh uHat uLevel uEnergy uBuild` 0..1. `uKickAge uSnareAge uBeatAge uDropAge` seconds since. `uBeat` counts beats (whole number, wraps at 4096), `uPhase` 0..1 inside the beat, `uBpm` 0 = unknown. `uBeatPhase` = the crowd's smooth clock in beats, best for continuous movement.
- **Mood:** `uSlow` 1 in slow songs, `uGentle` 0 party .. 1 gentle, `uDrums` 1 while drums play, `uQuiet` 1 in silence, `uCalm`, `uNight` 0..1 grows over the evening, `uIntensity`-like settings are already inside.
- **Long notes:** `uHold` 0..1 any held note, `uHoldLow uHoldBody uHoldLead uHoldAir` by voice. Something should stay lit and grow with it.
- **Sound itself:** `spec(band, ago)` band 0..1 = 35 Hz..14 kHz, ago 0..4.2 s back; `wave(x)`.
- **Camera:** `uView`, `uViewAge` seconds since the cut, `uViewSeed` random per cut. Cuts are made for you (on drops and bar lines, slow songs rarely). View 0 must be the calm wide one.
- `uTime` seconds, `uSeed` new each frame, `uTint uTintR uTintG uTintB` his colour key, `uWhite` white-out: all handled by the default final.

## Rules of taste (his words and tests)
- It is one projector filling a wall at a home party, seen from 3 to 6 m. Big shapes and real black win; thin grey detail is lost. Fill the 16:9 frame, no letterbox.
- The strongest light lands on the beat. Between beats it falls to dark, but the picture keeps moving slowly. Constant flicker is bad ("epilepsy"): most beats move or light a part of the picture; the whole picture may flash at most 3 times a second.
- Slow songs: long calm shots, slow swells, no jumps. Pauses: nearly dark and still, the start after a pause is gentle. Builds: tighten, narrow or speed up. The drop is the big reward: something that was never seen before in the song opens.
- Never one side right after the other like a ping-pong.
- Things must look real or clearly designed. No text, no logos, no gods or religious signs, no real persons.
- Everything must keep changing over minutes (use uViewSeed, floor(uBeat/32.), uNight), never loop visibly.

## Check
`./build.bat` (only needed once, shaders are read from the folder), then
`./RaveScreen.exe --shots "C:\...\out" --theme <folder>`: writes `sheet.png` (story, eight frames of one beat, every view), three big pictures, `light.csv`, and `report.txt` (build errors with line numbers, GPU ms, flashes a second). Budget: 5 ms average at 1920x1080 on the RTX 4070 Ti, 8 at worst. NEVER start RaveScreen.exe without --shots: it opens on his projector.
