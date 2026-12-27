using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Autumn
{
    // Helper comune per disegnare la scenografia dietro le finestre.
    static class Scenery
    {
        // Rettangoli delle finestre visibili, in coordinate locali all'overlay: tutto ciò che sta
        // "sul desktop" (alberi, nuvole) viene nascosto dove c'è una finestra sopra.
        public static List<Rectangle> Occluders(World w, Rectangle area)
        {
            var list = new List<Rectangle>();
            var clip = new Rectangle(0, 0, area.Width, area.Height);
            foreach (var win in w.Wins)
            {
                if (win.IsGround) continue;
                var r = Rectangle.FromLTRB(win.Left - area.Left, win.Top - area.Top, win.Right - area.Left, win.Bottom - area.Top);
                if (r.IntersectsWith(clip)) list.Add(r);
            }
            // le icone del desktop restano sempre visibili sopra la scenografia
            foreach (var ic in w.IconRects)
            {
                var r = Rectangle.FromLTRB(ic.Left - area.Left - 2, ic.Top - area.Top - 2, ic.Right - area.Left + 2, ic.Bottom - area.Top + 2);
                if (r.IntersectsWith(clip)) list.Add(r);
            }
            return list;
        }
    }

    // Nuvole semitrasparenti in alto, trascinate dal vento; cambiano con il meteo e con la luce del cielo.
    class Clouds : Sys
    {
        class Cloud { public float X, Y, Speed; public int Variant, Mon; }
        readonly List<Cloud> clouds = new List<Cloud>();
        readonly Dictionary<string, Pixels> cache = new Dictionary<string, Pixels>();
        int lastMonCount = -1;

        public Clouds() { Layer = 1; }

        int Target(World w)
        {
            switch (w.Weather.Kind)
            {
                case WeatherKind.Storm: return 6;
                case WeatherKind.Rain:
                case WeatherKind.Blizzard: return 5;
                case WeatherKind.Snow: return 4;
                case WeatherKind.Breezy: return 3;
                default: return w.Sky.IsNight ? 1 : 2;
            }
        }

        public override void Step(World w, float dt)
        {
            var mons = w.Monitors;
            if (mons.Count == 0) return;
            if (mons.Count != lastMonCount) { lastMonCount = mons.Count; clouds.Clear(); }
            int want = Target(w) * mons.Count;
            while (clouds.Count < want)
            {
                int mi = clouds.Count % mons.Count;
                var m = mons[mi];
                clouds.Add(new Cloud
                {
                    Variant = w.Rng.Next(4), Mon = mi,
                    X = w.Rand(m.Left - 0.2f * m.Width, m.Right + 0.2f * m.Width),
                    Y = m.Top + w.Rand(0.02f, 0.2f) * m.Height,
                    Speed = w.Rand(0.5f, 1.2f)
                });
            }
            if (clouds.Count > want) clouds.RemoveRange(want, clouds.Count - want);
            foreach (var c in clouds)
            {
                if (c.Mon >= mons.Count) c.Mon = c.Mon % mons.Count;
                var m = mons[c.Mon];
                c.X += (w.Wind * 0.12f * c.Speed + 3f * w.S) * dt;
                float half = m.Width * 0.3f;
                if (c.X > m.Right + half) c.X = m.Left - half;
                if (c.X < m.Left - half) c.X = m.Right + half;
            }
        }

        Pixels Sprite(int variant)
        {
            string key = "cloud" + variant;
            Pixels p;
            if (cache.TryGetValue(key, out p)) return p;
            int W = 460 + variant * 60, H = 220 + variant * 24;
            using (var b = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(b))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    var rng = new Random(1234 + variant * 77);
                    int blobs = 9 + variant * 2;
                    for (int i = 0; i < blobs; i++)
                    {
                        float cx = W * (0.18f + 0.64f * (float)rng.NextDouble());
                        float cy = H * (0.42f + 0.3f * (float)rng.NextDouble());
                        float rx = W * (0.10f + 0.12f * (float)rng.NextDouble());
                        float ry = H * (0.16f + 0.14f * (float)rng.NextDouble());
                        using (var path = new GraphicsPath())
                        {
                            path.AddEllipse(cx - rx, cy - ry, rx * 2, ry * 2);
                            using (var pg = new PathGradientBrush(path))
                            {
                                pg.CenterColor = Color.FromArgb(165, 255, 255, 255);
                                pg.SurroundColors = new[] { Color.FromArgb(0, 255, 255, 255) };
                                g.FillPath(pg, path);
                            }
                        }
                    }
                }
                p = Pixels.From(b, W / 2f, H / 2f);
            }
            cache[key] = p;
            return p;
        }

        public override void Paint(Surface s, World w, Rectangle area, List<Rectangle> drawn)
        {
            var mons = w.Monitors;
            if (mons.Count == 0) return;
            var hidden = Scenery.Occluders(w, area);
            var k = w.Weather.Kind;
            Light l;
            uint a;
            if (k == WeatherKind.Storm) { l = Light.From(0.42f, 0.44f, 0.50f); a = 170u; }
            else if (k == WeatherKind.Rain || k == WeatherKind.Blizzard || k == WeatherKind.Snow) { l = Light.From(0.70f, 0.72f, 0.76f); a = 150u; }
            else { l = w.Sky.Light; a = w.Sky.IsNight ? 70u : 100u; }
            foreach (var c in clouds)
            {
                if (c.Mon >= mons.Count) continue;
                var sp = Sprite(c.Variant);
                int dx = (int)Math.Round(c.X - area.Left - sp.Cx);
                int dy = (int)Math.Round(c.Y - area.Top - sp.Cy);
                var r = Blit.DrawClippedSpan(s, sp, dx, dy, a, l, hidden);
                if (!r.IsEmpty) drawn.Add(r);
            }
        }
    }

    // Grandi alberi sul desktop, in trasparenza, dietro le finestre: tronco imponente al bordo
    // dello schermo e chioma che sporge dall'alto. In fiore in primavera, verde d'estate,
    // rossa/arancio d'autunno, rami nudi con neve d'inverno. Dondolano col vento e in autunno
    // lasciano cadere le ghiande.
    class Trees : Sys
    {
        public class Tree
        {
            public int Mon, Side, Variant, Seed;
            public float X, Size, Span;      // X = base del tronco, Size = altezza, Span = larghezza chioma
        }
        public readonly List<Tree> Items = new List<Tree>();
        readonly Dictionary<string, Pixels> cache = new Dictionary<string, Pixels>();
        int lastMonCount = -1; Rectangle lastMon0; Season cacheSeason;

        public Trees() { Layer = 2; }

        void Build(World w)
        {
            Items.Clear();
            var mons = w.Monitors;
            for (int i = 0; i < mons.Count; i++)
            {
                var m = mons[i];
                for (int side = 0; side < 2; side++)
                {
                    Items.Add(new Tree
                    {
                        Mon = i, Side = side,
                        X = side == 0 ? m.Left : m.Right,
                        Size = m.Height * w.Rand(0.40f, 0.52f),
                        Span = m.Width * w.Rand(0.50f, 0.62f),
                        Variant = w.Rng.Next(2), Seed = w.Rng.Next(1000)
                    });
                }
            }
        }

        public override void Step(World w, float dt)
        {
            var mons = w.Monitors;
            if (mons.Count == 0) return;
            if (mons.Count != lastMonCount || mons[0] != lastMon0)
            {
                lastMonCount = mons.Count; lastMon0 = mons[0];
                Build(w);
            }
            if (w.Sky.Season != cacheSeason) { cacheSeason = w.Sky.Season; cache.Clear(); }
        }

        public Tree Pick(World w)
        {
            if (Items.Count == 0) return null;
            return Items[w.Rng.Next(Items.Count)];
        }

        // Ramo che scende e si allunga, con foglie distribuite lungo tutta la lunghezza e in punta.
        static void Limb(Graphics g, Random rng, float x, float y, float ang, float len, float wid, int depth,
                         Season season, bool snow, float H)
        {
            int segs = 6;
            float segLen = len / segs;
            float px = x, py = y, a = ang;
            float curl = 0.18f + (float)rng.NextDouble() * 0.24f;
            for (int i = 0; i < segs; i++)
            {
                a += curl / segs;
                float nx = px + (float)Math.Cos(a) * segLen, ny = py + (float)Math.Sin(a) * segLen;
                float w = Math.Max(1.5f, wid * (1f - 0.55f * i / segs));
                using (var pen = new Pen(Color.FromArgb(235, 30, 22, 18), w))
                {
                    pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                    g.DrawLine(pen, px, py, nx, ny);
                }
                if (snow && w > 4f)
                    using (var pen = new Pen(Color.FromArgb(150, 240, 244, 250), w * 0.5f))
                    {
                        pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                        float ox = (float)Math.Sin(a) * w * 0.35f, oy = -(float)Math.Cos(a) * w * 0.35f;
                        g.DrawLine(pen, px + ox, py + oy, nx + ox, ny + oy);
                    }
                px = nx; py = ny;
                if (rng.NextDouble() < 0.85) Clump(g, rng, px, py, H, season, snow, depth <= 1 ? 0.95f : 0.7f);
            }
            if (depth <= 0 || len < H * 0.09f)
            {
                Clump(g, rng, px, py, H, season, snow, 1.35f);
                return;
            }
            int kids = 2;
            for (int i = 0; i < kids; i++)
            {
                float spread = (i == 0 ? -1f : 1f) * (0.25f + (float)rng.NextDouble() * 0.3f);
                float a2 = a + spread;
                if (a2 > 1.62f) a2 = 1.62f;
                if (a2 < 0.05f) a2 = 0.05f;
                Limb(g, rng, px, py, a2, len * (0.62f + (float)rng.NextDouble() * 0.16f), wid * 0.6f, depth - 1, season, snow, H);
            }
            Clump(g, rng, px, py, H, season, snow, 0.8f);
        }

        // Ciuffo di foglie / fiori / neve: nuvola densa a due strati (ombre dietro, luce davanti).
        static void Clump(Graphics g, Random rng, float x, float y, float H, Season season, bool snow, float scale)
        {
            if (season == Season.Winter)
            {
                if (snow)
                    for (int i = 0; i < 3; i++)
                    {
                        float ox = ((float)rng.NextDouble() - 0.5f) * H * 0.05f, oy = ((float)rng.NextDouble() - 0.5f) * H * 0.03f;
                        float r = H * (0.006f + (float)rng.NextDouble() * 0.009f);
                        using (var br = new SolidBrush(Color.FromArgb(150, 242, 246, 252)))
                            g.FillEllipse(br, x + ox - r, y + oy - r, r * 2.2f, r * 1.6f);
                    }
                return;
            }
            float spread = H * 0.085f * scale;
            for (int pass = 0; pass < 2; pass++)
            {
                int n = (int)((pass == 0 ? 11 + rng.Next(8) : 16 + rng.Next(11)) * scale);
                for (int i = 0; i < n; i++)
                {
                    double th = rng.NextDouble() * Math.PI * 2, rr = Math.Sqrt(rng.NextDouble()) * spread * (pass == 0 ? 1f : 0.85f);
                    float ox = (float)Math.Cos(th) * (float)rr, oy = (float)Math.Sin(th) * (float)rr * 0.8f + (pass == 0 ? H * 0.008f : 0f);
                    float r = H * (pass == 0 ? 0.0085f + (float)rng.NextDouble() * 0.008f : 0.0055f + (float)rng.NextDouble() * 0.007f);
                    Color c = LeafColor(rng, season);
                    if (pass == 0) c = Color.FromArgb(c.A, (int)(c.R * 0.62), (int)(c.G * 0.62), (int)(c.B * 0.62));
                    float hh = r * (0.55f + (float)rng.NextDouble() * 0.5f);
                    using (var br = new SolidBrush(c)) g.FillEllipse(br, x + ox - r, y + oy - hh, r * 2f, hh * 2f);
                }
            }
        }

        static Color LeafColor(Random rng, Season season)
        {
            switch (season)
            {
                case Season.Spring:
                    return rng.NextDouble() < 0.42 ? Color.FromArgb(190, 252, 214, 228) : Color.FromArgb(185, 158, 206, 110);
                case Season.Summer:
                    return Color.FromArgb(190, 50 + rng.Next(40), 116 + rng.Next(46), 46 + rng.Next(28));
                default:
                    {
                        double t = rng.NextDouble();
                        return t < 0.36 ? Color.FromArgb(200, 212, 88, 28) : t < 0.68 ? Color.FromArgb(200, 240, 166, 40) : t < 0.86 ? Color.FromArgb(200, 186, 52, 34) : Color.FromArgb(200, 248, 212, 66);
                    }
            }
        }

        Pixels Sprite(int variant, int side, Season season, int hPx, int spanPx, bool snow)
        {
            string key = "bigtree3" + variant + ":" + side + ":" + (int)season + ":" + hPx + ":" + spanPx + (snow ? "s" : "");
            Pixels p;
            if (cache.TryGetValue(key, out p)) return p;
            if (cache.Count > 6) cache.Clear();
            int W = Math.Max(200, spanPx), H = Math.Max(160, hPx);
            float baseX = 0f;      // l'ancora è il bordo sinistro (o destro, specchiato)
            using (var b = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(b))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    var rng = new Random(41 + variant * 173);
                    // l'albero è tutto fuori dall'inquadratura (sopra): entrano dall'alto molti rami
                    // pendenti, distribuiti lungo il bordo, con foglie lungo tutto il ramo.
                    int limbs = 8;
                    for (int i = 0; i < limbs; i++)
                    {
                        float bx = W * (0.01f + 0.58f * i / (float)(limbs - 1) + (float)rng.NextDouble() * 0.03f);
                        float ang = 0.35f + 0.95f * (float)rng.NextDouble();
                        float len = H * (0.32f + 0.2f * (float)rng.NextDouble());
                        float wid = H * (0.034f - 0.014f * i / (float)(limbs - 1));
                        Limb(g, rng, bx, -H * 0.03f, ang, len, wid, 3, season, snow, H);
                    }
                    // due rami lunghi e tesi verso il centro schermo
                    for (int i = 0; i < 2; i++)
                        Limb(g, rng, W * (0.02f + 0.1f * i), -H * 0.02f, 0.3f + 0.18f * (float)rng.NextDouble(), W * (0.3f + 0.14f * (float)rng.NextDouble()), H * 0.026f, 4, season, snow, H);
                }
                if (side == 1) b.RotateFlip(RotateFlipType.RotateNoneFlipX);
                p = Pixels.From(b, side == 0 ? 0f : (float)W, 0f);   // lato destro: ancorato al bordo destro
            }
            cache[key] = p;
            return p;
        }

        public override void Paint(Surface s, World w, Rectangle area, List<Rectangle> drawn)
        {
            var mons = w.Monitors;
            if (mons.Count == 0 || Items.Count == 0) return;
            var hidden = Scenery.Occluders(w, area);
            Season se = w.Sky.Season;
            bool snow = se == Season.Winter || (w.Weather.Snowy(w.Sky) && w.Weather.Precip > 0.05f);
            foreach (var t in Items)
            {
                if (t.Mon >= mons.Count) continue;
                var m = mons[t.Mon];
                if (t.X < area.Left - t.Span || t.X > area.Right + t.Span) continue;
                if (m.Top > area.Bottom || m.Top + t.Size < area.Top) continue;
                int hPx = Math.Max(200, ((int)Math.Round(t.Size) / 32) * 32);
                int spanPx = Math.Max(200, ((int)Math.Round(t.Span) / 32) * 32);
                var sp = Sprite(t.Variant, t.Side, se, hPx, spanPx, snow);
                float sway = (float)Math.Sin(w.Time * 0.5f + t.Seed) * (1.5f + Math.Min(5f, Math.Abs(w.Wind) / (160f * w.S)));
                int dx = (int)Math.Round(t.X + sway * w.S - sp.Cx - area.Left);
                int dy = (int)(m.Top - sp.Cy - area.Top);
                var r = Blit.DrawClippedSpan(s, sp, dx, dy, 256, w.Sky.Light, hidden);
                if (!r.IsEmpty) drawn.Add(r);
            }
        }
    }

    // Ghiande: cadono dagli alberi in autunno e restano appoggiate su taskbar/terra/bordi finestra.
    class Acorns : Sys
    {
        public class Acorn
        {
            public float X, Y, Prev, Vy, Vx, Angle, Spin, Size;
            public bool Resting; public WinInfo Host; public float RelX;
        }
        public readonly List<Acorn> List = new List<Acorn>();
        readonly Dictionary<string, Pixels> cache = new Dictionary<string, Pixels>();
        float nextT = 4f;

        public Acorns() { Layer = 12; }

        public override void Step(World w, float dt)
        {
            float S = w.S;
            var trees = w.Get<Trees>();
            if (w.Sky.Season == Season.Autumn && !w.Stopping && trees != null && trees.Items.Count > 0)
            {
                nextT -= dt * (w.Sky.Lapsing ? 8 : 1);
                if (nextT <= 0 && List.Count < 45)
                {
                    nextT = w.Rand(3f, 9f);
                    var t = trees.Pick(w);
                    if (t != null && t.Mon < w.Monitors.Count)
                    {
                        var m = w.Monitors[t.Mon];
                        float dirIn = t.Side == 0 ? 1f : -1f;
                        var a = new Acorn
                        {
                            X = t.X + dirIn * w.Rand(0.04f, 0.5f) * t.Span,
                            Y = m.Top + t.Size * w.Rand(0.25f, 0.85f),
                            Size = w.Rand(7f, 10f) * S,
                            Spin = w.Rand(-6, 6), Angle = w.Rand(0, 6.28f)
                        };
                        a.Prev = a.Y;
                        List.Add(a);
                    }
                }
            }
            for (int i = List.Count - 1; i >= 0; i--)
            {
                var a = List[i];
                if (a.Resting)
                {
                    var h = a.Host;
                    if (h == null || (!h.IsGround && !w.Alive(h))) { List.RemoveAt(i); continue; }
                    a.X = h.Left + a.RelX;
                    a.Y = h.Top - w.HeightAt(h, a.X) - a.Size * 0.45f;
                    continue;
                }
                a.Prev = a.Y;
                a.Vy += 900 * S * dt;
                a.Vx += (w.Wind * 0.15f - a.Vx) * Math.Min(1, dt * 2);
                a.X += a.Vx * dt; a.Y += a.Vy * dt;
                a.Angle += a.Spin * dt;
                Ledge hit; float top;
                if (w.HitLedge(a.X, a.Prev, a.Y, true, out hit, out top))
                {
                    a.Resting = true; a.Host = hit.Host; a.RelX = a.X - hit.Host.Left;
                    a.Y = top - a.Size * 0.45f; a.Vy = 0; a.Vx = 0;
                }
                else if (a.Y > w.Virt.Bottom + 40 * S) List.RemoveAt(i);
            }
        }

        Pixels Sprite(float size)
        {
            string key = "acorn" + (int)size;
            Pixels p;
            if (cache.TryGetValue(key, out p)) return p;
            int h = (int)Math.Ceiling(size * 1.6f);
            using (var b = new Bitmap(h, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(b))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TranslateTransform(h / 2f, h / 2f);
                    g.ScaleTransform(size, size);
                    using (var br = new LinearGradientBrush(new PointF(-0.4f, 0), new PointF(0.4f, 0), LeafLook.Hex("C98A3E"), LeafLook.Hex("8A5A22")))
                        g.FillEllipse(br, -0.42f, -0.25f, 0.84f, 1.05f);
                    using (var br = new SolidBrush(LeafLook.Hex("6B4A26")))
                        g.FillEllipse(br, -0.48f, -0.52f, 0.96f, 0.5f);
                    using (var pen = new Pen(LeafLook.Hex("5A3E20"), 0.1f)) { pen.StartCap = LineCap.Round; g.DrawLine(pen, 0, -0.5f, 0.05f, -0.78f); }
                }
                p = Pixels.From(b, h / 2f, h / 2f);
            }
            cache[key] = p;
            return p;
        }

        public override void Paint(Surface s, World w, Rectangle area, List<Rectangle> drawn)
        {
            if (List.Count == 0) return;
            var m = new float[6];
            foreach (var a in List)
            {
                var p = Sprite(Math.Max(5f, (float)Math.Round(a.Size)));
                float c = (float)Math.Cos(a.Resting ? 0 : a.Angle), sn = (float)Math.Sin(a.Resting ? 0 : a.Angle);
                m[0] = c; m[1] = sn; m[2] = -sn; m[3] = c;
                m[4] = a.X - area.Left - p.Cx * c + p.Cy * sn;
                m[5] = a.Y - area.Top - p.Cx * sn - p.Cy * c;
                var r = Blit.DrawAffine(s, p, m, 256, w.Sky.Light, false);
                if (!r.IsEmpty) drawn.Add(r);
            }
        }
    }

    // Scoiattolo autunnale: corre sulla taskbar/terra, prende una ghianda e la porta via.
    class Squirrel : Sys
    {
        readonly Dictionary<string, Pixels> cache = new Dictionary<string, Pixels>();
        float cool = 20f, x, y, t;
        bool active, carrying;
        int dir;
        WinInfo host;
        Acorns.Acorn target;
        float logT;

        public Squirrel() { Layer = 41; }

        Acorns FindAcorns(World w)
        {
            return w.Get<Acorns>();
        }

        public override void Step(World w, float dt)
        {
            float S = w.S;
            cool -= dt;
            if (!active)
            {
                bool season = w.Sky.Season == Season.Autumn || (w.Sky.Season == Season.Summer && w.Sky.YearPhase < 0.75f);
                if (cool > 0 || !season || w.Stopping || w.Weather.Precip > 0.5f) return;
                var acorns = FindAcorns(w);
                if (acorns == null || acorns.List.Count == 0) { cool = 15f; return; }
                Acorns.Acorn pick = null;
                foreach (var a in acorns.List)
                    if (a.Resting && a.Host != null && (a.Host.IsTaskbar || a.Host.IsGround)) { pick = a; break; }
                if (pick == null) { cool = 25f; return; }
                target = pick; host = pick.Host; carrying = false; active = true; t = 0;
                var mon = w.PickMonitor();
                dir = pick.X > (mon.Left + mon.Right) / 2 ? -1 : 1;
                x = dir > 0 ? host.Left - 40 * S : host.Right + 40 * S;
                w.Journal.Count("squirrels", 1);
                return;
            }
            var ac = FindAcorns(w);
            if (ac == null || host == null || (!host.IsGround && !w.Alive(host))) { active = false; cool = 20f; return; }
            float speed = 170 * S;
            if (!carrying)
            {
                if (target == null || !ac.List.Contains(target) || !target.Resting) { active = false; cool = 25f; return; }
                float tx = target.X;
                dir = tx >= x ? 1 : -1;
                x += dir * speed * dt;
                if (Math.Abs(x - tx) < 10 * S)
                {
                    ac.List.Remove(target);
                    w.Journal.Count("acorns", 1);
                    carrying = true;
                    dir = -dir;
                    if (w.Sound != null) w.Sound.Play("crunch", 0.25f, 0);
                    if (w.Time - logT > 300)
                    {
                        logT = w.Time;
                        w.Journal.Log(DateTime.Now, Loc.T("A squirrel carried off an acorn."));
                    }
                }
            }
            else
            {
                x += dir * speed * 1.15f * dt;
                float edge = dir > 0 ? host.Right + 50 * S : host.Left - 50 * S;
                if ((dir > 0 && x > edge) || (dir < 0 && x < edge))
                {
                    active = false; carrying = false; target = null;
                    cool = w.Rand(150, 420);
                }
            }
            y = host.Top - w.HeightAt(host, x) - 1;
            t += dt;
        }

        // frame: 0 corsa A, 1 corsa B, 2 con ghianda in bocca
        Pixels Sprite(int frame, float size)
        {
            string key = "squirrel" + frame + ":" + (int)size;
            Pixels p;
            if (cache.TryGetValue(key, out p)) return p;
            int half = (int)Math.Ceiling(size * 0.95f) + 2;
            using (var b = new Bitmap(half * 2, half * 2, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(b))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TranslateTransform(half, half);
                    g.ScaleTransform(size, size);
                    Color fur = LeafLook.Hex("B06028"), furD = LeafLook.Hex("8A4218"), belly = LeafLook.Hex("F0D9B5"), dark = LeafLook.Hex("3A2A1C");
                    float bounce = frame == 1 ? -0.04f : 0f;
                    // tail (big, behind)
                    using (var path = new GraphicsPath())
                    {
                        path.AddBezier(-0.25f, -0.1f, -0.7f, -0.25f, -0.8f, 0.35f, -0.45f + bounce * 2, 0.55f);
                        path.AddBezier(-0.45f, 0.55f, -0.3f, 0.25f, -0.2f, 0.1f, -0.1f, 0.02f);
                        using (var br = new LinearGradientBrush(new PointF(-0.7f, -0.2f), new PointF(-0.3f, 0.5f), furD, fur))
                            g.FillPath(br, path);
                    }
                    // body + belly
                    using (var br = new LinearGradientBrush(new PointF(0, -0.3f), new PointF(0, 0.3f), fur, furD))
                        g.FillEllipse(br, -0.28f, -0.22f + bounce, 0.56f, 0.44f);
                    using (var br = new SolidBrush(belly))
                        g.FillEllipse(br, 0.0f, -0.02f + bounce, 0.26f, 0.28f);
                    // head
                    using (var br = new SolidBrush(fur))
                        g.FillEllipse(br, 0.16f, -0.42f + bounce, 0.34f, 0.32f);
                    using (var br = new SolidBrush(fur)) g.FillPolygon(br, new[] { new PointF(0.24f, -0.44f + bounce), new PointF(0.28f, -0.58f + bounce), new PointF(0.34f, -0.44f + bounce) });
                    using (var br = new SolidBrush(Color.FromArgb(255, 20, 16, 12))) g.FillEllipse(br, 0.40f, -0.34f + bounce, 0.05f, 0.05f);
                    using (var br = new SolidBrush(dark)) g.FillEllipse(br, 0.47f, -0.30f + bounce, 0.045f, 0.04f);
                    // paws / legs
                    using (var pen = new Pen(furD, 0.05f))
                    {
                        pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                        float sw = frame == 1 ? 0.04f : -0.04f;
                        g.DrawLine(pen, 0.1f, 0.2f + bounce, 0.18f + sw, 0.32f);
                        g.DrawLine(pen, -0.1f, 0.2f + bounce, -0.14f - sw, 0.32f);
                    }
                    if (frame == 2)
                    {
                        // acorn held at the mouth
                        using (var br = new SolidBrush(LeafLook.Hex("C98A3E"))) g.FillEllipse(br, 0.52f, -0.3f + bounce, 0.13f, 0.16f);
                        using (var br = new SolidBrush(LeafLook.Hex("6B4A26"))) g.FillEllipse(br, 0.51f, -0.34f + bounce, 0.15f, 0.07f);
                    }
                }
                p = Pixels.From(b, half, half + size * 0.32f);
            }
            cache[key] = p;
            return p;
        }

        public override void Paint(Surface s, World w, Rectangle area, List<Rectangle> drawn)
        {
            if (!active) return;
            float size = 26 * w.S;
            int frame = carrying ? 2 : ((int)(t * 9) % 2);
            var p = Sprite(frame, size);
            float sx = dir >= 0 ? 1f : -1f;
            var m = new float[6];
            m[0] = sx; m[1] = 0; m[2] = 0; m[3] = 1;
            m[4] = x - area.Left - p.Cx * sx;
            m[5] = y - area.Top - p.Cy;
            var r = Blit.DrawAffine(s, p, m, 256, w.Sky.Light, false);
            if (!r.IsEmpty) drawn.Add(r);
        }

        public override bool Quiet { get { return !active; } }
    }
}
