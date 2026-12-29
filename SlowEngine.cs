// SlowEngine: streaming, causal music analysis for the visualiser. Pure maths, no Windows calls.
// Fast path (every ~2.7 ms): complex resonator bank below 150 Hz -> kick onsets, low-end presence, drops.
//   Two-pole resonators replace a long FFT here: same sub resolution, about 8 ms delay instead of 43 ms.
// Hop path (every ~5.3 ms): 1024-point real FFT -> mid/high bands, snares, hats.
// Slow path (every ~21 ms): references (decaying dB histograms), energy, build-up.
// Beat clock (every ~10.7 ms): 19 band levels -> small network (how much is this a beat?) -> probability over every
//   tempo from 52 to 185 BPM and every position inside the beat -> one steady clock that is steered to the winner.
using System;

namespace RaveScreen
{
    

    public sealed class SlowEngine
    {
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

        const int Fft = 1024, Half = 512, NRes = 6, NFlux = 14, AmpHist = 16, Slope = 64, PastN = 600, Dead = -200;
        static readonly double[] ResHz = { 35, 46, 60, 80, 105, 140 };
        static readonly float[] ResFluxW = { 0f, 0.4f, 0.8f, 1f, 1f, 0.9f };
        const double OnsetLag = 0.018;      // detector delay of a kick, removed when a drop sets the clock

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
        float kickRate, snareRate, snareRateLong;

        // sections
        float energy, build, buildRaw, buildPeak, rawPeak; bool breakdown;
        double lowOut, hold, presentRun, candT, candOut, candDead; float candLevel, candLowAvg;
        readonly float[] past = new float[PastN]; int pastPos; double pastT;   // loudest low end per 0.1 s, one minute back
        readonly double[] gapLen = new double[12], gapAt = new double[12]; int gapPos;
        double lastDrop; int dropCount; float dropPower;
        readonly float[] slHi = new float[Slope], slCen = new float[Slope]; int slPos, slN; double slAcc; float hiSm, cenSm;

        // beat clock
        double period, beatPos, offTime, altTime; float conf; bool haveTempo; int altRow, slowTick;

        // beat network input: band energies per frame (two hops, about 10.7 ms)
        const int NB = NRes + 13, NF = 2 * NB;
        static readonly double[] BandHz = { 150, 250, 350, 480, 650, 900, 1250, 1750, 2500, 3500, 5000, 7000, 10000, 15500 };
        readonly int[] bandBin = new int[14]; readonly float[] bandE = new float[NB], bandM = new float[NB], logP1 = new float[NB], logP2 = new float[NB], feat = new float[NF];
        float totM; int hopHalf, featN; double dtFrame;
        // the network, weights at the end of the file
        int nc, nl, netN; float[] wI, bI, wO, bO, chan, add; float[][] wC, bC, past1; float beatNow, downNow;
        // beat tracker: row r = one tempo, len[r] frames per beat, a ring of positions inside the beat
        const int TapN = 15; const float ObsPart = 16f;
        int rows, tick; int[] len, off, head; float[] st, cosT, sinT, prior, trans, outP, mass; float hmMass, hmFocus, hitCos, hitAll, hitTwo, hitAlt; double split; double hmPhase, hmLen;

        // publishing
        AudioFrame pub; double pubNow, pubBeat, pubPeriod, pubLastDrop, pubSilent; double sincePush; double renderNow; bool renderInit;
        double lastBeatOut;

        public SlowEngine()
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
            LoadNet();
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
            for (int i = 0; i < 14; i++) { bandBin[i] = Math.Min(Half, Bin(BandHz[i])); if (i > 0 && bandBin[i] <= bandBin[i - 1]) bandBin[i] = Math.Min(Half, bandBin[i - 1] + 1); }
            dtFrame = 2 * dtHop; Array.Clear(bandE, 0, NB); Array.Clear(bandM, 0, NB); Array.Clear(logP1, 0, NB); Array.Clear(logP2, 0, NB); totM = 0; hopHalf = featN = 0;
            ClearStream();
            lowHist.Clear(); levelHist.Clear();
            for (int i = 0; i < 5; i++) { shortH[i].Clear(); longH[i].Clear(); bandPk[i] = -110; bandTop[i] = -30; bandDb[i] = -110; }
            lowRef = -20; levelRef = -20; levelDb = levelSm = -110; lowLearned = false; lowSeen = 0; musicTime = 0; silentTime = 10;
            BuildTracker(); ResetTracker();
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
            for (int i = 0; i < PastN; i++) past[i] = 99;      // unknown past counts as loud
            for (int i = 0; i < gapLen.Length; i++) gapAt[i] = -1000;
        }

        // Capture stopped delivering (loopback does this in silence): move time on without processing.
        void Gap(double sec)
        {
            ClearStream(); candT = 0; now += sec; silentTime += sec; beatPos += sec / period;
            if (sec > 0.8) ResetTracker(); else for (double g = 0; g < sec; g += dtFrame) Advance(-1);
            conf *= (float)Math.Exp(-sec / 40); energy *= (float)Math.Exp(-sec / 1.5); build *= (float)Math.Exp(-sec);
            Paused();
        }

        // Longer than any musical gap: whatever plays next has its own beat, so the old clock must win trust again.
        void Paused()
        {
            if (silentTime > 1 && conf > 0.2f) { conf = 0.2f; ResetTracker(); }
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
                float a = 2f * (float)Math.Sqrt(pwr); float[] h = amps[k]; h[p] = a; if (a * a > bandE[k]) bandE[k] = a * a;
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
                kick = true; kArmed = false; kLast = now; kLiveMax = flux; kickCount++; kStrengthUntil = now + 0.045; kickStrength = 0;
                kickRate += 1f;
            }
            if (!kArmed && flux > kLiveMax) kLiveMax = flux;
            if (now < kStrengthUntil) kickStrength = Math.Max(kickStrength, C01(0.15 + 0.85 * flux / Math.Max(1.3f, 1.1f * kPeak)));
            kPeak *= (float)(1 - dtBlk / (now - kLast > 1.2 && hold > 0 ? 1.5 : 5)); if (musicTime < 1.5) kPeak = Math.Min(kPeak, 0.7f);
            if (!kArmed && kLiveMax > kPeak) kPeak += (kLiveMax - kPeak) * 0.12f;
            kMean += (flux - kMean) * (float)(dtBlk / 1.0); kPrevFlux = flux;
            kickRate *= (float)(1 - dtBlk / 2.5);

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

            // drop: strong low-end return after an absence
            if (candT <= 0 && (kick || (above && !wasPresent))) { candT = 0.095; candOut = candDead = 0; candLevel = levelSm; candLowAvg = lowAvg; }
            if (candT > 0)
            {
                candT -= dtBlk;
                if (lowDb > lowRef - 4.5f) candOut = Math.Max(candOut, QuietFor(lowDb - 6));
                if (DropNow()) FireDrop();
                else if (candT <= 0 && candOut > 0.7) { gapPos = (gapPos + 1) % gapLen.Length; gapLen[gapPos] = candOut; gapAt[gapPos] = now; }
            }
            else lowAvg += (lowFloor - lowAvg) * (float)(dtBlk / 0.6);
            // a pause is not a breakdown: silence beyond half a second is marked, so it cannot earn a drop
            bool dead = silentTime > 0.5; if (!dead && lowDb > past[pastPos]) past[pastPos] = lowDb;
            pastT += dtBlk; if (pastT >= 0.1) { pastT -= 0.1; pastPos = (pastPos + 1) % PastN; past[pastPos] = dead ? Dead : -110; }
        }

        // seconds since the low end was last louder than db (the hit in progress excluded)
        double QuietFor(float db)
        {
            int skip = pastT < 0.1 - candT ? 2 : 1, n = 0, d = 0;
            for (int i = skip; i < PastN - 1; i++) { float v = past[(pastPos - i + PastN) % PastN]; if (v > db) break; n = i; if (v == Dead) d++; }
            candDead = d * 0.1; return n * 0.1;
        }

        bool DropNow()
        {
            if (candOut <= 0 || now - lastDrop < 6 || musicTime < 4 || lowDb < lowRef - 4.5f) return false;
            if (lowDb < levelDb - (lowLearned ? 7 : 3)) return false;     // a snare or synth hit leaking down, not a kick
            float bp = Math.Max(buildPeak, rawPeak);
            double beat = haveTempo ? period : 0.5, need = Math.Min(2.6, Math.Max(1.45, 3.4 * beat));
            // sparse patterns: the gap must beat the gaps this music has anyway
            double g1 = 0, g2 = 0;
            for (int i = 0; i < gapLen.Length; i++)
                if (now - gapAt[i] < 25) { if (gapLen[i] > g1) { g2 = g1; g1 = gapLen[i]; } else if (gapLen[i] > g2) g2 = gapLen[i]; }
            need = Math.Max(need, Math.Min(3.5, 1.3 * g2));
            if (bp > 0.45f) need = Math.Min(need, 1.7 * beat);
            if (candOut - candDead < need || lowDb - candLowAvg < 6) return false;
            if (conf < 0.2f && bp < 0.4f && candOut < 6) return false;
            // the hit itself must be loud overall; the low end alone is enough because it dominates a full mix
            return Math.Max(levelDb, lowDb) > levelRef - 7;
        }

        void FireDrop()
        {
            double beat = haveTempo ? period : 0.5; float bp = Math.Max(buildPeak, rawPeak);
            float dur = C01((candOut / beat - 3) / 24), big = C01((lowDb - candLowAvg - 8) / 14), lift = C01((levelDb - candLevel) / 8);
            dropPower = C01(0.22 + 0.24 * dur + 0.34 * C01(bp * 1.2) + 0.12 * big + 0.12 * lift);
            dropCount++; lastDrop = now; candT = 0; lowOut = 0; breakdown = false;
            build = buildRaw = buildPeak = rawPeak = 0; slN = 0; energy = Math.Max(energy, 0.6f + 0.4f * dropPower);
            // the first kick of a drop is a beat: line the clock up with it (BeatIndex still only ever steps by one)
            double at = beatPos - OnsetLag / period, e = at - Math.Round(at);
            if (conf < 0.35f) beatPos -= e;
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

            Frame();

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

        // every second hop: level of each band against its own recent mean, and how much it rose. Independent of volume.
        void Frame()
        {
            for (int k = 0; k < 13; k++) bandE[NRes + k] += 0.5f * Sum(bandBin[k], bandBin[k + 1]);
            if ((++hopHalf & 1) != 0) return;
            float tot = 1e-9f, w = Math.Max(1f / (featN + 1), (float)(dtFrame / 4)); featN = Math.Min(featN + 1, 100000);
            for (int k = 0; k < NB; k++) tot += bandE[k];
            totM += (tot - totM) * w; float fl = totM * 1e-5f + 1e-9f;
            for (int k = 0; k < NB; k++)
            {
                float e = bandE[k]; bandE[k] = 0; bandM[k] += (e - bandM[k]) * w;
                float l = (float)Math.Log(e + fl), a = (l - (float)Math.Log(bandM[k] + fl)) * 0.4f, d = (l - Math.Min(logP1[k], logP2[k])) * 0.4f;
                logP2[k] = logP1[k]; logP1[k] = l;
                feat[k] = a < -2 ? -2 : a > 2 ? 2 : a; feat[NB + k] = d < 0 ? 0 : d > 2 ? 2 : d;
            }
            Net(); Advance(beatNow); Agree(); if (++tick >= 6) { tick = 0; Steer(6 * dtFrame); }
        }

        float Sum(int a, int b) { float s = 0; for (int i = a; i < b; i++) s += pw[i]; return s; }

        // ---------- slow path ----------
        void Slow()
        {
            float dt = (float)dtSlow;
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

        // ---------- beat clock ----------
        static float Sig(float x) { return 1f / (1f + (float)Math.Exp(-x)); }

        void LoadNet()
        {
            byte[] b = Convert.FromBase64String(string.Concat(NetData)); int p = 2; nc = b[0]; nl = b[1]; wC = new float[nl][]; bC = new float[nl][]; past1 = new float[nl][];
            wI = Mat(b, ref p, nc, NF); bI = Mat(b, ref p, nc, 1); wO = Mat(b, ref p, 2, nc); bO = Mat(b, ref p, 2, 1);
            for (int i = 0; i < nl; i++) { wC[i] = Mat(b, ref p, nc, 3 * nc); bC[i] = Mat(b, ref p, nc, 1); past1[i] = new float[nc << (i + 1)]; }
            chan = new float[nc]; add = new float[nc];
        }

        static float[] Mat(byte[] b, ref int p, int r, int c)
        {
            float[] m = new float[r * c];
            for (int i = 0; i < r; i++) { float s = BitConverter.ToSingle(b, p); p += 4; for (int j = 0; j < c; j++) m[i * c + j] = s * (sbyte)b[p++]; }
            return m;
        }

        static float Elu(float x) { return x >= 0 ? x : (float)Math.Exp(x) - 1; }

        // one step of the network, a stack of causal filters that each look twice as far back as the one before.
        // beatNow = how much the sound about 50 ms ago was a beat
        void Net()
        {
            int n = nc; float[] h = chan, x = feat; netN++;
            for (int i = 0; i < n; i++) { float a = bI[i]; int o = i * NF; for (int j = 0; j < NF; j++) a += wI[o + j] * x[j]; h[i] = Elu(a); }
            for (int q = 0; q < nl; q++)
            {
                int d = 1 << q, at = (netN & (2 * d - 1)) * n, mid = ((netN + d) & (2 * d - 1)) * n; float[] w = wC[q], b = bC[q], z = past1[q];   // at: 2d frames ago, mid: d ago
                for (int i = 0; i < n; i++)
                {
                    float a = b[i]; int o = i * 3 * n, o1 = o + n, o2 = o1 + n;
                    for (int j = 0; j < n; j++) a += w[o + j] * z[at + j] + w[o1 + j] * z[mid + j] + w[o2 + j] * h[j];
                    add[i] = Elu(a);
                }
                for (int i = 0; i < n; i++) { z[at + i] = h[i]; h[i] += add[i]; }
            }
            float u = bO[0], v = bO[1]; for (int i = 0; i < n; i++) { float e = Elu(h[i]); u += wO[i] * e; v += wO[n + i] * e; }
            beatNow = Sig(u); downNow = Sig(v);
        }

        void BuildTracker()
        {
            int a = (int)Math.Round(60 / 185.0 / dtFrame), b = (int)Math.Round(60 / 52.0 / dtFrame), n = 0; rows = b - a + 1;
            len = new int[rows]; off = new int[rows]; head = new int[rows]; prior = new float[rows]; outP = new float[rows]; mass = new float[rows]; trans = new float[rows * TapN];
            for (int r = 0; r < rows; r++) { len[r] = a + r; off[r] = n; n += a + r; }
            st = new float[n]; cosT = new float[n]; sinT = new float[n]; double sum = 0;
            for (int r = 0; r < rows; r++)
            {
                double bpm = 60 / (len[r] * dtFrame), o = Math.Log(bpm / Mid) / Math.Log(2); prior[r] = (float)(Math.Exp(-0.5 * o * o / Wide) / len[r]); sum += prior[r];
                for (int k = 0; k < len[r]; k++) { double w = 2 * Math.PI * k / len[r]; cosT[off[r] + k] = (float)Math.Cos(w); sinT[off[r] + k] = (float)Math.Sin(w); }
                // from row r to its neighbours when a beat completes: small changes likely, larger ones quickly unlikely
                double t = 0; for (int k = 0; k < TapN; k++) { int q = r + k - TapN / 2; if (q >= 0 && q < rows) t += Math.Exp(-TransLambda * Math.Abs((double)len[q] / len[r] - 1)); }
                for (int k = 0; k < TapN; k++) { int q = r + k - TapN / 2; if (q >= 0 && q < rows) trans[r * TapN + k] = (float)(Math.Exp(-TransLambda * Math.Abs((double)len[q] / len[r] - 1)) / t); }
            }
            for (int r = 0; r < rows; r++) prior[r] = (float)(prior[r] / sum);
        }

        const double TransLambda = 140, EvHi = 0.3, EvT = 3, Hold = 0.8, Wide = 0.5, Mid = 112; const float Leak = 2e-5f, Jump = 0.002f;

        void ResetTracker()
        {
            for (int r = 0; r < rows; r++) { head[r] = 0; float v = prior[r] / len[r]; for (int k = 0; k < len[r]; k++) st[off[r] + k] = v; }
            for (int i = 0; i < nl; i++) Array.Clear(past1[i], 0, past1[i].Length);
            hmMass = hmFocus = hitCos = hitAll = hitTwo = hitAlt = 0; split = 0; tick = 0; altTime = offTime = 0;
        }

        // move every position on by one frame, then weigh it with what was heard. b < 0: nothing heard
        void Advance(float b)
        {
            float all = 0;
            for (int r = 0; r < rows; r++) { int h = head[r] - 1; if (h < 0) h = len[r] - 1; head[r] = h; float v = st[off[r] + h]; outP[r] = v; all += v; st[off[r] + h] = 0; }
            for (int r = 0; r < rows; r++)
            {
                float v = outP[r] * (1 - Jump); int e = r * TapN;
                if (v > 0) for (int k = 0; k < TapN; k++) { int q = r + k - TapN / 2; if (q >= 0 && q < rows) st[off[q] + head[q]] += v * trans[e + k]; }
            }
            float pb = b < 0 ? 1 / ObsPart : b < 0.01f ? 0.01f : b > 0.98f ? 0.98f : b, pn = (1 - pb) / (ObsPart - 1), sum = 0, g = (float)Math.Sqrt(pb / pn);   // the root: neighbouring frames are not independent evidence
            for (int r = 0; r < rows; r++)
            {
                int o = off[r], n = len[r], h = head[r], m = (int)Math.Round(n / ObsPart); st[o + h] += all * Jump * prior[r];
                float add = Leak * prior[r] / n, s = 0;
                for (int k = 0; k < n; k++) { float v = (st[o + k] + add) * pn; st[o + k] = v; s += v; }
                for (int k = 0; k < m; k++) { int i = h + k; if (i >= n) i -= n; float v = st[o + i]; s += v * (g - 1); st[o + i] = v * g; }
                mass[r] = s; sum += s;
            }
            float inv = 1 / sum; for (int i = 0; i < st.Length; i++) st[i] *= inv; for (int r = 0; r < rows; r++) mass[r] *= inv;
        }

        float Cluster(int c) { float s = 0; int w = Math.Max(1, len[c] / 24); for (int r = Math.Max(0, c - w); r <= Math.Min(rows - 1, c + w); r++) s += mass[r]; return s; }

        // read the winner off the probabilities and steer the clock to it
        void Steer(double dt)
        {
            int best = 0; float bm = 0; for (int r = 0; r < rows; r++) { float c = Cluster(r); if (c > bm) { bm = c; best = r; } }
            int cur = (int)Math.Round(period / dtFrame) - len[0]; if (cur < 0) cur = 0; if (cur >= rows) cur = rows - 1;
            int use = best;
            if (haveTempo && Math.Abs(len[best] - len[cur]) > Math.Max(1, len[cur] / 24))
            {
                float cm = Cluster(cur);
                if (Math.Abs(best - altRow) <= 2) altTime += dt; else altTime = 0; altRow = best;
                if (cm > 0.05f && (altTime < Hold || bm < 1.6f * cm)) use = cur;      // keep the level unless the other one is clearly and lastingly better
            }
            else altTime = 0;
            // the slow or the fast reading of the same beat? If every half beat hits as hard as the beat and has its own kick, the fast one is right.
            split -= dt; double fast = len[use] * 0.5 * dtFrame;
            if (haveTempo && split <= 0 && 60 / fast < FastMax && kickRate * 0.4 * fast > KickEv)
            {
                bool slowNow = Math.Abs(len[use] / (double)len[cur] - 1) < 0.1, dropping = Math.Abs(len[use] / (double)len[cur] - 2) < 0.15;
                if (slowNow && hitTwo > 0.35f * hitAll && hitCos < SplitAt * hitTwo && hitAll > 0.01f)
                { Split(); split = 2; period *= 0.5; double f = 2 * (beatPos - Math.Floor(beatPos)); beatPos = Math.Floor(beatPos) + f - Math.Floor(f); hitAlt = hitCos; hitCos = hitTwo; altTime = 0; return; }
                if (dropping && hitCos > 0.35f * hitAll && Math.Abs(hitAlt) < SplitAt * hitCos) { Split(); split = 1; altTime = 0; return; }
            }
            int w = Math.Max(1, len[use] / 24); double c1 = 0, s1 = 0, m1 = 0, l1 = 0;
            for (int r = Math.Max(0, use - w); r <= Math.Min(rows - 1, use + w); r++)
            {
                int o = off[r], n = len[r], h = head[r]; m1 += mass[r]; l1 += mass[r] * n;
                for (int k = 0, i = h; k < n; k++) { float v = st[o + i]; c1 += v * cosT[o + k]; s1 += v * sinT[o + k]; if (++i == n) i = 0; }
            }
            if (m1 < 1e-9) return;
            hmMass = (float)m1; hmFocus = (float)(Math.Sqrt(c1 * c1 + s1 * s1) / m1); hmLen = l1 / m1 * dtFrame; hmPhase = Math.Atan2(s1, c1) / (2 * Math.PI);
            Clock(dt);
        }

        const double NetLag = 0.045; const double FastMax = 176, SplitAt = 0.5, KickEv = 0.75;

        // hand the probability of each tempo to the one twice as fast, position by position
        void Split()
        {
            for (int q = 0; q < rows; q++)
            {
                int n = len[q], r = 2 * n - len[0]; if (r >= rows) break; if (r <= q) continue;
                for (int k = 0; k < 2 * n; k++)
                {
                    int i = off[r] + (head[r] + k) % (2 * n), j = off[q] + (head[q] + k % n) % n; float v = 0.9f * st[i]; st[i] -= v; st[j] += v; mass[r] -= v; mass[q] += v;
                }
            }
        }

        // do the beats that are heard fall where the clock says? 1 = always, 0 = anywhere, below 0 = between its beats
        void Agree()
        {
            float w = (float)(dtFrame / EvT), c = (float)Math.Cos(2 * Math.PI * (beatPos - NetLag / period)), a = (float)Math.Cos(Math.PI * (beatPos - NetLag / period));
            hitCos += (beatNow * c - hitCos) * w; hitTwo += (beatNow * (2 * c * c - 1) - hitTwo) * w; hitAlt += (beatNow * a - hitAlt) * w; hitAll += (beatNow - hitAll) * w;
        }

        void Clock(double dt)
        {
            float sure = hmMass * hmFocus * C01(hitCos / (hitAll + 0.01f) / EvHi); conf += (sure - conf) * (float)Math.Min(1, dt / (sure > conf ? 0.6 : 0.6));
            if (musicTime < 1) return;
            if (!haveTempo) { if (hmMass * hmFocus > 0.1f) { haveTempo = true; period = hmLen; double e0 = beatPos - (hmPhase + NetLag / period); beatPos -= e0 - Math.Round(e0); } return; }
            if (Math.Abs(hmLen / period - 1) > 0.03) { period = hmLen; offTime = 9; } else period += (hmLen - period) * 0.02;
            double err = beatPos - (hmPhase + NetLag / period); err -= Math.Round(err);
            if (Math.Abs(err) < 0.12) { offTime = 0; beatPos -= err * 0.12; period *= 1 + err * 0.004; }
            else { offTime += dt * hmFocus; if (offTime > 0.35) { beatPos -= err; offTime = 0; } }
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

        // ---------- network weights: per matrix row a float scale, then signed bytes ----------
        static readonly string[] NetData =
        {
            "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",
        };
    }
}
