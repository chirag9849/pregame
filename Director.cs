using System;
namespace RaveScreen {
  // Everything the shaders need for one frame. Each field Foo becomes uniform uFoo.
  public sealed class Look {
    public float Drive;   // 1 in a hard, fast song
    public float Time, Flash, FlashPos, Beams, Bass, Mid, High, Kick, Energy, Build, Drop, Hue, ColorAmt,
      ShakeX, ShakeY, Roll, Zoom = 1, Blur, CA, Grain, ClothPhase, ClothAmp, Crowd, CrowdLift, Seed, BeatPhase, Span = 0.5f, Slow, Haze, Calm = 1,
      Stage, Top, Left, Right, Back, Streak, StreakSeed, Wash, Red, Sharp, Cut, CutSeed, Sat, Balloon, BalloonSeed,
      MoveX, MoveY, Spin, Motion, Blue, Sweep, SweepAmt, White, Fog, Type, Tint, TintR, TintG, TintB, Angle,
      // For the looks in shaders/themes: see the README there.
      Sub, Hat, Level, Beat, Phase, Bpm, BeatAge, KickAge = 9, SnareAge = 9, DropAge = 999, Hold, HoldLow, HoldBody, HoldLead, HoldAir, Drums, Quiet, Night, Gentle, View, ViewAge, ViewSeed = 1,
      Dye, DyeAR, DyeAG, DyeAB, DyeBR, DyeBG, DyeBB, DyeCR, DyeCG, DyeCB,
      // Single lamps, 0..1. Roof: above the cloth, three rows of left, middle, right; 0-2 by the stage, 3-5 half way, 6-8 near us. Wall: on the side walls, 0-2 left, 3-5 right, each from the stage towards us.
      Roof0, Roof1, Roof2, Roof3, Roof4, Roof5, Roof6, Roof7, Roof8, Wall0, Wall1, Wall2, Wall3, Wall4, Wall5;   // Flash is the overall brightness of the lamps on this line
  }
  // Turns what the ears hear into what the lights do. All tuning of "the feel" lives here.
  public sealed class Director {
    public float Intensity = 1, StrobeMaxHz = 10, ColorBoost = 1, ShakeAmt = 1, FogMinutes = 12;
    public bool Mellow;   // for slow songs: the same show, but lamps swell instead of flash, cuts are rare and people sway. Holds the gentlest feel until switched off.
    // With Auto on, the show follows the song: Dance is 1 for dance music and 0 for a gentle song. The gentler it is, the more wide shots and slow
    // swells, and the fewer dancers and flashes. Auto off holds one feel: Mellow or party.
    public bool Auto; public float Dance = 1; float barRoll = 1;
    public float Gentle { get { return chill; } }
    // A slow song, in every mode: gentle, or a low tempo without a hard dance pulse. It moves the cameras far back, holds them still and calms the people.
    float slow, afar;
    // A hard, fast song, whatever its pulse: Drive comes from Mood.cs, go follows it. It overrules slow: more and brighter flashes, quick cuts, people jumping.
    // Such a song is often counted at half its speed (74 for 148 beats a minute); twice puts the missing beats back in between.
    public float Drive = 1; float go = 1; bool twice;
    // A slow song that turns fast. Mood needs up to 40 s to notice; the beat clock, or six strong even kicks, tell it within two or three, and until Mood has caught up they are believed.
    float wake, home = 0.5f, evenGap, sinceStrong = 9; int even;
    void Wake(AudioFrame a, bool strong, float dt) {
      wake = a.Silent ? 0 : wake - dt; sinceStrong += dt; bool up = false;
      if (locked && Math.Abs(spb / home - 1f) > 0.15f) { float k = home / spb; up = home > 0.58f && spb < 0.56f && Math.Abs(k - 2f) > 0.1f; if (k < 0.87f) wake = 0; home = spb; }   // exactly twice as fast is the same song, read in another way
      if (strong) {
        float g = sinceStrong; sinceStrong = 0; bool fast = g > 0.28f && g < 0.56f;
        even = !fast ? 0 : even > 0 && Math.Abs(g / evenGap - 1f) < 0.12f ? even + 1 : 1; evenGap = g; up |= even >= 5;
      }
      if (!up) return;
      if (wake <= 0 && slow > 0.5f) { slow = 0; drums = true; mode = 2; if (view != InCrowd) NextCrowd(); }
      wake = 40f;
    }
    float chill, sinceSwell = 9; readonly float[] glow = new float[7], aim = new float[7];
    // A long note (from Sustain.cs): the light comes up in half a second, stays up while the note sounds, six seconds at most, and sinks away over 1.2.
    // Each voice has its own lamps: low notes the stage and behind, the body the two sides, the lead the roof, the air the streaks.
    public readonly Sustain.State Note = new Sustain.State();
    readonly float[] voice = new float[Sustain.Voices]; float held, heldFor, heldAmt, noteGone = 9; int heldNote; float sinceClear = 9, sinceDrum = 9; bool holding, still, onDrum, few; int run, small; float ember, sinceBig = 9;   // still: a long note without steady drums, so only beats with a clear drum on them flash (onDrum)
    // The kinds of flash.
    const int Full = 0, Roof = 1, FromLeft = 2, FromRight = 3, Behind = 4, Stage = 5, Streaks = 6, Sides = 7;
    // Eight bars play one of these orders, four bars to a look. One side never follows the other directly: there is always another look in between.
    static readonly int[][] Orders = {
      new int[] { Roof, Behind }, new int[] { FromRight, Stage, FromLeft, Stage }, new int[] { Behind }, new int[] { Full, Roof, Roof, Behind },
      new int[] { Streaks, Behind, Streaks, Roof }, new int[] { FromLeft, Roof, FromRight, Behind }, new int[] { Stage, Stage, Sides },
      new int[] { Sides, Roof }, new int[] { Roof }, new int[] { Full, Streaks, FromLeft, Streaks, Full, Streaks, FromRight, Streaks } };
    // Which quarter beats fire, over two bars of 8 cells (bit 0 first). Six on, two off is the burst measured most often at the concert.
    static readonly int[] Gates = { 0x3F3F, 0xFFFF, 0xDDDD, 0x3F0F, 0x7777, 0x0FFF };
    // Each lamp group: how much of every lamp a kind of flash uses (stage, roof, left, right, behind, streaks), then the overall exposure.
    static readonly float[][] Mix = {
      new float[] { 1f, 0.8f, 0, 0, 0.7f, 0.8f, 1f }, new float[] { 0, 1.3f, 0, 0, 0.25f, 0, 0.95f }, new float[] { 0, 0.20f, 1.4f, 0, 0.15f, 0, 0.95f },
      new float[] { 0, 0.20f, 0, 1.4f, 0.15f, 0, 0.95f }, new float[] { 0, 0.15f, 0, 0, 1.3f, 0, 0.95f }, new float[] { 1f, 0, 0, 0, 0.35f, 0, 0.95f },
      new float[] { 0, 0.35f, 0, 0, 0.45f, 1.3f, 0.85f }, new float[] { 0, 0, 1.1f, 1.1f, 0.25f, 0, 0.95f } };

    // The small groups: a glow on the stage, the streaks, a touch of the roof. They light their own corner and leave the exposure, so the rest of the picture, alone.
    static readonly float[][] Few = { new float[] { 0.8f, 0, 0, 0, 0, 0, 0.2f }, new float[] { 0, 0, 0, 0, 0, 1.2f, 0.2f }, new float[] { 0, 0.6f, 0, 0, 0, 0, 0.2f } };
    static readonly int[] FewKind = { Stage, Streaks, Roof }, FewVoice = { Sustain.Low, Sustain.Air, Sustain.Lead };

    int kicks, camKicks, snares, drops, side = 1, order, gate, block = -1, mode, lastKind = -1; bool first = true, forced, quiet;
    float kick, drop, peak, crowd, lift, shake, sinceFlash = 9, sinceKick = 9, sinceDrop = 999, strobePhase, lastCell = -1, zoom, en, t, blackout, calm = 1;
    float wash, hits, streakSeed = 1; float onFor = 9, onLen = 0.048f, sag = 1, white, dark, nextWhite = 40; int whites, sweepLeft; bool sweepBack, drums, dancing; int shown;
    const int Wide = 0, InCrowd = 1, Far = 2, Spot = 3;   // Wide: the hall from the back. Far: across the crowd to the lights. Spot: one of the places in far.frag. All three stand still; the crowd shots move.
    // The far pictures: hall, long shot, balcony, behind the DJ, past a loudspeaker tower, up at the cloth. The tower exists left and right. The side of the hall with the DJ (2 in far.frag) and the gap in the cloth (7) are out on his word.
    static readonly int[] SpotOf = { 0, 0, 1, 3, 6, 4, 8, 9, 10, 11 }; const int TopView = 6; readonly int[] seen = { 0, -1, -1 }; int angle; float stay;
    int beatNo = -1, view = Wide, hold = 0, kickRun, type; float cutSeed = 1, balloon, balloonSeed = 1, nextBalloon = 70, sweepAt, nextSweep = 24, fog, silentFor, lastKick = 9, noBass = 9, sinceFar, farGap = 10, lastHit = 9, soft, sx, sy, sr, motion;
    // The camera is someone's head in the crowd: where it is, how fast it moves, and whether they are jumping right now.
    float px, py, pr, vx, vyy, vr, jump, bout, rest = 8, hop = 1, lean, shove, nextShove = 6; int hopBeat = -1;
    // The song's own clock. spb is seconds per beat, count goes up by one on every beat, phase runs 0..1 between two beats and tick is true on
    // the frame a beat lands. While the engine is unsure of the tempo, the drum hits themselves are the beats: there is no made-up tempo anywhere.
    bool locked, tick, dropped; int count, lastIndex, seenKicks; float spb = 0.5f, phase, sinceBeat = 9, pace = 1, power1 = 0.7f;
    // The crowd's own clock, in beats. It follows the song but never jumps when the beat clock is corrected, and on fast songs people move on every second beat.
    double groove; bool halfTime;
    readonly float[] lamp = new float[7];
    readonly Random rnd = new Random();
    public void ForceDrop() { forced = true; }
    // The colours a drop can bring: the lamps on the left, on the right, and those above and behind. Two colours are always close neighbours and none is at full strength: his wish, opposites like green and blue looked cheap. No red: strobing in it is the hardest on the eyes, so red never makes up 80% of the light. No amber or gold alone: dim, they are brown.
    static readonly float[][] Dyes = {
      new[] { 0.36f, 0.50f, 1f,  0.60f, 0.40f, 1f,  0.44f, 0.43f, 1f },       // blue and violet
      new[] { 0.36f, 0.68f, 1f,  0.40f, 0.54f, 1f,  0.38f, 0.61f, 1f },       // sky blue and blue
      new[] { 0.62f, 0.42f, 1f,  0.95f, 0.45f, 0.92f,  0.78f, 0.42f, 1f },    // violet and pink
      new[] { 1f, 0.46f, 0.62f,  0.95f, 0.45f, 0.85f,  1f, 0.45f, 0.74f },    // rose and magenta
      new[] { 0.36f, 0.82f, 1f,  0.36f, 0.70f, 1f,  0.36f, 0.76f, 1f },       // aqua and sky blue
      new[] { 0.52f, 0.42f, 1f,  0.72f, 0.42f, 1f,  0.62f, 0.42f, 1f },       // indigo and purple
      new[] { 1f, 0.45f, 0.64f,  1f, 0.45f, 0.64f,  0.98f, 0.45f, 0.72f },    // rose alone
      new[] { 0.36f, 0.54f, 1f,  0.36f, 0.54f, 1f,  0.36f, 0.62f, 1f },       // blue alone
      new[] { 0.40f, 0.95f, 0.72f,  0.40f, 0.95f, 0.72f,  0.40f, 0.95f, 0.80f }, // mint alone
      new[] { 0.68f, 0.42f, 1f,  0.68f, 0.42f, 1f,  0.76f, 0.42f, 1f },       // purple alone
      new[] { 0.36f, 0.82f, 1f,  0.36f, 0.82f, 1f,  0.36f, 0.74f, 1f } };     // cyan alone
    float dye, sinceDye = 99; int dyes, dyeNo; bool dyed, plain, swap; readonly int[] dyeSeen = { -1, -1, -1, -1 }; readonly float[] dyeRgb = { 1, 1, 1, 1, 1, 1, 1, 1, 1 };
    // As many pairs as single colours, and none of the last four again.
    void NextDye(bool cut) {
      int n; do n = rnd.Next(2) == 0 ? rnd.Next(6) : 6 + rnd.Next(5); while (Array.IndexOf(dyeSeen, n) >= 0);
      dyeSeen[dyes++ % 4] = dyeNo = n; if (cut) for (int i = 0; i < 9; i++) dyeRgb[i] = Dyes[n][i < 6 && swap ? (i + 3) % 6 : i];
    }
    // The night warms up. Away from the drops the show starts in pure black and white; over about 22 minutes of music more and more parts of it carry a faint
    // breath of colour, a little stronger as it gets later, until about four parts in ten are still black and white. Ten minutes of silence start a new night.
    public float Played; float part, owed = 0.5f; bool tinged;
    float Late { get { return Ramp(60f, 1320f, Played); } }
    // One colour over the whole show, chosen by hand. 0 is the normal black and white, with its own colours after most drops.
    public static readonly string[] HueName = { "default", "red", "amber", "green", "teal", "blue", "purple", "pink" };
    static readonly float[][] HueRgb = { new[] { 1f, 1f, 1f }, new[] { 1f, 0.13f, 0.08f }, new[] { 1f, 0.50f, 0.12f }, new[] { 0.20f, 1f, 0.38f }, new[] { 0.10f, 0.85f, 0.88f }, new[] { 0.16f, 0.36f, 1f }, new[] { 0.56f, 0.20f, 1f }, new[] { 1f, 0.20f, 0.60f } };
    public int HuePick; float tint; readonly float[] tintRgb = { 1, 1, 1 };
    public string NextHue() { HuePick = (HuePick + 1) % HueName.Length; return HueName[HuePick]; }
    public void ClearFog() { fog = 0; }
    public float MoreFog() { fog = fog > 0.99f ? 0 : Math.Min(1f, fog + 0.25f); return fog; }   // to see a later hour of the night now

    static float Decay(float v, float dt, float halfLife) { return v * (float)Math.Pow(0.5, dt / halfLife); }
    static float To(float v, float target, float dt, float up, float down) {
      return v + (target - v) * (1f - (float)Math.Exp(-dt / (target > v ? up : down)));
    }
    static float C(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
    static float Ramp(float a, float b, float v) { v = C((v - a) / (b - a)); return v * v * (3 - 2 * v); }
    float N(float f, float o) { // smooth handheld wobble, -1..1
      return (float)(Math.Sin(t * f + o) * 0.55 + Math.Sin(t * f * 1.73 + o * 2.1) * 0.3 + Math.Sin(t * f * 3.1 + o * 3.7) * 0.15);
    }
    void Clock(AudioFrame a, float dt) {
      bool was = locked, hit = a.KickCount != seenKicks; seenKicks = a.KickCount; sinceBeat += dt; int index = a.BeatIndex, bar = a.BarBeat; float at = a.BeatPhase;
      locked = !a.Silent && a.Bpm > 50 && a.BeatConfidence > (locked ? 0.25f : 0.40f);
      bool two = locked && go > (twice ? 0.3f : 0.5f) && a.Bpm < (twice ? 100f : 95f);
      if (two) { int half = at >= 0.5f ? 1 : 0; index = 2 * index + half; at = 2f * at - half; if (bar > 0) bar = (2 * (bar - 1) + half) % 4 + 1; }
      if (two != twice) { twice = two; lastIndex = index; }
      if (locked) spb = Math.Max(0.28f, Math.Min(1.2f, (two ? 30f : 60f) / a.Bpm));
      tick = (locked ? index != lastIndex : hit) && sinceBeat > 0.55f * spb; lastIndex = index;   // a correction of the clock never gives two beats in a row
      if (tick) { sinceBeat = 0; count++; if (bar > 0) count += ((bar - 1 - count) % 4 + 4) % 4; }   // count % 4 is 0 on the real one of the bar, once it is known
      if (locked && !was && !dropped && bar == 0) count += ((index - count) % 4 + 4) % 4;
      phase = locked ? at : Math.Min(0.999f, sinceBeat / spb);
      pace = Math.Max(0.65f, Math.Min(1.8f, spb / 0.476f));   // every time below was tuned at 126 BPM; this stretches it to the song that is playing
      halfTime = spb < (halfTime ? 0.42f : 0.39f); double k = halfTime ? 0.5 : 1, off = k * (count + phase) - groove; off -= Math.Round(off);
      if (sinceBeat > 1.5f * spb) off = 0;                                              // no beat to follow: keep the last speed
      groove = (groove + dt / spb * k * Math.Max(0.75, Math.Min(1.3, 1 + 1.5 * off))) % 4096;
    }
    // Every flash passes through here, so the user's strobe cap always holds.
    bool Fire(float strength, int kind) {
      if (still && !onDrum) return false;
      if (Mellow || barRoll < Ramp(0.25f, 0.85f, chill)) { Swell(strength, kind); return false; }   // in between, some bars flash and some breathe
      strength *= 1f - 0.4f * chill;
      if (sweepLeft > 0) { strength *= 0.5f; if (kind != Stage) kind = Behind; }        // while the lamps above run through the room, the beat stays on the stage
      if (quiet || StrobeMaxHz < 0.5f || sinceFlash < Math.Max(1f / StrobeMaxHz, locked ? 0 : 0.35f * soft) || strength < 0.03f) return false;
      // The whole picture lifts at most three times a second, five in a hard song, and in a slow song once a beat. Over a long note it stays still in a slow song, and lifts every second beat in a fast one. The flashes in between come from one small group that does not carry the note.
      bool hit = sinceDrop < (slow < 0.5f ? 4f : 0.5f) * spb; few = !hit && sinceBig < (slow > 0.5f ? held > 0.5f ? 99f : 0.8f * spb : held > 0.5f && go < 0.5f ? 1.8f * spb : 0.34f - 0.12f * go); float[] mix = Mix[kind];
      if (few) { int g = small; for (int n = 0; n < 3 && held > 0 && voice[FewVoice[g]] > 0.2f; n++) g = (g + 1) % 3; mix = Few[g]; kind = FewKind[g]; strength = 1f; }
      else sinceBig = 0;
      run = sinceFlash < 0.36f ? run + 1 : 0;
      sinceFlash = 0; if (held * voice[Sustain.Low] < 0.02f) side = -side; lastKind = kind; strength = C(strength);
      for (int i = 0; i < 7; i++) lamp[i] = onFor < onLen ? Math.Max(lamp[i], mix[i] * strength) : mix[i] * strength;
      if (mix[5] > 0 && held * voice[Sustain.Air] < 0.02f) streakSeed = 1f + rnd.Next(900);
      Shape(0.048f, 1f, 0f);
      return true;
    }
    // One lamp group comes up over a third of a second and sinks away over two: a breath, not a flash. At most one a bar.
    void Swell(float strength, int kind) {
      if (quiet || sweepLeft > 0 || StrobeMaxHz < 0.5f || sinceSwell < 3.4f * spb) return;
      sinceSwell = 0; if (Mix[kind][5] > 0 && held * voice[Sustain.Air] < 0.02f) streakSeed = 1f + rnd.Next(900);
      for (int i = 0; i < 7; i++) aim[i] = Mix[kind][i] * (0.20f + 0.25f * C(strength)) * (i == 5 ? 0.5f : 1f);
    }
    // The single lamps above the cloth (0-8) and on the side walls (9-14), measured frame by frame at the concert: one or two burn for 40 to 120 ms, then others
    // somewhere else, at times a run from one side to the other. Each lights only its own patch of the room, so the whole picture does not flash with them.
    const int Lamps = 15; readonly float[] spark = new float[Lamps], sparkWait = new float[Lamps], sparkLeft = new float[Lamps], sparkAmp = new float[Lamps]; readonly bool[] sparkSoft = new bool[Lamps];
    int flicker, trick, lastA = -1, lastB = -1; float sparkCell = -1;
    void Light(int i, float amp, float wait, float len, bool gently) { sparkAmp[i] = amp; sparkWait[i] = wait + 0.0001f; sparkLeft[i] = len; sparkSoft[i] = gently; lastB = lastA; lastA = i; }
    int Another() { int i; do i = rnd.Next(4) == 0 ? 9 + rnd.Next(6) : rnd.Next(Lamps); while (i == lastA || i == lastB); return i; }
    void Sparks(float amp, bool onBeat) {
      float len = 0.04f + 0.08f * (float)rnd.NextDouble(); int turn = count % 2, row = count % 3;
      if (!onBeat || trick == 0) { Light(Another(), amp, 0, len, false); if (onBeat) Light(Another(), amp, 0, len, false); }
      else if (trick == 1) for (int i = 0; i < 3; i++) Light(3 * row + (turn == 0 ? i : 2 - i), amp, 0.045f * i, 0.07f, false);      // across the roof
      else if (trick == 2) for (int i = 0; i < 3; i++) Light(9 + 3 * turn + i, amp, 0.045f * i, 0.07f, false);                       // along one wall, towards us
      else if (trick == 3) for (int i = 0; i < 3; i++) Light(3 * row + i, amp, 0, len, false);                                       // one row
      else for (int i = 0; i < 3; i++) { Light(3 * i + 2 * turn, amp, 0, len, false); if (i == row) Light(12 - 3 * turn + i, amp, 0, len, false); }   // one side of the roof and a lamp on the wall across
    }
    void SparkLamps(bool silent, bool pulsing, bool hit, float s, float I, float dt) {
      bool off = silent || still || sweepLeft > 0 || StrobeMaxHz < 0.5f;
      if (tick && count % 4 == 0) trick = (trick + 1 + rnd.Next(4)) % 5;
      float amp = C(I * s * (0.80f + 0.35f * en + 0.30f * drop)) * (1f - 0.65f * chill) * (1f + 0.3f * go), div = 4; while (div > 1 && div / spb > StrobeMaxHz + 0.5f) div *= 0.5f;
      float cell = (float)Math.Floor((count % 4096 + phase) * div); bool step = cell != sparkCell; sparkCell = cell;
      if (off) { }
      else if (afar > 0.5f) { if (hit && (chill < 0.5f || count % 2 == 0)) Light(Another(), amp, 0, 0.35f, true); }   // a slow or gentle song: one lamp swells and sinks
      else if (hit) Sparks(amp, true);
      else if (pulsing && step && phase > 0.1f && rnd.NextDouble() < 0.30f + 0.50f * en + 0.2f * drop + 0.15f * go) Sparks(0.9f * amp, Math.Abs(phase - 0.5f) < 0.1f && rnd.Next(5) < (go > 0.5f ? 4 : 2));   // half way between two beats a whole group may answer
      for (int i = 0; i < Lamps; i++) {
        if (sparkWait[i] > 0) { sparkWait[i] -= dt; if (sparkWait[i] > 0) continue; if (!sparkSoft[i]) { spark[i] = sparkAmp[i]; continue; } }
        if (sparkLeft[i] > 0 && !off) { sparkLeft[i] -= dt; if (sparkSoft[i]) spark[i] = To(spark[i], sparkAmp[i], dt, 0.12f, 0.12f); } else { sparkLeft[i] = 0; spark[i] = Decay(spark[i], dt, sparkSoft[i] ? 0.25f : 0.025f); }
      }
    }
    // Follows the long note. A hole of up to 0.3 s does not end it, and one note brings the light up only once. While its streaks or its stage are lit, a flash leaves them where they are.
    void Hold(bool silent, float dt, bool hitDrop) {
      bool on = Note.NoteAge > 0.55f && !silent; noteGone = on ? 0 : noteGone + dt;
      if (on && !holding && Note.NoteCount != heldNote) { holding = true; heldFor = 0; if (held == 0) { Array.Clear(voice, 0, voice.Length); streakSeed = 1f + rnd.Next(900); } }
      if (on) heldNote = Note.NoteCount;
      if (holding && (silent || noteGone > 0.3f || (heldFor += dt) > 6f)) holding = false;
      still = holding && !drums && !hitDrop; if (still) whites = 0;
      float goal = (drums || sinceDrum < 2.2f * spb ? 0.5f : 0.8f) * (sweepLeft > 0 ? 0.3f : 1f); heldAmt = held == 0 ? goal : To(heldAmt, goal, dt, 0.4f, 0.4f);
      held = holding ? Math.Min(1f, held + dt / 0.5f) : Math.Max(0f, held - dt / (silent ? 0.3f : 1.2f));
      if (holding && on) for (int v = 0; v < voice.Length; v++) voice[v] = To(voice[v], Math.Max(Note.Held[v] * Note.Level[v], v == Note.NoteVoice ? 0.3f : 0f), dt, 0.4f, 0.8f);
    }
    void Shape(float len, float left, float flood) { onLen = len; sag = left; white = flood; onFor = 0; }
    int Next() { int[] o = Orders[order]; return o[count / 16 % o.Length]; }
    // Half of the crowd shots are the close one of people jumping; the other two kinds share the rest.
    void NextCrowd() {
      int n = rnd.Next(3) < (type == 0 || afar > 0.5f ? 1 : 2) ? 0 : type == 0 ? 1 + rnd.Next(2) : 3 - type;
      type = n; view = InCrowd; cutSeed = 1f + rnd.Next(900); hold = rnd.NextDouble() < chill ? 12 : slow > 0.5f ? 8 : go > 0.5f ? (sinceDrop < 16f * spb || rnd.Next(2) == 0 ? 4 : 8) : rnd.Next(3) == 0 ? 8 : 4;
    }
    void Saw(int n) { seen[2] = seen[1]; seen[1] = seen[0]; seen[0] = n; }
    // One of the far pictures, never one of the last three: so the left side is never followed by the right side, or the other way round.
    // The top view of the DJ in the middle of the people is his favourite: it gets about one turn in six, where the others get one in fifteen. The gentler the song, the longer it stays there and the sooner it comes back. In a hard song every far picture lasts one bar or two, the top view one.
    // The hall from the back is the other one he loves: about one turn in four, only never twice running, and it is the first far picture after a drop.
    void NextFar() {
      int n; do { int k = rnd.Next(10); n = seen[0] != 0 && sinceDrop < 20f ? 0 : k < 2 ? TopView : k < 4 ? 0 : rnd.Next(SpotOf.Length); } while (Array.IndexOf(seen, n, 0, n == 0 ? 1 : 3) >= 0 || go > 0.5f && drums && (n == 7 || n == 8)); Saw(n);   // the door and the street are too small and dark for a hard part
      view = n == 0 ? Wide : n == 1 ? Far : Spot; angle = (n == 4 || n > 7) && rnd.Next(2) == 0 ? -SpotOf[n] : SpotOf[n]; stay = (10f + 6f * (float)rnd.NextDouble()) * (1f - 0.45f * go); if (n > 5) cutSeed = t;   // the newer places count from the moment of the cut
      hold = go > 0.5f ? (n == TopView || rnd.Next(3) > 0 ? 4 : 8) : 8 + 4 * rnd.Next(2) + 4 * (int)(2f * afar + 0.5f); farGap = (go > 0.5f ? 3f + 3f * (float)rnd.NextDouble() : 6f + 5f * (float)rnd.NextDouble()) * (1f - 0.8f * afar);
    }
    void NewOrder() { int n = rnd.Next(Orders.Length - 1); order = n >= order ? n + 1 : n; gate = Gates[rnd.Next(Gates.Length)]; small = rnd.Next(Few.Length); }

    // Measured from the concert video: the picture is nearly still for long stretches, then someone holds it loosely for a while. It drifts slowly,
    // more sideways than up, with a quarter-second jolt now and then. Jumps are added on top: land on the beat, knees give, float over the top.
    void Camera(AudioFrame a, float dt, bool hitDrop) {
      float bHz = 1f / spb, ph = (float)(groove - Math.Floor(groove)); int b = (int)groove;
      bool busy = calm < 0.3f && a.BuildUp < 0.5f;
      if (hitDrop) { bout = 12; rest = 0; shove = side * 0.7f; }
      if (b != hopBeat) {
        hopBeat = b;
        if (bout > 0) { if (--bout <= 0) rest = drop > 0.2f ? 8 + rnd.Next(12) : 16 + rnd.Next(28); }
        else if (busy && en > 0.35f && --rest <= 0) bout = 6 + rnd.Next(10);              // now and then they start jumping again
        hop = rnd.Next(9) == 0 ? 0.25f : 0.70f + 0.45f * (float)rnd.NextDouble();         // no two jumps the same, and some are missed
        lean = 0.6f * lean + 0.9f * ((float)rnd.NextDouble() - 0.5f);
      }
      bool cut = view == InCrowd;                                                       // how far the camera is from the action decides how much it moves
      jump = To(jump, !busy ? 0f : cut ? (bout > 0 ? 1f : 0.40f) : bout > 0 ? 0.55f + 0.45f * C(drop * 1.5f) : 0f, dt, 0.25f, 0.5f) * (1f - 0.04f * chill) * (1f - 0.8f * slow);
      if (busy && (nextShove -= dt * (0.3f + jump)) < 0) { nextShove = 2.5f + 5f * (float)rnd.NextDouble(); shove = (rnd.Next(2) == 0 ? 0.6f : -0.6f) * (0.35f + 0.65f * jump); }   // a shoulder in the back
      float knees = 0.30f, arc = ph < knees ? -0.42f * (float)Math.Sin(Math.PI * ph / knees) : 4f * (ph - knees) * (1f - ph) / ((1f - knees) * (1f - knees));
      float nod = -(float)Math.Cos(2 * Math.PI * ph), sway = (float)Math.Sin(Math.PI * (b % 2 + ph)), live = 1f - calm, big = view == InCrowd ? 1.7f : 0.16f, loose = 0.0025f + 0.022f * jump;   // still most of the time, then loose: a slow drift, wider than it is tall
      float ty = big * jump * hop * 0.017f * (arc - 0.35f) + big * (1f - jump) * live * 0.0020f * en * nod + big * loose * 0.45f * N(2.7f, 9) - big * 0.008f * Math.Abs(shove);
      float tx = big * (jump * (0.006f * sway + 0.010f * lean) + 0.026f * shove + loose * N(2.3f, 0));
      float tr = big * (jump * (0.004f * sway + 0.006f * lean) - 0.012f * shove + 0.32f * loose * N(2.0f, 3));
      shove = Decay(shove, dt, 0.13f);
      int n = 1 + (int)(dt / 0.006f); float h = dt / n, w = 2f * (float)Math.PI * Math.Max(3.4f, 1.9f * bHz);           // neck: quick, a little loose
      for (int i = 0; i < n; i++) {
        vx += h * (w * w * 0.6f * (tx - px) - 1.1f * w * vx); px += h * vx;
        vyy += h * (w * w * (ty - py) - 1.2f * w * vyy); py += h * vyy;
        vr += h * (w * w * 0.4f * (tr - pr) - 1.0f * w * vr); pr += h * vr;
      }
    }

    public void Update(AudioFrame a, float dt, Look o) {
      if (dt > 0.1f) dt = 0.1f;
      if (first) { kicks = a.KickCount; snares = a.SnareCount; drops = a.DropCount; first = false; camKicks = seenKicks = kicks; lastIndex = a.BeatIndex; NewOrder(); }
      Clock(a, dt); Wake(a, a.KickCount != kicks && a.KickStrength > 0.4f, dt); t += dt; sinceBig += dt; sinceFlash += dt; sinceDrop += dt;
      float I = Intensity * (1f - 0.6f * a.Soft); quiet = a.Silent && !forced; soft = a.Soft;
      bool hitDrop = a.DropCount != drops || forced;
      float power = forced ? 1f : 0.55f + 0.45f * a.DropPower;
      drops = a.DropCount; forced = false; if (hitDrop) { count = (count / 32 + 1) * 32; dropped = true; }   // a drop starts a new phrase

      // Sound has stopped: let go of the drop, the strobe and the energy within half a second instead of letting them ring out.
      if (a.Silent) { drop = Decay(drop, dt, 0.15f); peak = 0; hits = 0; whites = 0; onLen = 0; bout = 0; sinceKick = Math.Max(sinceKick, 3f); dyed = false; }
      en = To(en, a.Silent ? 0 : a.Energy, dt, 0.6f, a.Silent ? 0.25f : 1.5f);
      // A real flash is a block of light: on in one step, flat, off in one step. sag is how much is left at the end of a long one.
      onFor += dt; bool on = onFor < onLen;
      for (int i = 0; i < 7; i++) lamp[i] = on ? lamp[i] * (float)Math.Pow(sag, dt / onLen) : Decay(lamp[i], dt, 0.004f);
      if (!on) white = Decay(white, dt, 0.004f);
      if (tick && count % 4 == 0) barRoll = (float)rnd.NextDouble();
      chill = To(chill, Mellow ? 1f : Auto ? (1f - Ramp(0.25f, 0.70f, wake > 0 ? 1f : Dance)) * (1f - go) : 0f, dt, Mellow ? 0.7f : 4f, Auto && wake <= 0 ? 3f : 0.4f); sinceSwell += dt;
      float dance = wake > 0 ? 1f : Dance;
      go = To(go, Mellow ? 0f : a.Silent ? go : Ramp(0.67f, 0.83f, Drive + 0.3f * Dance - (a.Bpm < 95 ? 0.08f * (1f - Ramp(0.3f, 0.5f, Dance)) : 0f)), dt, 1f, 4f);   // together they tell hard from gentle about nine times in ten on 72 songs; Drive alone calls some gentle ones hard, so a low tempo without a dance pulse asks for more
      slow = To(slow, a.Silent ? slow : (1f - go) * Math.Max(1f - Ramp(0.25f, 0.60f, dance), Ramp(0.58f, 0.70f, spb) * (1f - Ramp(0.55f, 0.80f, dance))), dt, 3f, 3f); afar = Math.Max(chill, slow);
      bool gentle = chill > 0.5f; if (gentle) { whites = 0; peak = 0; }
      for (int i = 0; i < 7; i++) { aim[i] = a.Silent ? 0 : Decay(aim[i], dt, 0.8f); glow[i] = To(glow[i], aim[i], dt, 0.30f, a.Silent ? 0.15f : 0.7f); }
      Hold(a.Silent, dt, hitDrop);
      kick = Decay(kick, dt, 0.085f * pace);
      drop = Decay(drop, dt, 7f * pace); peak = Decay(peak, dt, 4.5f * pace);
      shake = Decay(shake, dt, 0.16f * pace); zoom = Decay(zoom, dt, 0.22f * pace);
      blackout = Decay(blackout, dt, 0.05f); hits = Decay(hits, dt, 3f * pace);

      // Every eight bars the lights may change their mind: take another order of looks, hold still, go slow, or follow each kick. Harder hits make the busier ones likelier.
      int b = count / 32;
      if (b != block) {
        block = b; NewOrder();
        float busy = C(0.55f * en + 0.12f * hits), r = (float)rnd.NextDouble();
        mode = r > 0.35f + 0.75f * busy ? 0 : r > 0.75f * busy ? 1 : 2;
      }

      if (!a.Silent) Played += dt; else if (silentFor > 600f) Played = 0;
      if (!dyed && (part -= dt) < 0) { part = 18f + 14f * (float)rnd.NextDouble(); owed += 0.62f * Late; bool was = tinged; tinged = owed >= 1f; if (tinged) { owed -= 1f; if (!was || rnd.Next(2) == 0) NextDye(dye < 0.02f); } }
      if (hitDrop) {
        drop = Math.Max(drop, power); peak = power; shake = 1.5f * power; zoom = power; strobePhase = 0; sinceDrop = 0;
        sinceFlash = 9; blackout = 0; NewOrder(); sweepLeft = 0; sinceBig = 9; if (Fire(1f, Full)) Shape(0.24f, 0.8f, few ? 0f : 1f); whites = 10; nextWhite = 45f + 45f * (float)rnd.NextDouble();
        // The show is black and white until a drop puts colour in the lamps: one, two or three colours, others every time. About one drop in six stays
        // black and white, never two in a row. A second drop within eight seconds belongs to the first one and keeps its colours.
        if (sinceDye > 8f || !dyed) { plain = !plain && dyes > 0 && rnd.NextDouble() < 0.2f - 0.12f * Late; dyed = !plain; if (dyed) { NextDye(true); sinceDye = 0; } else { tinged = false; part = 16f; } }
      }
      drop = Math.Min(drop, 1f - 0.65f * chill); if (gentle) { peak = 0; whites = 0; }
      // The colours stay while the drop section lasts, 16 s at least and a minute at most, and go before the next build is over, so the next drop has something to change.
      sinceDye += dt; if (sinceDye > 16f && (sinceDye > 60f || !drums || en < 0.3f) || sinceDrop > 4f && a.BuildUp > 0.6f) dyed = false;
      dye = dyed ? 1f : To(dye, tinged ? 0.24f + 0.16f * Late : 0f, dt, 3f, 1.5f);
      if (tick && count % 16 == 0) swap = !swap;   // every four bars the two sides trade colours, quickly: half way they would mix to grey
      for (int i = 0; i < 9; i++) dyeRgb[i] = To(dyeRgb[i], Dyes[dyeNo][i < 6 && swap ? (i + 3) % 6 : i], dt, dyed ? 0.06f : 2.5f, dyed ? 0.06f : 2.5f);

      // While drums play and the tempo is known, the beat clock fires the lights, on the drum that marks the beat, at the speed of the song. Hard hits between
      // two beats give a lighter flash from other lamps, never so close to the next beat that it would have to be left out. With no known tempo the drums lead.
      bool newKick = a.KickCount != kicks, newSnare = a.SnareCount != snares; kicks = a.KickCount; snares = a.SnareCount;
      lastHit = newKick || newSnare ? 0 : lastHit + dt; bool pulsing = locked && lastHit < (twice ? 8.6f : 4.3f) * spb; float hard = Math.Max(newKick ? a.KickStrength : 0, newSnare ? a.SnareStrength : 0);
      bool clear = newKick && a.KickStrength > 0.4f || newSnare && a.SnareStrength > 0.65f;
      sinceClear = clear ? 0 : sinceClear + dt; onDrum = sinceClear <= 0.07f && sinceBeat <= 0.07f; sinceDrum = onDrum && still ? 0 : sinceDrum + dt;
      if (newKick) {
        power1 = 0.35f + 0.65f * a.KickStrength; hits += a.KickStrength;
        if (pulsing && phase > 0.2f && phase < 0.8f) { kick = Math.Max(kick, 0.45f * power1); crowd = Math.Max(crowd, 0.4f * power1); }
      }
      else if (newSnare && !locked) power1 = 0.35f + 0.45f * a.SnareStrength;
      if (locked ? pulsing && tick : clear) {
        float s = power1; kick = Math.Max(kick, s); crowd = Math.Max(crowd, s); shake = Math.Max(shake, s * (0.18f + 0.5f * drop));
        zoom = Math.Max(zoom, s * (0.15f + 0.45f * drop));
        // The haze swells and a flash comes on every beat. The mode picks which beats hit in full: all, two and four, or one (and three when it is lively); the others are half as bright.
        bool now = drop > 0.25f || go > 0.5f || mode == 2 || (mode == 1 ? count % 2 == 1 : count % (en > 0.5f ? 2 : 4) == 0);
        if (whites == 0 && Fire((now ? 1f : 0.5f) * (0.24f + 0.76f * s) * I * (0.78f + 0.30f * en + 0.4f * drop + 0.18f * go), Next()) && drop < 0.25f && !still && go < 0.5f) {
          double k = rnd.NextDouble(); if (k < 0.09) Shape(0.40f * spb, 0.75f, 0); else if (k < 0.25) Shape(0.27f * spb, 0.85f, 0);   // one in eleven is held, one in six lingers
        }
      }
      // Beats.cs holds sounds that did not repeat, mostly voices, at 0.60: this must stay above that.
      else if (pulsing && (newKick && a.KickStrength > 0.35f || newSnare && a.SnareStrength > 0.60f) && (whites == 0 || sinceDrop >= 4f * spb) && onFor >= onLen && (1f - phase) * spb > 1.05f / Math.Max(1f, StrobeMaxHz))
        Fire((0.45f + 0.25f * go) * (0.24f + 0.76f * hard) * I * (0.78f + 0.30f * en + 0.4f * drop), Next());

      SparkLamps(a.Silent, pulsing, locked ? pulsing && tick : clear, power1, I, dt);

      // Strobe: build = 1/beat rising to 4/beat, drop = 4/beat in bursts for one bar, then back to the beat: longer than that hides where the beat is.
      float div = 0, str = 0;
      if (peak > 0.10f && sinceDrop < 4f * spb) { div = 4; str = 0.6f + 0.4f * peak; }
      else if (a.BuildUp > 0.35f) { div = a.BuildUp > 0.85f ? 4 : a.BuildUp > 0.6f ? 2 : 1; str = 0.40f + 0.60f * a.BuildUp; }
      // A hard song flickers: every four bars another way. Half beats or only the beats, plain or with a burst of quarters on the last beat of every second bar.
      bool fast = div == 0 && go > 0.5f && pulsing && drums && en > 0.35f && !still && sweepLeft == 0;
      if (tick && count % 16 == 0) flicker = (flicker + 1 + rnd.Next(3)) % 4;
      if (fast) { div = flicker > 1 && count % 8 == 7 ? 4 : flicker % 2 == 1 ? 1 : 2; str = 0.8f; }
      nextWhite -= dt * (1f + 0.5f * go);
      if (nextWhite < 0 && en > 0.45f && calm < 0.2f && a.BuildUp < 0.3f && tick && count % 4 == 0) { whites = 4 + rnd.Next(6); nextWhite = 45f + 45f * (float)rnd.NextDouble(); }
      if (whites > 0) div = sinceDrop < 4f * spb ? 4 : 1;
      float beatHz = 1f / spb;
      while (div > 1 && beatHz * div > StrobeMaxHz + 0.5f) div *= 0.5f;   // stay on the grid when the cap is lower
      if (div > 0) {
        if (locked) strobePhase = (count % 4096 + phase) * div; else strobePhase += beatHz * div * dt;
        float cell = (float)Math.Floor(strobePhase);
        if (cell != lastCell) {
          lastCell = cell; int c = (int)cell;
          if (whites > 0) { if ((div < 4 || (c & 7) < 6) && Fire(1f, Full)) { Shape(0.056f, 1f, few ? 0f : 1f); whites--; } }
          else if (div < 4 || peak <= 0.10f || ((gate >> (c & 15)) & 1) == 1) Fire(str * I * (0.80f + 0.20f * (float)rnd.NextDouble()), fast && (c & ((int)div - 1)) != 0 ? 1 + rnd.Next(7) : Next());   // between the beats other lamps answer
        }
      }

      int beat = count;
      bool busyNow = en > 0.35f && calm < 0.2f && a.BuildUp < 0.6f;
      // The fog machines run while music plays: clear air at the start, full after FogMinutes. A pause of more than 12 s lets it all out again.
      float slack = (1f + chill) * pace * (twice ? 2f : 1f);   // slow songs leave more room between the kicks
      silentFor = a.Silent ? silentFor + dt : 0;
      if (silentFor > 12f) fog = Decay(fog, dt, 1.2f); else if (!a.Silent) fog = Math.Min(1f, fog + dt / (60f * FogMinutes));
      // Are the drums and the bass playing? Three kicks or a drop say yes; about four beats without a kick, or without bass, say no.
      if (a.KickCount != camKicks) { camKicks = a.KickCount; kickRun = lastKick < 1.3f * slack ? kickRun + 1 : 1; lastKick = 0; } else lastKick += dt;
      noBass = Math.Max(a.Sub, a.Bass) > 0.12f ? 0 : noBass + dt;
      if (hitDrop) drums = true; else if (a.Silent || lastKick > 1.9f * slack || noBass > 1.9f * slack) { drums = false; kickRun = 0; } else if (kickRun >= 3 && en > 0.2f - 0.1f * chill) drums = true;
      // Now and then the lamps above the cloth run through the room row by row, twice: front to back, front to back. One pair in four comes towards us.
      bool wide = view == Wide; float bs = spb, len = gentle ? 16f : 8f / (4f * bs) > StrobeMaxHz ? 8f : 4f;
      nextSweep -= dt / bs;
      if (sweepLeft == 0 && nextSweep <= 0 && beat != beatNo && beat % 4 == 0 && wide && drums && hold > 0 && en > 0.4f - 0.2f * chill && calm < 0.2f && a.BuildUp < 0.35f && sinceDrop > 8f) {
        sweepLeft = gentle || go > 0.5f ? 1 : 2; sweepAt = 0; sweepBack = rnd.Next(4) == 0; hold = Math.Max(hold, gentle ? 20 : go > 0.5f ? (int)len : 12);
      }
      if (sweepLeft > 0) { sweepAt += dt / bs; if (sweepAt >= len) { sweepAt -= len; if (--sweepLeft == 0) nextSweep = 32 + 16 * rnd.Next(4); } }
      if (sweepLeft > 0 && (a.Silent || !wide || hitDrop || StrobeMaxHz < 0.5f)) { sweepLeft = 0; nextSweep = 16; }
      // Without drums and bass the camera stays far away and changes its place every 10 to 16 s, in a hard song every 4 to 7. With them it cuts between the crowd shots on the bar line,
      // and in a long stretch it goes back for a look from one of the far places every ten to twenty seconds, about a third of the time in all.
      sinceFar = drums && view == InCrowd ? sinceFar + dt / pace : 0; bool bar = beat != beatNo && beat % 4 == 0;
      stay -= dt;
      if (beat != beatNo) { beatNo = beat; if (hold > 0) hold--; }
      bool fresh = sinceDrop < Math.Min(10f, 24f * spb);   // a drop belongs to the people dancing: no far picture for its first six bars, then the hall comes first
      if (!drums) { hold = 0; if (a.Silent) { if (silentFor > 3f) { view = Wide; stay = 14f; if (seen[0] != 0) Saw(0); } } else if (view == InCrowd ? !fresh : stay < 0 && (bar || !locked)) NextFar(); }
      else if (!hitDrop && !dancing && view != InCrowd && afar > 0.5f) hold = 8;   // a slow song already far away: drums coming back are no reason to cut
      else if (hitDrop || !dancing) { if (!fresh && rnd.NextDouble() < 0.7f * afar) NextFar(); else NextCrowd(); }
      else if (hold <= 0 && bar && sweepLeft == 0 && (go > 0.5f || view == InCrowd && slow > 0.5f || lastKick < 1f * slack && noBass < 0.7f * slack)) {
        if (!fresh && (view == InCrowd ? sinceFar > farGap : rnd.NextDouble() < 0.65f * afar)) NextFar();
        else NextCrowd();
      }
      dancing = drums; int picture = view == Spot ? 10 * angle : view; bool cut = picture != shown; shown = picture;
      if (cut && view != InCrowd) px = py = pr = vx = vyy = vr = 0;   // the far camera stands on a tripod

      // A balloon or two, every few minutes, only while people are dancing.
      if (balloon > 0) { balloon += dt / 15f; if (balloon >= 1f) { balloon = 0; nextBalloon = 120f + 180f * (float)rnd.NextDouble(); } }
      else if ((nextBalloon -= dt) < 0 && busyNow) { balloon = 0.001f; balloonSeed = 1f + rnd.Next(900); }

      // Last moment before the drop goes dark, so the drop lands harder.
      if (!hitDrop && peak < 0.1f && a.BuildUp > 0.7f && a.Sub < 0.08f && a.Level < 0.25f) blackout = 1f;
      float lit = 1f - blackout;

      // While flashes follow each other quickly, a low light from behind stays on between them, so the room never blinks to black. It goes out over the next beat.
      ember = To(ember, run >= 2 && sinceFlash < 0.36f ? 0.14f : 0f, dt, 0.05f, 0.5f * spb);

      crowd = Decay(crowd, dt, 0.16f * pace);
      lift = To(lift, C(0.15f + 0.95f * drop + 0.75f * a.BuildUp + 0.2f * en), dt, 0.35f, 2.5f);
      // Calm: no kicks lately. Fades in slowly, leaves the instant a beat or drop arrives.
      sinceKick = kick > 0.3f ? 0 : sinceKick + dt;
      calm = To(calm, sinceKick > 2.2f * pace ? 1f - 0.6f * a.BuildUp : 0f, dt, a.Silent ? 0.30f : 1.8f, 0.25f);
      // Steady light in the haze. It steps back while strobes run, so the gaps between flashes stay dark.
      wash = To(wash, (0.03f + 0.22f * en * (1f - calm) + 0.10f * a.BuildUp) * (1f - 0.55f * C(peak * 2f)), dt, 0.8f, a.Silent ? 0.15f : 0.5f);

      bool sweeping = sweepLeft > 0; float dim = sweeping ? 0.3f : 1f;               // the room steps back so the wave is seen to travel
      o.Sweep = sweeping ? Math.Max(sweepAt / len, 0.0002f) * (sweepBack ? -1 : 1) : 0; o.SweepAmt = sweeping ? C(I) * lit * (1f - 0.55f * chill) : 0;
      Camera(a, dt, hitDrop);
      float S = ShakeAmt * Math.Min(I, 1.2f) * (1f - 0.65f * afar), loud = 1f - chill, sharp = Ramp(0.12f, 0.45f, drop);
      o.Time = t; o.FlashPos = side * (0.35f + 0.4f * Math.Abs(N(0.7f, 5)));
      o.Stage = (lamp[0] + glow[0]) * lit; o.Top = (lamp[1] + glow[1]) * lit; o.Left = (lamp[2] + glow[2]) * lit; o.Right = (lamp[3] + glow[3]) * lit; o.Back = Math.Max(lamp[4] + glow[4], ember) * lit; o.Streak = (lamp[5] + glow[5]) * lit;
      // The voices of a long note share one amount of light, so a second voice moves it to other lamps and does not add to it. Stage and behind light the same smoke, so each gives half.
      float all = 0; foreach (float v in voice) all += v * v; float hl = Ramp(0, 1, held) * heldAmt * C(I), hv = hl * lit / (float)Math.Sqrt(all + 1e-6f);
      o.Stage += 0.5f * hv * voice[Sustain.Low]; o.Back += 0.5f * hv * voice[Sustain.Low]; o.Left += hv * voice[Sustain.Body]; o.Right += hv * voice[Sustain.Body]; o.Top += hv * voice[Sustain.Lead]; o.Streak += hv * voice[Sustain.Air];
      o.Flash = C((few ? Math.Max(0f, lamp[6] - hl) : lamp[6]) + 0.5f * glow[6] + hl) * lit; o.StreakSeed = streakSeed; o.Wash = wash * I * lit * dim; o.Sharp = view == InCrowd ? 0.3f * sharp : sharp;
      o.Beams = C(I * (0.08f + 0.42f * en * (1f - calm) + 0.45f * drop + 0.25f * a.BuildUp + 0.25f * kick * (0.3f + drop))) * lit * dim;
      o.Bass = Math.Max(a.Sub, a.Bass); o.Mid = a.Mid; o.High = C(0.5f * a.High + 0.5f * a.Hat); o.Kick = C(kick) * (0.35f + 0.65f * loud);
      o.Energy = en * (0.65f + 0.35f * loud); o.Build = a.BuildUp; o.Drop = C(drop);
      o.Dye = C(0.85f * ColorBoost) * dye * (1f - tint); o.DyeAR = dyeRgb[0]; o.DyeAG = dyeRgb[1]; o.DyeAB = dyeRgb[2]; o.DyeBR = dyeRgb[3]; o.DyeBG = dyeRgb[4]; o.DyeBB = dyeRgb[5]; o.DyeCR = dyeRgb[6]; o.DyeCG = dyeRgb[7]; o.DyeCB = dyeRgb[8];
      o.ShakeX = S * px; o.ShakeY = S * py; o.Roll = S * pr; o.Zoom = 1.03f + S * 0.02f * zoom;
      // The shutter stays open for 1/13 s: whatever the camera does in that time smears the picture. A hard jolt also costs a little focus.
      float vX = (o.ShakeX - sx) / Math.Max(dt, 0.004f), vY = (o.ShakeY - sy) / Math.Max(dt, 0.004f), vR = (o.Roll - sr) / Math.Max(dt, 0.004f);
      if (cut) vX = vY = vR = 0; sx = o.ShakeX; sy = o.ShakeY; sr = o.Roll; const float shutter = 0.075f;
      o.MoveX = vX * shutter * o.Zoom; o.MoveY = vY * shutter * o.Zoom; o.Spin = vR * shutter;
      motion = To(motion, C((float)Math.Sqrt(vX * vX + vY * vY) * 4f + Math.Abs(vR) * 1.5f), dt, 0.03f, 0.16f); o.Motion = view == InCrowd ? Math.Max(motion, (0.35f + 0.45f * C(kick)) * (0.5f + 0.5f * loud)) : motion;   // dancers smear a little too
      o.Blur = (view == InCrowd ? 0.12f : 0.07f - 0.04f * sharp) + 0.16f * motion + 0.04f * chill; o.CA = C(0.16f + 0.4f * kick * (0.25f + drop) + 0.3f * peak * o.Flash + 0.2f * shake);
      o.Grain = 0.35f + 0.25f * (1f - en);
      o.ClothPhase += dt * 0.30f; if (o.ClothPhase > 6283.18f) o.ClothPhase = 0; o.ClothAmp = 0.45f;   // the cloth hangs in moving air; it does not hear the music
      o.Fog = fog; o.Type = type;
      tint = To(tint, HuePick > 0 ? 1f : 0f, dt, 0.25f, 0.25f); if (HuePick > 0) for (int i = 0; i < 3; i++) tintRgb[i] = To(tintRgb[i], HueRgb[HuePick][i], dt, 0.25f, 0.25f);
      o.Tint = 0.88f * tint; o.TintR = tintRgb[0]; o.TintG = tintRgb[1]; o.TintB = tintRgb[2];
      o.Crowd = C(crowd) * (0.35f + 0.65f * loud); o.CrowdLift = lift * (0.50f + 0.50f * loud); o.Seed = (float)rnd.NextDouble(); o.BeatPhase = (float)groove; o.Span = spb * (halfTime ? 2 : 1); o.Slow = slow; o.Drive = go * (1f - slow); o.Calm = C(calm);
      dark = To(dark, div >= (fast ? 4 : 2) ? 1f : 0.65f * (1f - calm), dt, 0.02f, 0.5f) * (1f - 0.9f * chill); o.White = C(white * I) * lit;   // the room goes black around the flashes
      o.Beams *= 1f - 0.88f * dark; o.Wash *= 1f - 0.85f * dark; o.Kick *= 1f - 0.6f * dark;
      o.Haze = C(0.34f + 0.40f * en + 0.30f * drop); o.Cut = view; o.Angle = view == Spot ? angle : 0; o.CutSeed = cutSeed; o.Balloon = balloon; o.BalloonSeed = balloonSeed;
      o.Sub = a.Sub; o.Hat = a.Hat; o.Level = a.Level; o.Beat = count % 4096; o.Phase = phase; o.Bpm = locked ? a.Bpm : 0; o.BeatAge = Math.Min(sinceBeat, 99f); o.KickAge = newKick ? 0 : Math.Min(o.KickAge + dt, 99f); o.SnareAge = newSnare ? 0 : Math.Min(o.SnareAge + dt, 99f);
      o.DropAge = Math.Min(sinceDrop, 999f); o.Hold = hl; o.HoldLow = held * voice[Sustain.Low]; o.HoldBody = held * voice[Sustain.Body]; o.HoldLead = held * voice[Sustain.Lead]; o.HoldAir = held * voice[Sustain.Air];
      o.Drums = drums ? 1 : 0; o.Quiet = a.Silent ? 1 : 0; o.Night = fog; o.Gentle = chill;
      o.Roof0 = spark[0] * lit; o.Roof1 = spark[1] * lit; o.Roof2 = spark[2] * lit; o.Roof3 = spark[3] * lit; o.Roof4 = spark[4] * lit; o.Roof5 = spark[5] * lit; o.Roof6 = spark[6] * lit; o.Roof7 = spark[7] * lit; o.Roof8 = spark[8] * lit;
      o.Wall0 = spark[9] * lit; o.Wall1 = spark[10] * lit; o.Wall2 = spark[11] * lit; o.Wall3 = spark[12] * lit; o.Wall4 = spark[13] * lit; o.Wall5 = spark[14] * lit;
      if (o.Angle < 0) { float l = o.Left; o.Left = o.Right; o.Right = l; o.FlashPos = -o.FlashPos; }   // that picture is mirrored: keep the left lamps on the left
    }
  }
}
