// What stays the same about an output when it is plugged into another computer: Windows' own id does not. Only looks, changes nothing.
using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace RaveSpeakers
{
    static class SpeakerKey
    {
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint node, string id, int flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_Parent(out uint parent, uint node, int flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_IDW(uint node, StringBuilder id, int length, int flags);

        static readonly PropertyKey KeyPath = new PropertyKey("B3F8FA53-0004-438E-9003-51A46E139BFC", 2);      // "{1}." and the device it hangs on

        // "": it has none that is sure. Null: it could not be asked now. Asking can take long, so never on the window's thread.
        public static string Of(string id)
        {
            IMMDevice d = null;
            try
            {
                d = Devices.Open(id);
                if (Wasapi.GetInt(d, Wasapi.KeyFormFactor) == 9) return "";      // a TV or monitor only tells its kind: two of the same are one to it
                string path = Wasapi.GetString(d, KeyPath).ToUpperInvariant();
                if (path.StartsWith("{1}.")) path = path.Substring(4);
                return path.StartsWith("BTH") ? Bluetooth(path) : Usb(path);
            }
            catch (Exception e) { Log.Write("no key for " + id + ": " + e.Message); return null; }
            finally { Wasapi.Release(d); }
        }

        // The calls of a headset hang under the PC's own radio: those have none.
        internal static string Bluetooth(string path)
        {
            Match m = Regex.Match(path, @"^BTHENUM\\.*&([0-9A-F]{12})_C[0-9A-F]+$");
            return m.Success ? "bluetooth " + m.Groups[1].Value : "";
        }

        // The sound part of a USB device hangs under the device itself, sometimes under its maker's own driver.
        static string Usb(string path)
        {
            uint node;
            StringBuilder id = new StringBuilder(260);
            if (CM_Locate_DevNodeW(out node, path, 0) != 0) return null;
            for (int up = 0; up < 4; up++)
            {
                if (CM_Get_Device_IDW(node, id, id.Capacity, 0) != 0) return null;
                string key = Serial(id.ToString().ToUpperInvariant());
                if (key != null) return key;
                if (CM_Get_Parent(out node, node, 0) != 0) break;
            }
            return "";
        }

        const string Counted = "01234567890123456789ABCDEF0123456789 1234567890ABCDEF 98765432109876543210";

        // Null: not the device itself. Windows makes a number up, with & in it, for one that has none, and many makers give all of theirs
        // the same: words, counted up, a date, or little more than one digit.
        internal static string Serial(string id)
        {
            Match m = Regex.Match(id, @"^USB\\VID_([0-9A-F]{4})&PID_([0-9A-F]{4})\\(.+)$");
            if (!m.Success) return null;
            string serial = m.Groups[3].Value;
            bool real = serial.Length >= 6 && serial.Count(char.IsDigit) >= 4 && !serial.Contains("&") && !Counted.Contains(serial) && !Regex.IsMatch(serial, "^20[0-9]{2}(0[1-9]|1[0-2])")
                && serial.GroupBy(c => c).Max(g => g.Count()) * 2 <= serial.Length;
            return real ? "usb " + m.Groups[1].Value + " " + m.Groups[2].Value + " " + serial : "";
        }
    }
}
