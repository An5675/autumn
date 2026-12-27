using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

namespace Autumn
{
    // Pannello di stato in tempo reale + impostazioni avanzate (foglie, vento, pioggia, neve, audio).
    class DiagPanel : Form
    {
        readonly App app;
        readonly TextBox state;
        readonly Timer timer = new Timer();
        readonly StringBuilder sb = new StringBuilder();
        readonly List<Slider> sliders = new List<Slider>();
        readonly Button copyBtn;
        readonly ComboBox snowStyle;
        readonly CheckBox fps30, chkDisp, chkFeed;
        bool updating;
        readonly float k = 1f;                  // scala DPI (1 a 96 dpi, 2 a 200%)
        int y;
        const int W = 800, Pad = 12;

        class Slider
        {
            public TrackBar bar; public Label val;
            public Func<float> get; public Action<float> set;
            public float min, max;
        }

        int S(int v) { return (int)Math.Round(v * k); }

        public DiagPanel(App a)
        {
            app = a;
            try { using (var g = CreateGraphics()) k = Math.Max(1f, g.DpiX / 96f); } catch (Exception) { k = 1f; }
            Text = Loc.T("Panel");
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(S(W), S(760));
            MinimumSize = new Size(S(W), S(400));
            AutoScroll = true;
            BackColor = SystemColors.Window;
            using (var bmp = LeafLook.RenderIcon(32)) Icon = Icon.FromHandle(bmp.GetHicon());
            y = S(10);

            AddHeader(Loc.T("Live state"));
            state = new TextBox();
            state.Multiline = true;
            state.ReadOnly = true;
            state.ScrollBars = ScrollBars.Vertical;
            state.Font = new Font("Consolas", 9.5f);
            state.BorderStyle = BorderStyle.FixedSingle;
            state.Location = new Point(S(Pad), y);
            state.Size = new Size(S(W - 2 * Pad), S(320));
            state.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(state);
            y += S(328);

            copyBtn = new Button();
            copyBtn.Text = Loc.T("Copy state");
            copyBtn.AutoSize = true;
            copyBtn.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            copyBtn.MinimumSize = new Size(S(110), S(28));
            copyBtn.Location = new Point(S(Pad), y);
            copyBtn.Click += delegate
            {
                try { Clipboard.SetText(state.Text); copyBtn.Text = Loc.T("Copied"); } catch (Exception) { }
            };
            Controls.Add(copyBtn);
            var resetCnt = new Button();
            resetCnt.Text = Loc.T("Reset counters");
            resetCnt.AutoSize = true;
            resetCnt.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            resetCnt.MinimumSize = new Size(S(110), S(28));
            resetCnt.Location = new Point(copyBtn.Right + S(8), y);
            resetCnt.Click += delegate { app.A.ResetCounters(); app.W.Journal.Dirty = true; };
            Controls.Add(resetCnt);
            y += copyBtn.Height + S(12);

            AddHeader(Loc.T("Advanced settings"));
            AddSlider("Leaf density", 0.2f, 3.5f, delegate { return app.W.Density; }, delegate(float v) { app.W.Density = v; });
            AddSlider("Fall speed", 0.3f, 2.0f, delegate { return app.W.FallScale; }, delegate(float v) { app.W.FallScale = v; });
            AddSlider("Wind strength", 0.0f, 2.5f, delegate { return app.W.WindScale; }, delegate(float v) { app.W.WindScale = v; });
            AddSlider("Rain intensity", 0.2f, 2.0f, delegate { return app.W.RainIntensity; }, delegate(float v) { app.W.RainIntensity = v; });
            AddSlider("Rain slant", 0.0f, 3.0f, delegate { return app.W.RainSlant; }, delegate(float v) { app.W.RainSlant = v; });
            AddSlider("Snow amount", 0.2f, 2.5f, delegate { return app.W.SnowAmount; }, delegate(float v) { app.W.SnowAmount = v; });
            AddSlider("Mouse wind", 0.0f, 2.5f, delegate { return app.W.MouseWind; }, delegate(float v) { app.W.MouseWind = v; });

            MakeLabel(Loc.T("Snow style"), S(Pad), y, S(235));
            snowStyle = new ComboBox();
            snowStyle.DropDownStyle = ComboBoxStyle.DropDownList;
            snowStyle.Items.Add(Loc.T("Mixed"));
            snowStyle.Items.Add(Loc.T("Dots"));
            snowStyle.Items.Add(Loc.T("Crystals"));
            snowStyle.Items.Add(Loc.T("Big only"));
            snowStyle.SelectedIndex = Math.Max(0, Math.Min(3, app.W.SnowStyle));
            snowStyle.Location = new Point(S(Pad + 245), y);
            snowStyle.Size = new Size(S(220), S(26));
            snowStyle.SelectedIndexChanged += delegate { app.W.SnowStyle = snowStyle.SelectedIndex; app.SaveSettings(); };
            Controls.Add(snowStyle);
            y += S(36);

            AddSlider("Master volume", 0.0f, 1.5f, delegate { return app.A.VolMaster; }, delegate(float v) { app.A.VolMaster = v; });
            AddSlider("Rain volume", 0.0f, 2.0f, delegate { return app.A.VolRain; }, delegate(float v) { app.A.VolRain = v; });
            AddSlider("Wind volume", 0.0f, 2.0f, delegate { return app.A.VolWind; }, delegate(float v) { app.A.VolWind = v; });

            fps30 = new CheckBox();
            fps30.Text = Loc.T("30 fps cap");
            fps30.Checked = app.Fps30;
            fps30.AutoSize = true;
            fps30.Location = new Point(S(Pad), y);
            fps30.CheckedChanged += delegate { app.Fps30 = fps30.Checked; app.SaveSettings(); };
            Controls.Add(fps30);
            y += fps30.Height + S(6);

            chkDisp = new CheckBox();
            chkDisp.Text = Loc.T("Show acorn dispenser");
            chkDisp.AutoSize = true;
            chkDisp.Location = new Point(S(Pad), y);
            chkDisp.CheckedChanged += delegate
            {
                if (updating) return;
                var wd = app.W.Get<Widgets>();
                if (wd != null) wd.SetDispVisible(app.W, chkDisp.Checked);
            };
            Controls.Add(chkDisp);
            y += chkDisp.Height + S(6);

            chkFeed = new CheckBox();
            chkFeed.Text = Loc.T("Show bird feeder");
            chkFeed.AutoSize = true;
            chkFeed.Location = new Point(S(Pad), y);
            chkFeed.CheckedChanged += delegate
            {
                if (updating) return;
                var wd = app.W.Get<Widgets>();
                if (wd != null) wd.SetFeedVisible(app.W, chkFeed.Checked);
            };
            Controls.Add(chkFeed);
            y += chkFeed.Height + S(10);

            var reset = new Button();
            reset.Text = Loc.T("Reset defaults");
            reset.AutoSize = true;
            reset.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            reset.MinimumSize = new Size(S(120), S(28));
            reset.Location = new Point(S(Pad), y);
            reset.Click += delegate { ResetDefaults(); };
            Controls.Add(reset);
            var close = new Button();
            close.Text = Loc.T("Close");
            close.AutoSize = true;
            close.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            close.MinimumSize = new Size(S(90), S(28));
            close.Location = new Point(reset.Right + S(8), y);
            close.Click += delegate { Close(); };
            Controls.Add(close);
            y += reset.Height + S(16);

            timer.Interval = 250;
            timer.Tick += delegate { UpdateLive(); };
            timer.Start();
            UpdateLive();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop(); timer.Dispose();
            base.OnFormClosed(e);
        }

        Label MakeLabel(string text, int x, int yy, int w)
        {
            var l = new Label();
            l.Text = text;
            l.Location = new Point(x, yy + S(7));
            l.Size = new Size(w, S(22));
            Controls.Add(l);
            return l;
        }

        void AddHeader(string text)
        {
            var l = new Label();
            l.Text = text;
            l.Font = new Font(Font, FontStyle.Bold);
            l.Location = new Point(S(Pad), y);
            l.AutoSize = true;
            Controls.Add(l);
            y += l.Height + S(6);
        }

        void AddSlider(string name, float min, float max, Func<float> get, Action<float> set)
        {
            MakeLabel(Loc.T(name), S(Pad), y, S(235));
            var bar = new TrackBar();
            bar.Minimum = 0; bar.Maximum = 1000; bar.TickFrequency = 100;
            bar.LargeChange = 50; bar.SmallChange = 10;
            bar.AutoSize = false;
            bar.Size = new Size(S(310), S(34));
            bar.Location = new Point(S(Pad + 245), y);
            float cur = get();
            bar.Value = max > min ? (int)Math.Round(Math.Max(0, Math.Min(1, (cur - min) / (max - min))) * 1000f) : 0;
            var val = new Label();
            val.Location = new Point(S(Pad + 565), y + S(8));
            val.AutoSize = true;
            val.Text = cur.ToString("0.00", CultureInfo.InvariantCulture);
            var s = new Slider { bar = bar, val = val, get = get, set = set, min = min, max = max };
            bar.ValueChanged += delegate
            {
                float v = min + (max - min) * bar.Value / 1000f;
                v = (float)Math.Round(v * 100) / 100f;
                set(v);
                val.Text = v.ToString("0.00", CultureInfo.InvariantCulture);
                app.SaveSettings();
            };
            sliders.Add(s);
            Controls.Add(bar);
            Controls.Add(val);
            y += S(40);
        }

        void ResetDefaults()
        {
            app.W.Density = 1f; app.W.FallScale = 1f; app.W.WindScale = 1f;
            app.W.RainIntensity = 1f; app.W.RainSlant = 1f; app.W.SnowAmount = 1f; app.W.SnowStyle = 0; app.W.MouseWind = 1f;
            app.A.VolMaster = 1f; app.A.VolRain = 1f; app.A.VolWind = 1f;
            app.Fps30 = false;
            fps30.Checked = false;
            snowStyle.SelectedIndex = 0;
            foreach (var s in sliders)
            {
                float v = s.get();
                s.bar.Value = s.max > s.min ? (int)Math.Round(Math.Max(0, Math.Min(1, (v - s.min) / (s.max - s.min))) * 1000f) : 0;
                s.val.Text = v.ToString("0.00", CultureInfo.InvariantCulture);
            }
            app.SaveSettings();
        }

        void UpdateLive()
        {
            if (copyBtn.Text != Loc.T("Copy state")) copyBtn.Text = Loc.T("Copy state");
            var w = app.W; var a = app.A;
            int rest = 0;
            foreach (var l in w.Leaves) if (l.Resting) rest++;
            var snow = w.Get<Snow>();
            string yes = Loc.T("yes"), no = Loc.T("no");
            var ci = CultureInfo.InvariantCulture;
            sb.Length = 0;
            sb.AppendLine(Loc.T("backend") + ": " + (Gpu.Available ? "GPU" + (Gpu.AdapterName != null ? " (" + Gpu.AdapterName + ")" : "") : "CPU (" + Loc.T("fallback") + ")"));
            sb.AppendLine(Loc.T("overlay") + " " + app.Overlays.Count + "  " + Loc.T("windows") + " " + w.Wins.Count + "  " + Loc.T("screen") + " " + w.Virt.Width + "x" + w.Virt.Height + "  " + Loc.T("scale") + " " + w.S.ToString("0.0", ci));
            sb.AppendLine(string.Format(ci, "fps {0:0.0}  {1} {2:0.0} ms  step {3:0.00} ms  {4} {5:0.00} ms",
                app.pFps, Loc.T("frame"), app.pFrameMs, app.pStepMs, Loc.T("render"), app.pRenderMs));
            sb.AppendLine(Loc.T("leaves") + " " + w.Leaves.Count + " (" + Loc.T("resting") + " " + rest + ")  " + Loc.T("flakes") + " " + (snow != null ? snow.Flakes.Count : 0)
                + "  " + Loc.T("density") + " " + w.Density.ToString("0.00", ci));
            sb.AppendLine(string.Format(ci, "{0} · {1} · {2:0.0}°C · {3} {4:0.0}° · {5} {6:0.0}",
                Loc.SeasonName(w.Sky.Season), Weather.Describe(w.Weather.Kind), w.Sky.Temperature, Loc.T("sun"), w.Sky.SunElev, Loc.T("hour"), w.Sky.Hour));
            sb.AppendLine(string.Format(ci, "{0} {1:0.0}  {2} {3}  {4} {5:0.00}  {6} {7:0.00}  {8} {9:0.00}  idle {10:0}s",
                Loc.T("wind"), w.Wind, Loc.T("gust"), w.GustActive ? yes : no, Loc.T("rain"), w.Weather.Precip,
                Loc.T("snow"), w.Weather.Snowy(w.Sky) ? w.Weather.Precip : 0f, Loc.T("storm"), w.Weather.Storminess, w.Idle));
            sb.AppendLine(Loc.T("stop") + ": " + (app.Paused ? yes : no) + "  " + Loc.T("snow style") + ": " + w.SnowStyle + "  fps30: " + (app.Fps30 ? yes : no)
                + "  " + Loc.T("mouse wind") + " " + Math.Sqrt((double)w.CurWindX * w.CurWindX + (double)w.CurWindY * w.CurWindY).ToString("0", ci));
            sb.AppendLine();
            sb.AppendLine(Loc.T("AUDIO") + "  " + Loc.T("open") + ": " + (a.IsOpen ? yes : no) + "  " + Loc.T("opens") + ": " + a.Opens
                + "  master: " + a.Master.ToString("0.00", ci)
                + "  idle: " + (a.Idle ? yes : no) + "  " + Loc.T("audible") + ": " + (a.AudibleNow ? yes : no)
                + "  " + Loc.T("voices") + ": " + a.VoiceCount);
            sb.AppendLine("  device: " + (a.DeviceName.Length > 0 ? a.DeviceName : "-"));
            sb.AppendLine("  " + Loc.T("rain") + " " + a.Ambient("rain") + "  " + Loc.T("wind") + " " + a.Ambient("wind") + "  " + Loc.T("crickets") + " " + a.Ambient("crickets")
                + "  vol " + a.VolMaster.ToString("0.00", ci) + "/" + a.VolRain.ToString("0.00", ci) + "/" + a.VolWind.ToString("0.00", ci));
            sb.AppendLine(string.Format(ci,
                "  gaps {0} (max {1:0} ms)  underrun {2}  writefail {3}  silent {4}  quiet {5} (max {6} ms)  stall {7} (max {8} ms)  posfail {9}",
                a.Gaps, a.MaxGapMs, a.Underruns, a.WriteFails, a.Silences, a.QuietEvents, a.MaxQuietMs, a.Stalls, a.MaxStallMs, a.PosFails));
            var wd = w.Get<Widgets>();
            if (wd != null)
            {
                sb.AppendLine(Loc.T("acorn dispenser") + ": " + wd.DispX.ToString("0", ci) + "," + wd.DispY.ToString("0", ci)
                    + "  " + Loc.T("visible") + ": " + (wd.DispenserOn(w) ? yes : no)
                    + (wd.DispenserOn(w) ? "  " + Loc.T("charge") + " " + (wd.Charge * 100f).ToString("0", ci) + "%  " + Loc.T("acorn out") + ": " + (wd.AcornOut(w) ? yes : no) : ""));
                sb.AppendLine(Loc.T("bird feeder") + ": " + wd.FeedX.ToString("0", ci) + "," + wd.FeedY.ToString("0", ci)
                    + "  " + Loc.T("visible") + ": " + (wd.FeederOn(w) ? yes : no));
            }
            sb.AppendLine("  " + Loc.T("last audio error") + ": " + (a.LastError.Length > 0 ? a.LastError : "-"));
            sb.AppendLine(Loc.T("last frame error") + ": " + (app.pLastError.Length > 0 ? app.pLastError : "-"));
            long ws = 0, gc = 0;
            try { ws = System.Diagnostics.Process.GetCurrentProcess().WorkingSet64 / 1048576; gc = GC.GetTotalMemory(false) / 1048576; } catch (Exception) { }
            sb.AppendLine(Loc.T("memory") + ": " + ws + " MB (" + Loc.T("managed") + " " + gc + " MB)");
            var wdg = w.Get<Widgets>();
            if (wdg != null)
            {
                updating = true;
                chkDisp.Checked = wdg.DispenserOn(w);
                chkFeed.Checked = wdg.FeederOn(w);
                updating = false;
            }
            string text = sb.ToString();
            if (state.Text == text) return;
            // Il testo cambia 4 volte al secondo: conserva la posizione di scorrimento/il cursore.
            int first = 0;
            try { first = state.GetCharIndexFromPosition(new Point(2, 2)); } catch (Exception) { }
            state.Text = text;
            if (first > 0)
            {
                try
                {
                    state.SelectionStart = Math.Min(first, state.TextLength);
                    state.SelectionLength = 0;
                    state.ScrollToCaret();
                }
                catch (Exception) { }
            }
        }
    }
}
