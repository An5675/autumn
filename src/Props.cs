using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace Autumn
{
    // Due oggetti sul desktop che si possono trascinare col mouse:
    //  - il distributore di ghiande (autunno): lancia una ghianda alla volta per attirare lo scoiattolo;
    //  - la mangiatoia (primavera/estate): gli uccelli ogni tanto ci scendono a mangiare.
    class Widgets : Sys
    {
        public float DispX, DispY, FeedX, FeedY;
        public const float DispW = 62, DispH = 76, FeedW = 78, FeedH = 92;
        bool loaded;
        int drag;                 // 0 nessuno, 1 distributore, 2 mangiatoia
        float dragDx, dragDy;
        float fireT = 14f;
        readonly Dictionary<string, Pixels> cache = new Dictionary<string, Pixels>();

        public Widgets() { Layer = 15; }

        public bool DispenserOn(World w) { return w.Sky.Season == Season.Autumn && !w.Stopping; }
        public bool FeederOn(World w) { return (w.Sky.Season == Season.Spring || w.Sky.Season == Season.Summer) && !w.Stopping; }

        public Rectangle DispenserRect(World w)
        {
            return new Rectangle((int)Math.Round(DispX), (int)Math.Round(DispY), (int)Math.Round(DispW * w.S), (int)Math.Round(DispH * w.S));
        }

        public Rectangle FeederRect(World w)
        {
            return new Rectangle((int)Math.Round(FeedX), (int)Math.Round(FeedY), (int)Math.Round(FeedW * w.S), (int)Math.Round(FeedH * w.S));
        }

        public float FeederTrayY(World w) { return FeedY + FeedH * 0.5f * w.S; }

        public bool Dragging { get { return drag != 0; } }
        public float FireIn { get { return Math.Max(0f, fireT); } }

        public bool CursorOver(World w)
        {
            if (!loaded || !w.HaveCursor) return false;
            if (DispenserOn(w) && DispenserRect(w).Contains((int)w.CurX, (int)w.CurY)) return true;
            if (FeederOn(w) && FeederRect(w).Contains((int)w.CurX, (int)w.CurY)) return true;
            return false;
        }

        void Load(World w)
        {
            loaded = true;
            Rectangle mon = w.Monitors.Count > 0 ? w.Monitors[0] : w.Virt;
            DispX = mon.Right - 190 * w.S; DispY = mon.Bottom - 230 * w.S;
            FeedX = mon.Left + mon.Width * 0.5f - 40 * w.S; FeedY = mon.Top + mon.Height * 0.14f;
            string v; float f;
            var x = w.Journal.Extra;
            if (x.TryGetValue("dispX", out v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) DispX = f;
            if (x.TryGetValue("dispY", out v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) DispY = f;
            if (x.TryGetValue("feedX", out v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) FeedX = f;
            if (x.TryGetValue("feedY", out v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) FeedY = f;
        }

        void Save(World w)
        {
            var x = w.Journal.Extra;
            x["dispX"] = DispX.ToString("0.#", CultureInfo.InvariantCulture);
            x["dispY"] = DispY.ToString("0.#", CultureInfo.InvariantCulture);
            x["feedX"] = FeedX.ToString("0.#", CultureInfo.InvariantCulture);
            x["feedY"] = FeedY.ToString("0.#", CultureInfo.InvariantCulture);
            w.Journal.Dirty = true;
        }

        public override void Step(World w, float dt)
        {
            if (!loaded) Load(w);
            float S = w.S;
            bool onDisp = DispenserOn(w), onFeed = FeederOn(w);
            Rectangle rd = DispenserRect(w), rf = FeederRect(w);
            // trascinamento col tasto sinistro
            if (w.MouseDown && w.HaveCursor)
            {
                if (drag == 0)
                {
                    if (onDisp && rd.Contains((int)w.CurX, (int)w.CurY)) { drag = 1; dragDx = w.CurX - DispX; dragDy = w.CurY - DispY; }
                    else if (onFeed && rf.Contains((int)w.CurX, (int)w.CurY)) { drag = 2; dragDx = w.CurX - FeedX; dragDy = w.CurY - FeedY; }
                }
                else
                {
                    float pw = (drag == 1 ? DispW : FeedW) * S, ph = (drag == 1 ? DispH : FeedH) * S;
                    float nx = w.CurX - dragDx, ny = w.CurY - dragDy;
                    nx = Math.Max(w.Virt.Left, Math.Min(w.Virt.Right - pw, nx));
                    ny = Math.Max(w.Virt.Top, Math.Min(w.Virt.Bottom - ph, ny));
                    if (drag == 1) { DispX = nx; DispY = ny; } else { FeedX = nx; FeedY = ny; }
                }
            }
            else if (drag != 0) { drag = 0; Save(w); }

            // il distributore spara una ghianda (una alla volta) con lancio casuale
            if (onDisp)
            {
                var ac = w.Get<Acorns>();
                if (ac != null && ac.List.Count == 0)
                {
                    fireT -= dt * (w.Sky.Lapsing ? 5 : 1);
                    if (fireT <= 0)
                    {
                        fireT = w.Rand(26f, 62f);
                        float side = w.Chance(0.5f) ? -1f : 1f;
                        var a = new Acorns.Acorn
                        {
                            X = DispX + DispW * 0.72f * S, Y = DispY + 10 * S,
                            Size = w.Rand(8f, 11f) * S, Angle = w.Rand(0, 6.28f),
                            Vx = side * w.Rand(80f, 420f) * S, Vy = -w.Rand(380f, 680f) * S,
                            Spin = w.Rand(-8, 8), Prev = DispY + 10 * S
                        };
                        ac.List.Add(a);
                        if (w.Sound != null) w.Sound.Play("pop", 0.2f, 0f);
                    }
                }
            }
        }

        Pixels Sprite(int kind, float S)
        {
            int w = (int)Math.Round((kind == 1 ? DispW : FeedW) * S), h = (int)Math.Round((kind == 1 ? DispH : FeedH) * S);
            string key = "widget" + kind + ":" + w + "x" + h;
            Pixels p;
            if (cache.TryGetValue(key, out p)) return p;
            using (var b = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(b))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(w, h);      // coordinate 0..1
                    Color woodA = LeafLook.Hex("9A6A38"), woodB = LeafLook.Hex("6B4520"), dark = LeafLook.Hex("3A2612");
                    if (kind == 1)
                    {
                        // gambe
                        using (var br = new SolidBrush(woodB))
                        {
                            g.FillRectangle(br, 0.20f, 0.78f, 0.09f, 0.22f);
                            g.FillRectangle(br, 0.71f, 0.78f, 0.09f, 0.22f);
                        }
                        // cassa di legno
                        using (var br = new LinearGradientBrush(new PointF(0, 0.36f), new PointF(0, 0.80f), woodA, woodB))
                            FillRound(g, br, 0.10f, 0.36f, 0.80f, 0.44f, 0.05f);
                        using (var pen = new Pen(Color.FromArgb(70, 40, 26, 12), 0.012f))
                        {
                            g.DrawLine(pen, 0.28f, 0.38f, 0.28f, 0.78f);
                            g.DrawLine(pen, 0.50f, 0.38f, 0.50f, 0.78f);
                            g.DrawLine(pen, 0.72f, 0.38f, 0.72f, 0.78f);
                        }
                        // apertura in alto con le ghiande dentro
                        using (var br = new SolidBrush(dark)) g.FillEllipse(br, 0.16f, 0.20f, 0.68f, 0.24f);
                        var rng = new Random(7);
                        for (int i = 0; i < 7; i++)
                        {
                            float x = 0.24f + 0.52f * (float)rng.NextDouble(), y = 0.26f + 0.12f * (float)rng.NextDouble();
                            using (var br = new SolidBrush(LeafLook.Hex("C98A3E"))) g.FillEllipse(br, x, y, 0.12f, 0.13f);
                            using (var br = new SolidBrush(LeafLook.Hex("6B4A26"))) g.FillEllipse(br, x - 0.01f, y - 0.03f, 0.14f, 0.06f);
                        }
                        // canna di lancio inclinata
                        using (var br = new LinearGradientBrush(new PointF(0.5f, 0.3f), new PointF(0.95f, 0.05f), woodA, woodB))
                            g.FillPolygon(br, new[]
                            {
                                new PointF(0.56f, 0.34f), new PointF(0.90f, 0.06f), new PointF(0.97f, 0.12f), new PointF(0.66f, 0.40f)
                            });
                        using (var br = new SolidBrush(dark)) g.FillEllipse(br, 0.88f, 0.03f, 0.10f, 0.09f);
                        // bordo cassa
                        using (var pen = new Pen(Color.FromArgb(90, 30, 20, 10), 0.02f)) g.DrawRectangle(pen, 0.10f, 0.36f, 0.80f, 0.44f);
                    }
                    else
                    {
                        // palo con piede
                        using (var br = new LinearGradientBrush(new PointF(0.44f, 0), new PointF(0.56f, 0), woodA, woodB))
                            g.FillRectangle(br, 0.45f, 0.62f, 0.10f, 0.38f);
                        using (var br = new SolidBrush(woodB)) g.FillEllipse(br, 0.34f, 0.94f, 0.32f, 0.07f);
                        // vassoio con semi
                        using (var br = new LinearGradientBrush(new PointF(0, 0.50f), new PointF(0, 0.64f), woodA, woodB))
                            FillRound(g, br, 0.10f, 0.50f, 0.80f, 0.15f, 0.04f);
                        var rng = new Random(11);
                        for (int i = 0; i < 22; i++)
                        {
                            float x = 0.14f + 0.72f * (float)rng.NextDouble(), y = 0.45f + 0.06f * (float)rng.NextDouble();
                            using (var br = new SolidBrush(i % 3 == 0 ? LeafLook.Hex("E8C25A") : LeafLook.Hex("C79A4A")))
                                g.FillEllipse(br, x, y, 0.035f, 0.03f);
                        }
                        // tettoia spiovente
                        using (var br = new LinearGradientBrush(new PointF(0, 0.1f), new PointF(0, 0.46f), LeafLook.Hex("8C4A2A"), LeafLook.Hex("5E3018")))
                            g.FillPolygon(br, new[] { new PointF(0.04f, 0.44f), new PointF(0.50f, 0.08f), new PointF(0.96f, 0.44f), new PointF(0.90f, 0.48f), new PointF(0.50f, 0.18f), new PointF(0.10f, 0.48f) });
                        // due pioli laterali
                        using (var pen = new Pen(woodB, 0.03f)) { pen.StartCap = LineCap.Round; g.DrawLine(pen, 0.06f, 0.48f, 0.20f, 0.48f); g.DrawLine(pen, 0.80f, 0.48f, 0.94f, 0.48f); }
                    }
                }
                p = Pixels.From(b, 0f, 0f);
            }
            cache[key] = p;
            return p;
        }

        static void FillRound(Graphics g, Brush br, float x, float y, float w, float h, float r)
        {
            using (var path = new GraphicsPath())
            {
                float d = r * 2;
                path.AddArc(x, y, d, d, 180, 90);
                path.AddArc(x + w - d, y, d, d, 270, 90);
                path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
                path.AddArc(x, y + h - d, d, d, 90, 90);
                path.CloseFigure();
                g.FillPath(br, path);
            }
        }

        public override void Paint(Surface s, World w, Rectangle area, List<Rectangle> drawn)
        {
            if (!loaded) return;
            if (DispenserOn(w))
            {
                var p = Sprite(1, w.S);
                var r = Blit.Draw(s, p, (int)Math.Round(DispX) - area.Left, (int)Math.Round(DispY) - area.Top, 256, w.Sky.Light);
                if (!r.IsEmpty) drawn.Add(r);
            }
            if (FeederOn(w))
            {
                var p = Sprite(2, w.S);
                var r = Blit.Draw(s, p, (int)Math.Round(FeedX) - area.Left, (int)Math.Round(FeedY) - area.Top, 256, w.Sky.Light);
                if (!r.IsEmpty) drawn.Add(r);
            }
        }

        public override bool Quiet { get { return true; } }
    }
}
