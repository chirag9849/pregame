using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using RaveSpeakers;   // Brand.cs: the font and the colours
namespace RaveScreen {
  /// RaveScreen.exe --send [--hidden | --min]: the sender and nothing else, with its small window or with none. One at a time.
  /// From outside: send-status.txt next to the settings (state, other, level, pid, time as Unix seconds, text, update: a newer version or nothing), and the event Local\RaveScreen.Send.Stop ends it.
  /// --test <folder> <port>: settings there, loopback only, no autostart entry, names of its own.
  public static class SendMode {
    const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run", RunName = "RaveScreen Send";
    public static int Run(string[] args) {
      int t = Array.IndexOf(args, "--test"); bool test = t >= 0, hidden = Array.IndexOf(args, "--hidden") >= 0, min = Array.IndexOf(args, "--min") >= 0;
      if (test) { Link.Tag = ".test"; Link.Port = int.Parse(args[t + 2], CultureInfo.InvariantCulture); }
      string dir = test ? args[t + 1] : Log.Dir;
      bool first; using (Mutex one = new Mutex(true, Link.Object(".Send"), out first))
      using (EventWaitHandle stop = new EventWaitHandle(false, EventResetMode.ManualReset, Link.Object(".Send.Stop")))
      using (EventWaitHandle show = new EventWaitHandle(false, EventResetMode.AutoReset, Link.Object(".Send.Show"))) {
        if (!first) { if (!hidden && !min) show.Set(); return 0; }      // one already runs: bring its window up, if it has one
        stop.Reset();
        Sender sender = new Sender(dir); if (test) sender.Local = IPAddress.Loopback;
        SendSettings set = new SendSettings(dir); sender.Address = set.Address;
        // "Start with Windows" is on by default, from the first time the window is opened on this computer and not before
        if (!hidden) { if (set.Auto == "") { set.Auto = "1"; set.Save(); } if (!test) Autostart(set.Auto == "1", RunKey); }
        StatusFile status = new StatusFile(dir);
        sender.Start();
        if (hidden) while (!stop.WaitOne(200)) status.Write(sender);
        else using (SendForm f = new SendForm(sender, set, test ? null : RunKey)) {
          if (min) f.WindowState = FormWindowState.Minimized;
          System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer(); tick.Interval = 100;
          tick.Tick += delegate {
            if (stop.WaitOne(0)) { f.Close(); return; }
            if (show.WaitOne(0)) { f.WindowState = FormWindowState.Normal; f.Activate(); }
            status.Write(sender); f.Now();
          };
          tick.Start(); Application.Run(f); tick.Dispose();
        }
        sender.Stop(); status.Write(sender);
        GC.KeepAlive(one); return 0;
      }
    }
    /// The entry under the current user's Run key: there while ticked, pointing at this exe.
    public static void Autostart(bool on, string key) {
      try {
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(key)) {
          if (on) k.SetValue(RunName, "\"" + Application.ExecutablePath + "\" --send --min"); else k.DeleteValue(RunName, false);
        }
      } catch (Exception ex) { Log.Write("autostart: " + ex.Message); }
    }
  }

  /// send.ini next to the settings: what only the sender remembers.
  public sealed class SendSettings {
    readonly string file; public string Auto = "", Address = "";
    public SendSettings(string dir) {
      file = Path.Combine(dir, "send.ini");
      try { if (File.Exists(file)) foreach (string l in File.ReadAllLines(file)) { if (l.StartsWith("Auto=")) Auto = l.Substring(5); if (l.StartsWith("Address=")) Address = l.Substring(8); } } catch (Exception ex) { Log.Write("send settings: " + ex.Message); }
    }
    public void Save() { try { Link.Write(file, new string[] { "Auto=" + Auto, "Address=" + Address }); } catch (Exception ex) { Log.Write("send settings: " + ex.Message); } }
  }

  /// send-status.txt, written whole about once a second and at every change. Nothing secret in it.
  public sealed class StatusFile {
    readonly string file; string was = ""; long at;
    public StatusFile(string dir) { file = Path.Combine(dir, "send-status.txt"); }
    public void Write(Sender s) {
      string now = s.Text + "\n" + s.Other + "\n" + s.News.Newer; long t = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds; if (now == was && t == at) return;
      try {
        Link.Write(file, new string[] { "state=" + s.State, "other=" + s.Other, "level=" + (int)Math.Round(100 * s.Level), "pid=" + Process.GetCurrentProcess().Id, "time=" + t, "text=" + s.Text.Replace('\r', ' ').Replace('\n', ' '), "update=" + s.News.Newer });
        was = now; at = t;
      } catch (IOException) { } catch (UnauthorizedAccessException) { }      // someone is reading it just now: next time
    }
  }

  public sealed class SendForm : Form {
    readonly Sender sender; readonly Label status = new Label(), where = new Label(); readonly Panel bar = new Panel(); readonly CheckBox auto = new CheckBox();
    readonly TextBox address = new TextBox(); readonly LinkLabel forget = new LinkLabel(), update = new LinkLabel(); readonly FlowLayoutPanel rows = new FlowLayoutPanel();
    float level; bool must, keys; public bool? ShowLost;     // must: he has to act; keys: the focus shows while he uses the keyboard; ShowLost: for the test pictures
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    public SendForm(Sender s, SendSettings set, string runKey) {
      sender = s; Text = RaveSpeakers.Ui.App + " Send"; try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
      if (Ui.FontProblem != "") Log.Write("font " + Ui.FontProblem); using (Graphics g = CreateGraphics()) Ui.SetDpi((int)g.DpiX);
      int wide = Ui.S(460), pad = Ui.S(20), gap = Ui.S(6);
      Font = Ui.MenuFont(); BackColor = Color.Black; ForeColor = Color.White; AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
      AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
      rows.FlowDirection = FlowDirection.TopDown; rows.WrapContents = false; rows.AutoSize = true; rows.AutoSizeMode = AutoSizeMode.GrowAndShrink; rows.Margin = Padding.Empty; Controls.Add(rows);
      status.Size = new Size(wide, Ui.S(112)); status.Margin = Padding.Empty;
      status.Paint += delegate(object o, PaintEventArgs e) {   // a short message large, a long one smaller; black on white when he has to act
        Graphics g = e.Graphics; Ui.Begin(g); g.Clear(must ? Color.White : Color.Black); float size = Ui.F(36); List<string> l = Ui.Wrap(status.Text, Cut.Normal, size, wide - 2 * pad, 9); if (l.Count > 2) l = Ui.Wrap(status.Text, Cut.Bold, size = Ui.F(19), wide - 2 * pad, 4);
        for (int i = 0; i < l.Count; i++) Ui.Write(g, l[i], size > Ui.F(20) ? Cut.Normal : Cut.Bold, size, must ? Ui.Black : Ui.White, pad, status.Height / 2f + (i - (l.Count - 1) / 2f) * size * 1.2f);
      };
      bar.Size = new Size(wide, Ui.S(28)); bar.BackColor = Color.FromArgb(0x44, 0x44, 0x44); bar.Margin = new Padding(0, gap, 0, gap); bar.AccessibleName = "Sound level";
      bar.Paint += delegate(object o, PaintEventArgs e) { e.Graphics.FillRectangle(Ui.Red, 0, 0, bar.Width * level, bar.Height); };
      where.Text = "Address or name of the other computer:"; where.AutoSize = true; where.Margin = new Padding(pad - 3, Ui.S(14), 0, gap); address.Margin = new Padding(pad, 0, pad, gap); address.Width = wide - 2 * pad; address.Text = set.Address; address.AccessibleName = where.Text;
      address.TextChanged += delegate { sender.Address = set.Address = address.Text; set.Save(); };
      PaintEventHandler link = delegate(object o, PaintEventArgs e) {
        LinkLabel l = (LinkLabel)o; bool here = keys && l.Focused; Ui.Begin(e.Graphics); e.Graphics.Clear(here ? Color.White : Color.Black); Ui.WriteLink(e.Graphics, Ui.Trim(l.Text, Cut.Text, Ui.F(15), l.Width), Cut.Text, here ? Ui.Black : Ui.White, 0, l.Height / 2f);
      };
      forget.Size = update.Size = new Size(wide - 2 * pad, Ui.S(36)); forget.Margin = update.Margin = new Padding(pad, 0, pad, gap); forget.Paint += link; update.Paint += link;
      forget.LinkClicked += delegate { sender.Forget(); };
      update.LinkClicked += delegate { if (sender.News.Site != "") try { Process.Start(sender.News.Site); } catch (Exception ex) { Log.Write("website: " + ex.Message); } };
      auto.Text = "Start with Windows"; auto.Size = new Size(wide, Ui.S(64)); auto.Margin = Padding.Empty;
      auto.Paint += delegate(object o, PaintEventArgs e) {   // like the switches of the speakers window: a light block while it is on
        Graphics g = e.Graphics; Brush ink = auto.Checked ? Ui.Black : Ui.White; Ui.Begin(g); g.FillRectangle(auto.Checked ? Ui.Paper : Ui.Black, 0, 0, auto.Width, auto.Height);
        Ui.Write(g, auto.Text, Cut.Normal, Ui.F(28), ink, pad, auto.Height / 2f); Ui.WriteRight(g, auto.Checked ? "On" : "Off", Cut.Bold, Ui.F(15), ink, auto.Width - Ui.S(14), Ui.S(18)); if (keys && auto.Focused) Ui.Frame(g, Ui.Red, Ui.S(6), auto.Width, auto.Height);
      };
      auto.Checked = set.Auto == "1";
      auto.CheckedChanged += delegate { set.Auto = auto.Checked ? "1" : "0"; set.Save(); if (runKey != null) SendMode.Autostart(auto.Checked, runKey); };
      rows.Controls.AddRange(new Control[] { update, status, bar, where, address, forget, auto });
      Now();
    }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); int dark = 1; DwmSetWindowAttribute(Handle, 20, ref dark, 4); }
    protected override bool ProcessTabKey(bool forward) { keys = true; return base.ProcessTabKey(forward); }
    public void Now() {
      if (status.Text != sender.Text) status.Text = sender.Text;
      string v = sender.News.Newer; update.Visible = v != ""; if (v != "") update.Text = "Version " + v + " is out. Get it";
      string title = (v != "" ? "Update ready - " : "") + RaveSpeakers.Ui.App + " Send"; if (Text != title) Text = title;      // seen on the taskbar too, when it started small
      bool lost = ShowLost ?? sender.Lost, act = lost || sender.State == "blocked"; if (act != must) { must = act; status.Invalidate(); }
      // shown when the other computer stays away; the address stays while something is typed in it
      address.Visible = where.Visible = lost || address.Text != "";     // the label first: shown the other way round they swap places
      forget.Visible = lost && sender.Other != ""; if (forget.Visible) forget.Text = "Pair with a different computer (forget " + sender.Other + ")";
      float l = sender.Level; if (Math.Abs(l - level) > 0.01f) { level = l; bar.Invalidate(); }
    }
  }
}
