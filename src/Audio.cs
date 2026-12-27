using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;

namespace Autumn
{
    // A small streaming mixer on waveOut. One-shot voices and continuous ambiences are mixed on a
    // worker thread. The device is opened only while something is audible and closed after a few
    // seconds of silence, so it never keeps the PC awake.
    class Audio : ISound, IDisposable
    {
        public const int Rate = 44100;
        const int Block = 1024, NBuf = 4, HdrSize = 48, FlagsOffset = 24;

        [StructLayout(LayoutKind.Sequential)]
        struct WAVEFORMATEX { public short wFormatTag, nChannels; public int nSamplesPerSec, nAvgBytesPerSec; public short nBlockAlign, wBitsPerSample, cbSize; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct WAVEOUTCAPS
        {
            public short wMid, wPid;
            public int vDriverVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szPname;
            public int dwFormats;
            public short wChannels, wReserved1;
            public int dwSupport;
        }
        [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr hwo, int dev, ref WAVEFORMATEX fmt, IntPtr cb, IntPtr inst, int flags);
        [DllImport("winmm.dll")] static extern int waveOutGetID(IntPtr hwo, out uint id);
        [StructLayout(LayoutKind.Sequential)]
        struct MMTIME { public uint wType, v, rest; }   // 12 byte come in winmm.h (wType + union, allineata a 4)
        [DllImport("winmm.dll")] static extern int waveOutGetPosition(IntPtr hwo, ref MMTIME t, int size);
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern int waveOutGetDevCapsW(UIntPtr id, ref WAVEOUTCAPS caps, int size);
        [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr hwo, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr hwo, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr hwo, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr hwo);
        [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr hwo);

        class Voice { public float[] Data; public int Pos; public float Gain, Pan; }

        public volatile float Master = 0.35f;     // 0 off, 0.35 quiet, 0.8 full
        public volatile bool Idle;                // person away: fade everything out
        volatile bool stopNow;                    // stop: chiudi subito device e svuota tutto
        // Volumi avanzati dal pannello (1 = originale).
        public volatile float VolMaster = 1f, VolRain = 1f, VolWind = 1f, VolCrickets = 1f;
        readonly object gate = new object();
        readonly List<Voice> voices = new List<Voice>();
        readonly Dictionary<string, Ambient> ambients = new Dictionary<string, Ambient>();
        readonly Synth synth = new Synth();
        readonly float[] L = new float[Block], R = new float[Block];
        IntPtr hwo;
        readonly IntPtr[] hdr = new IntPtr[NBuf], buf = new IntPtr[NBuf];
        bool open;
        readonly Thread thread;
        volatile bool running = true;
        double silentFor;
        float masterNow;
        bool audibleNow;
        public string LastError = "";
        public bool IsOpen { get { return open; } }
        public int Opens;

        // Diagnostica: quanto il thread audio resta lontano dal giro, buffer esauriti, scritture fallite.
        public static Action<string> Log;
        long lastLoop;
        long maxGap;
        int gaps, under, wfail, silences, stalls, posFail, quietEvents;
        long silenceBlocks, stallStart, maxStall, quietBlocks, maxQuiet;
        uint lastPos;
        bool stallLogged;
        bool lastIdle;
        string devName = "";

        public Audio()
        {
            foreach (var a in new Ambient[] { new RainNoise(), new WindNoise(), new Crickets(), new Hearth() }) ambients[a.Name] = a;
            for (int i = 0; i < NBuf; i++)
            {
                hdr[i] = Marshal.AllocHGlobal(HdrSize);
                buf[i] = Marshal.AllocHGlobal(Block * 4);
            }
            thread = new Thread(Run) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "Autumn audio" };
            thread.Start();
        }

        // ---------------------------------------------------------------- ISound

        public void Play(string name, float gain, float pan)
        {
            if (Master <= 0.001f || Idle) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                float[] data;
                try { data = synth.Make(name, gain); } catch { return; }
                if (data == null) return;
                lock (gate) { if (voices.Count < 24) voices.Add(new Voice { Data = data, Gain = Math.Min(1.2f, gain), Pan = pan }); }
            });
        }

        public void Ambience(string name, float level)
        {
            Ambient a;
            if (ambients.TryGetValue(name, out a)) a.Target = Math.Max(0, Math.Min(1, level));
        }

        public void CricketTemperature(float t) { var c = ambients["crickets"] as Crickets; if (c != null) c.Temperature = t; }

        // Come se l'app fosse chiusa: niente voci, ambienti a zero, device chiuso subito.
        public void StopNow()
        {
            Idle = true;
            foreach (var a in ambients.Values) { a.Target = 0; a.Level = 0; }
            lock (gate) voices.Clear();
            stopNow = true;
        }

        // ---------------------------------------------------------------- device

        bool Open()
        {
            var fmt = new WAVEFORMATEX { wFormatTag = 1, nChannels = 2, nSamplesPerSec = Rate, wBitsPerSample = 16, nBlockAlign = 4, nAvgBytesPerSec = Rate * 4 };
            int r = waveOutOpen(out hwo, -1, ref fmt, IntPtr.Zero, IntPtr.Zero, 0);
            if (r != 0) { LastError = "waveOutOpen " + r; return false; }
            for (int i = 0; i < NBuf; i++)
            {
                for (int k = 0; k < HdrSize; k++) Marshal.WriteByte(hdr[i], k, 0);
                Marshal.WriteIntPtr(hdr[i], 0, buf[i]);
                Marshal.WriteInt32(hdr[i], 8, Block * 4);
                waveOutPrepareHeader(hwo, hdr[i], HdrSize);
                Fill(i);
                waveOutWrite(hwo, hdr[i], HdrSize);
            }
            open = true;
            Opens++;
            if (Log != null)
            {
                uint devId;
                if (waveOutGetID(hwo, out devId) == 0)
                {
                    var caps = new WAVEOUTCAPS();
                    if (waveOutGetDevCapsW((UIntPtr)devId, ref caps, Marshal.SizeOf(typeof(WAVEOUTCAPS))) == 0)
                    {
                        devName = caps.szPname;
                        var caps0 = new WAVEOUTCAPS();
                        string first = waveOutGetDevCapsW(UIntPtr.Zero, ref caps0, Marshal.SizeOf(typeof(WAVEOUTCAPS))) == 0 ? caps0.szPname : "";
                        Log("audio device: " + caps.szPname + " | device 0: " + first);
                    }
                }
            }
            return true;
        }

        void Close()
        {
            if (!open) return;
            waveOutReset(hwo);
            for (int i = 0; i < NBuf; i++) waveOutUnprepareHeader(hwo, hdr[i], HdrSize);
            waveOutClose(hwo);
            open = false;
        }

        void Run()
        {
            while (running)
            {
                long nowT = Stopwatch.GetTimestamp();
                if (lastLoop != 0)
                {
                    long gap = nowT - lastLoop;
                    if (gap > Stopwatch.Frequency / 25)
                    {
                        gaps++;
                        if (gap > maxGap) maxGap = gap;
                        if (gap > Stopwatch.Frequency / 4 && Log != null) Log("audio gap " + (gap * 1000L / Stopwatch.Frequency) + "ms");
                    }
                }
                lastLoop = nowT;
                if (Idle != lastIdle) { lastIdle = Idle; if (Log != null) Log("audio idle=" + Idle); }
                if (stopNow)
                {
                    stopNow = false;
                    if (open) Close();
                    foreach (var a in ambients.Values) { a.Target = 0; a.Level = 0; }
                    masterNow = 0; silentFor = 0;
                }
                bool audible;
                lock (gate) audible = voices.Count > 0;
                foreach (var a in ambients.Values) audible |= a.Level > 0.002f || (a.Target > 0.002f && !Idle && Master > 0.001f);
                audibleNow = audible;
                if (audible) silentFor = 0;
                if (audible && !open) { if (!Open()) { Thread.Sleep(2000); continue; } }
                if (open)
                {
                    // Il device sta davvero consumando i buffer? (posizione waveOut che avanza)
                    if (audible)
                    {
                        var tm = new MMTIME { wType = 2 };   // TIME_SAMPLES
                        int pq = waveOutGetPosition(hwo, ref tm, 12);
                        if (pq != 0)
                        {
                            posFail++;
                            if (posFail == 1 && Log != null) Log("audio position query failed: " + pq);
                        }
                        else
                        {
                            long tPos = Stopwatch.GetTimestamp();
                            if (tm.v != lastPos)
                            {
                                if (stallStart != 0)
                                {
                                    long sms = (tPos - stallStart) * 1000L / Stopwatch.Frequency;
                                    if (sms > maxStall) maxStall = sms;
                                    if (Log != null && sms > 300) Log("audio resumed after " + sms + "ms without device consumption");
                                    stalls++; stallStart = 0; stallLogged = false;
                                }
                                lastPos = tm.v;
                            }
                            else if (stallStart == 0) stallStart = tPos;
                            else
                            {
                                long sms = (tPos - stallStart) * 1000L / Stopwatch.Frequency;
                                if (sms > 1000 && !stallLogged)
                                {
                                    stallLogged = true;
                                    if (Log != null) Log("audio stalled " + sms + "ms: device not consuming, pos=" + tm.v
                                        + " master=" + Master.ToString("0.00", CultureInfo.InvariantCulture) + " idle=" + Idle);
                                }
                            }
                        }
                    }
                    else { stallStart = 0; stallLogged = false; }
                    int done = 0;
                    for (int i = 0; i < NBuf; i++)
                        if ((Marshal.ReadInt32(hdr[i], FlagsOffset) & 1) != 0)
                        {
                            done++;
                            Fill(i);
                            int wr = waveOutWrite(hwo, hdr[i], HdrSize);
                            if (wr != 0)
                            {
                                wfail++; LastError = "waveOutWrite " + wr;
                                if (Log != null) Log("audio write fail " + wr);
                            }
                        }
                    if (done == NBuf)
                    {
                        under++;
                        if (Log != null && under <= 20) Log("audio underrun");
                    }
                    if (!audible) { silentFor += 0.005; if (silentFor > 3) Close(); }
                }
                Thread.Sleep(5);
            }
            Close();
        }

        float AmbGain(string name)
        {
            switch (name)
            {
                case "rain": return VolRain;
                case "wind": return VolWind;
                case "crickets": return VolCrickets;
                default: return 1f;
            }
        }

        void Fill(int i)
        {
            Array.Clear(L, 0, Block); Array.Clear(R, 0, Block);
            float target = Idle ? 0 : Master * VolMaster;
            foreach (var a in ambients.Values)
            {
                float tgt = Idle || Master <= 0.001f ? 0 : a.Target * AmbGain(a.Name);
                a.Level += (tgt - a.Level) * 0.02f;                 // ~1 s glide per block series
                if (a.Level > 0.002f) a.Render(L, R, Block, a.Level);
                else a.Level = Math.Max(0, a.Level);
            }
            lock (gate)
            {
                for (int v = voices.Count - 1; v >= 0; v--)
                {
                    var vo = voices[v];
                    float gl = (float)Math.Cos((vo.Pan + 1) * Math.PI / 4) * vo.Gain, gr = (float)Math.Sin((vo.Pan + 1) * Math.PI / 4) * vo.Gain;
                    int n = Math.Min(Block, vo.Data.Length - vo.Pos);
                    for (int k = 0; k < n; k++)
                    {
                        float x = vo.Data[vo.Pos + k];
                        if (float.IsNaN(x) || float.IsInfinity(x)) continue;
                        L[k] += x * gl; R[k] += x * gr;
                    }
                    vo.Pos += n;
                    if (vo.Pos >= vo.Data.Length) voices.RemoveAt(v);
                }
            }
            unsafe
            {
                short* o = (short*)buf[i];
                long sum = 0;
                float peakMix = 0;
                for (int k = 0; k < Block; k++)
                {
                    float aL = L[k];
                    if (aL > peakMix) peakMix = aL; else if (-aL > peakMix) peakMix = -aL;
                    masterNow += (target - masterNow) * 0.0005f;
                    short l = Clip(L[k] * masterNow), r = Clip(R[k] * masterNow);
                    o[2 * k] = l; o[2 * k + 1] = r;
                    sum += (l < 0 ? -l : l) + (r < 0 ? -r : r);
                }
                // Stretch di silenzio nel segnale scritto (anche brevi, indipendentemente da Idle).
                if (sum < Block * 8)
                {
                    quietBlocks++;
                }
                else if (quietBlocks > 0)
                {
                    long qms = quietBlocks * Block * 1000L / Rate;
                    if (qms > maxQuiet) maxQuiet = qms;
                    if (qms > 300 && Log != null)
                    {
                        quietEvents++;
                        float rl = 0, rt = 0; Ambient rn2;
                        if (ambients.TryGetValue("rain", out rn2)) { rl = rn2.Level; rt = rn2.Target; }
                        Log("audio quiet " + qms + "ms master=" + Master.ToString("0.00", CultureInfo.InvariantCulture)
                            + " idle=" + Idle + " audible=" + audibleNow
                            + " rain=" + rl.ToString("0.000", CultureInfo.InvariantCulture) + "/" + rt.ToString("0.000", CultureInfo.InvariantCulture));
                    }
                    quietBlocks = 0;
                }
                // Buffer scritto ma muto mentre dovrebbe suonare: il suono si azzera dentro l'app.
                bool expected = !Idle && Master > 0.001f && audibleNow;
                if (expected && sum < Block * 4) silenceBlocks++;
                else
                {
                    if (silenceBlocks * Block * 1000 / Rate > 600 && Log != null)
                    {
                        silences++;
                        float rainLvl = 0, rainTgt = 0;
                        Ambient rn;
                        if (ambients.TryGetValue("rain", out rn)) { rainLvl = rn.Level; rainTgt = rn.Target; }
                        float windLvl = 0, windTgt = 0, crLvl = 0;
                        Ambient rn2;
                        if (ambients.TryGetValue("wind", out rn2)) { windLvl = rn2.Level; windTgt = rn2.Target; }
                        if (ambients.TryGetValue("crickets", out rn2)) { crLvl = rn2.Level; }
                        int nv; lock (gate) nv = voices.Count;
                        Log("audio silent " + (silenceBlocks * Block * 1000 / Rate) + "ms master=" + Master.ToString("0.00", CultureInfo.InvariantCulture)
                            + " idle=" + Idle + " rain=" + rainLvl.ToString("0.000", CultureInfo.InvariantCulture) + "/" + rainTgt.ToString("0.000", CultureInfo.InvariantCulture)
                            + " wind=" + windLvl.ToString("0.000", CultureInfo.InvariantCulture) + "/" + windTgt.ToString("0.000", CultureInfo.InvariantCulture)
                            + " crickets=" + crLvl.ToString("0.000", CultureInfo.InvariantCulture) + " voices=" + nv
                            + " volMaster=" + VolMaster.ToString("0.00", CultureInfo.InvariantCulture) + " volWind=" + VolWind.ToString("0.00", CultureInfo.InvariantCulture)
                            + " masterNow=" + masterNow.ToString("0.0000", CultureInfo.InvariantCulture) + " peakMix=" + peakMix.ToString("0.000", CultureInfo.InvariantCulture));
                    }
                    silenceBlocks = 0;
                }
            }
        }

        // Gentle soft-clip so stacked sounds never crackle.
        static short Clip(float x)
        {
            if (float.IsNaN(x) || float.IsInfinity(x)) return 0;
            float y = x > 0.6f ? 0.6f + (x - 0.6f) / (1 + (x - 0.6f) * 2.5f) : x < -0.6f ? -0.6f + (x + 0.6f) / (1 - (x + 0.6f) * 2.5f) : x;
            return (short)(Math.Max(-1f, Math.Min(1f, y)) * 32000);
        }

        // Letture per il pannello di stato live.
        public bool AudibleNow { get { return audibleNow; } }
        public int Gaps { get { return gaps; } }
        public double MaxGapMs { get { return maxGap * 1000.0 / Stopwatch.Frequency; } }
        public int Underruns { get { return under; } }
        public int WriteFails { get { return wfail; } }
        public int Silences { get { return silences; } }
        public int QuietEvents { get { return quietEvents; } }
        public long MaxQuietMs { get { return maxQuiet; } }
        public int Stalls { get { return stalls; } }
        public long MaxStallMs { get { return maxStall; } }
        public int PosFails { get { return posFail; } }
        public string DeviceName { get { return devName; } }
        public int VoiceCount { get { lock (gate) return voices.Count; } }
        public string Ambient(string name)
        {
            Ambient a;
            if (!ambients.TryGetValue(name, out a)) return "-";
            return a.Level.ToString("0.000", CultureInfo.InvariantCulture) + "/" + a.Target.ToString("0.000", CultureInfo.InvariantCulture);
        }
        public void ResetCounters()
        {
            gaps = under = wfail = silences = quietEvents = stalls = posFail = 0;
            maxGap = maxStall = maxQuiet = 0; quietBlocks = 0; silenceBlocks = 0;
        }

        public string Stats()
        {
            float rl = 0, rt = 0; Ambient ra;
            if (ambients.TryGetValue("rain", out ra)) { rl = ra.Level; rt = ra.Target; }
            return string.Format(CultureInfo.InvariantCulture, " gaps={0} maxgap={1:0}ms under={2} wfail={3} silent={4} stalls={5} maxstall={6:0}ms quiet={7} maxquiet={8}ms posfail={9} master={10:0.00} rain={11:0.000}/{12:0.000} audible={13}",
                gaps, maxGap * 1000.0 / Stopwatch.Frequency, under, wfail, silences, stalls, maxStall, quietEvents, maxQuiet, posFail, masterNow, rl, rt, audibleNow);
        }

        public void Dispose()
        {
            running = false;
            thread.Join(500);
            for (int i = 0; i < NBuf; i++) { Marshal.FreeHGlobal(hdr[i]); Marshal.FreeHGlobal(buf[i]); }
        }
    }

    // A continuous sound whose loudness follows a level set by the simulation.
    abstract class Ambient
    {
        public string Name;
        public volatile float Target;
        public float Level;
        protected readonly Random rng = new Random();
        protected float Noise() { return (float)(rng.NextDouble() * 2 - 1); }
        public abstract void Render(float[] L, float[] R, int n, float level);
    }

    // Steady hiss of rainfall plus individual drop ticks scattered across the stereo field.
    class RainNoise : Ambient
    {
        float hl, hr, ll, lr;
        public RainNoise() { Name = "rain"; }
        public override void Render(float[] L, float[] R, int n, float level)
        {
            float g = 0.16f * level;
            for (int i = 0; i < n; i++)
            {
                float a = Noise(), b = Noise();
                ll += (a - ll) * 0.35f; lr += (b - lr) * 0.35f;            // low-pass ~ 3 kHz
                float xl = ll - hl, xr = lr - hr;                         // high-pass ~ 300 Hz
                hl += xl * 0.045f; hr += xr * 0.045f;
                L[i] += xl * g; R[i] += xr * g;
                if (rng.NextDouble() < 0.0012 * level)
                {
                    // a close drop: short bright tick
                    float amp = 0.25f * level * (float)rng.NextDouble(), pan = (float)rng.NextDouble();
                    int len = 40 + rng.Next(60);
                    for (int k = 0; k < len && i + k < n; k++)
                    {
                        float t = Noise() * amp * (float)Math.Exp(-k / 12.0);
                        L[i + k] += t * (1 - pan); R[i + k] += t * pan;
                    }
                }
            }
        }
    }

    // Wind: noise through a slowly wandering resonance, louder as the wind rises.
    class WindNoise : Ambient
    {
        float b1l, b2l, b1r, b2r, phase;
        public WindNoise() { Name = "wind"; }
        public override void Render(float[] L, float[] R, int n, float level)
        {
            if (level < 0) level = 0; else if (level > 1) level = 1;
            float g = 0.22f * level * level;
            for (int i = 0; i < n; i++)
            {
                phase += 1f / Audio.Rate;
                double f = 260 + 180 * Math.Sin(phase * 0.37) + 120 * Math.Sin(phase * 1.13) + 400 * level;
                float q = 0.06f;
                float w = (float)(2 * Math.Sin(Math.PI * f / Audio.Rate));
                float xl = Noise(), xr = Noise();
                b1l += w * (xl - b1l - q * b2l); b2l += w * b1l;
                b1r += w * (xr - b1r - q * b2r); b2r += w * b1r;
                // sicurezza: il risonatore non deve mai esplodere (stato riportato a zero)
                if (!(b1l > -8f && b1l < 8f) || !(b2l > -8f && b2l < 8f)) { b1l = b2l = 0; }
                if (!(b1r > -8f && b1r < 8f) || !(b2r > -8f && b2r < 8f)) { b1r = b2r = 0; }
                L[i] += b1l * g * 0.3f; R[i] += b1r * g * 0.3f;
            }
        }
    }

    // A few crickets, chirping at a rate set by temperature (Dolbear's law).
    class Crickets : Ambient
    {
        class C { public double Freq, Period, Phase, Pan, Carrier; }
        readonly List<C> list = new List<C>();
        public float Temperature = 22;
        public Crickets()
        {
            Name = "crickets";
            for (int i = 0; i < 4; i++) list.Add(new C { Freq = 4200 + rng.Next(700), Phase = rng.NextDouble(), Pan = rng.NextDouble(), Period = 0.55 + rng.NextDouble() * 0.3 });
        }
        public override void Render(float[] L, float[] R, int n, float level)
        {
            // Dolbear: chirps per minute ~ 7 * (T °C) - 30 for the snowy tree cricket (clamped).
            double cpm = Math.Max(40, Math.Min(200, 7 * Temperature - 30));
            foreach (var c in list)
            {
                double period = 60.0 / cpm * (0.85 + 0.3 * c.Period);
                for (int i = 0; i < n; i++)
                {
                    c.Phase += 1.0 / Audio.Rate / period;
                    if (c.Phase >= 1) c.Phase -= 1;
                    double t = c.Phase * period;                  // seconds into this chirp cycle
                    float env = 0;
                    if (t < 0.09)
                    {
                        double pulse = (t % 0.03) / 0.03;           // three pulses of ~20 ms
                        env = pulse < 0.66 ? (float)Math.Sin(Math.PI * pulse / 0.66) : 0;
                    }
                    c.Carrier += 2 * Math.PI * c.Freq / Audio.Rate;
                    float s = (float)Math.Sin(c.Carrier) * env * 0.05f * level;
                    L[i] += s * (float)(1 - c.Pan); R[i] += s * (float)c.Pan;
                }
            }
        }
    }

    // Soft crackle of a far-off fire: used on festival nights and cold evenings.
    class Hearth : Ambient
    {
        float lp;
        public Hearth() { Name = "hearth"; }
        public override void Render(float[] L, float[] R, int n, float level)
        {
            for (int i = 0; i < n; i++)
            {
                lp += (Noise() - lp) * 0.02f;
                float s = lp * 0.08f * level;
                if (rng.NextDouble() < 0.0006 * level) s += Noise() * 0.3f * level;
                L[i] += s; R[i] += s;
            }
        }
    }
}
