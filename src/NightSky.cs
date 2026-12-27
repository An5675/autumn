using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace Autumn
{
    // Cielo notturno sereno: stelle che tremolano e la luna con la fase reale (calendario lunare
    // gia' calcolato in Sky: MoonPhase 0 = novilunio, 0.5 = plenilunio, MoonIllum 0..1).
    class NightSky : Sys
    {
        class Star { public float X, Y, Size, Base, Speed, Phase; }
        readonly List<Star> stars = new List<Star>();
        readonly Dictionary<string, Pixels> cache = new Dictionary<string, Pixels>();
        int lastMonCount = -1; Rectangle lastMon0;
        float vis;

        public NightSky() { Layer = 0; }

        float Visibility(World w)
        {
            var sky = w.Sky;
            float night = Math.Max(0f, Math.Min(1f, (-sky.SunElev - 2f) / 10f));
            float clear = Math.Max(0f, Math.Min(1f, 1f - w.Weather.Precip / 0.12f)) * (1f - Math.Min(1f, w.Weather.Storminess * 0.9f));
            return w.Stopping ? 0f : night * clear;
        }

        void Build(World w)
        {
            stars.Clear();
            for (int i = 0; i < w.Monitors.Count; i++)
            {
                var m = w.Monitors[i];
                var rng = new Random(9001 + i * 37);
                for (int k = 0; k < 150; k++)
                {
                    stars.Add(new Star
                    {
                        X = m.Left + (float)rng.NextDouble() * m.Width,
                        Y = m.Top + (float)rng.NextDouble() * m.Height * 0.8f,
                        Size = 0.8f + (float)rng.NextDouble() * 1.6f,
                        Base = 0.35f + (float)rng.NextDouble() * 0.65f,
                        Speed = 0.6f + (float)rng.NextDouble() * 2.4f,
                        Phase = (float)(rng.NextDouble() * 6.283)
                    });
                }
            }
        }

        public override void Step(World w, float dt)
        {
            if (w.Monitors.Count == 0) return;
            if (w.Monitors.Count != lastMonCount || w.Monitors[0] != lastMon0)
            {
                lastMonCount = w.Monitors.Count; lastMon0 = w.Monitors[0];
                Build(w);
            }
            float target = Visibility(w);
            vis += (target - vis) * Math.Min(1f, dt * 0.6f);
        }

        Pixels DotSprite(int bucket, float S)
        {
            string key = "star" + bucket + ":" + S.ToString("0.0", CultureInfo.InvariantCulture);
            Pixels p;
            if (cache.TryGetValue(key, out p)) return p;
            float r = (1.0f + bucket * 0.9f) * S;
            p = Pixels.Dot(r, Color.FromArgb(255, 228, 236, 255), 0.15f);
            cache[key] = p;
            return p;
        }

        static float Crat(float x, float y, float cx, float cy, float rr)
        {
            float dx = x - cx, dy = y - cy;
            float d = (float)Math.Sqrt(dx * dx + dy * dy) / rr;
            return d < 1f ? 1f - d * d : 0f;
        }

        // Disco lunare con la parte illuminata per la fase reale (0 = nuova, 0.5 = piena).
        Pixels MoonSprite(float phase, float radius)
        {
            int r = Math.Max(6, (int)Math.Round(radius));
            int bucket = (int)Math.Round(phase * 200f);
            string key = "moon:" + bucket + ":" + r;
            Pixels p;
            if (cache.TryGetValue(key, out p)) return p;
            if (cache.Count > 40) cache.Clear();
            int size = r * 2 + 4;
            using (var b = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                float k = (float)Math.Cos(2 * Math.PI * phase);
                bool waxing = phase < 0.5f;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f - size / 2f) / r, dy = (y + 0.5f - size / 2f) / r;
                        float d2 = dx * dx + dy * dy;
                        if (d2 > 1f) continue;
                        float s = (float)Math.Sqrt(Math.Max(0f, 1f - dy * dy));
                        float edge = waxing ? dx - k * s : -k * s - dx;
                        if (edge <= 0f) continue;
                        float soft = Math.Min(1f, edge * 8f) * Math.Min(1f, (1f - (float)Math.Sqrt(d2)) * 10f);
                        float crater = Crat(dx, dy, -0.35f, -0.25f, 0.18f) + Crat(dx, dy, 0.25f, 0.15f, 0.22f)
                            + Crat(dx, dy, -0.05f, 0.42f, 0.14f) + Crat(dx, dy, 0.42f, -0.42f, 0.10f);
                        float l = 1f - 0.16f * Math.Min(1f, crater);
                        b.SetPixel(x, y, Color.FromArgb((int)(Math.Max(0f, Math.Min(1f, soft)) * 255), (int)(248 * l), (int)(241 * l), (int)(225 * l)));
                    }
                p = Pixels.From(b, size / 2f, size / 2f);
            }
            cache[key] = p;
            return p;
        }

        void PaintMoon(Surface s, World w, Rectangle area, List<Rectangle> drawn, List<Rectangle> hidden)
        {
            var sky = w.Sky;
            float phase = sky.MoonPhase;
            double transit = (12.0 + 24.0 * phase) % 24.0;   // transito: mezzanotte con la luna piena
            double dh = sky.Hour - transit;
            if (dh > 12) dh -= 24;
            if (dh < -12) dh += 24;
            if (Math.Abs(dh) > 6.2) return;                   // sotto l'orizzonte
            double u = (dh + 6.2) / 12.4;                     // 0 = sorge, 1 = tramonta
            double alt = Math.Sin(Math.PI * Math.Max(0, Math.Min(1, u)));
            foreach (var m in w.Monitors)
            {
                if (!m.IntersectsWith(area)) continue;
                float mx = m.Left + m.Width * (0.88f - 0.76f * (float)u);
                float my = m.Top + m.Height * (0.46f - 0.40f * (float)alt);
                if (mx < area.Left - 200 || mx > area.Right + 200) continue;
                float radius = Math.Min(m.Width, m.Height) * 0.03f;
                var sp = MoonSprite(phase, radius);
                uint a = (uint)(Math.Max(0f, Math.Min(1f, vis * (0.55f + 0.45f * sky.MoonIllum))) * 240f);
                var halo = Pixels.Dot(radius * 2.8f, Color.FromArgb(255, 206, 218, 240), 0.05f);
                var mtx = new float[] { 1, 0, 0, 1, mx - area.Left - halo.Cx, my - area.Top - halo.Cy };
                var rh = Blit.DrawAffine(s, halo, mtx, (uint)(70 * vis), w.Sky.Light, true);
                if (!rh.IsEmpty) drawn.Add(rh);
                var rm = Blit.DrawClippedSpan(s, sp, (int)Math.Round(mx - area.Left - sp.Cx), (int)Math.Round(my - area.Top - sp.Cy), a, w.Sky.Light, hidden);
                if (!rm.IsEmpty) drawn.Add(rm);
            }
        }

        public override void Paint(Surface s, World w, Rectangle area, List<Rectangle> drawn)
        {
            if (vis <= 0.02f || stars.Count == 0) return;
            var hidden = Scenery.Occluders(w, area);
            foreach (var st in stars)
            {
                if (st.X < area.Left - 8 || st.X >= area.Right + 8 || st.Y < area.Top - 8 || st.Y >= area.Bottom + 8) continue;
                float tw = 0.72f + 0.28f * (float)Math.Sin(w.Time * st.Speed + st.Phase);
                uint a = (uint)(Math.Max(0f, Math.Min(1f, st.Base * tw * vis)) * 256f);
                if (a < 6) continue;
                int bucket = st.Size > 1.6f ? 2 : st.Size > 1.1f ? 1 : 0;
                var p = DotSprite(bucket, w.S);
                var r = Blit.DrawClippedSpan(s, p, (int)Math.Round(st.X - area.Left - p.Cx), (int)Math.Round(st.Y - area.Top - p.Cy), a, Light.Full, hidden);
                if (!r.IsEmpty) drawn.Add(r);
            }
            PaintMoon(s, w, area, drawn, hidden);
        }
    }
}
