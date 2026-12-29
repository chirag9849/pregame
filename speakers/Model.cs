// What the window and the audio engine share about one output.
using System;

namespace RaveSpeakers
{
    enum SpeakerKind { Bluetooth, Wired, Screen, Virtual }   // Screen = a TV or monitor over HDMI or DisplayPort

    sealed class Speaker
    {
        public string Id = "", Name = "";
        public SpeakerKind Kind;
        public volatile bool Connected;

        // His choices, saved. Change them through Engine, never here.
        public volatile bool On;
        public volatile bool LimiterOn = true;
        public volatile float[] Eq = new float[10];      // dB per band, replaced as a whole, never edited in place
        public volatile string Sound = "Flat";           // the ready-made curve he chose, or Manual: see Sounds.cs, which alone writes these
        public volatile float[] Own;                     // his last own curve, kept while a ready-made one plays; null = never made one
        public long Changed;                             // when he last changed his sound or the limiter, UTC ticks; 0 = never
        public long OwnAt;                               // when he last changed his own curve, the same clock
        public volatile bool Room;                       // that curve came from Auto EQ: it belongs to this room
        public volatile float[] Before;                  // his own curve that another one took the place of; null = none
        public volatile bool Lifted;                     // the limiter is on only because a ready-made boost needs it
        public volatile int NudgeMs;                     // his own correction: positive = play this one later
        public volatile float LateMs;                    // how long after the PC this speaker is heard, by itself
        public volatile bool Measured;                   // false: LateMs is only the usual value for its kind
        public volatile bool NotSure;                    // the microphone could not time this one
        public volatile bool ByEar;                      // timed by ear against one that had no time of its own, so only the two agree

        public string Key;                               // the same on every computer, "" = none that is sure, null = not known yet

        // Live, written by the engine while playing.
        public volatile float Level;                     // loudest sample since the window last set it to 0 (0..1)
        public volatile float ReductionDb;               // what the limiter is taking off right now
        public volatile float HoldMs;                    // how long the app holds this one back
        public volatile bool Direct;                     // the PC plays straight into this one, the app only follows it
        public volatile bool InsideFailed;               // our equalizer is attached to it, but Windows does not use it: the slower way, until Stop
        public volatile string Problem = "";             // "" while all is well
    }

    sealed class SoundSource
    {
        public string Id = "";                           // "" = everything the PC plays
        public string Name = "";
        public bool IsInput;                             // a line-in or cable, not an output
    }
}
