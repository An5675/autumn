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

    // Una ghianda alla volta, in un punto casuale dello schermo: cade dall'alto, rimbalza, si ferma.
    // Il mouse la può spostare come le foglie (calcio, vento del mouse, finestre che la investono).
    class Acorns : Sys
    {
        public class Acorn
        {
            public float X, Y, Prev, Vy, Vx, Angle, Spin, Size, RestSince;
            public bool Resting; public WinInfo Host; public float RelX;
            public int Bounces;
        }
        public readonly List<Acorn> List = new List<Acorn>();
        readonly Dictionary<string, Pixels> cache = new Dictionary<string, Pixels>();
        float nextT = 12f;

        public Acorns() { Layer = 12; }

        static void Wake(Acorn a, float vx, float vy, Random rng)
        {
            a.Resting = false; a.Host = null;
            a.Vx = vx; a.Vy = vy; a.Spin = (float)(rng.NextDouble() - 0.5) * 14f; a.Bounces = 0;
        }

        public override void Step(World w, float dt)
        {
            float S = w.S;
            if (w.Sky.Season == Season.Autumn && !w.Stopping && w.Monitors.Count > 0 && List.Count == 0)
            {
                nextT -= dt * (w.Sky.Lapsing ? 6 : 1);
                if (nextT <= 0)
                {
                    nextT = w.Rand(45f, 140f);
                    var m = w.Monitors[w.Rng.Next(w.Monitors.Count)];
                    var a = new Acorn
                    {
                        X = m.Left + w.Rand(0.04f, 0.96f) * m.Width, Y = m.Top - 20 * S,
                        Size = w.Rand(8f, 11f) * S, Spin = w.Rand(-5, 5), Angle = w.Rand(0, 6.28f),
                        Vx = w.Rand(-25, 25) * S
                    };
                    a.Prev = a.Y;
                    List.Add(a);
                }
            }
            for (int i = List.Count - 1; i >= 0; i--)
            {
                var a = List[i];
                if (a.Resting)
                {
                    var h = a.Host;
                    if (h == null || (!h.IsGround && !w.Alive(h))) { a.Resting = false; a.Host = null; continue; }
                    a.X = h.Left + a.RelX;
                    a.Y = h.Top - w.HeightAt(h, a.X) - a.Size * 0.45f;
                    // spostata dal mouse, come le foglie
                    if (w.HaveCursor)
                    {
                        float dx = a.X - w.CurX, dy = a.Y - w.CurY;
                        if (dx * dx + dy * dy < (26 * S) * (26 * S) && w.CurSpeed > 150 * S)
                        {
                            Wake(a, w.CurVx * 0.55f, w.CurVy * 0.45f - 90 * S, w.Rng);
                            continue;
                        }
                    }
                    float wx = w.CursorWindXAt(a.X, a.Y, 70 * S), wy = w.CursorWindYAt(a.X, a.Y, 70 * S);
                    if (wx * wx + wy * wy > (380 * S) * (380 * S))
                    {
                        Wake(a, wx * 0.9f, wy * 0.6f - 60 * S, w.Rng);
                        continue;
                    }
                    bool swept = false;
                    foreach (var win in w.Wins)
                    {
                        if (win.IsGround) continue;
                        if (Math.Abs(win.Vx) < 25 * S && Math.Abs(win.Vy) < 25 * S) continue;
                        if (a.X < win.Left - 8 * S || a.X > win.Right + 8 * S) continue;
                        if (a.Y < win.Top || a.Y > win.Bottom + 24 * S) continue;
                        Wake(a, win.Vx * 0.85f, Math.Min(0f, win.Vy * 0.4f) - w.Rand(40, 110) * S, w.Rng);
                        swept = true;
                        break;
                    }
                    if (swept) continue;
                    continue;
                }
                a.Prev = a.Y;
                a.Vy += 900 * S * dt;
                float cwx = w.CursorWindXAt(a.X, a.Y, 190) * 1.2f, cwy = w.CursorWindYAt(a.X, a.Y, 190) * 0.8f;
                a.Vx += (w.Wind * 0.15f + cwx - a.Vx) * Math.Min(1, dt * 2.5f);
                a.X += a.Vx * dt;
                a.Y += (a.Vy + cwy) * dt;
                a.Angle += a.Spin * dt;
                Ledge hit; float top;
                if (a.Vy > 0 && w.HitLedge(a.X, a.Prev, a.Y, true, out hit, out top))
                {
                    if (a.Vy > 240 * S && a.Bounces < 2)
                    {
                        a.Bounces++;
                        a.Y = top - a.Size * 0.45f;
                        a.Vy = -a.Vy * 0.32f;
                        a.Vx *= 0.55f;
                        a.Spin *= 0.6f;
                    }
                    else
                    {
                        a.Resting = true; a.Host = hit.Host; a.RelX = a.X - hit.Host.Left;
                        a.Y = top - a.Size * 0.45f; a.Vy = 0; a.Vx = 0; a.Spin = 0; a.RestSince = w.Time;
                    }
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
                float c = (float)Math.Cos(a.Angle), sn = (float)Math.Sin(a.Angle);
                m[0] = c; m[1] = sn; m[2] = -sn; m[3] = c;
                m[4] = a.X - area.Left - p.Cx * c + p.Cy * sn;
                m[5] = a.Y - area.Top - p.Cx * sn - p.Cy * c;
                var r = Blit.DrawAffine(s, p, m, 256, w.Sky.Light, false);
                if (!r.IsEmpty) drawn.Add(r);
            }
        }
    }

    // Scoiattolo: quando una ghianda è a terra arriva da un lato casuale del monitor, corre sulla
    // superficie che la sostiene, la raccoglie, traffica un po' con le zampe e poi se la porta via.
    class Squirrel : Sys
    {
        readonly Dictionary<string, Pixels> cache = new Dictionary<string, Pixels>();
        int state;                 // 0 fermo, 1 verso la ghianda, 2 traffica, 3 porta via
        float x, y, t, timer, cool = 6f, logT, chaseT;
        int dir;
        WinInfo host;
        Acorns.Acorn target;

        public Squirrel() { Layer = 41; }

        static float Pan(World w, float px)
        {
            float half = Math.Max(1f, w.Virt.Width * 0.5f);
            return Math.Max(-1f, Math.Min(1f, (px - (w.Virt.Left + half)) / half));
        }

        public override void Step(World w, float dt)
        {
            float S = w.S;
            var acorns = w.Get<Acorns>();
            if (state == 0)
            {
                cool -= dt;
                if (cool > 0 || acorns == null || acorns.List.Count == 0 || w.Stopping || w.Weather.Precip > 0.6f) return;
                Acorns.Acorn a = null;
                foreach (var c in acorns.List) if (c.Resting && c.Host != null && w.Time - c.RestSince > w.Rand(1.5f, 4f) * 0.5f + 1.2f) { a = c; break; }
                if (a == null) { cool = 1.5f; return; }
                var m = w.PickMonitor();
                foreach (var mm in w.Monitors) if (a.X >= mm.Left && a.X < mm.Right) { m = mm; break; }
                host = a.Host; target = a; dir = w.Chance(0.5f) ? 1 : -1;
                x = dir > 0 ? Math.Max(host.Left, m.Left) - 30 * S : Math.Min(host.Right, m.Right) + 30 * S;
                y = host.Top - w.HeightAt(host, x) - 1;
                state = 1; chaseT = 0; t = 0;
                w.Journal.Count("squirrels", 1);
                return;
            }
            if (host == null || (!host.IsGround && !w.Alive(host))) { state = 0; cool = 25f; return; }
            float speed = 175 * S;
            if (state == 1)
            {
                chaseT += dt; t += dt;
                if (target == null || acorns.List.IndexOf(target) < 0) { state = 0; cool = 20f; return; }
                if (target.Resting && target.Host != host) { state = 0; cool = 15f; return; }   // spostata altrove: tornerà
                float tx = target.X;
                dir = tx >= x ? 1 : -1;
                x += dir * speed * dt;
                if (Math.Abs(x - tx) < 12 * S && target.Resting)
                {
                    state = 2; timer = w.Rand(2.5f, 5.5f); t = 0;
                    if (w.Sound != null) w.Sound.Play("crunch", 0.2f, Pan(w, x));
                }
                else if (chaseT > 16f) { state = 0; cool = 20f; return; }   // non la trova: se ne va
            }
            else if (state == 2)
            {
                timer -= dt; t += dt;
                if (target == null || acorns.List.IndexOf(target) < 0) { state = 0; cool = 25f; return; }
                if (!target.Resting) { state = 1; chaseT = 0; return; }                        // ghianda spostata: la segue
                if (target.Host != host) { state = 0; cool = 15f; return; }
                dir = target.X >= x ? 1 : -1;
                x += (target.X + dir * 5 * S - x) * Math.Min(1f, dt * 3f);
                target.Angle = (float)Math.Sin(t * 5.5f) * 0.35f;         // la rigira tra le zampe
                if (w.Sound != null && w.Chance(dt * 0.6f)) w.Sound.Play("crunch", 0.1f, Pan(w, x));
                if (timer <= 0)
                {
                    acorns.List.Remove(target);
                    w.Journal.Count("acorns", 1);
                    if (w.Time - logT > 240) { logT = w.Time; w.Journal.Log(DateTime.Now, Loc.T("A squirrel carried off an acorn.")); }
                    state = 3; dir = -dir; t = 0;
                    if (w.Sound != null) w.Sound.Play("crunch", 0.25f, Pan(w, x));
                }
            }
            else if (state == 3)
            {
                t += dt;
                x += dir * speed * 1.2f * dt;
                float edge = dir > 0 ? host.Right + 50 * S : host.Left - 50 * S;
                if ((dir > 0 && x > edge) || (dir < 0 && x < edge)) { state = 0; target = null; cool = w.Rand(30, 90); }
                else if (t > 22f) { state = 0; target = null; cool = 25f; }
            }
            y = host.Top - w.HeightAt(host, x) - 1;
        }

        // frame: 0 corsa A, 1 corsa B, 2 con ghianda in bocca, 3 seduto che traffica con la ghianda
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
                    float sit = frame == 3 ? -0.12f : 0f;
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
                        g.FillEllipse(br, -0.28f, -0.22f + bounce + sit, 0.56f, 0.44f - sit);
                    using (var br = new SolidBrush(belly))
                        g.FillEllipse(br, 0.0f, -0.02f + bounce + sit, 0.26f, 0.28f);
                    // head
                    using (var br = new SolidBrush(fur))
                        g.FillEllipse(br, 0.16f, -0.42f + bounce + sit, 0.34f, 0.32f);
                    using (var br = new SolidBrush(fur)) g.FillPolygon(br, new[] { new PointF(0.24f, -0.44f + bounce + sit), new PointF(0.28f, -0.58f + bounce + sit), new PointF(0.34f, -0.44f + bounce + sit) });
                    using (var br = new SolidBrush(Color.FromArgb(255, 20, 16, 12))) g.FillEllipse(br, 0.40f, -0.34f + bounce + sit, 0.05f, 0.05f);
                    using (var br = new SolidBrush(dark)) g.FillEllipse(br, 0.47f, -0.30f + bounce + sit, 0.045f, 0.04f);
                    // paws / legs
                    using (var pen = new Pen(furD, 0.05f))
                    {
                        pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                        float sw = frame == 1 ? 0.04f : -0.04f;
                        if (frame == 3)
                        {
                            // zampe anteriori tese verso la ghianda
                            float wig = (float)Math.Sin(frame * 1.0) * 0.01f;
                            g.DrawLine(pen, 0.2f, 0.02f, 0.4f, 0.1f + wig);
                            g.DrawLine(pen, 0.18f, 0.12f, 0.38f, 0.2f - wig);
                            g.DrawLine(pen, -0.12f, 0.2f, -0.02f, 0.3f);
                        }
                        else
                        {
                            g.DrawLine(pen, 0.1f, 0.2f + bounce, 0.18f + sw, 0.32f);
                            g.DrawLine(pen, -0.1f, 0.2f + bounce, -0.14f - sw, 0.32f);
                        }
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
            if (state == 0) return;
            float size = 26 * w.S;
            int frame = state == 2 ? 3 : state == 3 ? 2 : ((int)(t * 9) % 2);
            var p = Sprite(frame, size);
            float sx = dir >= 0 ? 1f : -1f;
            var m = new float[6];
            m[0] = sx; m[1] = 0; m[2] = 0; m[3] = 1;
            m[4] = x - area.Left - p.Cx * sx;
            m[5] = y - area.Top - p.Cy;
            var r = Blit.DrawAffine(s, p, m, 256, w.Sky.Light, false);
            if (!r.IsEmpty) drawn.Add(r);
        }

        public override bool Quiet { get { return state == 0; } }
    }
}
