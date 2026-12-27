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
            public WinInfo Host; public float RelX, Width, Wet, DripT, RippleT, SpanX0, SpanX1;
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
            return p.Host.Top - 0.6f * w.S;      // sul piano del bordo: le foglie posate le stanno sopra
        }

        // Tratto di bordo effettivamente visibile (non coperto da altre finestre) che contiene x.
        bool VisibleSpan(World w, WinInfo host, float x, out float x0, out float x1)
        {
            x0 = x1 = 0;
            foreach (var e in w.LedgeList)
            {
                if (e.Host != host) continue;
                if (x < e.X0 || x > e.X1) continue;
                x0 = e.X0; x1 = e.X1;
                return true;
            }
            return false;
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
                        if (width > e.X1 - e.X0) width = e.X1 - e.X0;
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
                // adatta la pozza al tratto di bordo visibile: se un'altra finestra la copre si accorcia,
                // se non e' piu' visibile si asciuga in fretta
                float sx0, sx1;
                if (!VisibleSpan(w, p.Host, px + p.Width * 0.5f, out sx0, out sx1))
                {
                    p.Wet -= dt * 0.5f;
                    if (p.Wet <= 0.02f) { puddles.RemoveAt(i); continue; }
                    continue;
                }
                float nx0 = Math.Max(px, sx0);
                float nx1 = Math.Min(px + p.Width, sx1);
                if (nx1 - nx0 < 14 * S) { puddles.RemoveAt(i); continue; }
                if (nx0 != px || nx1 != px + p.Width) { p.RelX = nx0 - p.Host.Left; p.Width = nx1 - nx0; px = nx0; }
                p.SpanX0 = sx0; p.SpanX1 = sx1;
                // interazione col mouse: passandoci sopra si increspa, schizza e la pozza si disperde
                p.RippleT -= dt;
                if (w.HaveCursor && p.Wet > 0.12f)
                {
                    float cx = px + p.Width * 0.5f;
                    float rx = Math.Max(8f, p.Width * 0.45f), ry = Math.Max(4f, 4f * S);
                    float dx = (w.CurX - cx) / rx, dy = (w.CurY - py) / ry;
                    if (dx * dx + dy * dy < 1f && w.CurSpeed > 80 * S && p.RippleT <= 0)
                    {
                        p.RippleT = 0.11f;
                        float rr = 12 * S + Math.Min(26 * S, w.CurSpeed * 0.02f);
                        AddRipple(w, w.CurX, py, rr);
                        if (w.CurSpeed > 350 * S) AddRipple(w, w.CurX, py, rr * 0.62f);
                        // ogni passata disperde acqua: dopo poche gesta la pozza si assottiglia e sparisce
                        p.Wet = Math.Max(0f, p.Wet - 0.24f);
                        if (p.Wet <= 0.02f) { puddles.RemoveAt(i); continue; }
                        if (w.Sound != null && w.Chance(0.4f)) w.Sound.Play("plop", 0.07f, PanOf(w, w.CurX));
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
            float y = p.Host.Top + 0.5f * w.S;
            drops.Add(new Drop { X = x, Y = y, Prev = y, Vy = 0, Vx = w.Rand(-4, 4) * w.S });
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
                    var rng = new Random(wp * 131 + hp * 17);
                    using (var br = new LinearGradientBrush(new PointF(0, 0), new PointF(0, hp), Color.FromArgb(210, 140, 172, 214), Color.FromArgb(200, 30, 44, 68)))
                    {
                        // pozza larga e bassa: ellissi fuse, con il bordo superiore irregolare
                        int blobs = 4 + Math.Min(5, wp / 40);
                        for (int k = 0; k < blobs; k++)
                        {
                            float bw = wp * (0.28f + 0.22f * (float)rng.NextDouble());
                            float bh = hp * (0.62f + 0.3f * (float)rng.NextDouble());
                            float bx = (wp - bw) * k / Math.Max(1, blobs - 1);
                            float by = hp - bh;
                            g.FillEllipse(br, bx, by, bw, bh);
                        }
                    }
                    // riflesso chiaro e sottile, solo sulla parte alta
                    using (var br = new SolidBrush(Color.FromArgb(105, 226, 238, 255)))
                        g.FillEllipse(br, wp * 0.16f, hp * 0.22f, wp * 0.5f, hp * 0.2f);
                }
                p = Pixels.From(b, wp / 2f, hp);
            }
            cache[key] = p;
            return p;
        }

        Pixels DropletSprite(float S)
        {
            Pixels p;
            if (cache.TryGetValue("drop", out p)) return p;
            int w = Math.Max(3, (int)Math.Round(3.2f * S)), h = Math.Max(5, (int)Math.Round(8.5f * S));
            using (var b = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(b))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    // goccia a lacrima: punta in alto, pancia in basso
                    using (var path = new GraphicsPath())
                    {
                        path.AddBezier(w * 0.5f, 0, w * 0.95f, h * 0.62f, w * 0.92f, h, w * 0.5f, h);
                        path.AddBezier(w * 0.5f, h, w * 0.08f, h, w * 0.05f, h * 0.62f, w * 0.5f, 0);
                        path.CloseFigure();
                        using (var br = new LinearGradientBrush(new PointF(0, 0), new PointF(0, h), Color.FromArgb(235, 190, 214, 248), Color.FromArgb(250, 240, 248, 255)))
                            g.FillPath(br, path);
                    }
                    using (var br = new SolidBrush(Color.FromArgb(230, 255, 255, 255)))
                        g.FillEllipse(br, w * 0.28f, h * 0.55f, w * 0.22f, h * 0.2f);
                }
                p = Pixels.From(b, w * 0.5f, h);
            }
            cache["drop"] = p;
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
                    using (var pen = new Pen(Color.FromArgb(190, 220, 236, 255), 1.5f))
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
                // ritaglio orizzontale a filo del tratto visibile: l'acqua finisce esattamente al bordo
                var cut = new List<Rectangle>();
                if (p.SpanX1 > p.SpanX0)
                {
                    float lx0 = p.SpanX0 - area.Left, lx1 = p.SpanX1 - area.Left;
                    if (lx0 > 0) cut.Add(Rectangle.FromLTRB(-1, -1, (int)Math.Ceiling(lx0), area.Height + 1));
                    if (lx1 < area.Width) cut.Add(Rectangle.FromLTRB((int)Math.Floor(lx1), -1, area.Width + 1, area.Height + 1));
                }
                foreach (var hd in hidden) cut.Add(hd);
                var r = Blit.DrawClippedSpan(s, sp, (int)Math.Round(x + (p.Width - sp.W) * 0.5f - area.Left), (int)Math.Round(y - sp.Cy - area.Top), a, w.Sky.Light, cut);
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
                var drop = DropletSprite(S);
                foreach (var d in drops)
                {
                    int dx = (int)Math.Round(d.X - area.Left - drop.Cx), dy = (int)Math.Round(d.Y - area.Top - drop.Cy);
                    Blit.Draw(s, drop, dx, dy, 255, Light.Full);
                }
            }
        }

        public override bool Quiet { get { return puddles.Count == 0 && drops.Count == 0 && ripples.Count == 0; } }
    }
}
