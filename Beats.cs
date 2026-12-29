using System;
namespace RaveScreen {
  // Listens at once and hands the results over later. A Bluetooth speaker plays what we hear a good part of a second after us, so by the time the lights
  // must act we already know what comes: each drum hit is timed by when it began, and a beat can wait for, or go early to, the drum that really marks it.
  // The beats come from one clock (IBeatClock): BeatNet, or Outside when that is surer. Levels, hits and drops are always BeatEngine's.
  // If BeatNet cannot run, one of two quick detectors is used: BeatEngine is right on most club music from 95 to 165 BPM, SlowEngine on slow songs.
  public sealed class Beats {
    public volatile int DelayMs;                 // how long the lights wait after the sound came in, so they land when the speaker does. Below 0 they run ahead of it: see Ahead
    public volatile IBeatClock Outside;          // set this to give the beat from elsewhere, on the clock of Heard. It is used while it is surer than BeatNet
    public double Heard { get { lock (gate) return line; } }    // seconds of sound heard so far, pauses included
    public double Playing { get { lock (gate) return played; } } double played;    // what the speaker is playing now, on the same clock
    readonly BeatEngine club = new BeatEngine(); readonly SlowEngine slow = new SlowEngine(); public readonly BeatNet Net = new BeatNet(); public readonly Phrase Phrase = new Phrase();
    public Beats() { Net.Heard = delegate(float[] y, double end) { Phrase.Read(y, end, 50, Net); }; }
    readonly object feed = new object(), gate = new object();
    // what was heard, waiting for its moment. Written by Push, read by Read.
    struct Moment { public double At; public AudioFrame F; }
    readonly Moment[] moments = new Moment[512]; int momentsIn; readonly Hit[] hits = new Hit[256]; int hitsIn, hitsOut; double line, idle; int rate = 48000; float filled;
    float lean; bool useSlow; int source, quick, quickLast;
    // the playhead: what the speaker is playing now
    double now; bool started, on; double counted, lit; int index, quickRead = -1, kicks, snares, drops; float kickPower, snarePower, dropPower, awake, quiet = 9; double struck = -9; string from = "";
    public string Source { get { return from; } }

    const float Nap = 4;    // after this much filled-in silence nothing more is worked out until sound comes back
    public void Push(float[] mono, int count, int sampleRate) { if (count > 0 && sampleRate >= 8000) Push(mono, count, sampleRate, false); }
    void Push(float[] mono, int count, int sampleRate, bool fill) {
      lock (feed) {
        double dt = count / (double)sampleRate; club.Push(mono, count, sampleRate); Net.Push(mono, count, sampleRate); AudioFrame f = club.Read(dt); Phrase.Push(mono, count, sampleRate); if (!f.Silent) f.BuildUp = Math.Max(f.BuildUp, Phrase.Build);
        if (!Net.Ready) { slow.Push(mono, count, sampleRate); Quick(ref f, slow.Read(dt), (float)dt); }
        lock (gate) {
          line += dt; rate = sampleRate; idle = 0; filled = fill ? filled + (float)dt : 0;
          for (int i = Math.Max(Math.Max(0, hitsIn - 8), club.HitCount - club.Hits.Length); i < club.HitCount; i++) {     // the last few again: a kick's strength is still growing at first
            Hit h = club.Hits[i % club.Hits.Length]; h.At += line - club.Now; hits[i % hits.Length] = h;
          }
          hitsIn = club.HitCount; if (hitsOut < hitsIn - hits.Length) hitsOut = hitsIn - hits.Length;
          if (momentsIn > 1 && line - moments[(momentsIn - 2) % moments.Length].At < 0.005) momentsIn--;                          // very short blocks share one moment
          moments[momentsIn % moments.Length] = new Moment { At = line, F = f }; momentsIn++;
        }
      }
    }
    static bool Same(float a, float b) { return Math.Abs(a / Math.Max(b, 1f) - 1f) < 0.04f; }
    static bool SlowIsRight(AudioFrame c, AudioFrame s) {
      if (c.Bpm <= 0) return true;
      if (s.Bpm <= 0 || Same(c.Bpm, s.Bpm)) return false;
      if (Same(c.Bpm, 2 * s.Bpm)) return c.Bpm >= 158;            // one hears double: up to here the faster one is usually right
      if (Same(2 * c.Bpm, s.Bpm)) return true;
      return c.Bpm < 137 && s.BeatConfidence > 0.5f * c.BeatConfidence;
    }
    void Quick(ref AudioFrame c, AudioFrame s, float dt) {
      lean += ((SlowIsRight(c, s) ? 1f : 0f) - lean) * Math.Min(1, dt / 1.5f);      // about two seconds of agreement before it changes over
      useSlow = lean > (useSlow ? 0.25f : 0.75f); int to = useSlow ? 1 : 0;
      if (to == 1) { c.Bpm = s.Bpm; c.BeatPhase = s.BeatPhase; c.BeatConfidence = s.BeatConfidence; c.BeatIndex = s.BeatIndex; }
      if (to != source) { source = to; quickLast = c.BeatIndex; }                   // the count goes on from where it was
      quick += Math.Max(0, c.BeatIndex - quickLast); quickLast = c.BeatIndex; c.BeatIndex = quick;
    }

    // What the lights should know now, dt seconds after the last call.
    public AudioFrame Read(double dt) {
      if (!(dt > 0)) dt = 0; if (dt > 1) dt = 1; int empty = 0, sr = 0;
      // a paused player often sends nothing at all; that is silence, and time goes on
      lock (gate) { idle += dt; if (idle > 0.2 && line > 0) { if (filled < Nap) { sr = rate; empty = (int)(idle * rate); } else idle = 0.2; } }
      if (empty > 0) Push(new float[empty], empty, sr, true);
      lock (gate) {
        double err = line - now; now += dt; if (!started || Math.Abs(err) > 0.12 + dt && idle < 0.04) { now = line; started = true; } else if (idle < 0.04) now += (line - now) * 0.06;
        now = Math.Min(now, line + 0.2); int delay = DelayMs; double play = now - 0.001 * delay; played = play;
        AudioFrame f = new AudioFrame(); f.Silent = true; int m = momentsIn - 1, oldest = Math.Max(0, momentsIn - moments.Length);
        if (delay > 0) while (m >= oldest && moments[m % moments.Length].At > play) m--; if (m >= oldest) f = moments[m % moments.Length].F;
        while (hitsOut < hitsIn && (delay <= 0 || hits[hitsOut % hits.Length].At <= play)) {
          Hit h = hits[hitsOut++ % hits.Length]; if (h.Strength > 0) struck = h.At; if (delay < 0 && on && h.Kind != Hit.Drop) { if (!Told(h)) late[h.Kind] = hitsOut - 1; continue; }
          if (h.Kind == Hit.Kick) { kicks++; kickPower = h.Strength; } else if (h.Kind == Hit.Snare) { if (h.Strength <= 0) continue; snares++; snarePower = Worth(h); } else { drops++; dropPower = h.Strength; }
        }
        f.KickCount = kicks; f.SnareCount = snares; f.DropCount = drops; f.KickStrength = kickPower; f.SnareStrength = snarePower; f.DropPower = dropPower;
        if (Math.Min(play, now) - struck < 0.1) f.Silent = false;                        // a drum ends a silence at once; the level needs a moment more to show it
        quiet = f.Silent ? quiet + (float)dt : 0; awake = quiet > 0.8f ? 0 : awake + (float)dt; f.Soft = Math.Max(0, 1 - awake / 2.5f);
        Clock(ref f, play, delay < 0); return f;
      }
    }
    // How much a sharp sound counts once the beat is known. Drums come back at the same place from beat to beat and bar to bar, a voice does not. So one that did
    // is enough for a flash even when it is soft, and one that did not, away from the beat and the half beat, counts as a weak hit.
    float Worth(Hit h) {
      double a, b; float sure; if (!Net.Firm || !Net.At(h.At, out a, out b, out sure) || Math.Min(h.At - a, b - h.At) <= Snap) return h.Strength;
      int again = 0; for (int n = 1; n <= 8; n *= 2) if (Sharp(h.At - n * (b - a))) again++;
      bool half = Math.Abs(h.At - (a + b) / 2) <= Snap;
      if (again >= 3 && h.Strength >= (half || again == 4 ? 0.55f : 0.65f)) return Math.Max(h.Strength, 0.66f);
      return half ? h.Strength : Math.Min(h.Strength, 0.6f);
    }
    bool Sharp(double t) { return Find(Hit.Snare, t, 0.5f) >= 0; }
    int Find(int kind, double t, float least) {
      for (int i = hitsOut - 1; i >= 0 && i > hitsIn - hits.Length; i--) { Hit h = hits[i % hits.Length]; if (h.At < t - 0.2) break; if (h.Kind == kind && h.Strength > least && Math.Abs(h.At - t) <= 0.035) return i; }
      return -1;
    }
    // A microphone hears the sound when it is already in the room, so the lights must run ahead of what was heard (DelayMs below 0). The clock gives the beats,
    // and a drum is shown before it is heard when it came at this place four and eight beats ago, or in three of the beats 1, 2, 4, 8 and 16 back:
    // on eight songs four in five of those came. When it is then heard it has had its light. The first one that stays away ends this until the next real one. A drum nobody could expect would be late: it gets no light of its own and counts with the next beat.
    readonly int[] late = { -1, -1 }; readonly bool[] missed = new bool[2]; readonly Hit[] told = new Hit[16]; int toldIn; double ahead;
    bool Told(Hit h) {
      missed[h.Kind] = false;
      for (int i = 0; i < told.Length; i++) if (told[i].Kind == h.Kind && told[i].Strength > 0 && Math.Abs(told[i].At - h.At) <= Snap) { told[i].Strength = 0; return true; }
      return false;
    }
    int Due(int kind, double t, double gap) {      // the drum it repeats, or -1
      float least = kind == Hit.Snare ? 0.5f : 0; int last = -1, places = 0, seen = 0;
      for (int n = 1; n <= 16; n *= 2) { int i = Find(kind, t - n * gap, least); if (i < 0) continue; if (last < 0) last = i; places |= n; seen++; }
      return seen >= 3 || (places & 12) == 12 ? last : -1;
    }
    void Ahead(ref AudioFrame f, double play, bool beat, double gap) {
      for (int i = 0; i < told.Length; i++) if (told[i].Strength > 0 && told[i].At < line - 0.1) { told[i].Strength = 0; missed[told[i].Kind] = true; }
      for (int kind = 0; kind < 2; kind++) {
        int from = -1; double t = lit;
        if (!f.Silent && !missed[kind]) {
          if (beat) from = Due(kind, lit, gap);
          else for (int i = hitsOut - 1; from < 0 && i >= 0 && i > hitsIn - hits.Length && hits[i % hits.Length].At > play - 16.5 * gap; i--) if (hits[i % hits.Length].Kind == kind) for (int n = 1; n <= 16 && from < 0; n *= 2) {
            t = hits[i % hits.Length].At + n * gap; if (t > ahead && t <= play && t - counted > Snap && counted + gap - t > Snap) from = Due(kind, t, gap);
          }
          for (int i = 0; i < told.Length && from >= 0; i++) if (told[i].Kind == kind && Math.Abs(told[i].At - t) < 0.1) from = -1;
        }
        if (from >= 0) told[toldIn++ % told.Length] = new Hit { At = t, Kind = kind, Strength = 1 };
        else if (beat && late[kind] >= 0 && hits[late[kind] % hits.Length].At > lit - gap - 0.5) from = late[kind];      // not one from before the beat was lost
        if (beat) late[kind] = -1; if (from < 0) continue;
        Hit h = hits[from % hits.Length]; if (h.Strength <= 0) continue;
        if (kind == Hit.Kick) { kicks++; kickPower = h.Strength; } else { snares++; snarePower = Worth(h); }
      }
      ahead = Math.Max(ahead, play); f.KickCount = kicks; f.SnareCount = snares; f.KickStrength = kickPower; f.SnareStrength = snarePower;
    }
    // Drums do not fall exactly on the clock: where they fell on the last beats, on average, is where the next one is expected.
    double Expect(double next, double gap) {
      double sum = 0; int n = 0; for (int k = 1; k <= 4; k++) { double at, t = next - k * gap; if (Best(t, -9, hits.Length, out at)) { sum += at - t; n++; } }
      return n > 0 ? next + sum / n : next;
    }
    bool Best(double t, double after, int back, out double at) {      // the drum that marks the beat expected at t
      double best = 0; at = t;
      for (int i = hitsIn - 1; i >= 0 && i > hitsIn - back && i >= hitsIn - hits.Length; i--) {
        Hit h = hits[i % hits.Length]; double d = Math.Abs(h.At - t); if (h.Kind == Hit.Drop || h.Strength <= 0 || d > Snap || h.At < after) continue;
        double v = 0.2 + h.Strength - 0.6 * d / Snap; if (v > best) { best = v; at = h.At; }
      }
      return best > 0;
    }
    void Clock(ref AudioFrame f, double play, bool early) {
      double a = 0, b = 0, a2, b2; float sure = 0, sure2; IBeatClock other = Outside; string name = "grid"; bool any = Net.At(play, out a, out b, out sure);
      if (other != null && other.At(play, out a2, out b2, out sure2) && (!any || sure2 > sure)) { any = true; a = a2; b = b2; sure = sure2; name = "song"; }
      if (!any && !Net.Ready) {                                                       // no beat model: the quick detectors' own clock
        if (quickRead < 0) quickRead = f.BeatIndex; index += Math.Max(0, f.BeatIndex - quickRead); quickRead = f.BeatIndex; f.BeatIndex = index; on = false; from = source == 1 ? "slow" : "club"; return;
      }
      quickRead = -1; bool was = on; on = any && quiet < 0.8f && sure > (on ? 0.25f : 0.4f); from = on ? name : "drums";
      if (!on) { f.Bpm = f.BeatPhase = f.BeatConfidence = 0; f.BeatIndex = index; return; }    // the drums themselves lead until the beat is known
      double gap = b - a, next = a; if (!was) counted = lit = a;
      while (next - counted < 0.55 * gap || play - next > 0.07) next += gap;          // never the same beat twice, and one that went by unseen is not made up for
      double at; if (!Best(next, lit + 0.1, 24, out at) && early) at = Expect(next, gap);      // a drum near the expected moment is the beat
      bool beat = play >= at && !(f.Silent && play < at + 0.03); if (beat) { index++; counted = next; lit = Math.Min(at, play); next += gap; }      // out of silence it waits a moment for its drum
      if (early) Ahead(ref f, play, beat, gap);
      f.Bpm = (float)(60 / gap); f.BeatConfidence = sure; f.BeatIndex = index; f.BeatPhase = (float)Math.Max(0, Math.Min(0.999, (play - lit) / Math.Max(0.1, next - lit))); f.BarBeat = name == "grid" ? Phrase.Beat(counted) : 0;
    }
    const double Snap = 0.06;
  }
}
