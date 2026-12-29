// BeatEngine: streaming, causal music analysis for the visualiser. Pure maths, no Windows calls.
// Fast path (every ~2.7 ms): complex resonator bank below 150 Hz -> kick onsets, low-end presence, drops.
//   Two-pole resonators replace a long FFT here: same sub resolution, about 8 ms delay instead of 43 ms.
// Hop path (every ~5.3 ms): 1024-point real FFT -> mid/high bands, snares, hats, tempo onset signal.
// Slow path (every ~21 ms): references (decaying dB histograms), energy, build-up. Tempo every ~0.25 s.
using System;

namespace RaveScreen
{
    public struct AudioFrame
    {
        public float Level, Sub, Bass, Mid, High;
        public int KickCount, SnareCount, DropCount;
        public float KickStrength, SnareStrength;
        public float Soft;          // 1 when music has just started after a pause, sinking to 0 in the first seconds
        public float Hat;
        public float Bpm, BeatPhase, BeatConfidence;
        public int BeatIndex;
        public int BarBeat;         // 1..4: which beat of the bar the last beat was; 0 while unknown (Phrase)
        public float Energy;
        public float BuildUp;
        public float DropAge;
        public float DropPower;
        public bool Breakdown, Silent;
    }

    // One drum hit or drop. At: when it began, on the engine's own clock. Snare: any hit that is sudden across the whole sound, such as a snare or a clap.
    public struct Hit { public double At; public int Kind; public float Strength; public const int Kick = 0, Snare = 1, Drop = 2; }

    public sealed class BeatEngine
    {
        // The latest hits, the newest at Hits[(HitCount - 1) % Hits.Length]. Read them on the thread that calls Push. A kick's strength is final after 45 ms.
        public readonly Hit[] Hits = new Hit[64]; public int HitCount; int lastKickHit = -1; double candAt;
        const double KickLag = 0.006, SharpLag = 0.009;     // how long after its start a hit is noticed
        public double Now { get { return now; } }
        void Note(int kind, double at, float strength) { Hits[HitCount % Hits.Length] = new Hit { At = at, Kind = kind, Strength = strength }; HitCount++; }

        // Exponentially forgetting histogram of dB values; gives a percentile that cannot be dragged by single peaks.
        sealed class Hist
        {
            const int N = 130; const float Lo = -110f;
            readonly float[] h = new float[N]; float sum;
            public void Clear() { Array.Clear(h, 0, N); sum = 0; }
            public void Scale(float k) { sum = 0; for (int i = 0; i < N; i++) { h[i] *= k; if (h[i] < 1e-9f) h[i] = 0; sum += h[i]; } }
            public void Add(float db, float w, float keep)
            {
                Scale(keep);
                int b = (int)(db - Lo); if (b < 0) b = 0; if (b >= N) b = N - 1;
                h[b] += w; sum += w;
            }
            public float Pct(float p)
            {
                if (sum <= 0) return Lo;
                float need = sum * (1f - p), a = 0;
                for (int i = N - 1; i >= 0; i--)
                {
                    if (a + h[i] >= need && h[i] > 0) return Lo + i + 1 - (need - a) / h[i];
                    a += h[i];
                }
                return Lo;
            }
        }

        const int Fft = 1024, Half = 512, OdfN = 2048, MaxLag = 660, NRes = 6, NFlux = 14, AmpHist = 16, Slope = 64, PastN = 600, Dead = -200;
        static readonly double[] ResHz = { 35, 46, 60, 80, 105, 140 };
        static readonly float[] ResFluxW = { 0f, 0.4f, 0.8f, 1f, 1f, 0.9f };
        const double OnsetLag = 0.018;      // detector delay of the onset signal, removed from the beat phase

        readonly object pushLock = new object(), pubLock = new object();

        // stream state
        int rate, pre, preN, dec, decN, blkN, blkCount; float preAcc; double fs, dtBlk, dtHop, dtSlow;
        double cicUp, cicDown, cicPrev;
        readonly float[] ring = new float[Fft]; int ringPos;
        readonly double[] rc = new double[NRes], rs = new double[NRes], rg = new double[NRes];
        readonly double[] z1r = new double[NRes], z1i = new double[NRes], z2r = new double[NRes], z2i = new double[NRes];
        readonly float[][] amps = new float[NRes][]; int ampPos;
        float bpA, bpB, bpKa, bpKb, rawAcc, clickAcc, clickSlow, click; double now, rawQuiet;

        // FFT
        readonly float[] win = new float[Fft], re = new float[Half], im = new float[Half], pw = new float[Half + 1];
        readonly float[] twR = new float[Half], twI = new float[Half], unR = new float[Half + 1], unI = new float[Half + 1];
        readonly int[] rev = new int[Half];
        readonly int[] fluxBin = new int[NFlux + 1]; readonly float[] fluxPrev = new float[NFlux], fluxPrev2 = new float[NFlux];
        int bLowMid, bMid, bHigh, bAir, bEnd;

        // references and envelopes
        readonly Hist lowHist = new Hist(), levelHist = new Hist();
        readonly Hist[] shortH = new Hist[5], longH = new Hist[5];   // sub, bass, mid, high, air
        readonly float[] bandDb = new float[5], bandPk = new float[5], bandTop = new float[5], bandOut = new float[5];
        float lowRef, levelRef, lowDb, lowHeld, lowAvg, levelDb, levelSm, levelOut, hatFloor, hatOut;
        bool lowLearned; double lowSeen, musicTime, silentTime;

        // kick / snare
        float kPeak, kMean, kPrevFlux, kickStrength, kLiveMax; bool kArmed; double kLast, kStrengthUntil;
        float sPeak, sMean; bool sArmed; double sLast; int kickCount, snareCount;
        float kickRate, snareRate, snareRateLong, odfKick;

        // sections
        float energy, build, buildRaw, buildPeak, rawPeak; bool breakdown;
        double lowOut, hold, presentRun, candT, candOut, candDead; float candLevel, candLowAvg;
        readonly float[] past = new float[PastN], loud = new float[PastN]; int pastPos; double pastT;   // loudest low end and whole sound per 0.1 s, one minute back
        float candPeak, candLowPeak;                                           // the loudest the hit in progress has been
        readonly double[] gapLen = new double[12], gapAt = new double[12]; int gapPos;
        double lastDrop; int dropCount; float dropPower;
        readonly float[] slHi = new float[Slope], slCen = new float[Slope]; int slPos, slN; double slAcc; float hiSm, cenSm;

        // tempo
        readonly float[] odf = new float[OdfN]; int odfPos; float odfMean, odf1, odf2;
        readonly float[] acf = new float[MaxLag + 2]; float acf0;
        double period, beatPos, altPeriod, altTime, phaseBadTime; float conf; int tempoTick, slowTick; bool haveTempo;

        // publishing
        AudioFrame pub; double pubNow, pubBeat, pubPeriod, pubLastDrop, pubSilent; double sincePush; double renderNow; bool renderInit;
        double lastBeatOut;

        public BeatEngine()
        {
            for (int i = 0; i < NRes; i++) amps[i] = new float[AmpHist];
            for (int i = 0; i < 5; i++) { shortH[i] = new Hist(); longH[i] = new Hist(); }
            for (int i = 0; i < Fft; i++) win[i] = (float)(0.5 - 0.5 * Math.Cos(2 * Math.PI * (i + 0.5) / Fft)) * (2f / Fft);
            for (int i = 0; i < Half; i++)
            {
                twR[i] = (float)Math.Cos(2 * Math.PI * i / Half); twI[i] = (float)-Math.Sin(2 * Math.PI * i / Half);
                int r = 0; for (int b = 0; b < 9; b++) if ((i & (1 << b)) != 0) r |= 1 << (8 - b);
                rev[i] = r;
            }
            for (int i = 0; i <= Half; i++) { unR[i] = (float)Math.Cos(2 * Math.PI * i / Fft); unI[i] = (float)-Math.Sin(2 * Math.PI * i / Fft); }
            Configure(48000); Publish();
        }

        void Configure(int sampleRate)
        {
            rate = sampleRate;
            pre = Math.Max(1, (int)Math.Round(sampleRate / 48000.0));
            fs = (double)sampleRate / pre;
            dec = Math.Max(1, (int)Math.Round(fs / 3000.0));
            double fd = fs / dec;
            dtBlk = 8 / fd; dtHop = 2 * dtBlk; dtSlow = 4 * dtHop;
            for (int i = 0; i < NRes; i++)
            {
                double bw = Math.Max(15, ResHz[i] * 0.30), r = Math.Exp(-2 * Math.PI * bw / fd), w = 2 * Math.PI * ResHz[i] / fd;
                rc[i] = r * Math.Cos(w); rs[i] = r * Math.Sin(w); rg[i] = 1 - r;
            }
            bpKa = (float)(1 - Math.Exp(-2 * Math.PI * 5000 / fs)); bpKb = (float)(1 - Math.Exp(-2 * Math.PI * 1200 / fs));
            bLowMid = Bin(150); bMid = Bin(400); bHigh = Bin(2500); bAir = Bin(8000); bEnd = Math.Min(Half, Bin(16000));
            if (bAir > Half - 2) bAir = Half - 2; if (bEnd <= bAir) bEnd = bAir + 1;
            double top = Math.Min(8000, fs * 0.45);
            for (int i = 0; i <= NFlux; i++) fluxBin[i] = Bin(1500 * Math.Pow(top / 1500, (double)i / NFlux));
            for (int i = 1; i <= NFlux; i++) if (fluxBin[i] <= fluxBin[i - 1]) fluxBin[i] = fluxBin[i - 1] + 1;
            ClearStream();
            lowHist.Clear(); levelHist.Clear();
            for (int i = 0; i < 5; i++) { shortH[i].Clear(); longH[i].Clear(); bandPk[i] = -110; bandTop[i] = -30; bandDb[i] = -110; }
            lowRef = -20; levelRef = -20; levelDb = levelSm = -110; lowLearned = false; lowSeen = 0; musicTime = 0; silentTime = 10;
            Array.Clear(odf, 0, OdfN); Array.Clear(acf, 0, acf.Length); acf0 = 0; odfMean = odf1 = odf2 = 0;
            period = 0.5; conf = 0; haveTempo = false; lastDrop = -1000; kLast = sLast = -10; kPeak = sPeak = 0;
            energy = build = buildRaw = buildPeak = rawPeak = 0; breakdown = false; ResetSection();
        }

        int Bin(double hz) { return Math.Max(1, (int)Math.Round(hz * Fft / fs)); }

        void ClearStream()
        {
            Array.Clear(ring, 0, Fft); preAcc = 0; preN = decN = blkN = 0; cicUp = cicDown = cicPrev = 0; bpA = bpB = rawAcc = clickAcc = click = 0;
            for (int i = 0; i < NRes; i++) { z1r[i] = z1i[i] = z2r[i] = z2i[i] = 0; Array.Clear(amps[i], 0, AmpHist); }
            lowDb = lowHeld = lowAvg = -110; kArmed = sArmed = true;
        }

        void ResetSection()
        {
            lowOut = hold = presentRun = candT = 0; slN = 0;
            for (int i = 0; i < PastN; i++) past[i] = loud[i] = 99;      // unknown past counts as loud
            for (int i = 0; i < gapLen.Length; i++) gapAt[i] = -1000;
        }

        // Capture stopped delivering (loopback does this in silence): move time on without processing.
        void Gap(double sec)
        {
            ClearStream(); candT = 0; now += sec; silentTime += sec; beatPos += sec / period;
            conf *= (float)Math.Exp(-sec / 40); energy *= (float)Math.Exp(-sec / 1.5); build *= (float)Math.Exp(-sec);
            Paused();
        }

        // Longer than any musical gap: whatever plays next has its own beat, so the old clock must win trust again.
        void Paused()
        {
            if (silentTime > 1) conf = Math.Min(conf, 0.28f);
            if (silentTime > 2.5 && musicTime > 0) AfterSilence();
        }

        void AfterSilence()
        {
            lowHist.Scale(0.3f); levelHist.Scale(0.3f); for (int i = 0; i < 5; i++) { shortH[i].Scale(0.3f); longH[i].Scale(0.3f); }
            musicTime = 0; breakdown = false; build = buildRaw = buildPeak = rawPeak = 0; ResetSection();
        }

        public void Push(float[] mono, int count, int sampleRate)
        {
            if (mono == null || count <= 0 || sampleRate < 8000) return;
            if (count > mono.Length) count = mono.Length;
            lock (pushLock)
            {
                if (sampleRate != rate) Configure(sampleRate);
                double gap; lock (pubLock) { gap = sincePush; sincePush = 0; }
                gap -= (double)count / sampleRate;
                if (gap > 0.25) Gap(gap);
                for (int n = 0; n < count; n++)
                {
                    float x = mono[n];
                    if (!(x > -16f && x < 16f)) x = 0;       // NaN, Inf, garbage
                    if (pre > 1) { preAcc += x; if (++preN < pre) continue; x = preAcc / pre; preAcc = 0; preN = 0; }
                    ring[ringPos] = x; ringPos = (ringPos + 1) & (Fft - 1); rawAcc += x * x;
                    bpA += bpKa * (x - bpA); bpB += bpKb * (bpA - bpB); float hp = bpA - bpB; clickAcc += hp * hp;
                    cicUp += x * decN; cicDown += x * (dec - decN);   // triangular decimator, nulls at every alias of DC
                    if (++decN < dec) continue;
                    decN = 0; double y = (cicUp + cicPrev) / ((double)dec * dec); cicPrev = cicDown; cicUp = cicDown = 0;
                    for (int k = 0; k < NRes; k++)
                    {
                        double c = rc[k], s = rs[k], g = rg[k], a = z1r[k], b = z1i[k];
                        double nr = a * c - b * s + y * g, ni = a * s + b * c; z1r[k] = nr; z1i[k] = ni;
                        a = z2r[k]; b = z2i[k]; z2r[k] = a * c - b * s + nr * g; z2i[k] = a * s + b * c + ni * g;
                    }
                    if (++blkN < 8) continue;
                    blkN = 0; Block();
                    if ((++blkCount & 1) == 0) Hop();
                }
                Publish();
            }
        }

        static float Db(double p) { return p < 1e-11 ? -110f : (float)(10 * Math.Log10(p)); }
        static float C01(double v) { return v < 0 ? 0f : v > 1 ? 1f : (float)v; }

        // ---------- fast path ----------
        void Block()
        {
            now += dtBlk; beatPos += dtBlk / period;
            int p = ampPos = (ampPos + 1) & (AmpHist - 1);
            double refAmp = Math.Pow(10, lowRef / 20) + 1e-6, sub = 0, bass = 0; float flux = 0;
            int lag = (int)Math.Round(0.016 / dtBlk);
            for (int k = 0; k < NRes; k++)
            {
                double r = z2r[k], i = z2i[k], pwr = r * r + i * i;
                if (pwr < 1e-24) { z1r[k] = z1i[k] = z2r[k] = z2i[k] = 0; pwr = 0; }
                float a = 2f * (float)Math.Sqrt(pwr); float[] h = amps[k]; h[p] = a;
                if (k < 2) sub += a * a; else bass += a * a;
                // rise against the loudest value 16..27 ms ago, so sustained subs, ripple and beating do not count
                float old = 0; for (int j = lag; j < lag + 5; j++) { float o = h[(p - j) & (AmpHist - 1)]; if (o > old) old = o; }
                if (a > old) flux += (a - old) * ResFluxW[k];
            }
            flux = (float)(flux / refAmp);
            bandDb[0] = Math.Max(bandDb[0], Db(sub * 0.5)); bandDb[1] = Math.Max(bandDb[1], Db(bass * 0.5));
            lowDb = Db((sub + bass) * 0.5);
            lowHeld = Math.Max(lowDb, lowHeld - (float)(9 * dtBlk));
            float lowFloor = Math.Max(lowDb, lowRef - 30);

            // click: a sudden burst at 1.2-5 kHz just before the low end rises marks a drum rather than a bass note
            float ce = clickAcc / (float)(dtBlk * fs); clickAcc = 0;
            float cl = C01((Db(ce) - Db(clickSlow + 1e-9f) - 2.5f) / 6f), quietClick = C01((Db(ce) - levelRef + 34) / 12f);
            click = Math.Max(cl * quietClick, click - (float)(dtBlk / 0.045)); clickSlow += (ce - clickSlow) * (float)(dtBlk / 0.04);

            // the filters ring on for some 50 ms, so the start of a silence is taken from the raw samples
            if (Db(rawAcc / (dtBlk * fs)) < Math.Max(-66, levelRef - 48)) rawQuiet += dtBlk; else rawQuiet = 0;
            rawAcc = 0;

            // kick decision
            // Offbeat bass notes rise like soft kicks. With a sure clock, off-beat hits must be nearly as strong as the
            // real kicks; on-beat hits get the benefit of the doubt.
            float frac = 0.5f, bias = 1f;
            if (conf > 0.3f)
            {
                double ph = beatPos - Math.Floor(beatPos); if (ph > 0.5) ph -= 1; float cw = C01((conf - 0.3) / 0.4);
                bool onBeat = Math.Abs(ph) * period < 0.05; frac += (onBeat ? -0.12f : 0.27f) * cw; bias += (onBeat ? -0.25f : 0.1f) * cw;
            }
            float thr = Math.Max(0.16f, Math.Max(frac * kPeak, 2.2f * kMean * bias));
            thr *= 1.14f - 0.28f * click;
            if (!kArmed && (flux < 0.35f * thr || flux < 0.3f * kLiveMax)) kArmed = true;
            bool kick = false;
            if (kArmed && flux > thr && flux >= kPrevFlux && now - kLast > 0.125 && silentTime < 0.1)
            {
                kick = true; kArmed = false; kLast = now; kLiveMax = flux; kickCount++; kStrengthUntil = now + 0.045; kickStrength = 0; lastKickHit = HitCount; Note(Hit.Kick, now - KickLag, 0);
                kickRate += 1f;
            }
            if (!kArmed && flux > kLiveMax) kLiveMax = flux;
            if (now < kStrengthUntil) { kickStrength = Math.Max(kickStrength, C01(0.15 + 0.85 * flux / Math.Max(1.3f, 1.1f * kPeak))); if (HitCount - lastKickHit <= Hits.Length) Hits[lastKickHit % Hits.Length].Strength = kickStrength; }
            kPeak *= (float)(1 - dtBlk / (now - kLast > 1.2 && hold > 0 ? 1.5 : 5)); if (musicTime < 1.5) kPeak = Math.Min(kPeak, 0.7f);
            if (!kArmed && kLiveMax > kPeak) kPeak += (kLiveMax - kPeak) * 0.12f;
            kMean += (flux - kMean) * (float)(dtBlk / 1.0); kPrevFlux = flux;
            kickRate *= (float)(1 - dtBlk / 2.5);
            if (flux > odfKick) odfKick = flux;

            // low-end presence
            bool above = lowDb > lowRef - 8;
            bool quietNow = levelDb < levelRef - 30 || silentTime > 0.03;
            bool wasPresent = hold > 0;
            if (above) hold = 0.35; else hold -= dtBlk;
            if (hold > 0)
            {
                presentRun += dtBlk; lowOut = Math.Max(0, lowOut - 3 * dtBlk);
                if (presentRun > 1.2) { lowOut = 0; breakdown = false; }
            }
            else
            {
                presentRun = 0;
                if (!quietNow || silentTime < 0.5) lowOut = Math.Min(8, lowOut + dtBlk);
            }

            // drop: strong low-end return after an absence, or a hit that steps clearly above everything just before it
            if (candT <= 0 && (kick || (above && !wasPresent))) { candT = 0.095; candAt = now - KickLag; candOut = candDead = 0; candLevel = levelSm; candLowAvg = lowAvg; candPeak = candLowPeak = -200; }
            if (candT > 0)
            {
                candT -= dtBlk;
                if (lowDb > lowRef - 4.5f) candOut = Math.Max(candOut, QuietFor(lowDb - 6));
                candPeak = Math.Max(candPeak, levelDb); candLowPeak = Math.Max(candLowPeak, lowDb);
                int way = DropNow();
                if (way != 0) FireDrop(way);
                else if (candT <= 0 && candOut > 0.7) { gapPos = (gapPos + 1) % gapLen.Length; gapLen[gapPos] = candOut; gapAt[gapPos] = now; }
            }
            else lowAvg += (lowFloor - lowAvg) * (float)(dtBlk / 0.6);
            // a pause is not a breakdown: silence beyond half a second is marked, so it cannot earn a drop
            bool dead = silentTime > 0.5; if (!dead && lowDb > past[pastPos]) past[pastPos] = lowDb;
            if (!dead && levelDb > loud[pastPos]) loud[pastPos] = levelDb;
            pastT += dtBlk; if (pastT >= 0.1) { pastT -= 0.1; pastPos = (pastPos + 1) % PastN; past[pastPos] = dead ? Dead : -110; loud[pastPos] = -110; }
        }

        // seconds since the low end was last louder than db (the hit in progress excluded)
        double QuietFor(float db)
        {
            int skip = pastT < 0.1 - candT ? 2 : 1, n = 0, d = 0;
            for (int i = skip; i < PastN - 1; i++) { float v = past[(pastPos - i + PastN) % PastN]; if (v > db) break; n = i; if (v == Dead) d++; }
            candDead = d * 0.1; return n * 0.1;
        }

        const int Return = 1, ShortPause = 2, Step = 3;      // ways to earn a drop; 0: none
        int DropNow()
        {
            if (musicTime < 4 || now - lastDrop < 2.5 || lowDb < lowRef - 4.5f) return 0;
            if (lowDb < levelDb - (lowLearned ? 7 : 3)) return 0;     // a snare or synth hit leaking down, not a kick
            int way = Back();
            if (way == Return) return way;
            if (candT > 0) return 0;          // the lesser ways wait until the hit is whole: it may yet earn the other
            // a step needs no pause, and may follow soon after a drop that was only a single hit: it has to be louder than that one too
            return way != 0 ? way : (lastDrop > 0 || musicTime > 15) && StepUp() ? Step : 0;
        }

        // the low end coming back after it was away
        int Back()
        {
            if (candOut <= 0 || now - lastDrop < 6) return 0;
            float bp = Math.Max(buildPeak, rawPeak);
            double beat = haveTempo ? period : 0.5, need = Math.Min(2.6, Math.Max(1.45, 3.4 * beat));
            // sparse patterns: the gap must beat the gaps this music has anyway
            double g1 = 0, g2 = 0;
            for (int i = 0; i < gapLen.Length; i++)
                if (now - gapAt[i] < 25) { if (gapLen[i] > g1) { g2 = g1; g1 = gapLen[i]; } else if (gapLen[i] > g2) g2 = gapLen[i]; }
            need = Math.Max(need, Math.Min(3.5, 1.3 * g2));
            if (bp > 0.45f) need = Math.Min(need, 1.7 * beat);
            int way = Return;
            if (candOut - candDead < need)
            {
                // eight bars or more since the last drop: a pause turned down only for its length, or for the sparse rule, can earn one after all
                if (candT > 0 || !lowLearned || musicTime <= 12 || now - lastDrop <= Math.Max(12, 31 * beat)) return 0;
                if (candOut - candDead < Math.Min(2.6, Math.Max(1.45, 3.4 * beat)) && !PhraseStop(beat, g2)) return 0;
                way = ShortPause;
            }
            if (lowDb - candLowAvg < 6) return 0;
            if (conf < 0.2f && bp < 0.4f && candOut < 6) return 0;
            // the hit itself must be loud overall; the low end alone is enough because it dominates a full mix
            return Math.Max(levelDb, lowDb) > levelRef - 7 ? way : 0;
        }

        // A stop of about three beats, as at the end of a phrase: the low end really gone (not an 808 dying away), not one of the stops
        // this music makes all the time (otherGap: the second longest of late), and a steady three seconds before it.
        bool PhraseStop(double beat, double otherGap)
        {
            double dead = candDead, gone = QuietFor(lowRef - 10) - candDead; candDead = dead;
            if (gone < Math.Max(1.0, Math.Min(1.3, 2.2 * beat)) || otherGap >= 0.75 * (candOut - candDead)) return false;
            int from = (pastT < 0.1 - candT ? 2 : 1) + (int)Math.Round(gone * 10), n = 0;
            for (int i = from; i < from + 30; i++) if (past[(pastPos - i + PastN) % PastN] > lowRef - 10) n++;
            return n >= 24;
        }

        // the hit stands above the loudest of the four seconds before it, in the low end and clearly in the whole sound
        bool StepUp()
        {
            if (candPeak < levelRef + 2.5f) return false;
            int skip = pastT < 0.1 - candT ? 2 : 1; float all = -200, low = -200;
            for (int i = skip; i < 41; i++) { int q = (pastPos - i + PastN) % PastN; all = Math.Max(all, loud[q]); low = Math.Max(low, past[q]); }
            return candPeak - all > 3 && candLowPeak - low > 1.5f;
        }

        void FireDrop(int way)
        {
            double beat = haveTempo ? period : 0.5; float bp = Math.Max(buildPeak, rawPeak);
            float dur = C01((candOut / beat - 3) / 24), big = C01((lowDb - candLowAvg - 8) / 14), lift = C01((levelDb - candLevel) / 8);
            dropPower = C01(0.22 + 0.24 * dur + 0.34 * C01(bp * 1.2) + 0.12 * big + 0.12 * lift);
            if (way == ShortPause && candOut < 1.45) dropPower *= 0.8f;       // a smaller event
            dropCount++; Note(Hit.Drop, candAt, dropPower); lastDrop = now; candT = 0; lowOut = 0; breakdown = false;
            build = buildRaw = buildPeak = rawPeak = 0; slN = 0; energy = Math.Max(energy, 0.6f + 0.4f * dropPower);
            // the first kick of a drop is a beat: line the clock up with it (BeatIndex still only ever steps by one)
            // Only after a real absence: the other ways happen in running music, where the clock and the kicks it weighs are left alone.
            double at = beatPos - OnsetLag / period, e = at - Math.Round(at);
            if (way == Return && (conf < 0.35f || Math.Abs(e) > 0.12)) beatPos -= e;
        }

        // ---------- hop path ----------
        void Hop()
        {
            Spectrum();
            double pLm = Sum(bLowMid, bMid), pMid = Sum(bMid, bHigh), pHi = Sum(bHigh, bAir), pAir = Sum(bAir, bEnd);
            double pLow = Math.Pow(10, lowDb / 10);
            levelDb = Db(pLow + pLm + pMid + pHi + pAir);
            bandDb[2] = Db(pLm * 0.5 + pMid); bandDb[3] = Db(pHi); bandDb[4] = Db(pAir);
            bool quiet = levelDb < -66 || levelDb < levelRef - 48;
            if (quiet) { silentTime = silentTime > 0 ? silentTime + dtHop : Math.Max(dtHop, Math.Min(0.15, rawQuiet)); Paused(); }
            else { silentTime = 0; musicTime += dtHop; }
            levelSm += (levelDb - levelSm) * (float)(dtHop / 0.35); if (levelSm < levelRef - 40) levelSm = levelRef - 40;

            // snare: mean positive log flux over 14 sub-bands, so a whole-band rise is needed
            float f = 0; int up = 0; float floor = (float)Math.Pow(10, (bandTop[3] - 42) / 10) / NFlux + 1e-10f;
            for (int k = 0; k < NFlux; k++)
            {
                float v = (float)Math.Log(floor + Sum(fluxBin[k], fluxBin[k + 1])) * 4.343f;
                float d = v - Math.Max(fluxPrev[k], fluxPrev2[k]); fluxPrev2[k] = fluxPrev[k]; fluxPrev[k] = v;
                if (d > 0) { f += d; if (d > 2) up++; }
            }
            f /= NFlux;
            // weight by how loud the band actually is, otherwise tiny ticks in quiet gaps look huge
            f *= C01((bandDb[3] - bandTop[3] + 26) / 20);
            float sThr = Math.Max(2.2f, Math.Max(0.45f * sPeak, 2.5f * sMean));
            if (!sArmed && f < 0.5f * sThr) sArmed = true;
            if (sArmed && f > sThr && up >= NFlux / 2 && now - sLast > 0.06 && silentTime == 0)
            { sArmed = false; sLast = now; snareCount++; snareRate += 1; sPeak += (f - sPeak) * 0.3f; }
            sPeak *= (float)(1 - dtHop / 5); sMean += (f - sMean) * (float)(dtHop / 1.0);
            snareRate *= (float)(1 - dtHop / 1.5); snareRateLong += (snareRate - snareRateLong) * (float)(dtHop / 12);

            if (silentTime == 0) Sharp();

            // tempo onset signal
            float kq = (float)Math.Min(1.4, odfKick / Math.Max(0.4f, kPeak)), o = kq * (0.2f + 0.8f * kq) + 0.65f * Math.Min(1.5f, f / Math.Max(4f, sPeak)); odfKick = 0;
            float os = 0.25f * o + 0.5f * odf1 + 0.25f * odf2; odf2 = odf1; odf1 = o; Odf(os);

            // band envelopes
            float rel = (float)(dtHop * 110);     // dB per second fall
            for (int k = 0; k < 5; k++)
            {
                bandPk[k] = Math.Max(bandDb[k], bandPk[k] - rel);
                float span = k == 0 || k == 1 ? 20f : 18f;
                float v = C01((bandPk[k] - bandTop[k] + span) / span);
                bandOut[k] = v * (0.4f + 0.6f * v);
            }
            bandDb[0] = bandDb[1] = -110;
            float lv = C01((levelSm * 0.4f + levelDb * 0.6f - levelRef + 20) / 20); levelOut += (lv - levelOut) * (lv > levelOut ? 0.6f : 0.08f);
            float hat = bandOut[4]; hatFloor += (hat - hatFloor) * (hat < hatFloor ? 0.25f : 0.012f);
            float hv = C01((hat - 0.7f * hatFloor) * 1.6f); hatOut = hv > hatOut ? hv : hatOut + (hv - hatOut) * 0.12f;
            if (++slowTick >= 4) { slowTick = 0; Slow(); }
        }

        // Sudden rises across the whole sound, rated against the loud ones of the last five seconds. Of two within 70 ms only the stronger one counts:
        // the lights act later than this, so a weak hit just before a strong one can still be taken back.
        readonly float[] amp1 = new float[Half + 1], amp2 = new float[Half + 1], topV = new float[64], topSort = new float[64]; readonly double[] topAt = new double[64]; int topPos, sharpHit = -1; float rise1, rise2; double sharpAt = -9;
        void Sharp()
        {
            float r = 0; for (int k = 1; k <= Half; k++) { float q = (float)Math.Sqrt(Math.Sqrt(pw[k])); if (q > amp2[k]) r += q - amp2[k]; amp2[k] = amp1[k]; amp1[k] = q; }
            if (rise1 > rise2 && rise1 >= r)
            {
                int n = 0; for (int i = 0; i < topV.Length; i++) if (topAt[i] > now - 5 && topV[i] > 0) topSort[n++] = topV[i];
                Array.Sort(topSort, 0, n); float loud = n < 4 ? Math.Max(rise1, n > 0 ? topSort[n - 1] : 0) : topSort[(int)(0.9f * (n - 1))], power = C01(rise1 / loud); double at = now - dtHop - SharpLag;
                bool near = at - sharpAt < 0.07;
                if (!near || rise1 > topV[topPos])
                {
                    if (!near) topPos = (topPos + 1) & 63; else if (sharpHit >= 0 && HitCount - sharpHit <= Hits.Length) Hits[sharpHit % Hits.Length].Strength = 0;
                    topV[topPos] = rise1; topAt[topPos] = now; sharpAt = at; sharpHit = -1; if (power > 0.3f) { sharpHit = HitCount; Note(Hit.Snare, at, power); }
                }
            }
            rise2 = rise1; rise1 = r;
        }

        float Sum(int a, int b) { float s = 0; for (int i = a; i < b; i++) s += pw[i]; return s; }

        // ---------- slow path ----------
        void Slow()
        {
            float dt = (float)dtSlow;
            conf *= 1 - dt / 90;
            if (silentTime > 0) { energy *= 1 - dt / 1.5f; build *= 1 - dt / 1f; return; }
            bool steadyKicks = kickRate * 0.4f * period > 0.6f;           // about 0.6 kicks per beat or more
            float w = hold > 0 || steadyKicks ? 1f : 0.15f;               // a breakdown hardly teaches the references
            float keepLong = 1 - dt * w / 45f;
            lowHist.Add(Math.Max(lowHeld, -100), w, keepLong); levelHist.Add(levelDb, w, keepLong);
            levelRef = levelHist.Pct(0.88f);
            if (lowHeld > levelRef - 8) { lowSeen += dt; if (lowSeen > 4) lowLearned = true; }
            // no low end heard yet: assume a dance mix carries it close to the overall level
            lowRef = Math.Max(lowHist.Pct(0.75f) - 0.5f, levelRef - (lowLearned ? 12 : 5));
            for (int k = 0; k < 5; k++)
            {
                shortH[k].Add(bandPk[k], 1, 1 - dt / 12); longH[k].Add(bandPk[k], w, 1 - dt * w / 60);
                float t = Math.Max(shortH[k].Pct(0.93f), longH[k].Pct(0.93f) - 7);
                bandTop[k] = Math.Max(t, levelRef - 40);
            }

            // energy
            float lowN = C01((lowHeld - lowRef + 14) / 12), levN = C01((levelSm - levelRef + 13) / 11), act = C01(kickRate * 0.4 * period * 1.7);
            float e = 0.10f + 0.36f * lowN + 0.26f * levN + 0.28f * act;
            energy += (e - energy) * dt / (e > energy ? 1.4f : 2.5f);

            // build-up: low end out + highs rising / brightening / roll getting denser
            float hi = Db((Math.Pow(10, bandDb[3] / 10) + Math.Pow(10, bandDb[4] / 10)));
            hiSm += (Math.Max(hi, levelRef - 45) - hiSm) * dt / 0.5f; cenSm += (Centroid() - cenSm) * dt / 0.7f;
            slAcc += dt;
            if (slAcc >= 0.1) { slAcc -= 0.1; slPos = (slPos + 1) % Slope; slHi[slPos] = hiSm; slCen[slPos] = cenSm; if (slN < Slope) slN++; }
            float rise = 0, bright = 0;
            if (slN >= 20)
            {
                rise = C01((Fit(slHi) - 0.15f) / 0.75f) * C01((slN - 15) / 20f); bright = C01((Fit(slCen) - 0.03f) / 0.12f) * C01((slN - 15) / 20f);
            }
            float rel = snareRateLong * 1.6f + 1.5f, rollRel = C01((snareRate - rel) / 5f), rollAbs = C01((snareRate / 1.5f - 3f) / 4f);
            float gate = C01((lowOut - 0.5) / 1.2) * C01((lowRef - lowHeld - 1.5f) / 4f + 0.35f);
            float tgt = gate * C01(0.75f * rise + 0.35f * bright + 0.6f * Math.Max(rollRel, rollAbs) - 0.08f);
            float raw = C01(0.6f * rise + 0.3f * bright + 0.7f * rollRel - 0.35f) / 0.65f;
            build += (tgt - build) * dt / (tgt > build ? 1.6f : gate < 0.1f ? 0.35f : 1.5f); if (build < 0.004f) build = 0;
            buildRaw += (raw - buildRaw) * dt / (raw > buildRaw ? 2.8f : 1.5f);
            buildPeak = Math.Max(build, buildPeak * (1 - dt / 3f)); rawPeak = Math.Max(buildRaw * 0.9f, rawPeak * (1 - dt / 2f));
            if (hold <= 0 && lowOut > Math.Max(1.6, 3.5 * period)) breakdown = true;
        }

        float Centroid()
        {
            double a = 1e-12, b = 0; int lo = bMid;
            for (int i = lo; i < bEnd; i += 1 + i / 24) { double q = pw[i] * (1 + i / 24); a += q; b += q * Math.Log(i); }
            return (float)(b / a * 1.4427);
        }

        // least-squares slope per second over the stored window
        float Fit(float[] v)
        {
            double n = slN, sx = 0, sy = 0, sxy = 0, sxx = 0;
            for (int i = 0; i < slN; i++) { double x = -0.1 * i, y = v[(slPos - i + Slope) % Slope]; sx += x; sy += y; sxy += x * y; sxx += x * x; }
            return (float)((n * sxy - sx * sy) / (n * sxx - sx * sx));
        }

        // ---------- tempo ----------
        void Odf(float o)
        {
            odfMean += (o - odfMean) * (float)(dtHop / 1.5);
            float x = o - odfMean; if (x < 0) x *= 0.3f;
            odfPos = (odfPos + 1) & (OdfN - 1); odf[odfPos] = x;
            // leaky autocorrelation, frozen when nothing is hitting so the clock coasts through a breakdown
            if (silentTime == 0 && kickRate > 0.8f || conf < 0.25f)
            {
                float keep = (float)(1 - dtHop / 7); acf0 = acf0 * keep + x * x;
                if (acf0 < 1e-12f) acf0 = 0;
                int p = odfPos;
                for (int l = 1; l <= MaxLag; l++) { acf[l] = acf[l] * keep + x * odf[(p - l) & (OdfN - 1)]; }
                if (++tempoTick >= 48) { tempoTick = 0; Tempo(); }
            }
        }

        float Acf(double lag) { int i = (int)lag; if (i >= MaxLag) return 0; float f = (float)(lag - i); return acf[i] * (1 - f) + acf[i + 1] * f; }
        float Near(double lag) { return Math.Max(Acf(lag), Math.Max(Acf(lag - 1), Acf(lag + 1))); }

        void Tempo()
        {
            if (acf0 <= 1e-6f || musicTime < 2) return;
            double best = 0, bestT = period; float bestRaw = 0;
            for (double bpm = 80; bpm <= 180; bpm *= 1.004)
            {
                double l = 60 / bpm / dtHop; float s = (Near(l) + Near(2 * l) + Acf(4 * l) * 1.3f) / 3.3f / acf0;
                double oct = Math.Log(bpm / 126) * 1.4427, sc = s * Math.Exp(-0.5 * oct * oct / 0.2);
                if (sc > best) { best = sc; bestT = l; bestRaw = s; }
            }
            double cur = period / dtHop; float curRaw = (Near(cur) + Near(2 * cur) + Acf(4 * cur) * 1.3f) / 3.3f / acf0;
            double co = Math.Log(60 / period / 126) * 1.4427, curSc = curRaw * Math.Exp(-0.5 * co * co / 0.2);
            if (best <= 0) return;
            // refine on the four-beat lag
            int c4 = (int)Math.Round(4 * bestT), at = c4; for (int l = Math.Max(2, c4 - 4); l <= Math.Min(MaxLag - 1, c4 + 4); l++) if (acf[l] > acf[at]) at = l;
            float a = acf[Math.Max(1, at - 1)], b = acf[at], c = acf[Math.Min(MaxLag, at + 1)]; double den = a - 2 * b + c, off = den < 0 ? 0.5 * (a - c) / den : 0;
            double t = (at + Math.Max(-0.5, Math.Min(0.5, off))) * dtHop / 4;
            double tick = 48 * dtHop;
            if (!haveTempo) { if (bestRaw > 0.2f) { period = t; haveTempo = true; } }
            else if (Math.Abs(t / period - 1) < 0.03) { period += (t - period) * 0.25; altTime = 0; }
            else
            {
                if (altPeriod > 0 && Math.Abs(t / altPeriod - 1) < 0.02) altTime += tick; else altTime = 0;
                altPeriod = t;
                if (altTime > (conf < 0.3f ? 0.7 : 2.0) && best > 1.12 * curSc) { double fr = beatPos; period = t; altTime = 0; beatPos = fr; conf *= 0.6f; }
            }
            float target = C01((bestRaw - 0.12f) / 0.4f) * C01(musicTime / 4); conf += (target - conf) * (float)(tick / (target > conf ? 1.2 : 2.5));
            Phase(tick);
        }

        // fold the onset signal at the beat period and pull the clock to the strongest phase
        void Phase(double tick)
        {
            double T = period / dtHop; int n = (int)T; double best = 0, sum = 0; int bp = 0; double curV = 0;
            double ph = beatPos - OnsetLag / period; ph -= Math.Floor(ph); double curBack = ph * T;
            for (int s = 0; s < n; s++)
            {
                double v = Fold(s, T); sum += Math.Max(0, v); if (v > best) { best = v; bp = s; }
                if (Math.Abs(s - curBack) < 2.5 || Math.Abs(Math.Abs(s - curBack) - T) < 2.5) curV = Math.Max(curV, v);
            }
            if (best <= 0) return;
            float a = (float)Fold(bp - 1 + (bp == 0 ? T : 0), T), c = (float)Fold(bp + 1, T); double den = a - 2 * best + c, off = den < 0 ? 0.5 * (a - c) / den : 0;
            double err = (curBack - (bp + Math.Max(-0.5, Math.Min(0.5, off)))) / T; err -= Math.Round(err);   // clock ahead > 0
            if (Math.Abs(err) < 0.12) { beatPos -= err * 0.35; period *= 1 + err * 0.004; phaseBadTime = 0; }
            else if (curV < 0.75 * best)
            {
                phaseBadTime += tick;
                if (phaseBadTime > (conf < 0.3f ? 0.2 : 1.5)) { beatPos -= err; phaseBadTime = 0; }
            }
            else phaseBadTime = Math.Max(0, phaseBadTime - tick);
        }

        double Fold(double back, double T)
        {
            double v = 0, w = 1;
            for (int k = 0; k < 14; k++)
            {
                double l = back + k * T; int i = (int)l; if (i > OdfN - 3) break; double f = l - i;
                v += w * (odf[(odfPos - i) & (OdfN - 1)] * (1 - f) + odf[(odfPos - i - 1) & (OdfN - 1)] * f); w *= 0.88;
            }
            return v;
        }

        // ---------- real FFT, 1024 points through a 512-point complex transform ----------
        void Spectrum()
        {
            int m = Fft - 1;
            for (int i = 0; i < Half; i++)
            {
                int r = rev[i]; re[r] = ring[(ringPos + 2 * i) & m] * win[2 * i]; im[r] = ring[(ringPos + 2 * i + 1) & m] * win[2 * i + 1];
            }
            for (int len = 2; len <= Half; len <<= 1)
            {
                int h = len >> 1, st = Half / len;
                for (int j = 0; j < h; j++)
                {
                    float wr = twR[j * st], wi = twI[j * st];
                    for (int a = j; a < Half; a += len)
                    {
                        int b = a + h; float xr = re[b] * wr - im[b] * wi, xi = re[b] * wi + im[b] * wr;
                        re[b] = re[a] - xr; im[b] = im[a] - xi; re[a] += xr; im[a] += xi;
                    }
                }
            }
            for (int k = 0; k <= Half; k++)
            {
                int a = k & (Half - 1), b = (Half - k) & (Half - 1);
                float er = 0.5f * (re[a] + re[b]), ei = 0.5f * (im[a] - im[b]), or = 0.5f * (im[a] + im[b]), oi = -0.5f * (re[a] - re[b]);
                float xr = er + or * unR[k] - oi * unI[k], xi = ei + or * unI[k] + oi * unR[k];
                pw[k] = 1.333f * (xr * xr + xi * xi);     // sums to mean square per band (Hann noise bandwidth removed)
            }
        }

        // ---------- output ----------
        void Publish()
        {
            AudioFrame f = new AudioFrame();
            f.Level = levelOut; f.Sub = bandOut[0]; f.Bass = bandOut[1]; f.Mid = bandOut[2]; f.High = bandOut[3]; f.Hat = hatOut;
            f.KickCount = kickCount; f.SnareCount = snareCount; f.DropCount = dropCount; f.KickStrength = kickStrength;
            f.Bpm = haveTempo ? (float)(60 / period) : 0; f.BeatConfidence = conf; f.Energy = C01(energy); f.BuildUp = C01(build);
            f.DropPower = dropPower; f.Breakdown = breakdown;
            lock (pubLock) { pub = f; pubNow = now; pubBeat = beatPos; pubPeriod = period; pubLastDrop = lastDrop; pubSilent = silentTime; }
        }

        public AudioFrame Read(double secondsSinceLastRead)
        {
            lock (pubLock)
            {
                double dt = secondsSinceLastRead; if (!(dt > 0)) dt = 0; if (dt > 5) dt = 5;
                sincePush += dt; renderNow += dt;
                // the render clock runs on frame time and is only nudged to the audio clock, so the phase never judders
                double err = pubNow - renderNow;
                if (!renderInit || Math.Abs(err) > 0.12 && sincePush < 0.1) { renderNow = pubNow; renderInit = true; } else if (sincePush < 0.1) renderNow += err * 0.06;
                AudioFrame f = pub;
                double beat = pubBeat + (renderNow - pubNow) / pubPeriod;
                if (beat < lastBeatOut && lastBeatOut - beat < 1.5) beat = lastBeatOut; else lastBeatOut = beat;
                double fl = Math.Floor(beat); f.BeatIndex = (int)fl; f.BeatPhase = (float)(beat - fl); if (f.BeatPhase >= 1f) f.BeatPhase = 0.9999f;
                f.DropAge = (float)Math.Min(1e6, Math.Max(0, renderNow - pubLastDrop));
                // Seconds without sound, on the render clock because a paused player may send no packets at all, or zeros, or faint noise.
                // Only the output is gated here; the analysis carries on, so a drop after a short hole still lands.
                double q = pubSilent + sincePush;
                if (q > 0.12)
                {
                    float k = C01((0.27 - q) / 0.15); f.Level *= k; f.Sub *= k; f.Bass *= k; f.Mid *= k; f.High *= k; f.Hat *= k;
                    f.Energy *= C01((0.55 - q) / 0.35);
                    if (q > 0.225) { f.Silent = true; f.Breakdown = false; f.BuildUp = 0; f.BeatConfidence = 0; }
                }
                return f;
            }
        }
    }
}
