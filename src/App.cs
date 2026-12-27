using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Autumn
{
    class App : ApplicationContext
    {
        readonly List<Overlay> overlays = new List<Overlay>();
        readonly HashSet<IntPtr> own = new HashSet<IntPtr>();
        readonly Painter painter = new Painter();
        float scale;
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly DesktopWindows desk;
        World world;
        readonly Audio audio;
        readonly NotifyIcon tray;
        readonly Control ui;
        readonly EventWaitHandle gustEv, stopEv, dumpEv, cmdEv;
        readonly string logPath = Path.Combine(Path.GetTempPath(), "autumn.log");
        readonly string dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Autumn");
        Thread pacer;
        volatile bool running = true;
        int pending;
        double last, statT, stepMs, paintMs, topT;
        int statFrames;
        double fpsT; int fpsFrames; double stepAcc, renderAcc; int accFrames;
        volatile bool stopped, stopApplied;
        bool stopping, locked;
        public int SoundLevel = 1;             // 0 off, 1 quiet, 2 full
        public bool Fps30;                     // limite 30 fps (pannello)
        // Valori live per il pannello di stato.
        public double pFps, pFrameMs, pStepMs, pRenderMs;
        public string pLastError = "";
        ToolStripMenuItem titleItem, pauseItem, densityItem, endItem;
        ToolStripMenuItem[] seasonItems, weatherItems, timeItems, soundItems, langItems;
        ToolStripMenuItem startupItem;
        DiagPanel panel;
        public World W { get { return world; } }
        public bool Paused { get { return stopped; } }
        public Audio A { get { return audio; } }
        public List<Overlay> Overlays { get { return overlays; } }

        public App(IntPtr foreground, string id)
        {
            ui = new Control();
            ui.CreateControl();
            scale = PrimaryScale();
            BuildOverlays();
            desk = new DesktopWindows(own);
            audio = new Audio();
            Audio.Log = delegate(string s) { Log(s); };
            world = NewWorld(foreground);
            LoadSettings();
            if (world.Journal.Stat("runs") == 0) world.Journal.Log(DateTime.Now, Loc.T("Autumn arrived on this desktop."));
            world.Journal.Count("runs", 1);

            tray = new NotifyIcon();
            int ico = SystemInformation.SmallIconSize.Width;
            using (var bmp = LeafLook.RenderIcon(ico)) tray.Icon = Icon.FromHandle(bmp.GetHicon());
            tray.Text = "Autumn";
            tray.ContextMenuStrip = BuildMenu();
            tray.DoubleClick += delegate { OpenAlmanac(); };
            tray.Visible = true;
            tray.ShowBalloonTip(9000, Greeting(), world.Journal.Stat("runs") <= 1
                ? Loc.T("Drag a window. Give one a shake. Sweep your mouse through a pile.\nDouble-click the leaf down here for the Almanac.")
                : Loc.T("Your desktop kept its leaves while you were gone. Double-click the leaf for the Almanac."), ToolTipIcon.None);

            gustEv = new EventWaitHandle(false, EventResetMode.AutoReset, id + ".gust");
            stopEv = new EventWaitHandle(false, EventResetMode.AutoReset, id + ".stop");
            dumpEv = new EventWaitHandle(false, EventResetMode.AutoReset, id + ".dump");
            cmdEv = new EventWaitHandle(false, EventResetMode.AutoReset, id + ".cmd");

            try { var fi = new FileInfo(logPath); if (fi.Exists && fi.Length > 256 * 1024) fi.Delete(); } catch { }
            SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
            SystemEvents.SessionSwitch += OnSessionSwitch;
            SystemEvents.SessionEnding += delegate { SaveState(); };
            Log("start scale=" + scale + " overlays=" + overlays.Count + " place=" + world.Sky.Place + " season=" + world.Sky.Season);

            pacer = new Thread(Pace);
            pacer.IsBackground = true;
            pacer.Start();
        }

        string Greeting()
        {
            world.Sky.Update(0);
            var sky = world.Sky;
            int h = DateTime.Now.Hour;
            string hello = h < 5 ? Loc.T("Still up?") : h < 12 ? Loc.T("Good morning.") : h < 17 ? Loc.T("Good afternoon.") : h < 22 ? Loc.T("Good evening.") : Loc.T("Good night.");
            string temp = string.Format(CultureInfo.InvariantCulture, "{0:0}°C", sky.Temperature);
            return hello + " " + Loc.F("{0}, {1} on your desktop", Loc.SeasonName(sky.Season), temp);
        }

        static float PrimaryScale()
        {
            float s = 1f;
            Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr h, IntPtr dc, ref Native.RECT r, IntPtr d)
            {
                var mi = new Native.MONITORINFO(); mi.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(mi);
                Native.GetMonitorInfo(h, ref mi);
                if ((mi.dwFlags & 1) != 0) { uint dx, dy; if (Native.GetDpiForMonitor(h, 0, out dx, out dy) == 0) s = dx / 96f; }
                return true;
            }, IntPtr.Zero);
            return s;
        }

        void BuildOverlays()
        {
            foreach (var o in overlays) { own.Remove(o.Handle); o.Close(); o.Dispose(); }
            overlays.Clear();
            var mons = new List<Native.RECT>();
            Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr h, IntPtr dc, ref Native.RECT r, IntPtr d) { mons.Add(r); return true; }, IntPtr.Zero);
            foreach (var m in mons)
            {
                var o = new Overlay(Rectangle.FromLTRB(m.Left, m.Top, m.Right, m.Bottom));
                o.Show();
                own.Add(o.Handle);
                overlays.Add(o);
            }
        }

        // ---------------------------------------------------------------- tray menu

        ContextMenuStrip BuildMenu()
        {
            var menu = new ContextMenuStrip();
            titleItem = new ToolStripMenuItem("Autumn") { Enabled = false };
            titleItem.Font = new Font(titleItem.Font, FontStyle.Bold);
            menu.Items.Add(titleItem);
            var alm = new ToolStripMenuItem(Loc.T("Almanac…"), null, delegate { OpenAlmanac(); });
            alm.Font = new Font(alm.Font, FontStyle.Regular);
            menu.Items.Add(alm);
            menu.Items.Add(new ToolStripMenuItem(Loc.T("Panel…"), null, delegate { OpenPanel(); }));
            menu.Items.Add(new ToolStripSeparator());

            var seasons = new ToolStripMenuItem(Loc.T("Season"));
            string[] sn = { Loc.T("Follow the calendar"), Loc.T("Spring"), Loc.T("Summer"), Loc.T("Autumn"), Loc.T("Winter") };
            seasonItems = new ToolStripMenuItem[sn.Length];
            for (int i = 0; i < sn.Length; i++)
            {
                int k = i - 1;
                seasonItems[i] = new ToolStripMenuItem(sn[i], null, delegate { SetSeason(k); });
                seasons.DropDownItems.Add(seasonItems[i]);
                if (i == 0) seasons.DropDownItems.Add(new ToolStripSeparator());
            }
            menu.Items.Add(seasons);

            var weather = new ToolStripMenuItem(Loc.T("Weather"));
            string[] wn = { Loc.T("Let it be"), Loc.T("Clear"), Loc.T("Breezy"), Loc.T("Rain"), Loc.T("Thunderstorm"), Loc.T("Snow"), Loc.T("Blizzard") };
            weatherItems = new ToolStripMenuItem[wn.Length];
            for (int i = 0; i < wn.Length; i++)
            {
                int k = i - 1;
                weatherItems[i] = new ToolStripMenuItem(wn[i], null, delegate { SetWeather(k); });
                weather.DropDownItems.Add(weatherItems[i]);
                if (i == 0) weather.DropDownItems.Add(new ToolStripSeparator());
            }
            menu.Items.Add(weather);

            var time = new ToolStripMenuItem(Loc.T("Time of day"));
            string[] tn = { Loc.T("Real time"), Loc.T("Dawn"), Loc.T("Noon"), Loc.T("Dusk"), Loc.T("Midnight") };
            timeItems = new ToolStripMenuItem[tn.Length];
            for (int i = 0; i < tn.Length; i++)
            {
                int k = i;
                timeItems[i] = new ToolStripMenuItem(tn[i], null, delegate { SetTime(k); });
                time.DropDownItems.Add(timeItems[i]);
                if (i == 0) time.DropDownItems.Add(new ToolStripSeparator());
            }
            menu.Items.Add(time);
            menu.Items.Add(new ToolStripSeparator());

            menu.Items.Add(Loc.T("Summon a gust"), null, delegate { if (world != null) world.StartGust(380); });
            densityItem = new ToolStripMenuItem(Loc.T("More leaves"), null, delegate
            {
                if (world == null) return;
                world.Density = world.Density < 1.4f ? 1.9f : 1f;
                SaveSettings();
            });
            menu.Items.Add(densityItem);
            var sound = new ToolStripMenuItem(Loc.T("Sound"));
            string[] so = { Loc.T("Off"), Loc.T("Quiet"), Loc.T("Full") };
            soundItems = new ToolStripMenuItem[3];
            for (int i = 0; i < 3; i++) { int k = i; soundItems[i] = new ToolStripMenuItem(so[i], null, delegate { SoundLevel = k; SaveSettings(); }); sound.DropDownItems.Add(soundItems[i]); }
            menu.Items.Add(sound);
            pauseItem = new ToolStripMenuItem(Loc.T("Stop"), null, delegate { ToggleStop(); });
            menu.Items.Add(pauseItem);
            startupItem = new ToolStripMenuItem(Loc.T("Start with Windows"), null, delegate
            {
                SetAutostart(!AutostartOn());
                RefreshMenu();
            });
            menu.Items.Add(startupItem);
            var language = new ToolStripMenuItem(Loc.T("Language"));
            langItems = new ToolStripMenuItem[Loc.Codes.Length];
            for (int i = 0; i < Loc.Codes.Length; i++)
            {
                string code = Loc.Codes[i];
                langItems[i] = new ToolStripMenuItem(Loc.Names[i], null, delegate { SetLanguage(code); });
                language.DropDownItems.Add(langItems[i]);
            }
            menu.Items.Add(language);
            menu.Items.Add(new ToolStripSeparator());
            endItem = new ToolStripMenuItem(Loc.EndSeason(world.Sky.Season), null, delegate { BeginEnd(); });
            menu.Items.Add(endItem);
            menu.Opening += delegate { RefreshMenu(); };
            return menu;
        }

        void RefreshMenu()
        {
            if (world == null)
            {
                titleItem.Text = "Autumn";
                pauseItem.Text = Loc.T("Start");
                startupItem.Checked = AutostartOn();
                return;
            }
            var sky = world.Sky;
            string part = sky.IsNight ? "night" : sky.SunElev < 6 ? (sky.Hour < 12 ? "dawn" : "dusk") : sky.Hour < 12 ? "morning" : sky.Hour < 17 ? "afternoon" : "evening";
            titleItem.Text = Loc.SeasonName(sky.Season) + " · " + Weather.Describe(world.Weather.Kind) + " · " + Loc.T(part);
            for (int i = 0; i < seasonItems.Length; i++) seasonItems[i].Checked = sky.SeasonOverride == i - 1;
            for (int i = 0; i < weatherItems.Length; i++) weatherItems[i].Checked = world.Weather.Override == i - 1;
            int t = sky.HourOverride < 0 ? 0 : timePreset;
            for (int i = 0; i < timeItems.Length; i++) timeItems[i].Checked = t == i;
            for (int i = 0; i < 3; i++) soundItems[i].Checked = SoundLevel == i;
            if (langItems != null)
                for (int i = 0; i < langItems.Length; i++) langItems[i].Checked = Loc.Codes[i] == Loc.Language;
            densityItem.Text = world.Density > 1.4f ? Loc.T("Fewer leaves") : Loc.T("More leaves");
            pauseItem.Text = stopped ? Loc.T("Start") : Loc.T("Stop");
            startupItem.Checked = AutostartOn();
            endItem.Text = Loc.EndSeason(sky.Season);
        }

        int timePreset;
        string lastErr = "";
        double lastErrT;
        volatile bool onBattery;
        int vblank;
        double powerT;
        Almanac almanac;

        void OpenPanel()
        {
            if (world == null) return;
            if (panel != null && !panel.IsDisposed) { panel.Activate(); return; }
            panel = new DiagPanel(this);
            panel.Show();
        }

        void OpenAlmanac()
        {
            if (world == null) return;
            if (almanac != null && !almanac.IsDisposed) { almanac.Activate(); return; }
            // Not added to our own windows: leaves may land on the Almanac too.
            almanac = new Almanac(world, delegate { var ev = world.Get<Events>(); if (ev != null) ev.StartYear(world); });
            almanac.Show();
        }

        void SetSeason(int k)
        {
            if (world == null) return;
            world.Sky.SeasonOverride = k;
            if (world.Weather.Override < 0) world.Weather.SpellLeft = Math.Min(world.Weather.SpellLeft, 3);
            SaveSettings();
        }

        void SetWeather(int k)
        {
            if (world == null) return;
            world.Weather.Force(k);
            bool cold = k == (int)WeatherKind.Snow || k == (int)WeatherKind.Blizzard;
            world.Sky.ColdOverride = 0;
            world.Sky.Update(0);
            if (cold && world.Sky.Temperature > -3) world.Sky.ColdOverride = -3 - world.Sky.Temperature;
        }

        void SetTime(int preset)
        {
            if (world == null) return;
            timePreset = preset;
            if (preset == 0) { world.Sky.HourOverride = -1; return; }
            DateTime rise, set;
            world.Sky.SunTimes(DateTime.Now, out rise, out set);
            float riseH = rise == DateTime.MinValue ? 6.5f : (float)rise.TimeOfDay.TotalHours;
            float setH = set == DateTime.MinValue ? 18.5f : (float)set.TimeOfDay.TotalHours;
            world.Sky.HourOverride = preset == 1 ? riseH + 0.1f : preset == 2 ? 12.5f : preset == 3 ? setH - 0.1f : 0.5f;
        }

        // ---------------------------------------------------------------- settings and saved state

        static float GetFloat(Dictionary<string, string> x, string k, float def, float min, float max)
        {
            string v; float f;
            if (x.TryGetValue(k, out v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f))
                return Math.Max(min, Math.Min(max, f));
            return def;
        }

        void LoadSettings()
        {
            var x = world.Journal.Extra;
            string v;
            x.Remove("taskbarLeaves"); x.Remove("taskbarSnow");   // non si ripristina piu' nulla a terra
            if (x.TryGetValue("language", out v) && Loc.IsValid(v)) Loc.Language = v;
            if (x.TryGetValue("sound", out v)) int.TryParse(v, out SoundLevel);
            if (x.TryGetValue("season", out v)) { int s; if (int.TryParse(v, out s)) world.Sky.SeasonOverride = s; }
            world.Density = GetFloat(x, "density", 1f, 0.2f, 3.5f);
            world.FallScale = GetFloat(x, "fall", 1f, 0.3f, 2f);
            world.WindScale = GetFloat(x, "wind", 1f, 0f, 2.5f);
            world.RainIntensity = GetFloat(x, "rainI", 1f, 0.2f, 2f);
            world.RainSlant = GetFloat(x, "rainS", 1f, 0f, 3f);
            world.SnowAmount = GetFloat(x, "snowA", 1f, 0.2f, 2.5f);
            world.MouseWind = GetFloat(x, "mouseWind", 1f, 0f, 2.5f);
            if (x.TryGetValue("snowStyle", out v)) { int st; if (int.TryParse(v, out st)) world.SnowStyle = Math.Max(0, Math.Min(3, st)); }
            if (x.TryGetValue("fps30", out v)) Fps30 = v == "1" || v == "true";
            audio.VolMaster = GetFloat(x, "volMaster", 1f, 0f, 1.5f);
            audio.VolRain = GetFloat(x, "volRain", 1f, 0f, 2f);
            audio.VolWind = GetFloat(x, "volWind", 1f, 0f, 2f);
            audio.VolCrickets = GetFloat(x, "volCrickets", 1f, 0f, 2f);
        }

        public void SaveSettings()
        {
            var x = world.Journal.Extra;
            x["language"] = Loc.Language;
            x["sound"] = SoundLevel.ToString();
            x["season"] = world.Sky.SeasonOverride.ToString();
            x["density"] = world.Density.ToString("R", CultureInfo.InvariantCulture);
            x["fall"] = world.FallScale.ToString("R", CultureInfo.InvariantCulture);
            x["wind"] = world.WindScale.ToString("R", CultureInfo.InvariantCulture);
            x["rainI"] = world.RainIntensity.ToString("R", CultureInfo.InvariantCulture);
            x["rainS"] = world.RainSlant.ToString("R", CultureInfo.InvariantCulture);
            x["snowA"] = world.SnowAmount.ToString("R", CultureInfo.InvariantCulture);
            x["mouseWind"] = world.MouseWind.ToString("R", CultureInfo.InvariantCulture);
            x["snowStyle"] = world.SnowStyle.ToString();
            x["fps30"] = Fps30 ? "1" : "0";
            x["volMaster"] = audio.VolMaster.ToString("R", CultureInfo.InvariantCulture);
            x["volRain"] = audio.VolRain.ToString("R", CultureInfo.InvariantCulture);
            x["volWind"] = audio.VolWind.ToString("R", CultureInfo.InvariantCulture);
            x["volCrickets"] = audio.VolCrickets.ToString("R", CultureInfo.InvariantCulture);
            world.Journal.Dirty = true;
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "Autumn";

        bool AutostartOn()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey, false))
                    return k != null && k.GetValue(RunName) != null;
            }
            catch (Exception) { return false; }
        }

        void SetAutostart(bool on)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (k == null) return;
                    if (on) k.SetValue(RunName, "\"" + Application.ExecutablePath + "\"");
                    else k.DeleteValue(RunName, false);
                }
            }
            catch (Exception ex) { Log("autostart error: " + ex.Message); }
        }

        World NewWorld(IntPtr foreground)
        {
            var w = new World(desk, scale, Environment.TickCount);
            w.FirstTargetHandle = foreground;
            Setup.AddSystems(w);
            w.Sound = audio;
            w.Journal.Path = Path.Combine(dataDir, "almanac.txt");
            w.Journal.Load();
            w.Journal.Announce += (title, body) => ui.BeginInvoke((Action)delegate { if (tray != null) tray.ShowBalloonTip(8000, title, body, ToolTipIcon.None); });
            return w;
        }

        void ToggleStop()
        {
            if (stopping) return;
            stopped = !stopped;
            if (stopped) SaveState();
        }

        // Stop: si butta via la scena (oggetti, sprite, cache), si liberano i buffer dell'overlay e
        // si restituisce la memoria al sistema; ad Avvia si ricrea tutto da zero.
        void ReleaseScene()
        {
            if (almanac != null && !almanac.IsDisposed) almanac.Close();
            if (panel != null && !panel.IsDisposed) panel.Close();
            world = null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect(2, GCCollectionMode.Forced, true, true);
            Native.TrimWorkingSet();
        }

        void SetLanguage(string lang)
        {
            if (!Loc.IsValid(lang) || Loc.Language == lang) return;
            Loc.Language = lang;
            SaveSettings();
            tray.ContextMenuStrip = BuildMenu();
            RefreshMenu();
            if (almanac != null && !almanac.IsDisposed)
            {
                almanac.Text = Loc.T("Almanac");
                almanac.Invalidate();
            }
        }

        // Keep the scene as it was before the farewell gust blows it away.
        void BeginEnd()
        {
            if (stopping) return;
            if (world == null) { stopped = false; Quit(); return; }
            SaveState(true);
            stopped = false;
            stopping = true;
        }

        void SaveState() { SaveState(!stopping); }

        void SaveState(bool scene)
        {
            if (world == null) return;
            try
            {
                SaveSettings();
                world.Journal.Save(world);
            }
            catch (Exception ex) { Log("save error: " + ex.Message); }
        }

        // ---------------------------------------------------------------- the frame loop

        // Frames are paced to the compositor's vblank on a worker thread, executed on the UI thread.
        void Pace()
        {
            Action frame = Frame;
            var handles = new WaitHandle[] { gustEv, stopEv, dumpEv, cmdEv };
            while (running)
            {
                long t0 = clock.ElapsedTicks;
                if (Native.DwmFlush() != 0) Thread.Sleep(16);
                if ((clock.ElapsedTicks - t0) * 1000.0 / Stopwatch.Frequency < 3) Thread.Sleep(12);
                if (stopped)
                {
                    int s0 = WaitHandle.WaitAny(handles, 200);
                    if (s0 == 0) Post(delegate { if (world != null) world.StartGust(380); });
                    else if (s0 == 1) Post(BeginEnd);
                    else if (s0 == 2) Post(Dump);
                    else if (s0 == 3) Post(ReadCommand);
                    continue;
                }
                int sig = WaitHandle.WaitAny(handles, 0);
                if (sig == 0) Post(delegate { if (world != null) world.StartGust(380); });
                else if (sig == 1) Post(BeginEnd);
                else if (sig == 2) Post(Dump);
                else if (sig == 3) Post(ReadCommand);
                // On battery (or 30 fps cap from the panel), every other vblank is enough.
                if ((onBattery || Fps30) && (++vblank & 1) == 1) continue;
                if (Interlocked.CompareExchange(ref pending, 1, 0) == 0 && !Post(frame)) break;
            }
        }

        bool Post(Action a)
        {
            try { ui.BeginInvoke(a); return true; } catch { return false; }
        }

        void Frame()
        {
            try
            {
                double now = clock.Elapsed.TotalSeconds;
                float dt = (float)Math.Min(0.05, now - last);
                last = now;
                if (stopped)
                {
                    if (!stopApplied)
                    {
                        stopApplied = true;
                        audio.StopNow();
                        foreach (var o in overlays) { o.SetHit(false); o.HideOverlay(); o.Release(); }
                        ReleaseScene();
                    }
                    return;
                }
                if (stopApplied)
                {
                    stopApplied = false;
                    if (world == null) { world = NewWorld(IntPtr.Zero); LoadSettings(); }
                    foreach (var o in overlays) o.ShowOverlay();
                    last = clock.Elapsed.TotalSeconds;
                }
                bool hide = locked || FullscreenForeground();
                audio.Master = SoundLevel == 0 ? 0 : SoundLevel == 1 ? 0.35f : 0.8f;
                audio.Idle = hide || Native.IdleSeconds() > 90;
                audio.CricketTemperature(world.Sky.Temperature);
                if (hide)
                {
                    foreach (var o in overlays) { o.Frame(world, painter, true); o.SetHit(false); }
                    return;
                }
                double t0 = clock.Elapsed.TotalMilliseconds;
                world.Idle = Native.IdleSeconds();
                world.MouseDown = Native.PrimaryDown();
                Native.POINT p;
                bool cur = Native.GetCursorPos(out p);
                if (stopping && world.StepStopping(dt)) { Quit(); return; }
                world.Step(dt, cur, p.X, p.Y);
                var wd = world.Get<Widgets>();
                bool hitWidget = wd != null && (wd.CursorOver(world) || wd.Dragging);
                foreach (var o in overlays) o.SetHit(hitWidget && o.Area.Contains(p.X, p.Y));
                double t1 = clock.Elapsed.TotalMilliseconds;
                foreach (var o in overlays) o.Frame(world, painter, false);
                double t2 = clock.Elapsed.TotalMilliseconds;
                stepMs += t1 - t0; paintMs += t2 - t1; statFrames++;
                stepAcc += t1 - t0; renderAcc += t2 - t1; accFrames++; fpsFrames++;
                if (now - fpsT >= 1.0)
                {
                    pFps = fpsFrames / (now - fpsT);
                    if (accFrames > 0) { pStepMs = stepAcc / accFrames; pRenderMs = renderAcc / accFrames; pFrameMs = 1000.0 / Math.Max(0.001, pFps); }
                    fpsT = now; fpsFrames = 0; stepAcc = renderAcc = 0; accFrames = 0;
                }
                topT += dt;
                if (topT > 2) { topT = 0; foreach (var o in overlays) o.KeepOnTop(); }
                powerT += dt;
                if (powerT > 10) { powerT = 0; onBattery = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline; }
                if (world.Journal.Dirty && world.Time % 30 < dt) SaveState();
                if (now - statT > (now < 120 ? 15 : 60))
                {
                    int rest = 0;
                    foreach (var l in world.Leaves) if (l.Resting) rest++;
                    var snow = world.Get<Snow>();
                    Log(string.Format("fps={0:0.0} step={1:0.00}ms paint+present={2:0.00}ms leaves={3} resting={4} flakes={5} {6} {7} {8:0.0}C sun={9:0.0}",
                        statFrames / (now - statT), stepMs / statFrames, paintMs / statFrames, world.Leaves.Count, rest, snow != null ? snow.Flakes.Count : 0,
                        world.Sky.Season, world.Weather.Kind, world.Sky.Temperature, world.Sky.SunElev) + " | " + Stats.Take(statFrames)
                        + string.Format(" | audio open={0} opens={1} idle={2:0}s {3}", audio.IsOpen, audio.Opens, world.Idle, audio.LastError) + audio.Stats());
                    statT = now; stepMs = paintMs = 0; statFrames = 0;
                }
            }
            catch (Exception ex)
            {
                // Log each distinct failure at most every ten seconds so a repeating fault can't flood the disk.
                string key = ex.GetType().Name + ex.TargetSite;
                double nowS = clock.Elapsed.TotalSeconds;
                if (key != lastErr || nowS - lastErrT > 10) { Log("frame error: " + ex); lastErr = key; lastErrT = nowS; }
                pLastError = DateTime.Now.ToString("HH:mm:ss ") + ex.GetType().Name + ": " + ex.Message;
            }
            finally { Interlocked.Exchange(ref pending, 0); }
        }

        bool FullscreenForeground()
        {
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero || own.Contains(fg)) return false;
            string cls = Native.ClassOf(fg);
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd") return false;
            Native.RECT r;
            if (!Native.GetWindowRect(fg, out r)) return false;
            foreach (var o in overlays)
                if (r.Left <= o.Area.Left && r.Top <= o.Area.Top && r.Right >= o.Area.Right && r.Bottom >= o.Area.Bottom) return true;
            return false;
        }

        // ---------------------------------------------------------------- commands (Autumn.exe --set ...)

        void ReadCommand()
        {
            if (world == null) return;
            string path = Path.Combine(Path.GetTempPath(), "autumn.cmd");
            string text;
            try { text = File.ReadAllText(path); File.Delete(path); } catch { return; }
            Log("command: " + text);
            foreach (var tok in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = tok.Split('=');
                string k = kv[0].ToLowerInvariant(), v = kv.Length > 1 ? kv[1].ToLowerInvariant() : "";
                if (k == "season") SetSeason(Array.IndexOf(new[] { "spring", "summer", "autumn", "winter" }, v));
                else if (k == "weather") SetWeather(Array.IndexOf(new[] { "clear", "breezy", "rain", "storm", "snow", "blizzard" }, v));
                else if (k == "hour") { float h; if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out h)) world.Sky.HourOverride = h; else world.Sky.HourOverride = -1; }
                else if (k == "gust") world.StartGust(400);
                else if (k == "save") SaveState();
                else if (k == "event") world.Trigger(v);
                else if (k == "sound") { int s; if (int.TryParse(v, out s)) SoundLevel = s; }
            }
        }

        // Debug aid: the overlay's own pixels (never screen content) over window outlines.
        void Dump()
        {
            if (world == null) return;
            string dir = Path.GetTempPath();
            var sb = new StringBuilder();
            foreach (var w in world.Wins)
                sb.AppendLine(string.Format("{0} {1},{2},{3},{4} hold={5}", Native.ClassOf(w.H), w.Left, w.Top, w.Right, w.Bottom, w.CanHold));
            foreach (var e in world.LedgeList) sb.AppendLine(string.Format("ledge y={0} {1}..{2}", e.Y, e.X0, e.X1));
            sb.AppendLine(string.Format("season={0} weather={1} temp={2:0.0} sun={3:0.0} moon={4:0.00} wind={5:0}", world.Sky.Season, world.Weather.Kind, world.Sky.Temperature, world.Sky.SunElev, world.Sky.MoonPhase, world.Wind));
            File.WriteAllText(Path.Combine(dir, "autumn_windows.txt"), sb.ToString());
            for (int i = 0; i < overlays.Count; i++)
            {
                var o = overlays[i];
                using (var leaves = o.Snapshot())
                using (var bmp = new Bitmap(o.Area.Width, o.Area.Height, PixelFormat.Format32bppPArgb))
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.FromArgb(40, 44, 52));
                    for (int k = world.Wins.Count - 1; k >= 0; k--)
                    {
                        var w = world.Wins[k];
                        var r = new Rectangle(w.Left - o.Area.Left, w.Top - o.Area.Top, w.Width, w.Bottom - w.Top);
                        using (var br = new SolidBrush(w.IsTaskbar ? Color.FromArgb(20, 20, 24) : Color.FromArgb(205, 208, 216))) g.FillRectangle(br, r);
                        using (var pen = new Pen(Color.FromArgb(90, 90, 100))) g.DrawRectangle(pen, r);
                    }
                    g.DrawImageUnscaled(leaves, 0, 0);
                    bmp.Save(Path.Combine(dir, "autumn_frame" + i + ".png"), ImageFormat.Png);
                }
            }
            Log("dumped frame");
        }

        void OnDisplayChanged(object s, EventArgs e)
        {
            ui.BeginInvoke((Action)delegate
            {
                BuildOverlays();
                desk.RefreshMonitors();
                if (stopped)
                {
                    foreach (var o in overlays) { o.SetHit(false); o.HideOverlay(); o.Release(); }
                    Log("display changed while stopped; overlays=" + overlays.Count);
                    return;
                }
                if (world != null) world.RefreshMonitors();
                Log("display changed; overlays=" + overlays.Count);
            });
        }

        void OnSessionSwitch(object s, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock || e.Reason == SessionSwitchReason.ConsoleDisconnect) { locked = true; SaveState(); }
            if (e.Reason == SessionSwitchReason.SessionUnlock || e.Reason == SessionSwitchReason.ConsoleConnect) locked = false;
        }

        void Quit()
        {
            running = false;
            SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            SaveState();
            tray.Visible = false;
            tray.Dispose();
            audio.Dispose();
            foreach (var o in overlays) { o.Close(); o.Dispose(); }
            Log("goodbye");
            ExitThread();
        }

        void Log(string s)
        {
            try { File.AppendAllText(logPath, DateTime.Now.ToString("HH:mm:ss ") + s + Environment.NewLine); } catch { }
        }
    }
}
