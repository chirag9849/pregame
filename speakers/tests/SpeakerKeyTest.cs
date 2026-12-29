// Which numbers of a device say for sure that it is the same one on another computer.
// test.bat SpeakerKeyTest SpeakerKey.cs Devices.cs Wasapi.cs Ring.cs Settings.cs Model.cs Brand.cs
using System;
using System.IO;
using System.Reflection;
using RaveSpeakers;

static class SpeakerKeyTest
{
    static int bad;
    static void Check(string what, string got, string want) { bool ok = got == want; Console.WriteLine((ok ? "ok   " : "FAIL ") + what + (ok ? "" : ": " + (got ?? "null"))); if (!ok) bad++; }

    static int Main()
    {
        Check("a Bluetooth speaker", SpeakerKey.Bluetooth(@"BTHENUM\{0000110B-0000-1000-8000-00805F9B34FB}_LOCALMFG&005D\A&2FE05BCE&0&112233445566_C00000000"), "bluetooth 112233445566");
        Check("the calls of a headset", SpeakerKey.Bluetooth(@"BTHHFENUM\BTHHFPAUDIO\B&1A2B3C4D&0&112233445566_C00000000"), "");
        Check("a real serial", SpeakerKey.Serial(@"USB\VID_2B73&PID_0045\TH5SI0018575"), "usb 2B73 0045 TH5SI0018575");
        Check("a part of the device", SpeakerKey.Serial(@"USB\VID_2B73&PID_0045&MI_00\TH5SI0018575"), null);
        foreach (string filler in new string[] { "0002", "9&1DEE", "000000000000", "123456789", "1234567890", "0123456789ABCDEF", "000000000001", "00E04C000001", "201405280001", "20210726905926", "5432109876", "LENOVO_FHD_WEBCAM_AUDIO", "USB_AUDIO", "V1.0.0" })
            Check("no serial: " + filler, SpeakerKey.Serial(@"USB\VID_0D8C&PID_0014\" + filler), "");
        typeof(Settings).Assembly.GetType("RaveSpeakers.Log").GetField("file", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, Path.Combine(Path.GetTempPath(), "ravespeakers-key-test.txt"));
        Check("an output that cannot be asked is not known, and not without one", SpeakerKey.Of("not there"), null);
        Console.WriteLine(bad == 0 ? "all passed" : bad + " failed");
        return bad;
    }
}
