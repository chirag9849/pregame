using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
namespace RaveScreen {
  /// The receiving end without the network: answers the other computer and puts its sound back together. Lock it to use it from two threads.
  public sealed class Inbox {
    // Sound goes to the show this long after the quickest packets could have, so that uneven Wi-Fi does not move the beat; a missing packet
    // gets this long again, then silence takes its place. The show so gets as many samples as time has passed.
    const double Hold = 0.020, Wait = 0.020, Gone = 4;
    public readonly Pairing Pair;
    public int Pairings;                          // goes up with each new pairing
    public volatile int SpeakerMs;                // how much later its room hears the sound (Sender.SpeakerMs)
    public double Seen = -99;                     // when the other computer was last heard from
    Sealer hello, session, next; byte[] nonce, mine, nextNonce, nextMine;
    byte[] askPub, askBack, askKey;               // a pairing asked for but not yet used
    readonly SortedDictionary<long, float[]> buf = new SortedDictionary<long, float[]>();
    long at, top; int rate; bool running; double zero, started, pumped, audio, onTime;       // at: the next sample for the show. zero: the local time of sample 0
    readonly double[] low = new double[6]; readonly long[] tag = new long[6]; float[] quiet = new float[0];

    public long At { get { return at; } }        // for tests
    public Inbox(Pairing pair) { Pair = pair; if (pair.Key != null) hello = new Sealer(pair.Key, "hello"); Restart(); }
    void Restart() { buf.Clear(); at = 0; top = -1; rate = 0; running = false; onTime = -99; NoClock(); }
    void NoClock() { for (int i = 0; i < low.Length; i++) low[i] = double.MaxValue; }      // an empty slot must never pass for the quickest packet

    /// What to send back, or null.
    public byte[] Receive(byte[] p, int len, double now) {
      switch (Link.Type(p, len)) {
        case Link.Pair: return Asked(p, len);
        case Link.Hello: return Greeted(p, len, now);
        case Link.Audio: Sound(p, len, now); return null;
        default: return null;
      }
    }
    byte[] Asked(byte[] p, int len) {
      if (Pair.Key != null || len != 4 + Link.PubSize) return null;      // paired: nobody else gets in until "Forget other computer"
      byte[] pub = Link.Part(p, 4, Link.PubSize); if (Link.Same(pub, askPub)) return askBack;
      using (ECDiffieHellmanCng own = Link.Ecdh()) {
        byte[] ours = own.PublicKey.ToByteArray(), key = Link.Shared(own, pub, pub, ours); if (key == null) return null;
        askPub = pub; askKey = key;
        return askBack = Link.Join(Link.Header(Link.PairBack), ours, new Sealer(key, "pair").Seal(Link.PairBack, Link.Join(Pair.Me, Encoding.UTF8.GetBytes(Environment.MachineName))));
      }
    }
    byte[] Greeted(byte[] p, int len, double now) {
      Sealer h = Pair.Key != null ? hello : askKey != null ? new Sealer(askKey, "hello") : null; if (h == null) return null;
      byte[] m = h.Open(Link.Hello, p, len); if (m == null || m.Length < 48) return null;     // their random number, their secret number, their name
      if (Pair.Key == null) { hello = h; Pair.Set(askKey, Link.Part(m, 16, 32), Link.Text(m, 48)); askKey = askPub = askBack = null; Pairings++; }
      byte[] n = Link.Part(m, 0, 16), other = Link.Same(n, nonce) ? mine : Link.Same(n, nextNonce) ? nextMine : null;
      // A new session counts from its first sound only, so an old hello played again cannot break the one that runs.
      if (other == null) { nextNonce = n; other = nextMine = Link.Random(16); next = new Sealer(Pair.Key, "session", n, nextMine); }
      Seen = now; return h.Seal(Link.Answer, Link.Join(n, other, m[m.Length - 1] == '\n' ? Encoding.UTF8.GetBytes(Pair.News.Card) : new byte[0]));      // 2.3.0 takes no longer answer
    }
    void Sound(byte[] p, int len, double now) {
      byte[] m = session == null ? null : session.Open(Link.Audio, p, len);
      if (m == null) {
        if (next == null || (m = next.Open(Link.Audio, p, len)) == null) return;
        session = next; nonce = nextNonce; mine = nextMine; next = null; nextNonce = null; Restart();
      }
      if (m.Length < 16 || m.Length % 2 != 0) return;
      long index = BitConverter.ToInt64(m, 0); int sr = BitConverter.ToInt32(m, 8), n = (m.Length - 14) / 2, late = BitConverter.ToInt16(m, 12);
      if (index < 0 || index > 1L << 50 || sr < 8000 || sr > 48000 || n > 960 || late < 0 || late > 2000 || rate != 0 && sr != rate) return;
      rate = sr; Seen = now; if (index > top) SpeakerMs = late; double offset = now - (double)index / rate;
      bool fresh = index > top; if (fresh) { top = index; audio = now; long b = (long)(now * 2); int i = (int)(b % 6); if (tag[i] != b) { tag[i] = b; low[i] = offset; } else low[i] = Math.Min(low[i], offset); }
      if (!running) { if (!fresh) return; running = true; zero = offset; started = pumped = now; if (index >= at) at = index; }
      if (index + n <= at) {          // too late, or already played. Late for a whole second means our clock for it ran ahead: take it from here
        if (!fresh || now - onTime < 1) return; at = index; zero = offset; started = now; buf.Clear(); NoClock();
      }
      if (buf.ContainsKey(index) || buf.Count >= 200) return;
      float[] s = new float[n]; for (int i = 0; i < n; i++) s[i] = BitConverter.ToInt16(m, 14 + 2 * i) / 32767f;
      buf.Add(index, s); onTime = now;
    }
    /// Seconds until Pump has something to do, 0.05 at the most.
    public double Due(double now) { if (!running) return 0.05; double d = zero + (double)at / rate + Hold - now; return d > 0 ? Math.Min(d, 0.05) : 0.003; }
    /// Hands the show what is due by now.
    public void Pump(double now, SamplesHandler show) {
      if (!running) return;
      if (now - audio > Gone) { running = false; buf.Clear(); return; }      // the show sees a pause and rests by itself
      Follow(now);
      while (true) {
        double due = zero + (double)at / rate + Hold; if (now < due) return;
        long first = -1; float[] s = null; foreach (KeyValuePair<long, float[]> x in buf) { first = x.Key; s = x.Value; break; }
        if (s != null && first <= at) {
          buf.Remove(first); int skip = (int)Math.Min(at - first, s.Length), n = s.Length - skip; if (n <= 0) continue;
          if (skip > 0) { float[] rest = new float[n]; Array.Copy(s, skip, rest, 0, n); s = rest; }
          at += n; show(s, n, rate);
        } else {
          if (now < due + Wait) return;
          int n = rate / 100; if (s != null) { if (first - at > rate) { at = first; continue; } n = (int)Math.Min(n, first - at); }
          if (quiet.Length < n) quiet = new float[n]; Array.Clear(quiet, 0, n); at += n; show(quiet, n, rate);
        }
      }
    }
    // The clock for the sound follows the quickest packets of the last three seconds: the two computers' clocks drift apart a little.
    void Follow(double now) {
      double target = double.MaxValue; long b = (long)(now * 2); for (int i = 0; i < 6; i++) if (tag[i] > b - 6) target = Math.Min(target, low[i]);
      double dt = Math.Max(0, now - pumped); pumped = now; if (target == double.MaxValue) return;
      if (now - started < 2 || Math.Abs(target - zero) > 0.1) zero = target;           // just started, or the sender's own count has jumped
      else zero += Math.Max(-0.010 * dt, Math.Min(0.002 * dt, target - zero));
    }
  }

  /// "Other computer" as a sound source: Start opens the port, Stop closes it, Status says how it stands. It also picks which of the two sounds the
  /// show gets, the other computer's or this one's own. Knows nothing of the light window.
  public sealed class Receiver : IDisposable {
    public const string Entry = "other", ForgetEntry = "forget-other";     // its rows on D
    public static volatile Receiver Current;
    readonly string dir;
    public Receiver(string settingsFolder) { dir = settingsFolder; Current = this; }
    public SamplesHandler To;                     // the show
    public IPAddress Local = IPAddress.Any;       // tests use the loopback address
    public volatile bool Using;                   // the show is hearing the other computer now
    public volatile string Problem = "";
    static readonly Stopwatch clock = Stopwatch.StartNew(); static double Now { get { return clock.Elapsed.TotalSeconds; } }
    readonly object gate = new object();
    volatile Inbox box; volatile Thread thread; EventWaitHandle flag;
    double loud = -99, from = -99, ownLoud = -99;
    string said = ""; int pairings; bool forgot;

    public bool Started { get { return thread != null; } }
    public int SpeakerMs { get { Inbox b = box; return b == null ? 0 : b.SpeakerMs; } }
    public bool Connected { get { Inbox b = box; return b != null && Now - b.Seen < 3; } }
    /// The paired computer, "" when none.
    public string Paired { get { Inbox b = box; try { return b != null ? b.Pair.Name : new Pairing(dir).Name; } catch (Exception) { return ""; } } }

    /// Opens the port. Only while the source is "Other computer": Windows asks its firewall question at that moment. UI thread, as are Stop and Forget.
    public void Start() {
      if (thread != null) return;
      try { box = new Inbox(new Pairing(dir)); } catch (Exception ex) { Problem = ex.Message; Log.Write("other computer: " + ex.Message); return; }
      flag = new EventWaitHandle(true, EventResetMode.ManualReset, Link.Object(".Receiving"));      // while it stands, this computer does not send: no loops
      pairings = 0; said = ""; Problem = "";
      thread = new Thread(Run); thread.IsBackground = true; thread.Name = "Receiver"; thread.Priority = ThreadPriority.AboveNormal; thread.Start();
    }
    public void Stop() {
      Thread t = thread; thread = null; if (t != null) t.Join(500);
      if (flag != null) flag.Dispose(); flag = null; box = null; Using = false; loud = from = -99; Problem = "";
    }
    public void Dispose() { Stop(); }
    public void Forget() {
      try { Inbox b = box; if (b == null) new Pairing(dir).Forget(); else lock (b) { b.Pair.Forget(); box = new Inbox(b.Pair); } pairings = 0; forgot = true; }
      catch (Exception ex) { Log.Write("forget: " + ex.Message); }
    }

    void Run() {
      Thread me = Thread.CurrentThread; Socket sock = null; byte[] buffer = new byte[2048]; SamplesHandler show = FromOther;
      while (thread == me) {
        try {
          if (sock == null) {
            sock = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp); sock.ExclusiveAddressUse = true; sock.ReceiveBufferSize = 1 << 18;
            sock.Bind(new IPEndPoint(Local, Link.Port)); Problem = "";
          }
          Inbox b = box; if (b == null) break; double wait; lock (b) wait = b.Due(Now);
          if (sock.Poll((int)(wait * 1e6), SelectMode.SelectRead)) {
            EndPoint who = new IPEndPoint(IPAddress.Any, 0); int len = 0;
            try { len = sock.ReceiveFrom(buffer, ref who); } catch (SocketException) { }     // too big, or the sender has just closed
            byte[] reply = null; if (len > 0) lock (b) reply = b.Receive(buffer, len, Now);
            if (reply != null) try { sock.SendTo(reply, who); } catch (SocketException) { }
          }
          lock (b) b.Pump(Now, show);
        } catch (Exception ex) {
          if (Problem != ex.Message) Log.Write("other computer: " + ex.Message); Problem = ex.Message;
          if (sock != null) sock.Close(); sock = null; Thread.Sleep(1000);
        }
      }
      if (sock != null) sock.Close();
    }

    // Both sounds arrive here, each on its own thread. The other computer's is preferred; this one's takes over when the other has had no music
    // for 4 s while this one has some, and gives way again after 1 s of the other's music, at once if this one is quiet.
    static bool Loud(float[] m, int n) { for (int i = 0; i < n; i++) if (m[i] > 0.001f || m[i] < -0.001f) return true; return false; }
    void FromOther(float[] m, int n, int sr) { lock (gate) { double now = Now; if (Loud(m, n)) Heard(true, now); Choose(now); if (Using && To != null) To(m, n, sr); } }
    /// This computer's own sound, on the capture thread. Without "Other computer" it goes straight on.
    public void Own(float[] m, int n, int sr) {
      lock (gate) { if (thread != null) { double now = Now; if (Loud(m, n)) Heard(false, now); Choose(now); if (Using) return; } if (To != null) To(m, n, sr); }
    }
    public void Heard(bool other, double now) { if (!other) { ownLoud = now; return; } if (now - loud > 0.5) from = now; loud = now; }
    public void Choose(double now) {
      if (Using) { if (now - loud > 4 && now - ownLoud < 0.5) Using = false; }
      else if (now - loud < 0.5 && (now - from >= 1 || now - ownLoud > 0.5)) Using = true;
    }

    /// One plain line on how it stands, "" when not started.
    public string Status {
      get {
        Inbox b = box; if (b == null) return "";
        if (Problem != "") return "Other computer: " + Problem;
        lock (gate) {
          double now = Now; Choose(now); bool music = now - loud < 4; string name = b.Pair.Name, line;
          if (music) line = Using ? "Listening to the other computer" : said;
          else if (b.Seen == -99) line = name == "" ? "Waiting for the other computer: open " + RaveSpeakers.Ui.App + " Send on it once" : "Waiting for " + name;
          else line = Connected ? "The other computer is quiet" : "The other computer dropped out. It comes back by itself";
          if (!Using && !music && now - ownLoud < 4) line += "  \u00b7  listening to this one";
          return line;
        }
      }
    }
    /// Asked four times a second: a line for the screen when something changed, else null.
    public string Changed() {
      if (forgot) { forgot = false; said = ""; return "Other computer forgotten. The next one that asks is connected"; }
      Inbox b = box; if (b == null) return null;
      if (b.Pairings != pairings) { pairings = b.Pairings; Log.Write("paired with " + b.Pair.Name); return "Other computer connected: " + b.Pair.Name; }
      string line = Status; if (line == said || line == "") return null; said = line; return line;
    }
  }
}
