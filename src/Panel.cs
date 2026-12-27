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
        readonly CheckBox fps30;
        int y = 12;
        const int W = 780, Pad = 12;

        class Slider
        {
            public TrackBar bar; public Label val;
            public Func<float> get; public Action<float> set;
            public float min, max;
        }

        public DiagPanel(App a)
        {
            app = a;
            Text = Loc.T("Panel");
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(W, 720);
            MinimumSize = new Size(W, 400);
            AutoScroll = true;
            BackColor = SystemColors.Window;
            using (var bmp = LeafLook.RenderIcon(32)) Icon = Icon.FromHandle(bmp.GetHicon());

            AddHeader(Loc.T("Live state"));
            state = new TextBox();
            state.Multiline = true;
            state.ReadOnly = true;
            state.ScrollBars = ScrollBars.Vertical;
            state.Font = new Font("Consolas", 9.5f);
            state.BorderStyle = BorderStyle.FixedSingle;
            state.Location = new Point(Pad, y);
            state.Size = new Size(W - 2 * Pad, 300);
            state.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(state);
            y += 310;

            copyBtn = new Button();
            copyBtn.Text = Loc.T("Copy state");
            copyBtn.Location = new Point(Pad, y);
            copyBtn.Size = new Size(120, 26);
            copyBtn.Click += delegate
            {
                try { Clipboard.SetText(state.Text); copyBtn.Text = Loc.T("Copied"); } catch (Exception) { }
            };
            Controls.Add(copyBtn);
            var resetCnt = new Button();
            resetCnt.Text = Loc.T("Reset counters");
            resetCnt.Location = new Point(Pad + 130, y);
            resetCnt.Size = new Size(130, 26);
            resetCnt.Click += delegate { app.A.ResetCounters(); app.W.Journal.Dirty = true; };
            Controls.Add(resetCnt);
            y += 38;

            AddHeader(Loc.T("Advanced settings"));
            AddSlider("Leaf density", 0.2f, 2.5f, delegate { return app.W.Density; }, delegate(float v) { app.W.Density = v; });
            AddSlider("Fall speed", 0.3f, 2.0f, delegate { return app.W.FallScale; }, delegate(float v) { app.W.FallScale = v; });
            AddSlider("Wind strength", 0.0f, 2.5f, delegate { return app.W.WindScale; }, delegate(float v) { app.W.WindScale = v; });
            AddSlider("Rain intensity", 0.2f, 2.0f, delegate { return app.W.RainIntensity; }, delegate(float v) { app.W.RainIntensity = v; });
            AddSlider("Rain slant", 0.0f, 3.0f, delegate { return app.W.RainSlant; }, delegate(float v) { app.W.RainSlant = v; });
            AddSlider("Snow amount", 0.2f, 2.5f, delegate { return app.W.SnowAmount; }, delegate(float v) { app.W.SnowAmount = v; });

            Label sl = MakeLabel(Loc.T("Snow style"), Pad, y, 190);
            snowStyle = new ComboBox();
            snowStyle.DropDownStyle = ComboBoxStyle.DropDownList;
            snowStyle.Items.Add(Loc.T("Mixed"));
            snowStyle.Items.Add(Loc.T("Dots"));
            snowStyle.Items.Add(Loc.T("Crystals"));
            snowStyle.Items.Add(Loc.T("Big only"));
            snowStyle.SelectedIndex = Math.Max(0, Math.Min(3, app.W.SnowStyle));
            snowStyle.Location = new Point(Pad + 195, y);
            snowStyle.Size = new Size(200, 24);
            snowStyle.SelectedIndexChanged += delegate { app.W.SnowStyle = snowStyle.SelectedIndex; app.SaveSettings(); };
            Controls.Add(snowStyle);
            y += 32;

            AddSlider("Master volume", 0.0f, 1.5f, delegate { return app.A.VolMaster; }, delegate(float v) { app.A.VolMaster = v; });
            AddSlider("Rain volume", 0.0f, 2.0f, delegate { return app.A.VolRain; }, delegate(float v) { app.A.VolRain = v; });
            AddSlider("Wind volume", 0.0f, 2.0f, delegate { return app.A.VolWind; }, delegate(float v) { app.A.VolWind = v; });

            fps30 = new CheckBox();
            fps30.Text = Loc.T("30 fps cap");
            fps30.Checked = app.Fps30;
            fps30.Location = new Point(Pad, y);
            fps30.AutoSize = true;
            fps30.CheckedChanged += delegate { app.Fps30 = fps30.Checked; app.SaveSettings(); };
            Controls.Add(fps30);
            y += 30;

            var reset = new Button();
            reset.Text = Loc.T("Reset defaults");
            reset.Location = new Point(Pad, y);
            reset.Size = new Size(140, 26);
            reset.Click += delegate { ResetDefaults(); };
            Controls.Add(reset);
            var close = new Button();
            close.Text = Loc.T("Close");
            close.Location = new Point(Pad + 150, y);
            close.Size = new Size(100, 26);
            close.Click += delegate { Close(); };
            Controls.Add(close);
            y += 36;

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
            l.Location = new Point(x, yy + 7);
            l.Size = new Size(w, 20);
            Controls.Add(l);
            return l;
        }

        void AddHeader(string text)
        {
            var l = new Label();
            l.Text = text;
            l.Font = new Font(Font, FontStyle.Bold);
            l.Location = new Point(Pad, y);
            l.AutoSize = true;
            Controls.Add(l);
            y += 26;
        }

        void AddSlider(string name, float min, float max, Func<float> get, Action<float> set)
        {
            MakeLabel(Loc.T(name), Pad, y, 190);
            var bar = new TrackBar();
            bar.Minimum = 0; bar.Maximum = 1000; bar.TickFrequency = 100;
            bar.LargeChange = 50; bar.SmallChange = 10;
            bar.AutoSize = false;
            bar.Size = new Size(330, 30);
            bar.Location = new Point(Pad + 195, y);
            bar.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            float cur = get();
            bar.Value = max > min ? (int)Math.Round(Math.Max(0, Math.Min(1, (cur - min) / (max - min))) * 1000f) : 0;
            var val = new Label();
            val.Location = new Point(Pad + 535, y + 7);
            val.Size = new Size(70, 20);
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
            y += 34;
        }

        void ResetDefaults()
        {
            app.W.Density = 1f; app.W.FallScale = 1f; app.W.WindScale = 1f;
            app.W.RainIntensity = 1f; app.W.RainSlant = 1f; app.W.SnowAmount = 1f; app.W.SnowStyle = 0;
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
            if (copyBtn.Text != Loc.T("Copy state") && DateTime.Now.Millisecond % 1000 < 250) copyBtn.Text = Loc.T("Copy state");
            var w = app.W; var a = app.A;
            int rest = 0;
            foreach (var l in w.Leaves) if (l.Resting) rest++;
            var snow = w.Get<Snow>();
            sb.Length = 0;
            sb.AppendLine("backend: " + (Gpu.Available ? "GPU" + (Gpu.AdapterName != null ? " (" + Gpu.AdapterName + ")" : "") : "CPU (fallback)"));
            sb.AppendLine("overlay " + app.Overlays.Count + "  finestre " + w.Wins.Count + "  schermo " + w.Virt.Width + "x" + w.Virt.Height + "  scala " + w.S.ToString("0.0", CultureInfo.InvariantCulture));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "fps {0:0.0}  frame {1:0.0} ms  step {2:0.00} ms  render {3:0.00} ms",
                app.pFps, app.pFrameMs, app.pStepMs, app.pRenderMs));
            sb.AppendLine("foglie " + w.Leaves.Count + " (posate " + rest + ")  fiocchi " + (snow != null ? snow.Flakes.Count : 0)
                + "  densità " + w.Density.ToString("0.00", CultureInfo.InvariantCulture));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0} · {1} · {2:0.0}°C · sole {3:0.0}° · ora {4:0.0}",
                Loc.SeasonName(w.Sky.Season), Weather.Describe(w.Weather.Kind), w.Sky.Temperature, w.Sky.SunElev, w.Sky.Hour));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "vento {0:0.0}  raffica {1}  pioggia {2:0.00}  neve {3:0.00}  temporale {4:0.00}  idle {5:0}s",
                w.Wind, w.GustActive ? "sì" : "no", w.Weather.Precip, w.Weather.Snowy(w.Sky) ? w.Weather.Precip : 0f, w.Weather.Storminess, w.Idle));
            sb.AppendLine("pausa: " + (app.Paused ? "sì" : "no") + "  stile neve: " + w.SnowStyle + "  fps30: " + (app.Fps30 ? "sì" : "no"));
            sb.AppendLine();
            sb.AppendLine("AUDIO  aperto: " + (a.IsOpen ? "sì" : "no") + "  aperture: " + a.Opens
                + "  master: " + a.Master.ToString("0.00", CultureInfo.InvariantCulture)
                + "  idle: " + (a.Idle ? "sì" : "no") + "  udibile: " + (a.AudibleNow ? "sì" : "no")
                + "  voci: " + a.VoiceCount);
            sb.AppendLine("  device: " + (a.DeviceName.Length > 0 ? a.DeviceName : "-"));
            sb.AppendLine("  pioggia " + a.Ambient("rain") + "  vento " + a.Ambient("wind") + "  grilli " + a.Ambient("crickets"));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "  gaps {0} (max {1:0} ms)  underrun {2}  writefail {3}  silent {4}  quiet {5} (max {6} ms)  stall {7} (max {8} ms)  posfail {9}",
                a.Gaps, a.MaxGapMs, a.Underruns, a.WriteFails, a.Silences, a.QuietEvents, a.MaxQuietMs, a.Stalls, a.MaxStallMs, a.PosFails));
            sb.AppendLine("  ultimo errore audio: " + (a.LastError.Length > 0 ? a.LastError : "-"));
            sb.AppendLine("ultimo errore frame: " + (app.pLastError.Length > 0 ? app.pLastError : "-"));
            string text = sb.ToString();
            if (state.Text != text) state.Text = text;
        }
    }
}
