using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace Autumn
{
    // Pozzanghere dopo la pioggia sui bordi delle finestre, sulla taskbar e a terra:
    // si formano mentre piove, si asciugano col sole (piu' in fretta se fa caldo o c'e' vento)
    // e nei primi tempi colano gocce dal bordo.
    class Puddles : Sys
    {
        class Puddle
        {
            public WinInfo Host; public float RelX, Width, Wet, DripT;
        }
        class Drop { public float X, Y, Prev, Vy; public bool Used; }
        readonly List<Puddle> puddles = new List<Puddle>();
        readonly List<Drop> drops = new List<Drop>();
        readonly Dictionary<string, Pixels> cache = new Dictionary<string, Pixels>();
        float dryLog;

        public Puddles() { Layer = 9; }

        static float DryRate(World w)
        {
            var sky = w.Sky;
            float sun = Math.Max(0f, Math.Min(1f, sky.SunElev / 35f));
            float temp = Math.Max(0.2f, Math.Min(1.6f, (sky.Temperature + 3f) / 25f));
            float wind = 1f + Math.Min(0.6f, Math.Abs(w.Wind) / (400f * w.S));
            return (0.004f + 0.016f * sun) * temp * wind;
        }

        public override void Step(World w, float dt)
        {
            float S = w.S;
            bool raining = w.Weather.Precip > 0.12f;
            // formazione: mentre piove, ogni tanto nasce una pozzanghera su un bordo asciutto
            if (raining && puddles.Count < 16 && w.LedgeList.Count > 0)
            {
                if (w.Chance(dt * 0.35f * Math.Min(1.5f, w.Weather.Precip / 0.5f)))
                {
                    for (int tries = 0; tries < 6; tries++)
                    {
                        var e = w.LedgeList[w.Rng.Next(w.LedgeList.Count)];
                        if (e.Host == null || e.X1 - e.X0 < 70 * S) continue;
                        bool taken = false;
                        foreach (var p in puddles) if (p.Host == e.Host && Math.Abs((p.Host.Left + p.RelX) - (e.X0 + e.X1) * 0.5f) < 40 * S) { taken = true; break; }
                        if (taken) continue;
                        float width = w.Rand(45, 130) * S;
                        if (e.X1 - e.X0 < width + 12 * S) width = Math.Max(24 * S, e.X1 - e.X0 - 12 * S);
                        puddles.Add(new Puddle
                        {
                            Host = e.Host,
                            RelX = w.Rand(e.X0 + 6 * S, Math.Max(e.X0 + 7 * S, e.X1 - 6 * S - width)) - e.Host.Left,
                            Width = width, Wet = 0f, DripT = w.Rand(0.5f, 3f)
                        });
                        break;
                    }
                }
            }
            float dry = DryRate(w);
            for (int i = puddles.Count - 1; i >= 0; i--)
            {
                var p = puddles[i];
                var h = p.Host;
                if (h == null || (!h.IsGround && !w.Alive(h))) { puddles.RemoveAt(i); continue; }
                if (raining) p.Wet = Math.Min(1f, p.Wet + dt * 0.35f);
                else
                {
                    if (p.Wet > 0.25f && w.Chance(dt * 1.6f)) Drip(w, p);
                    p.Wet = Math.Max(0f, p.Wet - dt * dry);
                    if (p.Wet <= 0.02f) { puddles.RemoveAt(i); continue; }
                }
                p.DripT -= dt;
                if (!raining && p.Wet > 0.2f && p.DripT <= 0)
                {
                    p.DripT = w.Rand(1.8f, 6.5f);
                    Drip(w, p);
                }
            }
            // gocce che cadono
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                var d = drops[i];
                d.Prev = d.Y;
                d.Vy += 900 * S * dt;
                d.Y += d.Vy * dt;
                Ledge hit; float top;
                if (d.Vy > 0 && w.HitLedge(d.X, d.Prev, d.Y, true, out hit, out top))
                {
                    drops.RemoveAt(i);
                    if (w.Sound != null && w.Chance(0.3f)) w.Sound.Play("plop", 0.06f, Math.Max(-1f, Math.Min(1f, (d.X - w.Virt.Left) / Math.Max(1f, w.Virt.Width) * 2 - 1)));
                }
                else if (d.Y > w.Virt.Bottom + 30 * S) drops.RemoveAt(i);
            }
        }

        void Drip(World w, Puddle p)
        {
            if (drops.Count > 30) return;
            float x = p.Host.Left + p.RelX + w.Rand(0.35f, 0.65f) * p.Width;
            float y = p.Host.Top - w.HeightAt(p.Host, x) + 2 * w.S;
            drops.Add(new Drop { X = x, Y = y, Prev = y, Vy = 0 });
        }

        Pixels PuddleSprite(int wp, int hp)
        {
            string key = "pud:" + wp + "x" + hp;
            Pixels p;
            if (cache.TryGetValue(key, out p)) return p;
            if (cache.Count > 60) cache.Clear();
            using (var b = new Bitmap(wp, hp, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(b))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var br = new LinearGradientBrush(new PointF(0, 0), new PointF(0, hp), Color.FromArgb(190, 128, 158, 198), Color.FromArgb(175, 34, 48, 70)))
                        g.FillEllipse(br, 0, 0, wp - 0.5f, hp - 0.5f);
                    // riflesso chiaro in alto
                    using (var br = new SolidBrush(Color.FromArgb(120, 225, 238, 255)))
                        g.FillEllipse(br, wp * 0.16f, hp * 0.12f, wp * 0.5f, hp * 0.26f);
                    using (var pen = new Pen(Color.FromArgb(110, 200, 220, 245), 1.2f))
                        g.DrawArc(pen, 1, 1, wp - 3, hp - 2, 190, 150);
                }
                p = Pixels.From(b, wp / 2f, hp);
            }
            cache[key] = p;
            return p;
        }

        public override void Paint(Surface s, World w, Rectangle area, List<Rectangle> drawn)
        {
            if (puddles.Count == 0 && drops.Count == 0) return;
            float S = w.S;
            var hidden = Scenery.Occluders(w, area);
            foreach (var p in puddles)
            {
                var h = p.Host;
                if (h == null) continue;
                float x = h.Left + p.RelX;
                if (x + p.Width < area.Left || x > area.Right) continue;
                float y = h.Top - w.HeightAt(h, x + p.Width * 0.5f) + 1 * S;
                if (y < area.Top - 20 * S || y > area.Bottom + 20 * S) continue;
                float wNow = p.Width * (0.35f + 0.65f * p.Wet);
                int wp = Math.Max(8, (int)Math.Round(wNow));
                int hp = Math.Max(4, (int)Math.Round(5.5f * S + 2f * S * p.Wet));
                var sp = PuddleSprite(wp - wp % 4, hp);
                uint a = (uint)(Math.Max(0f, Math.Min(1f, 0.35f + 0.65f * p.Wet)) * 256f);
                var r = Blit.DrawClippedSpan(s, sp, (int)Math.Round(x + (p.Width - sp.W) * 0.5f - area.Left), (int)Math.Round(y - sp.Cy - area.Top), a, w.Sky.Light, hidden);
                if (!r.IsEmpty) drawn.Add(r);
            }
            if (drops.Count > 0)
            {
                var dot = Pixels.Dot(1.7f * S, Color.FromArgb(255, 196, 220, 255), 0.4f);
                foreach (var d in drops)
                    Blit.Draw(s, dot, (int)Math.Round(d.X - area.Left - dot.Cx), (int)Math.Round(d.Y - area.Top - dot.Cy), 220, w.Sky.Light);
            }
        }

        public override bool Quiet { get { return puddles.Count == 0 && drops.Count == 0; } }
    }
}
