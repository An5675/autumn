using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Autumn
{
    // Animazione di volo con ali che sbattono (frame 2 = ali su, 3 = ali giu'): tenuta da parte
    // per i pipistrelli, che volano cosi'. Il gufo invece plana.
    static class BatArt
    {
        static readonly Dictionary<string, Pixels> cache = new Dictionary<string, Pixels>();

        public static Pixels Fly(int frame, float S)
        {
            bool up = frame == 2;
            int pw = (int)Math.Ceiling(56 * S), ph = (int)Math.Ceiling(46 * S);
            string key = "bat" + frame + ":" + pw + "x" + ph;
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
                p = Pixels.From(b, pw / 2f, ph - 2f);
            }
            cache[key] = p;
            return p;
        }
    }
}
