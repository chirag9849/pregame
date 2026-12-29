using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
// Switch.exe <RaveScreen.exe to open>: closes the RaveScreen that is running (the same way its own X does, so it saves its settings), then opens the other one.
static class Switch {
  [STAThread] static int Main(string[] a) {
    if (a.Length < 1 || !File.Exists(a[0])) { MessageBox.Show("Cannot find " + (a.Length < 1 ? "the program" : a[0]), "RaveScreen"); return 1; }
    foreach (Process p in Process.GetProcessesByName("RaveScreen")) {
      if (p.MainWindowHandle == IntPtr.Zero) continue; // a test without a window
      p.CloseMainWindow(); if (!p.WaitForExit(6000)) { MessageBox.Show("The other RaveScreen does not close. Close it with Alt+F4 and try again.", "RaveScreen"); return 1; }
    }
    ProcessStartInfo s = new ProcessStartInfo(a[0]); s.WorkingDirectory = Path.GetDirectoryName(a[0]); s.UseShellExecute = false; Process.Start(s); return 0;
  }
}
