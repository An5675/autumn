using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Autumn
{
    // Gufo notturno: si posa sull'angolo (sinistro o destro) di una finestra a caso; se lo avvicini
    // col mouse vola su un altro angolo di un'altra finestra, con il suo verso. Di giorno non c'e'.
    class Owl : Sys
    {
        readonly Dictionary<string, Pixels> cache = new Dictionary<string, Pixels>();
        int state;               // 0 assente, 1 posato, 2 in volo
        WinInfo host; int corner;
        float x, y, t;
        float flyT, flyDur, fromX, fromY, toX, toY;
        WinInfo toHost; int toCorner;
        float hootT, arriveT, spawnT = 20f, cool;
        bool tonight, wasNight;
        int chases;

        public Owl() { Layer = 45; }

        bool Night(World w)
        {
            var sky = w.Sky;
            bool season = sky.Season == Season.Autumn || sky.Season == Season.Winter;
            return season && sky.IsNight && w.Weather.Precip < 0.25f && w.Weather.Storminess < 0.4f && !w.Stopping;
        }

        static float Pan(World w, float px)
        {
            float half = Math.Max(1f, w.Virt.Width * 0.5f);
            return Math.Max(-1f, Math.Min(1f, (px - (w.Virt.Left + half)) / half));
        }

        bool PickCorner(World w, float avoidX, float avoidY, out WinInfo h, out int c, out float cx, out float cy)
        {
            var cands = new List<WinInfo>();
            foreach (var win in w.Wins)
            {
                if (win.IsGround || win.IsTaskbar) continue;
                if (win.Right - win.Left < 120 * w.S || win.Bottom - win.Top < 90 * w.S) continue;
                // l'angolo in alto deve stare dentro lo schermo (il gufo ci sta sopra, alto ~48 px)
                bool ok = false;
                foreach (var m in w.Monitors)
                {
                    if (win.Left >= m.Left && win.Right <= m.Right && win.Top >= m.Top + 80 * w.S && win.Top < m.Bottom - 120 * w.S && win.Top > m.Top) { ok = true; break; }
                }
                if (ok) cands.Add(win);
            }
            for (int tries = 0; tries < 14 && cands.Count > 0; tries++)
            {
                var win = cands[w.Rng.Next(cands.Count)];
                int k = w.Rng.Next(2);
                float px = k == 0 ? win.Left + 8 * w.S : win.Right - 8 * w.S;
                float py = win.Top - 1;
                float ax = px - avoidX, ay = py - avoidY;
                if (avoidX > -1e6f && ax * ax + ay * ay < (320 * w.S) * (320 * w.S)) continue;
                h = win; c = k; cx = px; cy = py;
                return true;
            }
            h = null; c = 0; cx = 0; cy = 0; return false;
        }

        public override void Step(World w, float dt)
        {
            float S = w.S;
            bool night = Night(w);
            if (night && !wasNight) { tonight = w.Chance(0.85f); spawnT = w.Rand(6f, 45f); chases = 0; }
            wasNight = night;
            if (!night) { state = 0; return; }
            if (state == 0)
            {
                if (!tonight) return;
                spawnT -= dt; cool -= dt;
                if (spawnT <= 0 && cool <= 0)
                {
                    WinInfo h; int c; float cx, cy;
                    if (PickCorner(w, -1e6f, -1e6f, out h, out c, out cx, out cy))
                    {
                        host = h; corner = c; x = cx; y = cy; state = 1; t = 0; arriveT = 0; hootT = w.Rand(6f, 20f);
                        if (w.Sound != null) w.Sound.Play("owl", 0.45f, Pan(w, x));
                    }
                    else spawnT = 5f;
                }
                return;
            }
            if (state == 1)
            {
                t += dt; arriveT += dt;
                if (host == null || (!host.IsGround && !w.Alive(host)) || host.IsTaskbar) { state = 0; spawnT = w.Rand(20, 60); return; }
                float hx = corner == 0 ? host.Left + 8 * S : host.Right - 8 * S;
                float hy = host.Top - 1;
                bool moved = Math.Abs(hx - x) > 40 * S || Math.Abs(hy - y) > 40 * S;
                float dx = w.CurX - x, dy = w.CurY - y;
                bool chased = w.HaveCursor && arriveT > 0.8f && dx * dx + dy * dy < (85 * S) * (85 * S);
                if (moved || chased)
                {
                    if (chased && w.Sound != null) w.Sound.Play("owl", 0.5f, Pan(w, x));
                    if (chased) { w.Journal.Count("owls", 1); chases++; }
                    if (chases > 4 || !PickCorner(w, x, y, out toHost, out toCorner, out toX, out toY))
                    {
                        state = 0; spawnT = w.Rand(90, 240); tonight = false;
                        if (w.Sound != null) w.Sound.Play("whoosh", 0.22f, Pan(w, x));
                        return;
                    }
                    fromX = x; fromY = y;
                    float dist = (float)Math.Sqrt((toX - fromX) * (toX - fromX) + (toY - fromY) * (toY - fromY));
                    flyDur = Math.Max(0.6f, dist / (520 * S) + 0.35f);
                    flyT = 0; state = 2; t = 0;
                    if (w.Sound != null) w.Sound.Play("whoosh", 0.32f, Pan(w, x));
                }
                else
                {
                    x = hx; y = hy;   // segue piano la finestra se la sposti
                    hootT -= dt;
                    if (hootT <= 0)
                    {
                        hootT = w.Rand(16f, 50f);
                        if (w.Sound != null) w.Sound.Play("owl", 0.4f, Pan(w, x));
                    }
                }
                return;
            }
            if (state == 2)
            {
                flyT += dt; t += dt;
                float u = Math.Min(1f, flyT / flyDur);
                x = fromX + (toX - fromX) * u;
                y = fromY + (toY - fromY) * u - (float)Math.Sin(Math.PI * u) * 90 * S;
                if (u >= 1f)
                {
                    host = toHost; corner = toCorner; x = toX; y = toY; state = 1; arriveT = 0; hootT = w.Rand(5f, 16f);
                    if (w.Sound != null) w.Sound.Play("owl", 0.4f, Pan(w, x));
                }
            }
        }

        // frames: 0 posato (occhi aperti), 1 posato (occhi chiusi), 2/3 in volo (ali su/giu)
        Pixels Sprite(int frame, float S)
        {
            bool fly = frame >= 2;
            int pw = (int)Math.Ceiling((fly ? 56 : 42) * S), ph = (int)Math.Ceiling((fly ? 46 : 48) * S);
            string key = "owl" + frame + ":" + pw + "x" + ph;
            Pixels p;
            if (cache.TryGetValue(key, out p)) return p;
            using (var b = new Bitmap(pw, ph, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(b))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(pw, ph);
                    Color brownA = LeafLook.Hex("9A7850"), brownB = LeafLook.Hex("5E4226"), dark = LeafLook.Hex("33240F");
                    Color belly = LeafLook.Hex("E2CFA8"), eye = LeafLook.Hex("F2C230"), beak = LeafLook.Hex("E08A28");
                    if (!fly)
                    {
                        // ali chiuse ai lati del corpo
                        using (var br = new LinearGradientBrush(new PointF(0, 0.3f), new PointF(0, 0.9f), brownA, brownB))
                            g.FillEllipse(br, 0.16f, 0.36f, 0.68f, 0.60f);
                        // pancia chiara con striature
                        using (var br = new SolidBrush(belly)) g.FillEllipse(br, 0.30f, 0.52f, 0.40f, 0.36f);
                        using (var pen = new Pen(Color.FromArgb(120, 90, 66, 34), 0.015f))
                            for (int i = 0; i < 4; i++) g.DrawLine(pen, 0.36f, 0.59f + i * 0.07f, 0.44f, 0.63f + i * 0.07f);
                        // ciuffi delle orecchie
                        using (var br = new SolidBrush(brownB))
                        {
                            g.FillPolygon(br, new[] { new PointF(0.26f, 0.20f), new PointF(0.24f, 0.04f), new PointF(0.40f, 0.14f) });
                            g.FillPolygon(br, new[] { new PointF(0.74f, 0.20f), new PointF(0.76f, 0.04f), new PointF(0.60f, 0.14f) });
                        }
                        // testa
                        using (var br = new LinearGradientBrush(new PointF(0.5f, 0.1f), new PointF(0.5f, 0.5f), brownA, brownB))
                            g.FillEllipse(br, 0.17f, 0.10f, 0.66f, 0.46f);
                        // disco facciale
                        using (var br = new SolidBrush(LeafLook.Hex("D8C49C"))) g.FillEllipse(br, 0.25f, 0.15f, 0.50f, 0.36f);
                        // occhi grandi gialli
                        using (var br = new SolidBrush(dark)) { g.FillEllipse(br, 0.29f, 0.20f, 0.19f, 0.19f); g.FillEllipse(br, 0.52f, 0.20f, 0.19f, 0.19f); }
                        using (var br = new SolidBrush(eye)) { g.FillEllipse(br, 0.315f, 0.225f, 0.14f, 0.14f); g.FillEllipse(br, 0.545f, 0.225f, 0.14f, 0.14f); }
                        if (frame == 0)
                        {
                            using (var br = new SolidBrush(Color.FromArgb(255, 18, 14, 10))) { g.FillEllipse(br, 0.355f, 0.27f, 0.07f, 0.07f); g.FillEllipse(br, 0.585f, 0.27f, 0.07f, 0.07f); }
                            using (var br = new SolidBrush(Color.FromArgb(230, 255, 255, 255))) { g.FillEllipse(br, 0.37f, 0.28f, 0.022f, 0.022f); g.FillEllipse(br, 0.60f, 0.28f, 0.022f, 0.022f); }
                        }
                        else
                        {
                            // palpebre chiuse
                            using (var pen = new Pen(dark, 0.03f))
                            {
                                pen.StartCap = LineCap.Round;
                                g.DrawLine(pen, 0.325f, 0.30f, 0.455f, 0.30f);
                                g.DrawLine(pen, 0.555f, 0.30f, 0.685f, 0.30f);
                            }
                        }
                        // becco
                        using (var br = new SolidBrush(beak)) g.FillPolygon(br, new[] { new PointF(0.46f, 0.38f), new PointF(0.54f, 0.38f), new PointF(0.50f, 0.47f) });
                        // artigli sul bordo
                        using (var pen = new Pen(dark, 0.025f))
                        {
                            pen.StartCap = LineCap.Round;
                            g.DrawLine(pen, 0.36f, 0.93f, 0.36f, 0.99f); g.DrawLine(pen, 0.42f, 0.94f, 0.42f, 0.99f);
                            g.DrawLine(pen, 0.58f, 0.94f, 0.58f, 0.99f); g.DrawLine(pen, 0.64f, 0.93f, 0.64f, 0.99f);
                        }
                    }
                    else
                    {
                        bool up = frame == 2;
                        // ali spiegate
                        using (var br = new LinearGradientBrush(new PointF(0, 0.2f), new PointF(0, 0.8f), brownA, brownB))
                        {
                            if (up)
                            {
                                g.FillPolygon(br, new[] { new PointF(0.48f, 0.52f), new PointF(0.06f, 0.06f), new PointF(0.34f, 0.14f), new PointF(0.50f, 0.42f) });
                                g.FillPolygon(br, new[] { new PointF(0.52f, 0.52f), new PointF(0.94f, 0.06f), new PointF(0.66f, 0.14f), new PointF(0.50f, 0.42f) });
                            }
                            else
                            {
                                g.FillPolygon(br, new[] { new PointF(0.46f, 0.52f), new PointF(0.08f, 0.90f), new PointF(0.30f, 0.80f), new PointF(0.48f, 0.60f) });
                                g.FillPolygon(br, new[] { new PointF(0.54f, 0.52f), new PointF(0.92f, 0.90f), new PointF(0.70f, 0.80f), new PointF(0.52f, 0.60f) });
                            }
                        }
                        // corpo
                        using (var br = new LinearGradientBrush(new PointF(0.5f, 0.3f), new PointF(0.5f, 0.9f), brownA, brownB))
                            g.FillEllipse(br, 0.36f, 0.34f, 0.28f, 0.52f);
                        using (var br = new SolidBrush(belly)) g.FillEllipse(br, 0.42f, 0.50f, 0.16f, 0.30f);
                        // testa con orecchie
                        using (var br = new SolidBrush(brownB))
                        {
                            g.FillPolygon(br, new[] { new PointF(0.38f, 0.36f), new PointF(0.36f, 0.24f), new PointF(0.46f, 0.30f) });
                            g.FillPolygon(br, new[] { new PointF(0.62f, 0.36f), new PointF(0.64f, 0.24f), new PointF(0.54f, 0.30f) });
                        }
                        using (var br = new SolidBrush(brownA)) g.FillEllipse(br, 0.37f, 0.26f, 0.26f, 0.24f);
                        using (var br = new SolidBrush(LeafLook.Hex("D8C49C"))) g.FillEllipse(br, 0.40f, 0.29f, 0.20f, 0.17f);
                        using (var br = new SolidBrush(eye)) { g.FillEllipse(br, 0.415f, 0.325f, 0.065f, 0.065f); g.FillEllipse(br, 0.525f, 0.325f, 0.065f, 0.065f); }
                        using (var br = new SolidBrush(dark)) { g.FillEllipse(br, 0.435f, 0.345f, 0.028f, 0.028f); g.FillEllipse(br, 0.545f, 0.345f, 0.028f, 0.028f); }
                        using (var br = new SolidBrush(beak)) g.FillPolygon(br, new[] { new PointF(0.485f, 0.39f), new PointF(0.515f, 0.39f), new PointF(0.5f, 0.45f) });
                    }
                }
                p = Pixels.From(b, pw / 2f, ph - 2f);
            }
            cache[key] = p;
            return p;
        }

        public override void Paint(Surface s, World w, Rectangle area, List<Rectangle> drawn)
        {
            if (state == 0) return;
            float S = w.S;
            int frame;
            if (state == 2) frame = 2 + (((int)(t * 9f)) & 1);
            else frame = ((int)(t * 0.35f) % 5 == 0) ? 1 : 0;      // ogni tanto chiude gli occhi
            var p = Sprite(frame, S);
            int dx = (int)Math.Round(x - area.Left - p.Cx);
            int dy = (int)Math.Round(y - area.Top - p.Cy);
            // di notte la luce e' bassissima: il gufo va schiarito per restare visibile
            var l = w.Sky.Light;
            l = Light.From(Math.Max(l.R, 0.78f), Math.Max(l.G, 0.82f), Math.Max(l.B, 0.92f));
            var r = Blit.Draw(s, p, dx, dy, 256, l);
            if (!r.IsEmpty) drawn.Add(r);
        }

        public override bool Quiet { get { return true; } }
    }
}
