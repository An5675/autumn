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
        float flyT, flyDur, fromX, fromY, toX, toY, flyAng;
        WinInfo toHost; int toCorner;
        float hootT, arriveT, spawnT = 20f, cool;
        bool tonight, wasNight;
        int chases;
        bool leaving;           // in volo ma di uscita (fuori schermo)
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
            if (!night)
            {
                // pioggia/vento o arriva il giorno: se e' posato o in volo se ne va volando fuori schermo
                if (state == 1) FlyOut(w, S);
                else if (state == 2) leaving = true;
                else if (state == 0) return;
            }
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
                if (host == null || (!host.IsGround && !w.Alive(host)) || host.IsTaskbar) { FlyOut(w, S); return; }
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
                        FlyOut(w, S);
                        return;
                    }
                    fromX = x; fromY = y;
                    mon = toMon; minY = toMon.Top + 50 * S;
                    float dist = (float)Math.Sqrt((toX - fromX) * (toX - fromX) + (toY - fromY) * (toY - fromY));
                    flyDur = Math.Max(0.6f, dist / (520 * S) + 0.35f);
                    flyAng = (float)Math.Atan2(toY - fromY, toX - fromX);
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
            if (state == 2 || state == 3)
            {
                flyT += dt; t += dt;
                float u = Math.Min(1f, flyT / flyDur);
                float nx = fromX + (toX - fromX) * u;
                float ny = fromY + (toY - fromY) * u - (float)Math.Sin(Math.PI * u) * 90 * S;
                float vx = nx - x, vy = ny - y;
                if (vx * vx + vy * vy > 0.01f)
                {
                    float want = (float)Math.Atan2(vy, vx);
                    // interpolazione angolare lungo il verso piu' corto
                    float d = want - flyAng;
                    while (d > Math.PI) d -= (float)(2 * Math.PI);
                    while (d < -Math.PI) d += (float)(2 * Math.PI);
                    flyAng += d * Math.Min(1f, dt * 9f);
                }
                x = nx; y = ny;
                if (u >= 1f)
                {
                    if (state == 3)
                    {
                        state = 0; leaving = false; tonight = false; spawnT = w.Rand(90, 240); cool = 0;
                        return;
                    }
                    if (leaving || !night) { leaving = false; FlyOut(w, S); return; }
                    host = toHost; corner = toCorner; x = toX; y = toY; state = 1; arriveT = 0; hootT = w.Rand(5f, 16f);
                    if (w.Sound != null) w.Sound.Play("owl", 0.4f, Pan(w, x));
                }
            }
        }

        // Parte dal punto in cui si trova e plana fuori dallo schermo (lato piu' vicino, in alto).
        void FlyOut(World w, float S)
        {
            fromX = x; fromY = y;
            float left = mon.Width > 0 ? mon.Left : w.Virt.Left;
            float right = mon.Width > 0 ? mon.Right : w.Virt.Right;
            bool toLeft = x < (left + right) * 0.5f;
            toX = toLeft ? left - 180 * S : right + 180 * S;
            toY = (mon.Width > 0 ? mon.Top : w.Virt.Top) - 90 * S - w.Rand(0f, 80f) * S;
            float dist = (float)Math.Sqrt((toX - fromX) * (toX - fromX) + (toY - fromY) * (toY - fromY));
            flyDur = Math.Max(0.8f, dist / (560 * S) + 0.4f);
            flyAng = (float)Math.Atan2(toY - fromY, toX - fromX);
            flyT = 0; t = 0; state = 3; leaving = true;
            if (w.Sound != null) w.Sound.Play("whoosh", 0.28f, Pan(w, x));
        }

        // frames: 0 posato (occhi aperti), 1 posato (occhi chiusi), 2/3 planata (ali distese, leggera
        // inclinazione) — il gufo non sbatte le ali; lo sbatacchio e' in BatArt per i pipistrelli.
        Pixels Sprite(int frame, float S)
        {
            bool fly = frame >= 2;
            int pw = (int)Math.Ceiling((fly ? 46 : 42) * S), ph = (int)Math.Ceiling((fly ? 62 : 48) * S);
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
                        // planata vista di tre quarti dall'alto: muso verso destra, ali distese di traverso
                        bool arc = frame == 3;
                        float sweep = arc ? 0.05f : 0.02f;
                        // ali (dorso grigio con punte scure e "dita" delle penne)
                        using (var br = new LinearGradientBrush(new PointF(0.55f, 0.5f), new PointF(0.5f, arc ? 0.98f : 0.94f), greyA, greyB))
                        {
                            g.FillPolygon(br, new[]
                            {
                                new PointF(0.62f, 0.44f), new PointF(0.44f - sweep, 0.16f), new PointF(0.34f - sweep * 2, 0.07f),
                                new PointF(0.27f - sweep * 2, 0.10f), new PointF(0.31f - sweep, 0.20f), new PointF(0.50f, 0.46f)
                            });
                            g.FillPolygon(br, new[]
                            {
                                new PointF(0.62f, 0.56f), new PointF(0.44f - sweep, 0.84f), new PointF(0.34f - sweep * 2, 0.93f),
                                new PointF(0.27f - sweep * 2, 0.90f), new PointF(0.31f - sweep, 0.80f), new PointF(0.50f, 0.54f)
                            });
                        }
                        using (var br = new SolidBrush(dark))
                        {
                            g.FillPolygon(br, new[] { new PointF(0.345f - sweep * 2, 0.095f), new PointF(0.27f - sweep * 2, 0.10f), new PointF(0.30f - sweep, 0.155f) });
                            g.FillPolygon(br, new[] { new PointF(0.345f - sweep * 2, 0.905f), new PointF(0.27f - sweep * 2, 0.90f), new PointF(0.30f - sweep, 0.845f) });
                        }
                        // barra scura sull'ala
                        using (var pen = new Pen(Color.FromArgb(120, 40, 36, 30), 0.03f))
                        {
                            pen.StartCap = LineCap.Round;
                            g.DrawLine(pen, 0.56f, 0.42f, 0.37f, 0.15f);
                            g.DrawLine(pen, 0.56f, 0.58f, 0.37f, 0.85f);
                        }
                        // coda a ventaglio dietro
                        using (var br = new SolidBrush(greyB))
                            g.FillPolygon(br, new[] { new PointF(0.27f, 0.44f), new PointF(0.10f, 0.36f), new PointF(0.07f, 0.5f), new PointF(0.10f, 0.64f), new PointF(0.27f, 0.56f) });
                        // corpo allungato
                        using (var br = new LinearGradientBrush(new PointF(0.3f, 0.5f), new PointF(0.9f, 0.5f), greyB, greyA))
                            g.FillEllipse(br, 0.26f, 0.38f, 0.52f, 0.24f);
                        // groppone chiaro
                        using (var br = new SolidBrush(belly)) g.FillEllipse(br, 0.32f, 0.44f, 0.26f, 0.12f);
                        // testa di tre quarti, con ciuffi e occhi gialli socchiusi
                        using (var br = new SolidBrush(greyB))
                        {
                            g.FillPolygon(br, new[] { new PointF(0.70f, 0.40f), new PointF(0.68f, 0.28f), new PointF(0.80f, 0.34f) });
                            g.FillPolygon(br, new[] { new PointF(0.74f, 0.60f), new PointF(0.76f, 0.70f), new PointF(0.83f, 0.60f) });
                        }
                        using (var br = new SolidBrush(greyA)) g.FillEllipse(br, 0.70f, 0.35f, 0.24f, 0.30f);
                        using (var br = new SolidBrush(LeafLook.Hex("BDB6A2"))) g.FillEllipse(br, 0.74f, 0.38f, 0.16f, 0.24f);
                        using (var br = new SolidBrush(eye)) { g.FillEllipse(br, 0.80f, 0.40f, 0.055f, 0.055f); g.FillEllipse(br, 0.80f, 0.54f, 0.055f, 0.055f); }
                        using (var br = new SolidBrush(dark)) { g.FillEllipse(br, 0.815f, 0.415f, 0.026f, 0.026f); g.FillEllipse(br, 0.815f, 0.555f, 0.026f, 0.026f); }
                        using (var br = new SolidBrush(beak)) g.FillPolygon(br, new[] { new PointF(0.90f, 0.47f), new PointF(0.97f, 0.50f), new PointF(0.90f, 0.53f) });
                    }
                }
                p = Pixels.From(b, fly ? pw * 0.52f : pw / 2f, fly ? ph * 0.5f : ph - 2f);
            }
            cache[key] = p;
            return p;
        }

        public override void Paint(Surface s, World w, Rectangle area, List<Rectangle> drawn)
        {
            if (state == 0) return;
            float S = w.S;
            int frame;
            if (state >= 2) frame = 2 + (((int)(t * 1.6f)) & 1);
            else frame = ((int)(t * 0.35f) % 5 == 0) ? 1 : 0;
            var p = Sprite(frame, S);
            // di notte la luce e' bassissima: il gufo va schiarito per restare visibile
            var l = w.Sky.Light;
            l = Light.From(Math.Max(l.R, 0.78f), Math.Max(l.G, 0.82f), Math.Max(l.B, 0.92f));
            if (state >= 2)
            {
                // obliquo nella direzione del volo, con una leggera inclinazione (banca)
                float c = (float)Math.Cos(flyAng), sn = (float)Math.Sin(flyAng);
                float bank = 0.86f + 0.06f * (float)Math.Sin(t * 2.2f);
                float e0 = c, e1 = sn, e2 = -sn * bank, e3 = c * bank;
                float tx = x - area.Left, ty = y - area.Top;
                float ex = tx - (e0 * p.Cx + e2 * p.Cy);
                float ey = ty - (e1 * p.Cx + e3 * p.Cy);
                var r = Blit.DrawAffine(s, p, new float[] { e0, e1, e2, e3, ex, ey }, 256, l, false);
                if (!r.IsEmpty) drawn.Add(r);
                return;
            }
            int dx = (int)Math.Round(x - area.Left - p.Cx);
            int dy = (int)Math.Round(y - area.Top - p.Cy);
            var rr = Blit.Draw(s, p, dx, dy, 256, l);
            if (!rr.IsEmpty) drawn.Add(rr);
        }

        public override bool Quiet { get { return true; } }
    }
}
