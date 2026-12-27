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
        Rectangle mon;          // monitor dell'angolo attuale
        float minY;             // l'angolo non scende sopra questo (il gufo deve restare in schermo)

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

        static bool MonitorOf(World w, WinInfo win, out Rectangle m)
        {
            foreach (var mm in w.Monitors)
                if (win.Left >= mm.Left && win.Left < mm.Right && win.Top >= mm.Top - 8 && win.Top < mm.Bottom) { m = mm; return true; }
            m = new Rectangle();
            return false;
        }

        bool PickCorner(World w, float avoidX, float avoidY, out WinInfo h, out int c, out float cx, out float cy, out Rectangle outMon)
        {
            h = null; c = 0; cx = 0; cy = 0; outMon = new Rectangle();
            var cands = new List<WinInfo>();
            foreach (var win in w.Wins)
            {
                if (win.IsGround || win.IsTaskbar) continue;
                if (win.Right - win.Left < 120 * w.S || win.Bottom - win.Top < 90 * w.S) continue;
                Rectangle m;
                if (!MonitorOf(w, win, out m)) continue;
                if (win.Top < m.Top - 4 || win.Top > m.Bottom - 120 * w.S) continue;
                cands.Add(win);
            }
            for (int tries = 0; tries < 16 && cands.Count > 0; tries++)
            {
                var win = cands[w.Rng.Next(cands.Count)];
                Rectangle m; MonitorOf(w, win, out m);
                int k = w.Rng.Next(2);
                // angolo sinistro o destro, tenuto dentro il monitor (anche per finestre massimizzate
                // o a cavallo dei due schermi) e abbastanza in basso da tenere il gufo in vista
                float px = k == 0 ? win.Left + 8 * w.S : win.Right - 8 * w.S;
                px = Math.Max(m.Left + 16 * w.S, Math.Min(m.Right - 16 * w.S, px));
                float py = Math.Max(win.Top, m.Top + 50 * w.S) - 1;
                float ax = px - avoidX, ay = py - avoidY;
                if (avoidX > -1e6f && ax * ax + ay * ay < (300 * w.S) * (300 * w.S)) continue;
                h = win; c = k; cx = px; cy = py; outMon = m;
                return true;
            }
            return false;
        }

        public override void Step(World w, float dt)
        {
            float S = w.S;
            bool night = Night(w);
            if (night && !wasNight) { tonight = w.Chance(0.9f); spawnT = w.Rand(5f, 35f); chases = 0; }
            wasNight = night;
            if (!night) { state = 0; return; }
            if (state == 0)
            {
                if (!tonight) return;
                spawnT -= dt; cool -= dt;
                if (spawnT <= 0 && cool <= 0)
                {
                    WinInfo h; int c; float cx, cy; Rectangle mm;
                    if (PickCorner(w, -1e6f, -1e6f, out h, out c, out cx, out cy, out mm))
                    {
                        host = h; corner = c; x = cx; y = cy; mon = mm; minY = mm.Top + 50 * S;
                        state = 1; t = 0; arriveT = 0; hootT = w.Rand(6f, 20f);
                        if (w.Sound != null) w.Sound.Play("owl", 0.45f, Pan(w, x));
                    }
                    else spawnT = 2f;
                }
                return;
            }
            if (state == 1)
            {
                t += dt; arriveT += dt;
                if (host == null || (!host.IsGround && !w.Alive(host)) || host.IsTaskbar) { state = 0; spawnT = w.Rand(20, 60); return; }
                float hx = corner == 0 ? host.Left + 8 * S : host.Right - 8 * S;
                if (mon.Width > 0) hx = Math.Max(mon.Left + 16 * S, Math.Min(mon.Right - 16 * S, hx));
                float hy = Math.Max(host.Top, minY) - 1;
                bool moved = Math.Abs(hx - x) > 40 * S || Math.Abs(hy - y) > 40 * S;
                float dx = w.CurX - x, dy = w.CurY - y;
                bool chased = w.HaveCursor && arriveT > 0.8f && dx * dx + dy * dy < (85 * S) * (85 * S);
                if (moved || chased)
                {
                    if (chased && w.Sound != null) w.Sound.Play("owl", 0.5f, Pan(w, x));
                    if (chased) { w.Journal.Count("owls", 1); chases++; }
                    Rectangle toMon;
                    if (chases > 4 || !PickCorner(w, x, y, out toHost, out toCorner, out toX, out toY, out toMon))
                    {
                        state = 0; spawnT = w.Rand(90, 240); tonight = false;
                        if (w.Sound != null) w.Sound.Play("whoosh", 0.22f, Pan(w, x));
                        return;
                    }
                    fromX = x; fromY = y;
                    mon = toMon; minY = toMon.Top + 50 * S;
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

        // frames: 0 posato (occhi aperti), 1 posato (occhi chiusi), 2/3 planata (ali distese, leggera
        // inclinazione) — il gufo non sbatte le ali; lo sbatacchio e' in BatArt per i pipistrelli.
        Pixels Sprite(int frame, float S)
        {
            bool fly = frame >= 2;
            int pw = (int)Math.Ceiling((fly ? 64 : 42) * S), ph = (int)Math.Ceiling((fly ? 40 : 48) * S);
            string key = "owl2-" + frame + ":" + pw + "x" + ph;
            Pixels p;
            if (cache.TryGetValue(key, out p)) return p;
            using (var b = new Bitmap(pw, ph, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(b))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(pw, ph);
                    Color greyA = LeafLook.Hex("8E8A80"), greyB = LeafLook.Hex("56524A"), dark = LeafLook.Hex("232019");
                    Color belly = LeafLook.Hex("CFC8B4"), eye = LeafLook.Hex("E8B81E"), beak = LeafLook.Hex("C98A2A");
                    if (!fly)
                    {
                        // corpo grigio sporco
                        using (var br = new LinearGradientBrush(new PointF(0, 0.3f), new PointF(0, 0.9f), greyA, greyB))
                            g.FillEllipse(br, 0.16f, 0.36f, 0.68f, 0.60f);
                        // ali chiuse con barre scure
                        using (var pen = new Pen(Color.FromArgb(140, 40, 36, 30), 0.035f))
                        {
                            pen.StartCap = LineCap.Round;
                            g.DrawLine(pen, 0.22f, 0.48f, 0.34f, 0.76f);
                            g.DrawLine(pen, 0.78f, 0.48f, 0.66f, 0.76f);
                            g.DrawLine(pen, 0.20f, 0.60f, 0.32f, 0.86f);
                            g.DrawLine(pen, 0.80f, 0.60f, 0.68f, 0.86f);
                        }
                        // pancia chiara con macchie
                        using (var br = new SolidBrush(belly)) g.FillEllipse(br, 0.30f, 0.52f, 0.40f, 0.36f);
                        using (var pen = new Pen(Color.FromArgb(150, 70, 64, 52), 0.02f))
                            for (int i = 0; i < 4; i++) { g.DrawLine(pen, 0.37f, 0.60f + i * 0.065f, 0.44f, 0.635f + i * 0.065f); g.DrawLine(pen, 0.63f, 0.60f + i * 0.065f, 0.56f, 0.635f + i * 0.065f); }
                        // ciuffi lunghi e appuntiti (aria arcigna)
                        using (var br = new SolidBrush(greyB))
                        {
                            g.FillPolygon(br, new[] { new PointF(0.22f, 0.22f), new PointF(0.18f, 0.00f), new PointF(0.40f, 0.14f) });
                            g.FillPolygon(br, new[] { new PointF(0.78f, 0.22f), new PointF(0.82f, 0.00f), new PointF(0.60f, 0.14f) });
                        }
                        // testa
                        using (var br = new LinearGradientBrush(new PointF(0.5f, 0.1f), new PointF(0.5f, 0.5f), greyA, greyB))
                            g.FillEllipse(br, 0.17f, 0.10f, 0.66f, 0.46f);
                        // disco facciale
                        using (var br = new SolidBrush(LeafLook.Hex("BDB6A2"))) g.FillEllipse(br, 0.25f, 0.15f, 0.50f, 0.36f);
                        // occhi gialli con palpebra socchiusa (sguardo truce)
                        using (var br = new SolidBrush(dark)) { g.FillEllipse(br, 0.285f, 0.205f, 0.20f, 0.185f); g.FillEllipse(br, 0.515f, 0.205f, 0.20f, 0.185f); }
                        using (var br = new SolidBrush(eye))
                        {
                            g.FillEllipse(br, 0.31f, 0.235f, 0.15f, 0.135f);
                            g.FillEllipse(br, 0.54f, 0.235f, 0.15f, 0.135f);
                        }
                        if (frame == 0)
                        {
                            using (var br = new SolidBrush(Color.FromArgb(255, 14, 11, 8))) { g.FillEllipse(br, 0.355f, 0.275f, 0.072f, 0.075f); g.FillEllipse(br, 0.585f, 0.275f, 0.072f, 0.075f); }
                            using (var br = new SolidBrush(Color.FromArgb(230, 255, 250, 220))) { g.FillEllipse(br, 0.372f, 0.286f, 0.02f, 0.02f); g.FillEllipse(br, 0.602f, 0.286f, 0.02f, 0.02f); }
                        }
                        else
                        {
                            using (var br = new SolidBrush(LeafLook.Hex("BDB6A2"))) g.FillEllipse(br, 0.30f, 0.24f, 0.17f, 0.12f);
                            using (var br = new SolidBrush(LeafLook.Hex("BDB6A2"))) g.FillEllipse(br, 0.53f, 0.24f, 0.17f, 0.12f);
                            using (var pen = new Pen(dark, 0.028f))
                            {
                                pen.StartCap = LineCap.Round;
                                g.DrawLine(pen, 0.325f, 0.295f, 0.455f, 0.295f);
                                g.DrawLine(pen, 0.555f, 0.295f, 0.685f, 0.295f);
                            }
                        }
                        // sopracciglia aggressive: scendono verso il centro del becco
                        using (var br = new SolidBrush(dark))
                        {
                            g.FillPolygon(br, new[] { new PointF(0.255f, 0.16f), new PointF(0.47f, 0.26f), new PointF(0.47f, 0.31f), new PointF(0.25f, 0.22f) });
                            g.FillPolygon(br, new[] { new PointF(0.745f, 0.16f), new PointF(0.53f, 0.26f), new PointF(0.53f, 0.31f), new PointF(0.75f, 0.22f) });
                        }
                        // becco adunco, piu' grande
                        using (var br = new SolidBrush(beak)) g.FillPolygon(br, new[] { new PointF(0.455f, 0.36f), new PointF(0.545f, 0.36f), new PointF(0.52f, 0.47f), new PointF(0.5f, 0.52f), new PointF(0.48f, 0.47f) });
                        using (var pen = new Pen(dark, 0.02f)) { g.DrawLine(pen, 0.50f, 0.42f, 0.50f, 0.50f); }
                        // artigli stretti sul bordo
                        using (var pen = new Pen(dark, 0.03f))
                        {
                            pen.StartCap = LineCap.Round;
                            g.DrawLine(pen, 0.34f, 0.92f, 0.34f, 0.99f); g.DrawLine(pen, 0.40f, 0.94f, 0.41f, 0.99f);
                            g.DrawLine(pen, 0.60f, 0.94f, 0.59f, 0.99f); g.DrawLine(pen, 0.66f, 0.92f, 0.66f, 0.99f);
                        }
                    }
                    else
                    {
                        // planata: ali distese e ferme (frame 2 piatte, frame 3 leggermente arcuite = planata morbida)
                        bool arc = frame == 3;
                        using (var br = new LinearGradientBrush(new PointF(0, 0.25f), new PointF(0, 0.75f), greyA, greyB))
                        {
                            float tip = arc ? 0.78f : 0.70f;
                            g.FillPolygon(br, new[] { new PointF(0.47f, 0.46f), new PointF(0.02f, arc ? 0.52f : 0.36f), new PointF(0.20f, tip - 0.16f), new PointF(0.48f, 0.56f) });
                            g.FillPolygon(br, new[] { new PointF(0.53f, 0.46f), new PointF(0.98f, arc ? 0.52f : 0.36f), new PointF(0.80f, tip - 0.16f), new PointF(0.52f, 0.56f) });
                        }
                        // penne d'ala scure in punta
                        using (var br = new SolidBrush(dark))
                        {
                            g.FillPolygon(br, new[] { new PointF(0.10f, arc ? 0.50f : 0.40f), new PointF(0.02f, arc ? 0.52f : 0.36f), new PointF(0.16f, arc ? 0.56f : 0.45f) });
                            g.FillPolygon(br, new[] { new PointF(0.90f, arc ? 0.50f : 0.40f), new PointF(0.98f, arc ? 0.52f : 0.36f), new PointF(0.84f, arc ? 0.56f : 0.45f) });
                        }
                        // corpo allungato
                        using (var br = new LinearGradientBrush(new PointF(0.5f, 0.3f), new PointF(0.5f, 0.85f), greyA, greyB))
                            g.FillEllipse(br, 0.40f, 0.36f, 0.20f, 0.44f);
                        using (var br = new SolidBrush(belly)) g.FillEllipse(br, 0.445f, 0.50f, 0.11f, 0.25f);
                        // testa con ciuffi e sguardo truce
                        using (var br = new SolidBrush(greyB))
                        {
                            g.FillPolygon(br, new[] { new PointF(0.40f, 0.34f), new PointF(0.36f, 0.20f), new PointF(0.48f, 0.28f) });
                            g.FillPolygon(br, new[] { new PointF(0.60f, 0.34f), new PointF(0.64f, 0.20f), new PointF(0.52f, 0.28f) });
                        }
                        using (var br = new SolidBrush(greyA)) g.FillEllipse(br, 0.39f, 0.24f, 0.22f, 0.21f);
                        using (var br = new SolidBrush(LeafLook.Hex("BDB6A2"))) g.FillEllipse(br, 0.415f, 0.265f, 0.17f, 0.15f);
                        using (var br = new SolidBrush(eye)) { g.FillEllipse(br, 0.425f, 0.295f, 0.06f, 0.06f); g.FillEllipse(br, 0.515f, 0.295f, 0.06f, 0.06f); }
                        using (var br = new SolidBrush(dark)) { g.FillEllipse(br, 0.442f, 0.31f, 0.026f, 0.026f); g.FillEllipse(br, 0.532f, 0.31f, 0.026f, 0.026f); }
                        using (var br = new SolidBrush(dark))
                        {
                            g.FillPolygon(br, new[] { new PointF(0.405f, 0.265f), new PointF(0.50f, 0.31f), new PointF(0.405f, 0.30f) });
                            g.FillPolygon(br, new[] { new PointF(0.595f, 0.265f), new PointF(0.50f, 0.31f), new PointF(0.595f, 0.30f) });
                        }
                        using (var br = new SolidBrush(beak)) g.FillPolygon(br, new[] { new PointF(0.478f, 0.345f), new PointF(0.522f, 0.345f), new PointF(0.5f, 0.42f) });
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
            if (state == 2) frame = 2 + (((int)(t * 1.6f)) & 1);       // planata: altalenata lenta, non battito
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
