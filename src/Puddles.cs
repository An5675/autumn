using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace Autumn
{
    // Pozzanghere dopo la pioggia sui bordi delle finestre, sulla taskbar e a terra:
    // si formano mentre piove, si asciugano col sole (piu' in fretta se fa caldo o c'e' vento),
    // colano gocce dal bordo e si increspano quando ci passi sopra col mouse.
    class Puddles : Sys
    {
        class Puddle
        {
            public WinInfo Host; public float RelX, Width, Wet, DripT, RippleT;
        }
        class Drop { public float X, Y, Prev, Vy, Vx; }
        class Ripple { public float X, Y, R, Max, Life, Life0; }
        readonly List<Puddle> puddles = new List<Puddle>();
        readonly List<Drop> drops = new List<Drop>();
        readonly List<Ripple> ripples = new List<Ripple>();
        readonly Dictionary<string, Pixels> cache = new Dictionary<string, Pixels>();

        public Puddles() { Layer = 9; }

        static float DryRate(World w)
        {
            var sky = w.Sky;
            float sun = Math.Max(0f, Math.Min(1f, sky.SunElev / 35f));
            float temp = Math.Max(0.2f, Math.Min(1.6f, (sky.Temperature + 3f) / 25f));
            float wind = 1f + Math.Min(0.6f, Math.Abs(w.Wind) / (400f * w.S));
            return (0.004f + 0.016f * sun) * temp * wind;
        }

        static float PanOf(World w, float x) { return Math.Max(-1f, Math.Min(1f, (x - w.Virt.Left) / Math.Max(1f, w.Virt.Width) * 2 - 1)); }

        float PuddleY(World w, Puddle p, out float x)
        {
            x = p.Host.Left + p.RelX;
            return p.Host.Top - w.HeightAt(p.Host, x + p.Width * 0.5f) + 1.2f * w.S;
        }

        public override void Step(World w, float dt)
        {
            float S = w.S;
            bool raining = w.Weather.Precip > 0.12f;
            // formazione: mentre piove, ogni tanto nasce una pozzanghera su un bordo (finestre preferite)
            if (raining && puddles.Count < 16 && w.LedgeList.Count > 0)
            {
                if (w.Chance(dt * 0.5f * Math.Min(1.6f, w.Weather.Precip / 0.5f)))
                {
                    for (int tries = 0; tries < 8; tries++)
                    {
                        var e = w.LedgeList[w.Rng.Next(w.LedgeList.Count)];
                        if (e.Host == null || e.X1 - e.X0 < 70 * S) continue;
                        if (e.Host.IsGround && !w.Chance(0.35f)) continue;     // piu' spesso sui bordi delle finestre
                        bool taken = false;
                        foreach (var p in puddles) if (p.Host == e.Host && Math.Abs((p.Host.Left + p.RelX) - (e.X0 + e.X1) * 0.5f) < 40 * S) { taken = true; break; }
                        if (taken) continue;
                        float width = w.Rand(55, 150) * S;
                        if (e.X1 - e.X0 < width + 12 * S) width = Math.Max(24 * S, e.X1 - e.X0 - 12 * S);
                        puddles.Add(new Puddle
                        {
                            Host = e.Host,
                            RelX = w.Rand(e.X0 + 6 * S, Math.Max(e.X0 + 7 * S, e.X1 - 6 * S - width)) - e.Host.Left,
                            Width = width, Wet = 0f, DripT = w.Rand(0.4f, 2f), RippleT = 0f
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
                if (raining) p.Wet = Math.Min(1f, p.Wet + dt * 0.5f);
                else
                {
                    p.Wet = Math.Max(0f, p.Wet - dt * dry);
                    if (p.Wet <= 0.02f) { puddles.RemoveAt(i); continue; }
                }
                float px; float py = PuddleY(w, p, out px);
                // interazione col mouse: passandoci sopra (o spazzolandola) si increspa e schizza
                p.RippleT -= dt;
                if (w.HaveCursor && p.Wet > 0.12f)
                {
                    float cx = px + p.Width * 0.5f;
                    float rx = Math.Max(8f, p.Width * 0.45f), ry = Math.Max(4f, 4.5f * S);
                    float dx = (w.CurX - cx) / rx, dy = (w.CurY - py) / ry;
                    if (dx * dx + dy * dy < 1f && w.CurSpeed > 90 * S && p.RippleT <= 0)
                    {
                        p.RippleT = 0.14f;
                        AddRipple(w, w.CurX, py, 10 * S + Math.Min(22 * S, w.CurSpeed * 0.02f));
                        int n = w.CurSpeed > 500 * S ? 4 : 2;
                        for (int k = 0; k < n; k++)
                        {
                            if (drops.Count > 60) break;
                            drops.Add(new Drop
                            {
                                X = w.CurX + w.Rand(-8, 8) * S, Y = py - 1 * S, Prev = py - 1 * S,
                                Vy = -w.Rand(70, 170) * S, Vx = w.Rand(-70, 70) * S
                            });
                        }
                        if (w.Sound != null && w.Chance(0.25f)) w.Sound.Play("plop", 0.05f, PanOf(w, w.CurX));
                    }
                }
                // gocce che colano dal bordo
                p.DripT -= dt;
                if (!raining && p.Wet > 0.15f && p.DripT <= 0)
                {
                    p.DripT = w.Rand(0.7f, 2.8f);
                    Drip(w, p, px);
                }
            }
            // gocce
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                var d = drops[i];
                d.Prev = d.Y;
                d.Vy += 900 * S * dt;
                d.X += d.Vx * dt;
                d.Y += d.Vy * dt;
                Ledge hit; float top;
                if (d.Vy > 0 && w.HitLedge(d.X, d.Prev, d.Y, true, out hit, out top))
                {
                    AddRipple(w, d.X, top, 9 * S);
                    drops.RemoveAt(i);
                    if (w.Sound != null && w.Chance(0.25f)) w.Sound.Play("plop", 0.06f, PanOf(w, d.X));
                }
                else if (d.Y > w.Virt.Bottom + 30 * S) drops.RemoveAt(i);
            }
            // increspature
            for (int i = ripples.Count - 1; i >= 0; i--)
            {
                var r = ripples[i];
                r.Life -= dt;
                r.R += (r.Max - r.R) * Math.Min(1f, dt * 5f);
                if (r.Life <= 0) ripples.RemoveAt(i);
            }
        }

        void AddRipple(World w, float x, float y, float maxR)
        {
            if (ripples.Count > 40) return;
            ripples.Add(new Ripple { X = x, Y = y, R = 3 * w.S, Max = maxR, Life = 0.85f, Life0 = 0.85f });
        }

        void Drip(World w, Puddle p, float px)
        {
            if (drops.Count > 45) return;
            float x = px + w.Rand(0.3f, 0.7f) * p.Width;
            float y = p.Host.Top - w.HeightAt(p.Host, x) + 2.2f * w.S;
            drops.Add(new Drop { X = x, Y = y, Prev = y, Vy = 0, Vx = w.Rand(-6, 6) * w.S });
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
                    using (var br = new LinearGradientBrush(new PointF(0, 0), new PointF(0, hp), Color.FromArgb(205, 136, 168, 210), Color.FromArgb(190, 31, 46, 70)))
                        g.FillEllipse(br, 0, 0, wp - 0.5f, hp - 0.5f);
                    using (var br = new SolidBrush(Color.FromArgb(130, 228, 240, 255)))
                        g.FillEllipse(br, wp * 0.15f, hp * 0.10f, wp * 0.55f, hp * 0.26f);
                    using (var pen = new Pen(Color.FromArgb(130, 205, 225, 250), 1.3f))
                        g.DrawArc(pen, 1, 1, wp - 3, hp - 2, 190, 150);
                }
                p = Pixels.From(b, wp / 2f, hp);
            }
            cache[key] = p;
            return p;
        }

        Pixels RingSprite()
        {
            Pixels p;
            if (cache.TryGetValue("ripple", out p)) return p;
            int w = 64, h = 26;
            using (var b = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(b))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var pen = new Pen(Color.FromArgb(230, 225, 240, 255), 2.6f))
                        g.DrawEllipse(pen, 2, 2, w - 5, h - 5);
                }
                p = Pixels.From(b, w / 2f, h / 2f);
            }
            cache["ripple"] = p;
            return p;
        }

        public override void Paint(Surface s, World w, Rectangle area, List<Rectangle> drawn)
        {
            if (puddles.Count == 0 && drops.Count == 0 && ripples.Count == 0) return;
            float S = w.S;
            var hidden = Scenery.Occluders(w, area);
            foreach (var p in puddles)
            {
                var h = p.Host;
                if (h == null) continue;
                float x; float y = PuddleY(w, p, out x);
                if (x + p.Width < area.Left || x > area.Right) continue;
                if (y < area.Top - 20 * S || y > area.Bottom + 20 * S) continue;
                float wNow = p.Width * (0.35f + 0.65f * p.Wet);
                int wp = Math.Max(8, (int)Math.Round(wNow));
                int hp = Math.Max(4, (int)Math.Round(7f * S + 2.5f * S * p.Wet));
                var sp = PuddleSprite(wp - wp % 4, hp);
                uint a = (uint)(Math.Max(0f, Math.Min(1f, 0.45f + 0.55f * p.Wet)) * 256f);
                var r = Blit.DrawClippedSpan(s, sp, (int)Math.Round(x + (p.Width - sp.W) * 0.5f - area.Left), (int)Math.Round(y - sp.Cy - area.Top), a, w.Sky.Light, hidden);
                if (!r.IsEmpty) drawn.Add(r);
            }
            if (ripples.Count > 0)
            {
                var ring = RingSprite();
                foreach (var rp in ripples)
                {
                    float k = Math.Max(0.05f, rp.Life / rp.Life0);
                    float sx = rp.R * 2f / 60f, sy = Math.Max(0.25f, Math.Min(1.15f, rp.R * 0.7f / 20f));
                    var e = new float[] { sx, 0, 0, sy, rp.X - area.Left - ring.Cx * sx, rp.Y - area.Top - ring.Cy * sy };
                    var r = Blit.DrawAffine(s, ring, e, (uint)(k * 210f), w.Sky.Light, false);
                    if (!r.IsEmpty) drawn.Add(r);
                }
            }
            if (drops.Count > 0)
            {
                var halo = Pixels.Dot(4.6f * S, Color.FromArgb(255, 180, 210, 255), 0.0f);
                var core = Pixels.Dot(2.3f * S, Color.FromArgb(255, 226, 240, 255), 0.5f);
                foreach (var d in drops)
                {
                    int dx = (int)Math.Round(d.X - area.Left), dy = (int)Math.Round(d.Y - area.Top);
                    Blit.Draw(s, halo, (int)Math.Round(dx - halo.Cx), (int)Math.Round(dy - halo.Cy - 2 * S), 90, Light.Full);
                    Blit.Draw(s, core, (int)Math.Round(dx - core.Cx), (int)Math.Round(dy - core.Cy), 255, Light.Full);
                }
            }
        }

        public override bool Quiet { get { return puddles.Count == 0 && drops.Count == 0 && ripples.Count == 0; } }
    }
}
