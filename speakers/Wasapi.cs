// Windows audio definitions. Vtable order and IIDs follow mmdeviceapi.idl, audioclient.idl, audiopolicy.idl,
// endpointvolume.idl and audioclientactivationparams.h. Taken from RaveScreen's AudioCapture.cs and extended.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace RaveSpeakers
{
    static class Native
    {
        public const int Render = 0, Capture = 1, Shared = 0, ClsCtxAll = 23;
        public const uint Active = 1;
        public const uint FlagLoopback = 0x00020000, FlagEvent = 0x00040000, FlagAutoConvert = 0x80000000, FlagSrcQuality = 0x08000000;
        public const uint BufSilent = 2, BufDiscontinuity = 1, BufTimeError = 4;
        public const uint WaitTimeout = 258;

        [DllImport("ole32.dll")] public static extern int PropVariantClear(ref PropVariant v);
        [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] public static extern uint timeEndPeriod(uint ms);
        [DllImport("avrt.dll", CharSet = CharSet.Unicode)] public static extern IntPtr AvSetMmThreadCharacteristicsW(string task, ref uint index);
        [DllImport("avrt.dll")] public static extern bool AvRevertMmThreadCharacteristics(IntPtr h);
        [DllImport("kernel32.dll")] public static extern bool SetProcessInformation(IntPtr process, int what, uint[] values, int size);
        [DllImport("mmdevapi.dll", ExactSpelling = true)]
        public static extern int ActivateAudioInterfaceAsync([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid iid, ref PropVariant p,
            IActivateAudioInterfaceCompletionHandler done, out IActivateAudioInterfaceAsyncOperation op);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    struct PropertyKey
    {
        public Guid FmtId; public uint Pid;
        public PropertyKey(string g, uint pid) { FmtId = new Guid(g); Pid = pid; }
    }

    // 24 bytes on x64: the union is as large as its counted-array members (count + pointer).
    [StructLayout(LayoutKind.Sequential)]
    struct PropVariant { public ushort Vt, R1, R2, R3; public IntPtr Ptr; public IntPtr Ptr2; }

    // WAVEFORMATEXTENSIBLE, always 32-bit float here: shared mode mixes in float on every device.
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct WaveFormat
    {
        public ushort Tag, Channels; public uint Rate, AvgBytes; public ushort Align, Bits, Size, ValidBits; public uint Mask; public Guid Sub;
        public static WaveFormat Float(int rate, int ch, uint mask)
        {
            WaveFormat f = new WaveFormat();
            f.Tag = 0xFFFE; f.Channels = (ushort)ch; f.Rate = (uint)rate; f.Bits = 32; f.ValidBits = 32;
            f.Align = (ushort)(ch * 4); f.AvgBytes = (uint)(rate * ch * 4); f.Size = 22; f.Mask = mask;
            f.Sub = new Guid("00000003-0000-0010-8000-00aa00389b71");
            return f;
        }
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumeratorClass { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, uint stateMask, out IMMDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        [PreserveSig] int RegisterEndpointNotificationCallback(IMMNotificationClient client);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr client);
    }

    [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMNotificationClient
    {
        [PreserveSig] int OnDeviceStateChanged(IntPtr id, uint state);
        [PreserveSig] int OnDeviceAdded(IntPtr id);
        [PreserveSig] int OnDeviceRemoved(IntPtr id);
        [PreserveSig] int OnDefaultDeviceChanged(int dataFlow, int role, IntPtr id);
        [PreserveSig] int OnPropertyValueChanged(IntPtr id, PropertyKey key);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out uint state);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
        [PreserveSig] int SetValue(ref PropertyKey key, ref PropVariant value);
        [PreserveSig] int Commit();
    }

    // IAudioClient3 with its two base interfaces written out, as COM interop needs. Every Windows 10 device client has it,
    // except the process loopback one, which only answers for IAudioClient.
    [ComImport, Guid("7ED4EE07-8E67-4CD4-8C1A-2B7A5987AD42"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient3
    {
        [PreserveSig] int Initialize(int shareMode, uint flags, long buffer, long period, IntPtr format, IntPtr session);
        [PreserveSig] int GetBufferSize(out uint frames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out uint frames);
        [PreserveSig] int IsFormatSupported(int shareMode, IntPtr format, out IntPtr closest);
        [PreserveSig] int GetMixFormat(out IntPtr format);
        [PreserveSig] int GetDevicePeriod(out long def, out long min);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr handle);
        [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
        [PreserveSig] int IsOffloadCapable(int category, out int capable);
        [PreserveSig] int SetClientProperties(IntPtr props);
        [PreserveSig] int GetBufferSizeLimits(IntPtr format, int eventDriven, out long min, out long max);
        [PreserveSig] int GetSharedModeEnginePeriod(IntPtr format, out uint def, out uint fundamental, out uint min, out uint max);
        [PreserveSig] int GetCurrentSharedModeEnginePeriod(out IntPtr format, out uint current);
        [PreserveSig] int InitializeSharedAudioStream(uint flags, uint period, IntPtr format, IntPtr session);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        [PreserveSig] int Initialize(int shareMode, uint flags, long buffer, long period, IntPtr format, IntPtr session);
        [PreserveSig] int GetBufferSize(out uint frames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out uint frames);
        [PreserveSig] int IsFormatSupported(int shareMode, IntPtr format, out IntPtr closest);
        [PreserveSig] int GetMixFormat(out IntPtr format);
        [PreserveSig] int GetDevicePeriod(out long def, out long min);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr handle);
        [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
    }

    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out IntPtr data, out uint frames, out uint flags, out ulong devicePosition, out ulong qpcPosition);
        [PreserveSig] int ReleaseBuffer(uint frames);
        [PreserveSig] int GetNextPacketSize(out uint frames);
    }

    [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioRenderClient
    {
        [PreserveSig] int GetBuffer(uint frames, out IntPtr data);
        [PreserveSig] int ReleaseBuffer(uint frames, uint flags);
    }

    [ComImport, Guid("CD63314F-3FBA-4A1B-812C-EF96358728E7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClock
    {
        [PreserveSig] int GetFrequency(out ulong freq);
        [PreserveSig] int GetPosition(out ulong pos, out ulong qpc);
        [PreserveSig] int GetCharacteristics(out uint c);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr n);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr n);
        [PreserveSig] int GetChannelCount(out uint n);
        [PreserveSig] int SetMasterVolumeLevel(float db, IntPtr ctx);
        [PreserveSig] int SetMasterVolumeLevelScalar(float v, IntPtr ctx);
        [PreserveSig] int GetMasterVolumeLevel(out float db);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float v);
        [PreserveSig] int SetChannelVolumeLevel(uint ch, float db, IntPtr ctx);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint ch, float v, IntPtr ctx);
        [PreserveSig] int GetChannelVolumeLevel(uint ch, out float db);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint ch, out float v);
        [PreserveSig] int SetMute(int mute, IntPtr ctx);
        [PreserveSig] int GetMute(out int mute);
        [PreserveSig] int GetVolumeStepInfo(out uint step, out uint count);
        [PreserveSig] int VolumeStepUp(IntPtr ctx);
        [PreserveSig] int VolumeStepDown(IntPtr ctx);
        [PreserveSig] int QueryHardwareSupport(out uint mask);
        [PreserveSig] int GetVolumeRange(out float min, out float max, out float step);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(IntPtr guid, uint flags, out IntPtr c);
        [PreserveSig] int GetSimpleAudioVolume(IntPtr guid, uint flags, out ISimpleAudioVolume v);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator e);
        [PreserveSig] int RegisterSessionNotification(IAudioSessionNotification n);
        [PreserveSig] int UnregisterSessionNotification(IAudioSessionNotification n);
        [PreserveSig] int RegisterDuckNotification([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr n);
        [PreserveSig] int UnregisterDuckNotification(IntPtr n);
    }

    [ComImport, Guid("641DD20B-4D41-49CC-ABA3-174B9477BB08"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionNotification { [PreserveSig] int OnSessionCreated(IntPtr newSession); }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int n);
        [PreserveSig] int GetSession(int i, out IAudioSessionControl2 s);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2
    {
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string s);
        [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string s, IntPtr ctx);
        [PreserveSig] int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string s);
        [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string s, IntPtr ctx);
        [PreserveSig] int GetGroupingParam(out Guid g);
        [PreserveSig] int SetGroupingParam(ref Guid g, IntPtr ctx);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr n);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr n);
        [PreserveSig] int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string s);
        [PreserveSig] int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string s);
        [PreserveSig] int GetProcessId(out uint pid);
        [PreserveSig] int IsSystemSoundsSession();
        [PreserveSig] int SetDuckingPreference(int optOut);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float v, IntPtr ctx);
        [PreserveSig] int GetMasterVolume(out float v);
        [PreserveSig] int SetMute(int mute, IntPtr ctx);
        [PreserveSig] int GetMute(out int mute);
    }

    [ComImport, Guid("1C158861-B533-4B30-B1CF-E853E51C59B8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IChannelAudioVolume
    {
        [PreserveSig] int GetChannelCount(out uint n);
        [PreserveSig] int SetChannelVolume(uint i, float v, IntPtr ctx);
        [PreserveSig] int GetChannelVolume(uint i, out float v);
    }

    // A session answers for it too: the loudest sample of that program just now, before its channel volumes.
    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioMeterInformation { [PreserveSig] int GetPeakValue(out float peak); }

    // Not documented by Microsoft, but the same since Windows 7. Only SetDefaultEndpoint is used.
    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    class PolicyConfigClass { }

    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        void U1(); void U2(); void U3(); void U4(); void U5(); void U6(); void U7(); void U8(); void U9(); void U10();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    }

    [ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDeviceTopology { void U1(); [PreserveSig] int GetConnector(uint i, out IConnector c); }

    [ComImport, Guid("9C2C4058-23F5-41DE-877A-DF3AF236A09E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IConnector
    {
        void U1(); void U2(); void U3(); void U4(); void U5(); void U6(); void U7();
        [PreserveSig] int GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IKsControl { [PreserveSig] int KsProperty(ref KsProperty p, int size, IntPtr data, int dataSize, out int got); }

    [StructLayout(LayoutKind.Sequential)]
    struct KsProperty { public Guid Set; public int Id, Flags; }

    [ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IActivateAudioInterfaceAsyncOperation
    {
        [PreserveSig] int GetActivateResult(out int hr, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
    }

    [ComImport, Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IActivateAudioInterfaceCompletionHandler
    {
        [PreserveSig] int ActivateCompleted(IActivateAudioInterfaceAsyncOperation op);
    }

    // Marks the handler as free-threaded, which ActivateAudioInterfaceAsync demands.
    [ComImport, Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAgileObject { }

    [ComVisible(true)]
    sealed class ActivateDone : IActivateAudioInterfaceCompletionHandler, IAgileObject
    {
        public readonly ManualResetEvent Done = new ManualResetEvent(false);
        public int ActivateCompleted(IActivateAudioInterfaceAsyncOperation op) { Done.Set(); return 0; }
    }

    static class Wasapi
    {
        public static readonly PropertyKey KeyDescription = new PropertyKey("A45C254E-DF1C-4EFD-8020-67D146A850E0", 2);
        public static readonly PropertyKey KeyAdapter = new PropertyKey("026E516E-B814-414B-83CD-856D6FEF4822", 2);
        public static readonly PropertyKey KeyFormFactor = new PropertyKey("1DA5D803-D492-4EDD-8C23-E0C0FFEE7F0E", 0);
        public static readonly PropertyKey KeyName = new PropertyKey("A45C254E-DF1C-4EFD-8020-67D146A850E0", 14);
        public static readonly PropertyKey KeyEnumerator = new PropertyKey("A45C254E-DF1C-4EFD-8020-67D146A850E0", 24);
        public static readonly PropertyKey KeyContainer = new PropertyKey("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C", 2);

        public static void Release(object o) { if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o); }

        public static void Check(int hr, string what)
        {
            if (hr < 0) throw new AudioException(what, hr);
        }

        public static T Activate<T>(IMMDevice dev) where T : class
        {
            Guid iid = typeof(T).GUID; object o;
            Check(dev.Activate(ref iid, Native.ClsCtxAll, IntPtr.Zero, out o), "open device");
            return (T)o;
        }

        public static string GetString(IMMDevice dev, PropertyKey key)
        {
            IPropertyStore st;
            if (dev.OpenPropertyStore(0, out st) < 0) return "";
            PropVariant v = new PropVariant();
            try { return st.GetValue(ref key, out v) >= 0 && v.Vt == 31 ? Marshal.PtrToStringUni(v.Ptr) : ""; }
            finally { Native.PropVariantClear(ref v); Release(st); }
        }

        public static int GetInt(IMMDevice dev, PropertyKey key)
        {
            IPropertyStore st;
            if (dev.OpenPropertyStore(0, out st) < 0) return -1;
            PropVariant v = new PropVariant();
            try { return st.GetValue(ref key, out v) >= 0 && v.Vt == 19 ? (int)(v.Ptr.ToInt64() & 0xFFFFFFFF) : -1; }
            finally { Native.PropVariantClear(ref v); Release(st); }
        }

        // "": there is none. Throws when it cannot be asked.
        public static string GetGuid(IMMDevice dev, PropertyKey key)
        {
            IPropertyStore st;
            Check(dev.OpenPropertyStore(0, out st), "read device");
            PropVariant v = new PropVariant();
            try
            {
                Check(st.GetValue(ref key, out v), "read device");
                return v.Vt == 72 ? Marshal.PtrToStructure(v.Ptr, typeof(Guid)).ToString() : "";
            }
            finally { Native.PropVariantClear(ref v); Release(st); }
        }

        public static T Service<T>(IAudioClient c) where T : class
        {
            Guid iid = typeof(T).GUID; object o;
            Check(c.GetService(ref iid, out o), "open stream");
            return (T)o;
        }

        // The device's own mixing format; always float in shared mode.
        public static WaveFormat MixFormat(IAudioClient c)
        {
            IntPtr p; Check(c.GetMixFormat(out p), "read format");
            try
            {
                WaveFormat f = (WaveFormat)Marshal.PtrToStructure(p, typeof(WaveFormat));
                return WaveFormat.Float((int)f.Rate, f.Channels, f.Tag == 0xFFFE ? f.Mask : f.Channels == 1 ? 4u : 3u);
            }
            finally { Marshal.FreeCoTaskMem(p); }
        }

        public static void Initialize(IAudioClient c, WaveFormat f, uint flags, long buffer, string what)
        {
            IntPtr p = Marshal.AllocCoTaskMem(Marshal.SizeOf(typeof(WaveFormat)));
            try { Marshal.StructureToPtr(f, p, false); Check(c.Initialize(Native.Shared, flags, buffer, 0, p, IntPtr.Zero), what); }
            finally { Marshal.FreeCoTaskMem(p); }
        }

        // Everything the PC plays except one process tree (exclude = true), or only that tree. Windows 10 2004 and later.
        public static IAudioClient ActivateProcessLoopback(int pid, bool exclude)
        {
            IntPtr blob = Marshal.AllocCoTaskMem(12);
            try
            {
                Marshal.WriteInt32(blob, 0, 1); Marshal.WriteInt32(blob, 4, pid); Marshal.WriteInt32(blob, 8, exclude ? 1 : 0);
                PropVariant p = new PropVariant();
                p.Vt = 65; p.Ptr = new IntPtr(12); p.Ptr2 = blob;
                Guid iid = typeof(IAudioClient).GUID;
                ActivateDone done = new ActivateDone();
                IActivateAudioInterfaceAsyncOperation op;
                Check(Native.ActivateAudioInterfaceAsync("VAD\\Process_Loopback", ref iid, ref p, done, out op), "start process capture");
                if (!done.Done.WaitOne(5000)) throw new AudioException("process capture did not start", unchecked((int)0x800705B4));
                int hr; object o;
                Check(op.GetActivateResult(out hr, out o), "process capture result");
                Check(hr, "process capture");
                Release(op);
                return (IAudioClient)o;
            }
            finally { Marshal.FreeCoTaskMem(blob); }
        }
    }

    sealed class AudioException : Exception
    {
        public AudioException(string what, int hr) : base(what + ": " + Describe(hr)) { }

        static string Describe(int hr)
        {
            switch (unchecked((uint)hr))
            {
                case 0x88890004: return "the device was unplugged or its format changed";
                case 0x8889000A: return "another program is using it in exclusive mode";
                case 0x8889000F: return "the device could not be opened";
                case 0x88890010: return "the Windows Audio service is not running";
                case 0x88890026: return "the audio stream was reset";
                case 0x80070005: return "access denied";
                case 0x80070490: return "not found";
                default: return "error 0x" + hr.ToString("X8");
            }
        }
    }
}
