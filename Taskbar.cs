// --no-taskbar: the speakers window started the lights, so they take their own button off the taskbar (Alt+Tab still finds
// them). Not ShowInTaskbar = false: that gives the window an owner, and Process.MainWindowHandle, by which the speakers
// window finds and closes the lights, becomes 0.
using System;
using System.Runtime.InteropServices;

namespace RaveScreen {
  static class Taskbar {
    // Windows sends this to a window each time it gives it a button.
    public static readonly int ButtonMade = RegisterWindowMessage("TaskbarButtonCreated");

    public static void Remove(IntPtr window) {
      try { ITaskbarList bar = (ITaskbarList)new TaskbarList(); bar.HrInit(); bar.DeleteTab(window); Marshal.ReleaseComObject(bar); }
      catch (Exception ex) { Log.Write("taskbar: " + ex.Message); }   // the button stays, the show goes on
    }

    [ComImport, Guid("56FDF342-FD6D-11d0-958A-006097C9A090"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ITaskbarList { void HrInit(); void AddTab(IntPtr window); void DeleteTab(IntPtr window); }
    [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090")] class TaskbarList { }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
  }
}
