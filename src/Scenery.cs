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

    // Nuvole semitrasparenti in alto: non compaiono né spariscono nel mezzo — entrano ed escono
    // dai bordi del monitor, trascinate dal vento e dalla velocità del tempo; col cambio del meteo
    // ne arrivano altre o le eccedenti scivolano via.
    class Clouds : Sys
    {
        class Cloud { public float X, Y, Speed, Alpha; public int Variant, Mon; public bool Leaving; }
        readonly List<Cloud> clouds = new List<Cloud>();
        readonly Dictionary<string, Pixels> cache = new Dictionary<string, Pixels>();
        int lastMonCount = -1;
        float spawnT;
        float fade = 1f;          // 1 = normali, scende a 0 durante la chiusura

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
            if (w.Stopping)
            {
                // chiusura: nessuna nuvola nuova, tutte sfumano fino a sparire del tutto
                fade = Math.Max(0f, fade - dt / 2.5f);
                foreach (var c in clouds) c.Leaving = true;
            }
            else fade = 1f;
            int want = w.Stopping ? 0 : Target(w) * mons.Count;
            int active = 0, leaving = 0;
            foreach (var c in clouds) { if (c.Leaving) leaving++; else active++; }
            if (active > want)
            {
                // le eccedenti salpano: escono dal bordo e vengono tolte solo quando sono fuori vista
                int excess = active - want;
                foreach (var c in clouds) { if (excess <= 0) break; if (!c.Leaving) { c.Leaving = true; excess--; } }
            }
            spawnT -= dt;
            if (!w.Stopping && active < want && spawnT <= 0)
            {
                spawnT = w.Rand(1.2f, 2.6f);
                int mi = 0, best = int.MaxValue;
                for (int i = 0; i < mons.Count; i++)
                {
                    int n = 0;
                    foreach (var c in clouds) if (c.Mon == i) n++;
                    if (n < best) { best = n; mi = i; }
                }
                var m = mons[mi];
                int v = w.Rng.Next(4);
                var sp = Sprite(v);
                bool fromLeft = w.Wind >= 0;
                var cl = new Cloud
                {
                    Variant = v, Mon = mi, Speed = w.Rand(0.6f, 1.25f), Alpha = 0f,
                    Y = m.Top + w.Rand(0.02f, 0.2f) * m.Height,
                    X = fromLeft ? m.Left - sp.W * 0.55f : m.Right + sp.W * 0.55f
                };
                clouds.Add(cl);
            }
            for (int i = clouds.Count - 1; i >= 0; i--)
            {
                var c = clouds[i];
                if (c.Mon >= mons.Count) { clouds.RemoveAt(i); continue; }
                var m = mons[c.Mon];
                var sp = Sprite(c.Variant);
                float vx = w.Wind * 0.22f * c.Speed;
                if (Math.Abs(vx) < 2 * w.S) vx = 2 * w.S;
                if (c.Leaving) vx += Math.Sign(vx) * 55 * w.S;
                c.X += vx * dt;
                if (c.Alpha < 1f) c.Alpha = Math.Min(1f, c.Alpha + dt / 3f);   // entra sfumando
                float half = sp.W * 0.55f;
                if (c.Leaving)
                {
                    if (c.X > m.Right + half || c.X < m.Left - half) clouds.RemoveAt(i);
                }
                else
                {
                    // rientra dal lato opposto solo fuori dallo schermo
                    if (c.X > m.Right + half) c.X = m.Left - half;
                    else if (c.X < m.Left - half) c.X = m.Right + half;
                }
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
            if (fade <= 0f) return;
            Light l;
            uint a;
            if (k == WeatherKind.Storm) { l = Light.From(0.42f, 0.44f, 0.50f); a = 170u; }
            else if (k == WeatherKind.Rain || k == WeatherKind.Blizzard || k == WeatherKind.Snow) { l = Light.From(0.70f, 0.72f, 0.76f); a = 150u; }
            else { l = w.Sky.Light; a = w.Sky.IsNight ? 70u : 100u; }
            a = (uint)(a * fade);
            if (a == 0) return;
            foreach (var c in clouds)
            {
                if (c.Mon >= mons.Count) continue;
                var sp = Sprite(c.Variant);
                int dx = (int)Math.Round(c.X - area.Left - sp.Cx);
                int dy = (int)Math.Round(c.Y - area.Top - sp.Cy);
                uint ca = (uint)(a * c.Alpha);
                if (ca == 0) continue;
                var r = Blit.DrawClippedSpan(s, sp, dx, dy, ca, l, hidden);
                if (!r.IsEmpty) drawn.Add(r);
            }
        }

        public override bool Quiet { get { return fade <= 0f; } }
    }

    // Una ghianda alla volta, in un punto casuale dello schermo: cade dall'alto, rimbalza, si ferma.
    // Il mouse la può spostare come le foglie (calcio, vento del mouse, finestre che la investono).
    class Acorns : Sys
    {
        public class Acorn
        {
            public float X, Y, Prev, Vy, Vx, Angle, Spin, Size, RestSince, RestAngle;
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
                    nextT = w.Rand(22f, 65f);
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
                        // si appoggia di fianco, coricata su un lato (non in piedi)
                        a.Angle = a.RestAngle = (w.Chance(0.5f) ? 1f : -1f) * ((float)Math.PI / 2 + w.Rand(-0.22f, 0.22f));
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

    // Scoiattolo: quando una ghianda si posa arriva da un lato casuale del monitor, corre a balzi
    // sulla superficie che la sostiene, la raccoglie, traffica un po' con le zampe e se la porta via.
    class Squirrel : Sys
    {
        readonly Dictionary<string, Pixels> cache = new Dictionary<string, Pixels>();
        int state;                 // 0 fermo, 1 verso la ghianda, 2 traffica, 3 porta via
        float x, y, vx, t, timer, cool = 4f, logT, chaseT;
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
                foreach (var c in acorns.List) if (c.Resting && c.Host != null && w.Time - c.RestSince > 1.2f) { a = c; break; }
                if (a == null) { cool = 0.8f; return; }
                var m = w.PickMonitor();
                foreach (var mm in w.Monitors) if (a.X >= mm.Left && a.X < mm.Right) { m = mm; break; }
                host = a.Host; target = a; dir = w.Chance(0.5f) ? 1 : -1;
                x = dir > 0 ? Math.Max(host.Left, m.Left) - 30 * S : Math.Min(host.Right, m.Right) + 30 * S;
                y = host.Top - w.HeightAt(host, x) - 1;
                vx = dir * 140 * S; state = 1; chaseT = 0; t = 0;
                w.Journal.Count("squirrels", 1);
                return;
            }
            if (host == null || (!host.IsGround && !w.Alive(host))) { state = 0; cool = 20f; return; }
            float maxSpeed = 190 * S;
            if (state == 1)
            {
                chaseT += dt; t += dt;
                if (target == null || acorns.List.IndexOf(target) < 0) { state = 0; cool = 15f; return; }
                if (target.Resting && target.Host != host) { state = 0; cool = 10f; return; }   // spostata altrove
                float tx = target.X;
                if (Math.Abs(tx - x) > 5 * S) dir = tx >= x ? 1 : -1;
                float want = dir * maxSpeed * (Math.Abs(tx - x) < 60 * S ? 0.45f : 1f);
                vx += (want - vx) * Math.Min(1f, dt * 7f);
                x += vx * dt;
                if (Math.Abs(x - tx) < 14 * S && target.Resting)
                {
                    state = 2; timer = w.Rand(2.6f, 5.5f); t = 0; vx = 0;
                    dir = tx >= x ? 1 : -1;      // resta girato verso la ghianda, senza rigirarsi
                    if (w.Sound != null) w.Sound.Play("crunch", 0.2f, Pan(w, x));
                }
                else if (chaseT > 16f) { state = 0; cool = 12f; return; }
            }
            else if (state == 2)
            {
                timer -= dt; t += dt;
                if (target == null || acorns.List.IndexOf(target) < 0) { state = 0; cool = 20f; return; }
                if (!target.Resting) { state = 1; chaseT = 0; return; }
                if (target.Host != host) { state = 0; cool = 10f; return; }
                float want = target.X - dir * 9 * S;      // fermo di fianco, girato verso la ghianda
                vx += ((want - x) * 6f - vx) * Math.Min(1f, dt * 8f);
                x += vx * dt;
                target.Angle = target.RestAngle + (float)Math.Sin(t * 5.5f) * 0.35f;   // la rigira tra le zampe
                if (w.Sound != null && w.Chance(dt * 0.6f)) w.Sound.Play("crunch", 0.1f, Pan(w, x));
                if (timer <= 0)
                {
                    acorns.List.Remove(target);
                    w.Journal.Count("acorns", 1);
                    if (w.Time - logT > 240) { logT = w.Time; w.Journal.Log(DateTime.Now, Loc.T("A squirrel carried off an acorn.")); }
                    state = 3; dir = -dir; t = 0; vx = dir * 80 * S;
                    if (w.Sound != null) w.Sound.Play("crunch", 0.25f, Pan(w, x));
                }
            }
            else if (state == 3)
            {
                t += dt;
                float want = dir * maxSpeed * 1.15f;
                vx += (want - vx) * Math.Min(1f, dt * 5f);
                x += vx * dt;
                float edge = dir > 0 ? host.Right + 60 * S : host.Left - 60 * S;
                if ((dir > 0 && x > edge) || (dir < 0 && x < edge)) { state = 0; target = null; cool = w.Rand(18, 50); }
                else if (t > 22f) { state = 0; target = null; cool = 15f; }
            }
            y = host.Top - w.HeightAt(host, x) - 1;
        }

        // frames: 0..3 corsa (4 fasi), 4..5 seduto che traffica (2 fasi), 6..7 corsa con ghianda in bocca
        Pixels Sprite(int frame, float size)
        {
            string key = "sq2:" + frame + ":" + (int)size;
            Pixels p;
            if (cache.TryGetValue(key, out p)) return p;
            int half = (int)Math.Ceiling(size * 1.25f) + 2;
            using (var b = new Bitmap(half * 2, half * 2, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(b))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TranslateTransform(half, half);
                    g.ScaleTransform(size, size);
                    bool sit = frame == 4 || frame == 5;
                    bool carry = frame >= 6;
                    int runFrame = carry ? frame - 6 : (sit ? 0 : frame);
                    float ph = runFrame / 4f * (float)Math.PI * 2;
                    Color back = LeafLook.Hex("C86A2A"), mid = LeafLook.Hex("A9541F"), deep = LeafLook.Hex("7A3C16");
                    Color belly = LeafLook.Hex("F4E4C6"), tailTip = LeafLook.Hex("E9A44E"), dark = LeafLook.Hex("2A1E14");

                    // ---- coda a piuma (bezier) che si arriccia dietro la schiena
                    float lift = sit ? -0.06f : (float)Math.Sin(ph) * 0.06f;
                    float rootX = sit ? -0.18f : -0.16f, rootY = sit ? 0.22f : 0.10f;
                    using (var path = new GraphicsPath())
                    {
                        path.AddBezier(rootX, rootY, -0.62f, rootY + 0.24f, -0.96f, 0.02f, -0.86f, -0.34f + lift);
                        path.AddBezier(-0.86f, -0.34f + lift, -0.80f, -0.66f + lift, -0.50f, -0.82f + lift, -0.34f, -0.60f + lift);
                        path.AddBezier(-0.34f, -0.60f + lift, -0.28f, -0.44f + lift, -0.40f, -0.28f + lift, -0.50f, -0.16f + lift);
                        path.AddBezier(-0.50f, -0.16f + lift, -0.42f, 0.00f + lift, -0.30f, 0.08f, rootX, rootY);
                        path.CloseFigure();
                        using (var br = new LinearGradientBrush(new PointF(rootX, rootY + 0.1f), new PointF(-0.85f, -0.78f + lift), deep, tailTip))
                            g.FillPath(br, path);
                    }
                    // riflesso chiaro e pelo sulla piuma
                    using (var pen = new Pen(Color.FromArgb(130, 255, 228, 174), 0.05f))
                    {
                        pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                        g.DrawBezier(pen, -0.42f, 0.02f, -0.72f, -0.10f, -0.80f, -0.42f + lift, -0.58f, -0.64f + lift);
                    }
                    using (var pen = new Pen(Color.FromArgb(110, 92, 48, 22), 0.022f))
                    {
                        pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                        g.DrawBezier(pen, -0.58f, 0.06f, -0.78f, -0.06f, -0.88f, -0.28f + lift, -0.82f, -0.46f + lift);
                        g.DrawBezier(pen, -0.46f, 0.10f, -0.66f, 0.02f, -0.78f, -0.16f + lift, -0.74f, -0.34f + lift);
                    }

                    float bodyY, hx, hy;
                    if (sit)
                    {
                        // seduto: corpo eretto, coscia grande, testa alta
                        bodyY = 0.06f;
                        using (var br = new LinearGradientBrush(new PointF(0, -0.25f), new PointF(0, 0.4f), back, deep))
                            g.FillEllipse(br, -0.20f, -0.24f, 0.42f, 0.58f);
                        using (var br = new SolidBrush(belly))
                            g.FillEllipse(br, 0.02f, -0.08f, 0.22f, 0.34f);
                        using (var br = new LinearGradientBrush(new PointF(-0.1f, 0.2f), new PointF(0.2f, 0.5f), back, deep))
                            g.FillEllipse(br, -0.10f, 0.20f, 0.38f, 0.26f);
                        using (var br = new SolidBrush(mid))
                            g.FillEllipse(br, 0.10f, 0.38f, 0.28f, 0.085f);
                        hx = 0.14f; hy = -0.36f;
                        // zampe anteriori verso la ghianda, che si alternano
                        using (var pen = new Pen(mid, 0.08f))
                        {
                            pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                            float pw = frame == 4 ? 0.0f : 0.035f;
                            g.DrawLine(pen, 0.14f, -0.06f, 0.40f, 0.02f + pw);
                            g.DrawLine(pen, 0.10f, 0.04f, 0.36f, 0.16f - pw);
                            using (var br = new SolidBrush(deep))
                            {
                                g.FillEllipse(br, 0.36f, -0.02f + pw, 0.09f, 0.07f);
                                g.FillEllipse(br, 0.32f, 0.12f - pw, 0.09f, 0.07f);
                            }
                        }
                    }
                    else
                    {
                        // in corsa: corpo allungato che oscilla, coscia e piede in movimento
                        bodyY = 0.02f + (float)Math.Sin(ph * 2) * 0.03f;
                        using (var br = new LinearGradientBrush(new PointF(0, bodyY - 0.3f), new PointF(0, bodyY + 0.3f), back, deep))
                            g.FillEllipse(br, -0.34f, bodyY - 0.24f, 0.68f, 0.46f);
                        using (var br = new SolidBrush(belly))
                            g.FillEllipse(br, 0.06f, bodyY + 0.04f, 0.24f, 0.19f);
                        float legA = (float)Math.Sin(ph) * 0.14f;
                        using (var br = new LinearGradientBrush(new PointF(-0.1f, 0.1f), new PointF(0.15f, 0.4f), back, deep))
                            g.FillEllipse(br, -0.16f, bodyY + 0.04f, 0.36f, 0.25f);
                        using (var br = new SolidBrush(mid))
                            g.FillEllipse(br, 0.04f + legA, bodyY + 0.23f, 0.30f, 0.085f);
                        hx = 0.32f; hy = -0.24f + bodyY;
                        // zampe anteriori a passo alterno
                        using (var pen = new Pen(mid, 0.075f))
                        {
                            pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                            float sw = (float)Math.Sin(ph) * 0.11f;
                            g.DrawLine(pen, 0.16f, bodyY + 0.08f, 0.30f + sw, bodyY + 0.25f);
                            g.DrawLine(pen, 0.10f, bodyY + 0.10f, 0.22f - sw, bodyY + 0.27f);
                        }
                    }

                    // ---- testa (comune): muso, guancia chiara, orecchie col ciuffo, occhio, naso, baffi
                    using (var br = new LinearGradientBrush(new PointF(hx, hy - 0.2f), new PointF(hx + 0.1f, hy + 0.2f), back, mid))
                        g.FillEllipse(br, hx - 0.17f, hy - 0.155f, 0.35f, 0.31f);
                    using (var br = new SolidBrush(belly))
                        g.FillEllipse(br, hx + 0.03f, hy - 0.01f, 0.20f, 0.16f);
                    using (var br = new SolidBrush(mid))
                    {
                        g.FillPolygon(br, new[] { new PointF(hx - 0.10f, hy - 0.12f), new PointF(hx - 0.08f, hy - 0.34f), new PointF(hx + 0.0f, hy - 0.14f) });
                        g.FillPolygon(br, new[] { new PointF(hx + 0.01f, hy - 0.14f), new PointF(hx + 0.07f, hy - 0.33f), new PointF(hx + 0.12f, hy - 0.12f) });
                    }
                    // ciuffi delle orecchie
                    using (var pen = new Pen(deep, 0.03f))
                    {
                        pen.StartCap = LineCap.Round;
                        g.DrawLine(pen, hx - 0.08f, hy - 0.33f, hx - 0.09f, hy - 0.42f);
                        g.DrawLine(pen, hx + 0.07f, hy - 0.32f, hx + 0.08f, hy - 0.41f);
                    }
                    using (var br = new SolidBrush(dark)) g.FillEllipse(br, hx + 0.08f, hy - 0.08f, 0.065f, 0.068f);
                    using (var br = new SolidBrush(Color.FromArgb(255, 255, 255, 255))) g.FillEllipse(br, hx + 0.10f, hy - 0.062f, 0.024f, 0.024f);
                    using (var br = new SolidBrush(dark)) g.FillEllipse(br, hx + 0.20f, hy - 0.02f, 0.05f, 0.045f);
                    using (var pen = new Pen(deep, 0.018f))
                    {
                        pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                        g.DrawBezier(pen, hx + 0.17f, hy + 0.05f, hx + 0.21f, hy + 0.085f, hx + 0.25f, hy + 0.085f, hx + 0.28f, hy + 0.06f);   // bocca
                        g.DrawLine(pen, hx + 0.21f, hy + 0.03f, hx + 0.34f, hy + 0.06f);
                        g.DrawLine(pen, hx + 0.21f, hy + 0.035f, hx + 0.33f, hy + 0.11f);
                    }
                    if (carry)
                    {
                        using (var br = new SolidBrush(LeafLook.Hex("C98A3E"))) g.FillEllipse(br, hx + 0.25f, hy + 0.02f, 0.16f, 0.18f);
                        using (var br = new SolidBrush(LeafLook.Hex("6B4A26"))) g.FillEllipse(br, hx + 0.24f, hy - 0.025f, 0.18f, 0.08f);
                        using (var pen = new Pen(LeafLook.Hex("5A3E20"), 0.025f)) { pen.StartCap = LineCap.Round; g.DrawLine(pen, hx + 0.33f, hy - 0.01f, hx + 0.35f, hy - 0.08f); }
                    }
                }
                p = Pixels.From(b, half, half + size * 0.30f);
            }
            cache[key] = p;
            return p;
        }

        public override void Paint(Surface s, World w, Rectangle area, List<Rectangle> drawn)
        {
            if (state == 0) return;
            float size = 23 * w.S;
            int frame;
            if (state == 2) frame = ((int)(t * 2.2f) % 2) == 0 ? 4 : 5;
            else if (state == 3) frame = 6 + ((int)(t * 11) % 2);
            else frame = ((int)(t * 13) % 4 + 4) % 4;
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
