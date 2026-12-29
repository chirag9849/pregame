// Records the room for the test sounds: mono, 48000 a second, and when the first sample was heard.
using System;
using System.Threading;

namespace RaveSpeakers
{
    unsafe sealed class Mic : IDisposable
    {
        const double MostSeconds = 8;

        readonly IAudioClient client;
        readonly IAudioCaptureClient reader;
        readonly int channels;
        readonly float[] heard = new float[(int)(Measure.Rate * MostSeconds)];
        int count;
        double start;       // when heard[0] was in the air: the earliest any packet says, as a late stamp is the usual error

        public Mic(Device d)
        {
            IMMDevice dev = Devices.Open(d.Id);
            try
            {
                IAudioClient3 c = Wasapi.Activate<IAudioClient3>(dev);
                // Raw: without the microphone's own noise removal and automatic level, which would spoil a measurement.
                int* props = stackalloc int[4];
                props[0] = 16; props[1] = 0; props[2] = 0; props[3] = 1;
                c.SetClientProperties((IntPtr)props);           // not every microphone has it; then as it is
                client = (IAudioClient)c;
                WaveFormat f = Wasapi.MixFormat(client);
                channels = f.Channels;
                uint flags = 0;
                if (f.Rate != Measure.Rate) { f = WaveFormat.Float(Measure.Rate, channels, f.Mask); flags = Native.FlagAutoConvert | Native.FlagSrcQuality; }
                Wasapi.Initialize(client, f, flags, 10000000, "open microphone");
                reader = Wasapi.Service<IAudioCaptureClient>(client);
                Wasapi.Check(client.Start(), "start microphone");
            }
            finally { Wasapi.Release(dev); }
        }

        public void Restart() { Read(); count = 0; }

        // Takes in what was recorded since the last call. At least every second.
        public void Read()
        {
            uint next;
            Wasapi.Check(reader.GetNextPacketSize(out next), "read microphone");
            while (next > 0)
            {
                IntPtr p; uint n, flags; ulong at, when;
                Wasapi.Check(reader.GetBuffer(out p, out n, out flags, out at, out when), "read microphone");
                float* s = (float*)p;
                double first = when * 1e-7 - count / (double)Measure.Rate;
                if ((flags & Native.BufTimeError) == 0) start = count == 0 ? first : Math.Min(start, first);
                for (uint i = 0; i < n && count < heard.Length; i++) heard[count++] = (flags & Native.BufSilent) != 0 ? 0 : s[i * channels];
                reader.ReleaseBuffer(n);
                Wasapi.Check(reader.GetNextPacketSize(out next), "read microphone");
            }
        }

        public double Start { get { return start; } }
        public double End { get { return start + count / (double)Measure.Rate; } }
        public int Index(double time) { return (int)Math.Max(0, Math.Min(count, (time - start) * Measure.Rate)); }
        public float[] Take() { float[] a = new float[count]; Array.Copy(heard, a, count); return a; }

        public void Dispose() { client.Stop(); Wasapi.Release(reader); Wasapi.Release(client); }
    }
}
