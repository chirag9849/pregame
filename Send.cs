using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
namespace RaveScreen {
  /// Sends what this computer plays to the paired one while that has "Other computer" chosen; until then only a small hello every few seconds.
  /// Start, Stop and a plain status. Knows nothing of the light window. Plays nothing and keeps no sound.
  public sealed class Sender {
    readonly Pairing pair; static readonly Stopwatch clock = Stopwatch.StartNew(); static double Now { get { return clock.Elapsed.TotalSeconds; } }
    public Sender(string settingsFolder) { pair = new Pairing(settingsFolder); }

    public volatile string State = "stopped";     // searching, paired, sending, silent, blocked, stopped
    public volatile string Text = "Stopped";      // the same in plain words
    public volatile float SpeakerMs;              // how much later the room hears this sound, when something here (RaveSpeakers) holds it back on purpose. Run sets it from its capture
    public volatile float Level;                  // of the sound being sent, 0 to 1
    public volatile bool Lost;                    // no other computer for a while: time to offer a typed address
    public volatile string Address = "";          // typed by hand, for networks that drop broadcasts
    public IPAddress Local;                       // tests: the loopback address, and only there
    public bool Capture = true;                   // false: tests hand in the sound themselves through Push
    public string Other { get { return pair.Name; } }
    public Updates News { get { return pair.News; } }

    // ---- the talk, without the network ------------------------------------------------------------------------------
    ECDiffieHellmanCng own; byte[] pub;                              // for one pairing attempt
    byte[] newKey, newId; string newName; double newAt;               // a pairing not yet confirmed
    byte[] nonce = Link.Random(16), theirs; volatile Sealer session; double answered = -99, loud = -99, last = -1;
    Sealer hello; byte[] helloKey; long index; int rate, fill, count; float sum; short[] block;
    public bool Connected { get { return session != null; } }

    Sealer HelloSealer(byte[] key) { if (key != helloKey) { helloKey = key; hello = new Sealer(key, "hello"); } return hello; }
    byte[] HelloPacket(byte[] key) { return HelloSealer(key).Seal(Link.Hello, Link.Join(nonce, pair.Me, Encoding.UTF8.GetBytes(Environment.MachineName + "\n"))); }      // the line end: we understand an answer with news in it
    /// What to call out now.
    public List<byte[]> Hellos(double now) {
      lock (pair) {
        List<byte[]> l = new List<byte[]>(); if (pair.Changed) pair.Read();
        if (newKey != null && now - newAt > 5) newKey = null;
        byte[] key = newKey ?? pair.Key; if (key != null) l.Add(HelloPacket(key));
        if (pair.Key == null || now - answered > 5) {      // nobody knows us: ask to pair. A computer that has a partner ignores this
          if (own == null) { own = Link.Ecdh(); pub = own.PublicKey.ToByteArray(); }
          l.Add(Link.Join(Link.Header(Link.Pair), pub));
        }
        return l;
      }
    }
    /// What to send back, or null. answer: this was the other computer saying it listens.
    public byte[] Handle(byte[] p, int len, double now, out bool answer) {
      answer = false;
      lock (pair) {
        if (Link.Type(p, len) == Link.PairBack && own != null && len > 4 + Link.PubSize) {
          byte[] their = Link.Part(p, 4, Link.PubSize), key = Link.Shared(own, their, pub, their); if (key == null) return null;
          byte[] sealedPart = Link.Part(p, 4 + Link.PubSize, len - 4 - Link.PubSize), m = new Sealer(key, "pair").Open(Link.PairBack, sealedPart, sealedPart.Length); if (m == null || m.Length < 32) return null;
          byte[] id = Link.Part(m, 0, 32);
          if (pair.OtherId != null && !Link.Same(id, pair.OtherId)) return null;    // paired: only our own partner may pair anew (after it forgot us)
          newKey = key; newId = id; newName = Link.Text(m, 32); newAt = now; return HelloPacket(key);
        }
        byte[] used = newKey ?? pair.Key; if (used == null) return null;
        byte[] a = HelloSealer(used).Open(Link.Answer, p, len); if (a == null || a.Length < 32 || !Link.Same(Link.Part(a, 0, 16), nonce)) return null;
        if (newKey != null) { pair.Set(newKey, newId, newName); newKey = null; own.Dispose(); own = null; }
        byte[] n = Link.Part(a, 16, 16);
        if (session == null || !Link.Same(n, theirs)) { theirs = n; session = new Sealer(pair.Key, "session", nonce, n); index = 0; fill = count = rate = 0; sum = 0; last = -1; }
        if (a.Length > 32) pair.News.Heard(Encoding.UTF8.GetString(a, 32, a.Length - 32));
        answered = now; answer = true; return null;
      }
    }
    /// Ends the session when the other computer no longer answers, or now.
    public void Drop(double now, bool at_once) { lock (pair) if (session != null && (at_once || now - answered > 4)) { session = null; nonce = Link.Random(16); } }
    public void Forget() { lock (pair) { pair.Forget(); newKey = null; session = null; nonce = Link.Random(16); } }

    /// The sound, on the capture thread. send gets a packet for each 10 ms.
    public void Push(float[] m, int n, int sr, double now, Action<byte[]> send) {
      float top = 0; for (int i = 0; i < n; i++) top = Math.Max(top, Math.Abs(m[i]));
      Level = Math.Min(1, Math.Max(top, Level * 0.9f)); if (top > 0.001f) loud = now;
      lock (pair) {
        Sealer k = session; if (k == null) return;
        int step = (sr + 47999) / 48000, r = sr / step;                  // 48000 at the most: a packet must fit the network
        if (rate != 0 && r != rate) { session = null; nonce = Link.Random(16); return; }     // another output with another rate: another session
        if (rate == 0) { rate = r; block = new short[r / 100]; }
        // a paused player sends nothing at all: the count goes on, so that the other side's clock for it stays right
        if (last >= 0) { double gap = now - last - (double)n / sr; if (gap > 0.25) { index += fill + (long)(gap * r); fill = count = 0; sum = 0; } }
        last = now;
        for (int i = 0; i < n; i++) {
          sum += m[i]; if (++count < step) continue;
          block[fill++] = (short)(Math.Max(-1, Math.Min(1, sum / step)) * 32767); sum = 0; count = 0; if (fill < block.Length) continue;
          byte[] plain = new byte[14 + 2 * fill]; BitConverter.GetBytes(index).CopyTo(plain, 0); BitConverter.GetBytes(r).CopyTo(plain, 8); BitConverter.GetBytes((short)Math.Max(0, Math.Min(2000, SpeakerMs))).CopyTo(plain, 12); Buffer.BlockCopy(block, 0, plain, 14, 2 * fill);
          send(k.Seal(Link.Audio, plain)); index += fill; fill = 0;
        }
      }
    }

    // ---- the network ------------------------------------------------------------------------------------------------
    volatile Thread thread; volatile Socket sock; volatile IPEndPoint peer;
    public void Start() { if (thread != null) return; thread = new Thread(Run); thread.IsBackground = true; thread.Name = "Sender"; thread.Start(); }
    public void Stop() { Thread t = thread; thread = null; if (t != null) t.Join(3000); State = "stopped"; Text = "Stopped"; Level = 0; }
    public void Send(byte[] p) { Socket s = sock; IPEndPoint to = peer; if (s != null && to != null) try { s.SendTo(p, to); } catch (SocketException) { } catch (ObjectDisposedException) { } }

    static bool Receiving() { EventWaitHandle h; if (!EventWaitHandle.TryOpenExisting(Link.Object(".Receiving"), out h)) return false; h.Dispose(); return true; }

    void Run() {
      Thread me = Thread.CurrentThread; byte[] buffer = new byte[2048]; double nextHello = 0, found = Now; bool capturing = false; string typed = ""; IPAddress typedAt = null;
      AudioCapture show = AudioCapture.Current, audio = new AudioCapture(); if (show != null) AudioCapture.Current = show;     // a host's own capture stays the current one
      audio.OnSamples = delegate(float[] m, int n, int sr) { SpeakerMs = audio.Linked ? audio.LinkDelayMs : 0; Push(m, n, sr, Now, Send); };
      while (thread == me) {
        try {
          if (sock == null) { Socket s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp); s.EnableBroadcast = true; s.Bind(new IPEndPoint(Local ?? IPAddress.Any, 0)); sock = s; }
          if (sock.Poll(100000, SelectMode.SelectRead)) {
            EndPoint who = new IPEndPoint(IPAddress.Any, 0); int len = 0; bool answer = false; byte[] reply = null;
            try { len = sock.ReceiveFrom(buffer, ref who); } catch (SocketException) { }
            if (len > 0) reply = Handle(buffer, len, Now, out answer);
            if (reply != null) try { sock.SendTo(reply, who); } catch (SocketException) { }
            if (answer) peer = (IPEndPoint)who;
          }
          double now = Now; bool receiving = Receiving();
          Drop(now, receiving); if (Connected) found = now;
          if (!receiving && now >= nextHello) {
            nextHello = now + (Connected ? 1 : 2);
            List<IPEndPoint> to = new List<IPEndPoint>();
            if (Connected) to.Add(peer);
            else if (Local != null) to.Add(new IPEndPoint(Local, Link.Port));
            else {
              to.AddRange(Broadcasts());
              if (Address != typed || typedAt == null) { typed = Address; typedAt = Resolve(typed); }
              if (typedAt != null) to.Add(new IPEndPoint(typedAt, Link.Port));
            }
            foreach (byte[] p in Hellos(now)) foreach (IPEndPoint t in to) try { sock.SendTo(p, t); } catch (SocketException) { }
          }
          if (Capture && Connected != capturing) { capturing = Connected; if (capturing) audio.Start(null); else { audio.Stop(); Level = 0; } }     // capture only while wanted: an open one can keep a laptop awake
          Describe(now, receiving, capturing && !audio.Running ? audio.LastError : "");
          Lost = !Connected && !receiving && now - found > 15;
        } catch (Exception ex) {
          State = "blocked"; Text = "Network: " + ex.Message; if (sock != null) sock.Close(); sock = null; Thread.Sleep(1000);
        }
      }
      audio.Dispose(); if (sock != null) sock.Close(); sock = null; Drop(Now, true);
    }
    void Describe(double now, bool receiving, string problem) {
      string name = Other;
      if (receiving) { State = "blocked"; Text = "The lights on this computer are listening to the other one, so it does not send."; }
      else if (problem != "") { State = "blocked"; Text = problem; }
      else if (Connected) { bool sound = now - loud < 1; State = sound ? "sending" : "silent"; Text = sound ? "Sending to " + name : "Connected to " + name + ". Nothing is playing."; }
      else if (name != "") { State = "paired"; Text = "Waiting for " + name + ". On it, press D and choose Other computer."; }
      else { State = "searching"; Text = "Looking for the other computer. Start " + RaveSpeakers.Ui.App + " on it, press D and choose Other computer."; }
    }
    static IPAddress Resolve(string name) {
      if (name.Trim() == "") return null;
      try { foreach (IPAddress a in Dns.GetHostAddresses(name.Trim())) if (a.AddressFamily == AddressFamily.InterNetwork) return a; } catch (Exception) { }
      return null;
    }
    // Every network this computer is on: 255.255.255.255 alone leaves by one of them only.
    static List<IPEndPoint> Broadcasts() {
      List<IPEndPoint> l = new List<IPEndPoint>(); l.Add(new IPEndPoint(IPAddress.Broadcast, Link.Port));
      foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces()) {
        if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
        foreach (UnicastIPAddressInformation u in n.GetIPProperties().UnicastAddresses) {
          if (u.Address.AddressFamily != AddressFamily.InterNetwork || u.IPv4Mask == null) continue;
          byte[] a = u.Address.GetAddressBytes(), m = u.IPv4Mask.GetAddressBytes(); for (int i = 0; i < 4; i++) a[i] |= (byte)~m[i];
          l.Add(new IPEndPoint(new IPAddress(a), Link.Port));
        }
      }
      return l;
    }
  }
}
