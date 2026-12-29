using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
namespace RaveScreen {
  // The line between two computers running RaveScreen: one sends what it plays ("--send"), the other shows lights to it ("Other computer" on D).
  // One UDP port on the home network. Pairing: each side makes a throwaway ECDH key (P-256) and the two give the pairing key. The first contact is
  // trusted: whoever asks while this computer has no partner gets the place, which is why its name goes on screen. After that every packet is AES
  // encrypted and then HMAC-SHA256 signed, with fresh keys for each session from the pairing key and a random number from each side.
  //   packet: R S 1 type | IV 16 | AES-CBC | HMAC 32 over everything before it        (Pair is the one plain packet: header and public key)
  public static class Link {
    public const int PubSize = 72, Max = 1500;
    public const byte Pair = 1, PairBack = 2, Hello = 3, Answer = 4, Audio = 5;
    public static int Port = 47821;
    public static string Tag = "";   // tests set it, so that they never meet the real thing
    /// The names in this Windows session: ".Send" (mutex), ".Send.Stop", ".Send.Show", ".Receiving" (events).
    public static string Object(string what) { return "Local\\RaveScreen" + Tag + what; }
    static readonly RandomNumberGenerator rng = new RNGCryptoServiceProvider();
    public static byte[] Random(int n) { byte[] b = new byte[n]; lock (rng) rng.GetBytes(b); return b; }
    public static byte[] Join(params byte[][] parts) {
      int n = 0; foreach (byte[] p in parts) n += p.Length; byte[] b = new byte[n]; n = 0;
      foreach (byte[] p in parts) { Buffer.BlockCopy(p, 0, b, n, p.Length); n += p.Length; } return b;
    }
    public static byte[] Part(byte[] b, int from, int count) { byte[] p = new byte[count]; Buffer.BlockCopy(b, from, p, 0, count); return p; }
    public static bool Same(byte[] a, byte[] b) { if (a == null || b == null || a.Length != b.Length) return false; int d = 0; for (int i = 0; i < a.Length; i++) d |= a[i] ^ b[i]; return d == 0; }   // takes as long right or wrong
    public static byte[] Header(byte type) { return new byte[] { (byte)'R', (byte)'S', 1, type }; }
    public static byte Type(byte[] p, int len) { return len >= 4 && len <= Max && p[0] == 'R' && p[1] == 'S' && p[2] == 1 ? p[3] : (byte)0; }

    public static ECDiffieHellmanCng Ecdh() { ECDiffieHellmanCng e = new ECDiffieHellmanCng(256); e.KeyDerivationFunction = ECDiffieHellmanKeyDerivationFunction.Hash; e.HashAlgorithm = CngAlgorithm.Sha256; return e; }
    /// The pairing key, bound to both public keys. Null when the other side's key is no key.
    public static byte[] Shared(ECDiffieHellmanCng mine, byte[] theirs, byte[] senderPub, byte[] receiverPub) {
      try { using (CngKey k = CngKey.Import(theirs, CngKeyBlobFormat.EccPublicBlob)) using (HMACSHA256 h = new HMACSHA256(mine.DeriveKeyMaterial(k))) return h.ComputeHash(Join(Encoding.ASCII.GetBytes("RaveScreen pair"), senderPub, receiverPub)); }
      catch (CryptographicException) { return null; }
    }
    /// A computer name as it came over the network, fit to show.
    public static string Text(byte[] b, int from) { StringBuilder s = new StringBuilder(); foreach (char c in Encoding.UTF8.GetString(b, from, b.Length - from).Split('\n')[0]) if (!char.IsControl(c) && s.Length < 40) s.Append(c); return s.ToString(); }
    /// Writes a small file so that a reader sees the old one or the new one, never half.
    public static void Write(string file, string[] lines) {
      File.WriteAllLines(file + ".tmp", lines); if (File.Exists(file)) File.Replace(file + ".tmp", file, null); else File.Move(file + ".tmp", file);
    }
  }

  /// update.ini next to the settings: the newest version the website has, then the website. installer/upload.sh writes it on the PC once an installer
  /// is up; a laptop gets both lines from the PC it is paired with and keeps them for its next start. Without the file nothing is ever said.
  public sealed class Updates {
    public static Version Mine = Three(Assembly.GetExecutingAssembly().GetName().Version);
    static Version Three(Version v) { return new Version(v.Major, v.Minor, Math.Max(0, v.Build)); }
    readonly string file; volatile Version newest = new Version(0, 0, 0); volatile string site = "";
    public Updates(string dir) { file = Path.Combine(dir, "update.ini"); try { if (File.Exists(file)) Take(File.ReadAllText(file)); } catch (Exception) { } }
    void Take(string card) {
      string[] l = card.Split('\n'); Version v; if (!Version.TryParse(l[0].Trim(), out v)) return; newest = Three(v);
      Uri u; site = l.Length > 1 && Uri.TryCreate(l[1].Trim(), UriKind.Absolute, out u) && u.Scheme == Uri.UriSchemeHttps ? u.AbsoluteUri : "";      // it gets opened: a web page and nothing else
    }
    public string Card { get { return newest + "\n" + site; } }
    /// What the paired computer says.
    public void Heard(string card) { string was = Card; Take(card); if (Card != was) try { Link.Write(file, Card.Split('\n')); } catch (Exception ex) { Log.Write("update: " + ex.Message); } }
    /// The version to get, "" when this one is new enough.
    public string Newer { get { return newest > Mine ? newest.ToString() : ""; } }
    public string Site { get { return site; } }
  }

  /// pair.ini next to the settings, used by sending and receiving alike: who this computer is, and the one it is paired with.
  /// Both lines are DPAPI protected: readable only by this Windows user on this computer.
  public sealed class Pairing {
    readonly string file; DateTime read;
    byte[] me;
    public byte[] Key, OtherId; public string Name = "";      // Key == null: no partner
    public readonly Updates News;
    public Pairing(string dir) { file = Path.Combine(dir, "pair.ini"); News = new Updates(dir); Read(); }
    public bool Changed { get { return File.GetLastWriteTimeUtc(file) != read; } }
    public void Read() {
      me = Key = OtherId = null; Name = ""; read = File.GetLastWriteTimeUtc(file);
      if (!File.Exists(file)) return;
      foreach (string line in File.ReadAllLines(file)) {
        byte[] b = null; try { if (line.Length > 6) b = ProtectedData.Unprotect(Convert.FromBase64String(line.Substring(6)), null, DataProtectionScope.CurrentUser); } catch (Exception) { }
        if (b == null) continue;
        if (line.StartsWith("me   =") && b.Length == 32) me = b;
        if (line.StartsWith("other=") && b.Length >= 64) { Key = Link.Part(b, 0, 32); OtherId = Link.Part(b, 32, 32); Name = Link.Text(b, 64); }
      }
    }
    /// This computer's own secret number, told to its partner only, so that it can tell us from another RaveScreen.
    public byte[] Me { get { if (me == null) { me = Link.Random(32); Save(); } return me; } }
    public void Set(byte[] key, byte[] otherId, string name) { Key = key; OtherId = otherId; Name = name; Save(); }
    public void Forget() { if (Key == null) return; Key = OtherId = null; Name = ""; Save(); }
    void Save() {
      List<string> l = new List<string>(); if (me != null) l.Add("me   =" + Hide(me)); if (Key != null) l.Add("other=" + Hide(Link.Join(Key, OtherId, Encoding.UTF8.GetBytes(Name))));
      Link.Write(file, l.ToArray()); read = File.GetLastWriteTimeUtc(file);
    }
    static string Hide(byte[] b) { return Convert.ToBase64String(ProtectedData.Protect(b, null, DataProtectionScope.CurrentUser)); }
  }

  /// One key for hiding and one for signing, both made from a secret. One thread at a time.
  public sealed class Sealer {
    readonly byte[] enc; readonly HMACSHA256 mac; readonly Aes aes = new AesCryptoServiceProvider();
    public Sealer(byte[] secret, string use, params byte[][] with) {
      using (HMACSHA256 h = new HMACSHA256(secret)) {
        byte[] w = Link.Join(with); enc = h.ComputeHash(Link.Join(Encoding.ASCII.GetBytes(use + " enc"), w)); mac = new HMACSHA256(h.ComputeHash(Link.Join(Encoding.ASCII.GetBytes(use + " mac"), w)));
      }
    }
    public byte[] Seal(byte type, byte[] plain) {
      byte[] iv = Link.Random(16), hidden; using (ICryptoTransform t = aes.CreateEncryptor(enc, iv)) hidden = t.TransformFinalBlock(plain, 0, plain.Length);
      byte[] p = Link.Join(Link.Header(type), iv, hidden); return Link.Join(p, mac.ComputeHash(p));
    }
    /// What the packet holds, or null: wrong size, wrong kind, wrong key or changed on the way.
    public byte[] Open(byte type, byte[] p, int len) {
      if (Link.Type(p, len) != type || len < 4 + 16 + 16 + 32 || (len - 52) % 16 != 0) return null;
      if (!Link.Same(mac.ComputeHash(p, 0, len - 32), Link.Part(p, len - 32, 32))) return null;
      try { using (ICryptoTransform t = aes.CreateDecryptor(enc, Link.Part(p, 4, 16))) return t.TransformFinalBlock(p, 20, len - 52); }
      catch (CryptographicException) { return null; }
    }
  }
}
