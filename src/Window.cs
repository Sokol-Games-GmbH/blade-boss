#if !CLI
// Tray icon, the small black-green window and the 2-second loop that ties everything together.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace BladeControl
{
    struct Sample { public int Cpu, Gpu, CpuTemp, GpuTemp; public double CpuWatts, GpuWatts; }

    // What the window shows; filled by Tray every tick.
    sealed class View
    {
        public Mode Mode; public bool Boosted, AutoStart, Error, FanMax;
        public byte GpuLevel;
        public int Load, Temp = -1; public double Watts = -1, Ghz = -1, MaxWatts = -1, MaxGhz = -1;
        public int GpuLoad = -1, GpuTemp = -1; public double GpuWatts = -1, GpuGhz = -1, GpuMaxWatts = -1, GpuMaxGhz = -1;
        public int Fan1 = -1, Fan2 = -1;
        public string Line1 = "", Line2 = ""; public bool Cooling;
        public string Hardware = "";
        public readonly List<Sample> History = new List<Sample>(); // one per tick, collected with the window closed too
    }

    sealed class Panel : Form
    {
        static readonly Color Back = Color.FromArgb(10, 10, 10), Card = Color.FromArgb(22, 22, 22), Hover = Color.FromArgb(38, 38, 38),
            Edge = Color.FromArgb(48, 48, 48), Green = Color.FromArgb(68, 214, 44), Dim = Color.FromArgb(150, 150, 150), Red = Color.FromArgb(255, 96, 80), Blue = Color.FromArgb(90, 170, 255);
        const int W = 360, Shift = 14, H = 586; // Shift: everything under the header is shifted down by it
        readonly float k;
        readonly View v;
        readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        readonly Rectangle[] modes = { new Rectangle(20, 292, 154, 44), new Rectangle(186, 292, 154, 44), new Rectangle(20, 344, 154, 44), new Rectangle(186, 344, 154, 44) };
        readonly Rectangle[] levels = { new Rectangle(150, 400, 58, 36), new Rectangle(216, 400, 58, 36), new Rectangle(282, 400, 58, 36) };
        readonly Rectangle[] fans = { new Rectangle(150, 444, 91, 36), new Rectangle(249, 444, 91, 36) };
        readonly Rectangle close = new Rectangle(W - 44, 0, 44, 44), auto = new Rectangle(20, 532, 320, 32);
        int hot = -1; // 0..3 modes, 4 close, 5 autostart, 6..8 gpu level, 9..10 fans
        Point grab; bool dragging;
        public Action<Mode> Chosen; public Action<byte> LevelChosen; public Action<bool> FanChosen; public Action AutoClicked; public Action<Point> Moved;

        public Panel(View view, Icon icon)
        {
            v = view;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) k = g.DpiX / 96f;
            Text = "Blade Control"; Icon = icon;
            FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true; KeyPreview = true; BackColor = Back;
            ClientSize = new Size((int)(W * k), (int)(H * k));
        }

        public void Place(Point? saved)
        {
            Rectangle a = Screen.PrimaryScreen.WorkingArea;
            Point p = new Point(a.Right - Width - (int)(12 * k), a.Bottom - Height - (int)(12 * k));
            if (saved.HasValue)
                foreach (Screen s in Screen.AllScreens)
                    if (s.WorkingArea.Contains(new Rectangle(saved.Value, Size))) p = saved.Value;
            Location = p;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
            base.OnFormClosing(e);
        }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Hide(); base.OnKeyDown(e); }

        int Hit(Point p)
        {
            Point l = new Point((int)(p.X / k), (int)(p.Y / k));
            if (close.Contains(l)) return 4;
            l.Y -= Shift;
            for (int i = 0; i < 4; i++) if (modes[i].Contains(l)) return i;
            if (v.Mode != Mode.Quiet) for (int i = 0; i < 3; i++) if (levels[i].Contains(l)) return 6 + i;
            for (int i = 0; i < 2; i++) if (fans[i].Contains(l)) return 9 + i;
            return auto.Contains(l) ? 5 : -1;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging) { Location = new Point(Cursor.Position.X - grab.X, Cursor.Position.Y - grab.Y); return; }
            int h = Hit(e.Location);
            if (h != hot) { hot = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Hit(e.Location) < 0) { dragging = true; grab = e.Location; }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (dragging) { dragging = false; if (Moved != null) Moved(Location); return; }
            if (e.Button != MouseButtons.Left) return;
            int h = Hit(e.Location);
            if (h == 4) Hide();
            else if (h == 5) { if (AutoClicked != null) AutoClicked(); }
            else if (h >= 9) { if (FanChosen != null) FanChosen(h == 10); }
            else if (h >= 6) { if (LevelChosen != null) LevelChosen((byte)(h - 6)); }
            else if (h >= 0 && Chosen != null) Chosen((Mode)h);
            Invalidate();
        }

        Font F(float px, bool bold)
        {
            string key = px + (bold ? "b" : "");
            Font f;
            if (!fonts.TryGetValue(key, out f)) fonts[key] = f = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", px, GraphicsUnit.Pixel);
            return f;
        }
        void Say(Graphics g, string s, float px, bool bold, Color c, RectangleF r, StringAlignment h)
        {
            using (SolidBrush b = new SolidBrush(c))
            using (StringFormat f = new StringFormat(StringFormat.GenericTypographic))
            {
                f.Alignment = h; f.LineAlignment = StringAlignment.Center;
                f.FormatFlags |= StringFormatFlags.NoWrap;
                g.DrawString(s, F(px, bold), b, r, f);
            }
        }
        static void Fill(Graphics g, Color c, RectangleF r) { using (SolidBrush b = new SolidBrush(c)) g.FillRectangle(b, r); }
        static void Frame(Graphics g, Color c, Rectangle r) { using (Pen p = new Pen(c, 1)) g.DrawRectangle(p, r); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.ScaleTransform(k, k);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            Frame(g, Edge, new Rectangle(0, 0, W - 1, H - 1));
            Fill(g, Green, new RectangleF(0, 0, W, 2));
            Say(g, "BLADE CONTROL", 14, true, Green, new RectangleF(20, 14, 200, 20), StringAlignment.Near);
            Say(g, "v" + App.Version, 11, false, Dim, new RectangleF(138, 14, 60, 20), StringAlignment.Near);
            using (Pen p = new Pen(hot == 4 ? Color.White : Dim, 1.6f)) { g.DrawLine(p, 330, 18, 341, 29); g.DrawLine(p, 341, 18, 330, 29); }

            Say(g, v.Hardware, 11, false, Dim, new RectangleF(20, 34, 320, 18), StringAlignment.Near);
            g.TranslateTransform(0, Shift);

            Meter(g, 20, L.T("PROCESSOR", "ПРОЦЕССОР"), v.Load, v.Temp, v.Watts, v.MaxWatts, v.Ghz, v.MaxGhz);
            Meter(g, 186, L.T("GRAPHICS", "ВИДЕОКАРТА"), v.GpuLoad, v.GpuTemp, v.GpuWatts, v.GpuMaxWatts, v.GpuGhz, v.GpuMaxGhz);
            Graph(g, new Rectangle(20, 184, 320, 96));

            string[] names = { L.T("QUIET", "ТИХО"), L.T("AUTO", "АВТО"), L.T("BUILD", "СБОРКА"), L.T("MAXIMUM", "МАКСИМУМ") };
            string[] levelNames = { L.T("LOW", "МИН"), L.T("MID", "СРЕДН"), L.T("HIGH", "МАКС") };
            for (int i = 0; i < 4; i++)
            {
                bool on = (int)v.Mode == i;
                Fill(g, on ? Green : hot == i ? Hover : Card, modes[i]);
                if (!on) Frame(g, hot == i ? Green : Edge, modes[i]);
                Say(g, names[i], 14, true, on ? Color.Black : Color.White, modes[i], StringAlignment.Center);
            }
            bool own = v.Mode == Mode.Quiet; // silent mode limits the card itself
            Say(g, L.T("GRAPHICS", "ВИДЕОКАРТА"), 11, false, Dim, new RectangleF(20, 400, 94, 36), StringAlignment.Near);
            for (int i = 0; i < 3; i++)
            {
                bool on = !own && v.GpuLevel == i;
                Fill(g, on ? Green : hot == 6 + i ? Hover : Card, levels[i]);
                if (!on) Frame(g, hot == 6 + i ? Green : Edge, levels[i]);
                Say(g, levelNames[i], 12, true, on ? Color.Black : own ? Color.FromArgb(90, 90, 90) : Color.White, levels[i], StringAlignment.Center);
            }
            Say(g, L.T("FANS", "ВЕНТИЛЯТОРЫ"), 11, false, Dim, new RectangleF(20, 444, 96, 18), StringAlignment.Near);
            if (v.Fan1 < 0) Say(g, L.T("no data", "нет данных"), 12, false, Dim, new RectangleF(20, 460, 120, 20), StringAlignment.Near);
            else // one number: the two fans always run within 100-200 rpm of each other
            {
                Say(g, Math.Max(v.Fan1, v.Fan2).ToString(), 17, true, Color.White, new RectangleF(20, 459, 50, 22), StringAlignment.Near);
                Say(g, L.T("rpm", "об/мин"), 11, false, Dim, new RectangleF(66, 462, 60, 18), StringAlignment.Near);
            }
            for (int i = 0; i < 2; i++)
            {
                bool on = v.FanMax == (i == 1);
                Fill(g, on ? Green : hot == 9 + i ? Hover : Card, fans[i]);
                if (!on) Frame(g, hot == 9 + i ? Green : Edge, fans[i]);
                Say(g, i == 0 ? L.T("AUTO", "АВТО") : L.T("MAX", "МАКС"), 12, true, on ? Color.Black : Color.White, fans[i], StringAlignment.Center);
            }
            Say(g, v.Line1, 12, false, v.Error ? Red : v.Boosted ? Green : Color.White, new RectangleF(20, 490, 320, 20), StringAlignment.Near);
            Say(g, v.Line2, 12, false, v.Cooling ? Red : Dim, new RectangleF(20, 510, 320, 20), StringAlignment.Near);

            Say(g, L.T("Start with Windows", "Запускать вместе с Windows"), 12, false, hot == 5 ? Color.White : Dim, new RectangleF(20, 532, 260, 32), StringAlignment.Near);
            Rectangle t = new Rectangle(306, 540, 34, 16);
            Fill(g, v.AutoStart ? Green : Edge, t);
            Fill(g, v.AutoStart ? Color.Black : Dim, new RectangleF(v.AutoStart ? t.Right - 14 : t.X + 2, t.Y + 2, 12, 12));
        }

        void Meter(Graphics g, int x, string name, int percent, int temp, double watts, double maxWatts, double ghz, double maxGhz)
        {
            Fill(g, Card, new Rectangle(x, 48, 154, 124));
            Say(g, name, 11, false, Dim, new RectangleF(x + 12, 56, 130, 18), StringAlignment.Near);
            Say(g, percent < 0 ? "—" : percent + "%", 30, true, Color.White, new RectangleF(x + 12, 76, 86, 40), StringAlignment.Near);
            if (temp > 0) Say(g, temp + "°C", 18, true, temp >= 90 ? Red : Color.White, new RectangleF(x + 82, 80, 60, 36), StringAlignment.Far);
            Row(g, x, 120, watts, "0", L.T("W", "Вт"), maxWatts);
            Row(g, x, 140, ghz, "0.0", L.T("GHz", "ГГц"), maxGhz);
            Fill(g, Edge, new RectangleF(x, 169, 154, 3));
            if (percent > 0) Fill(g, Green, new RectangleF(x, 169, 154 * Math.Min(percent, 100) / 100f, 3));
        }

        void Row(Graphics g, int x, int y, double now, string format, string unit, double max)
        {
            if (now < 0) return;
            IFormatProvider f = System.Globalization.CultureInfo.GetCultureInfo(L.Ru ? "ru-RU" : "en-US");
            Say(g, now.ToString(format, f) + " " + unit, 13, true, Color.White, new RectangleF(x + 12, y, 80, 18), StringAlignment.Near);
            if (max > 0) Say(g, L.T("max ", "до ") + Math.Max(max, now).ToString(format, f), 12, false, Dim, new RectangleF(x + 72, y, 70, 18), StringAlignment.Far);
        }

        // Ten minutes of load, long enough to look at a benchmark after it ends, and the peaks of the same period.
        void Graph(Graphics g, Rectangle r)
        {
            Fill(g, Card, r);
            Say(g, L.T("Load, 10 minutes", "Нагрузка, 10 минут"), 11, false, Dim, new RectangleF(r.X + 12, r.Y + 5, 180, 16), StringAlignment.Near);
            Say(g, L.T("CPU", "ЦП"), 11, true, Green, new RectangleF(r.Right - 82, r.Y + 5, 34, 16), StringAlignment.Far);
            Say(g, L.T("GPU", "ГП"), 11, true, Blue, new RectangleF(r.Right - 46, r.Y + 5, 34, 16), StringAlignment.Far);
            Rectangle plot = new Rectangle(r.X, r.Y + 24, r.Width, 46);
            Line(g, plot, Blue, false);
            Line(g, plot, Green, true);
            Fill(g, Edge, new RectangleF(r.X, plot.Bottom, r.Width, 1));

            Sample p = new Sample();
            foreach (Sample x in v.History)
            {
                p.CpuTemp = Math.Max(p.CpuTemp, x.CpuTemp); p.GpuTemp = Math.Max(p.GpuTemp, x.GpuTemp);
                p.CpuWatts = Math.Max(p.CpuWatts, x.CpuWatts); p.GpuWatts = Math.Max(p.GpuWatts, x.GpuWatts);
            }
            string w = L.T("W", "Вт");
            Say(g, L.T("Peak", "Пик"), 11, false, Dim, new RectangleF(r.X + 12, plot.Bottom + 4, 40, 18), StringAlignment.Near);
            Say(g, string.Format("{0}°C  {1:0} {2}", p.CpuTemp, p.CpuWatts, w), 12, true, Green, new RectangleF(r.X + 60, plot.Bottom + 4, 110, 18), StringAlignment.Near);
            Say(g, string.Format("{0}°C  {1:0} {2}", p.GpuTemp, p.GpuWatts, w), 12, true, Blue, new RectangleF(r.Right - 122, plot.Bottom + 4, 110, 18), StringAlignment.Far);
        }

        void Line(Graphics g, Rectangle r, Color c, bool cpu)
        {
            int n = v.History.Count;
            if (n < 2) return;
            PointF[] line = new PointF[n];
            for (int i = 0; i < n; i++)
                line[i] = new PointF(r.Right - (n - 1 - i) * r.Width / (float)(Tray.HistoryPoints - 1), r.Bottom - 1 - Math.Max(0, cpu ? v.History[i].Cpu : v.History[i].Gpu) * (r.Height - 3) / 100f);
            PointF[] area = new PointF[n + 2];
            line.CopyTo(area, 0);
            area[n] = new PointF(r.Right, r.Bottom); area[n + 1] = new PointF(line[0].X, r.Bottom);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(cpu ? 50 : 30, c))) g.FillPolygon(b, area);
            using (Pen p = new Pen(c, 1.3f)) { p.LineJoin = LineJoin.Round; g.DrawLines(p, line); }
        }
    }

    sealed class Gpu
    {
        IntPtr device; bool ok;
        public Gpu() { try { ok = Native.nvmlInit_v2() == 0 && Native.nvmlDeviceGetHandleByIndex_v2(0, out device) == 0; } catch (Exception) { } }
        public string Name()
        {
            StringBuilder b = new StringBuilder(96);
            return ok && Native.nvmlDeviceGetName(device, b, 96) == 0 ? b.ToString().Replace("NVIDIA ", "").Replace("GeForce ", "").Replace(" Laptop GPU", "") : "";
        }
        public void Fill(View v)
        {
            if (!ok) return;
            uint t, mw; Native.GpuUse u;
            v.GpuTemp = Native.nvmlDeviceGetTemperature(device, 0, out t) == 0 ? (int)t : -1;
            v.GpuWatts = Native.nvmlDeviceGetPowerUsage(device, out mw) == 0 ? mw / 1000.0 : -1;
            uint mhz;
            v.GpuGhz = Native.nvmlDeviceGetClockInfo(device, 0, out mhz) == 0 ? mhz / 1000.0 : -1;
            v.GpuMaxGhz = Native.nvmlDeviceGetMaxClockInfo(device, 0, out mhz) == 0 ? mhz / 1000.0 : -1;
            v.GpuLoad = Native.nvmlDeviceGetUtilizationRates(device, out u) == 0 ? (int)u.Gpu : -1;
        }
    }

    sealed class Tray : ApplicationContext
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "BladeControl";
        const int TickSeconds = 2, CheckSeconds = 10, BuildIdleSeconds = 600;
        public const int HistoryPoints = 600 / TickSeconds;
        const double BaseGhz = 2.2;
        static string Name(Mode m) { return m == Mode.Quiet ? L.T("Quiet", "Тихо") : m == Mode.Auto ? L.T("Auto", "Авто") : m == Mode.Build ? L.T("Build", "Сборка") : L.T("Maximum", "Максимум"); }
        readonly string dir = AppDomain.CurrentDomain.BaseDirectory;
        readonly NotifyIcon icon = new NotifyIcon();
        readonly ToolStripMenuItem[] items = new ToolStripMenuItem[4];
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer(), live = new System.Windows.Forms.Timer();
        readonly FanGuard guard = new FanGuard();
        Laptop sensors; // stays open: read every second
        readonly CpuLoad cpu = new CpuLoad();
        readonly AutoBoost boost = new AutoBoost();
        readonly BuildWatch build = new BuildWatch();
        readonly Unthrottler free = new Unthrottler();
        readonly Gpu gpu = new Gpu();
        readonly View view = new View();
        readonly Panel panel;
        readonly PerformanceCounter watts, speed;
        Mode mode = Mode.Auto;
        readonly byte[] gpuLevel = new byte[4]; // every mode remembers its own
        bool fanMax; // stays on in every mode until switched off
        bool pending = true, mains = Power.OnMains;
        int retryIn, checkIn, buildIdle, lost, lastBuild, hotCpu, hotGpu;
        string error;
        Icon current; Color currentColor;

        public Tray(WaitHandle show, bool open)
        {
            try { mode = (Mode)Enum.Parse(typeof(Mode), File.ReadAllText(ModeFile).Trim()); } catch (Exception) { }
            if (!Enum.IsDefined(typeof(Mode), mode) || mode == Mode.Build) mode = Mode.Auto; // a build does not survive a restart
            try { string l = File.ReadAllText(LanguageFile).Trim(); if (l == "ru" || l == "en") L.Ru = l == "ru"; } catch (Exception) { }
            for (int i = 0; i < 4; i++) gpuLevel[i] = Profile.DefaultGpu((Mode)i);
            try { string g = File.ReadAllText(GpuFile).Trim(); for (int i = 0; i < 4; i++) if (g[i] >= '0' && g[i] <= '2') gpuLevel[i] = (byte)(g[i] - '0'); } catch (Exception) { }
            try { fanMax = File.ReadAllText(FanFile).Trim() == "max"; } catch (Exception) { }
            watts = Counter("Energy Meter", "Power", "RAPL_Package0_PKG");
            speed = Counter("Processor Information", "% Processor Performance", "_Total");

            BuildMenu();
            icon.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { if (panel.Visible) panel.Hide(); else Open(); } };
            Paint(Color.LimeGreen);
            icon.Visible = true;

            view.Hardware = Machine.Model + "  ·  " + Machine.Cpu + (gpu.Name() == "" ? "" : "  ·  " + gpu.Name());
            panel = new Panel(view, current);
            panel.Chosen = Choose;
            panel.LevelChosen = ChooseLevel;
            panel.FanChosen = ChooseFan;
            panel.AutoClicked = delegate { ToggleAutostart(); Refresh(view.Load); };
            panel.Moved = delegate(Point p) { Write(WindowFile, p.X + "," + p.Y); };
            panel.Place(SavedPlace());
            IntPtr force = panel.Handle; // BeginInvoke below needs a real window
            ThreadPool.RegisterWaitForSingleObject(show, delegate { panel.BeginInvoke((Action)Open); }, null, -1, false);

            SystemEvents.PowerModeChanged += OnPower;
            timer.Interval = TickSeconds * 1000;
            timer.Tick += delegate { try { Tick(); } catch (Exception e) { Log("failure: " + e.Message); } };
            live.Interval = 1000;
            live.Tick += delegate { try { Live(); } catch (Exception e) { Log("sensor failure: " + e.Message); } };
            timer.Start(); live.Start();
            Tick();
            if (open) Open();
        }

        string ModeFile { get { return Path.Combine(dir, "mode.txt"); } }
        string GpuFile { get { return Path.Combine(dir, "gpu.txt"); } }
        string FanFile { get { return Path.Combine(dir, "fan.txt"); } }
        string LanguageFile { get { return Path.Combine(dir, "language.txt"); } }
        string WindowFile { get { return Path.Combine(dir, "window.txt"); } }
        void Write(string file, string text) { try { File.WriteAllText(file, text); } catch (Exception e) { Log(e.Message); } }

        void BuildMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip(), old = icon.ContextMenuStrip;
            menu.Items.Add(L.T("Open window", "Открыть окно"), null, delegate { Open(); });
            menu.Items.Add(new ToolStripSeparator());
            for (int i = 0; i < items.Length; i++)
            {
                Mode m = (Mode)i;
                items[i] = new ToolStripMenuItem(Name(m), null, delegate { Choose(m); });
                items[i].Checked = m == mode;
                menu.Items.Add(items[i]);
            }
            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem en = new ToolStripMenuItem("English", null, delegate { Speak(false); }), ru = new ToolStripMenuItem("Русский", null, delegate { Speak(true); });
            en.Checked = !L.Ru; ru.Checked = L.Ru;
            menu.Items.Add(new ToolStripMenuItem("Language / Язык", null, en, ru));
            menu.Items.Add(L.T("Exit", "Выход"), null, delegate { Quit(); });
            icon.ContextMenuStrip = menu;
            if (old != null) panel.BeginInvoke((Action)old.Dispose); // it is still handling the click
        }

        void Speak(bool russian)
        {
            L.Ru = russian;
            Write(LanguageFile, russian ? "ru" : "en");
            BuildMenu();
            Refresh(view.Load);
        }

        static PerformanceCounter Counter(string set, string name, string instance)
        {
            try { PerformanceCounter c = new PerformanceCounter(set, name, instance, true); c.NextValue(); return c; } catch (Exception) { return null; }
        }

        Point? SavedPlace()
        {
            try { string[] p = File.ReadAllText(WindowFile).Split(','); return new Point(int.Parse(p[0]), int.Parse(p[1])); } catch (Exception) { return null; }
        }

        void Open() { panel.Show(); panel.Activate(); Refresh(view.Load); }

        void Choose(Mode m)
        {
            mode = m;
            boost.Reset(); buildIdle = 0; lost = 0; lastBuild = 0;
            pending = true; retryIn = 0;
            Write(ModeFile, m.ToString());
            Tick();
        }

        void ChooseLevel(byte level)
        {
            gpuLevel[(int)mode] = level;
            pending = true; retryIn = 0; lost = 0;
            Write(GpuFile, string.Join("", gpuLevel));
            Tick();
        }

        void ChooseFan(bool max)
        {
            fanMax = max;
            pending = true; retryIn = 0; lost = 0;
            Write(FanFile, max ? "max" : "auto");
            Tick();
        }

        Profile Wanted { get { Profile p = Profile.Of(mode, Boosted, gpuLevel[(int)mode], fanMax ? 2 : guard.Level); return guard.Trim ? p.Trimmed() : p; } }

        void OnPower(object s, PowerModeChangedEventArgs e)
        {
            if (e.Mode != PowerModes.Resume) return; // mains on/off is noticed in Tick
            pending = true; retryIn = 6; // the controller needs a moment after sleep
        }

        bool Boosted { get { return mains && (mode == Mode.Build || mode == Mode.Max || (mode == Mode.Auto && boost.On)); } }

        // Every second: temperatures, fan speed, and the fans' reaction to heat.
        void Live()
        {
            int cpuTemp = -1, gpuTemp = -1;
            try
            {
                if (sensors == null) sensors = Laptop.Open();
                int[] t = sensors.GetTemps(); cpuTemp = t[0]; gpuTemp = t[1];
                int a = sensors.GetFanRpm(1), b = sensors.GetFanRpm(2);
                if (a > 0 || view.Fan1 < 0) view.Fan1 = a; // right after a mode change the controller reports 0 for a moment
                if (b > 0 || view.Fan2 < 0) view.Fan2 = b;
            }
            catch (Exception) { if (sensors != null) sensors.Dispose(); sensors = null; view.Fan1 = view.Fan2 = -1; }
            view.Temp = cpuTemp;
            hotCpu = Math.Max(hotCpu, cpuTemp); hotGpu = Math.Max(hotGpu, gpuTemp);
            if (guard.Step(cpuTemp, gpuTemp, 1))
            {
                Log("cooling " + guard.Level + (guard.Trim ? " and power cut" : "") + ": CPU " + cpuTemp + ", GPU " + gpuTemp);
                pending = true;
                if (retryIn <= 0) { ApplyNow(view.Load); Refresh(view.Load); }
            }
            if (panel.Visible) panel.Invalidate();
        }

        void Tick()
        {
            int load = cpu.Read();
            gpu.Fill(view);
            bool now = Power.OnMains;
            if (now != mains) { mains = now; pending = true; }
            bool help = Machine.Supported && mains; // on any other laptop this program must not touch anything
            free.Step(help && mode != Mode.Quiet, help && mode == Mode.Build);
            if (build.Step(free.BuildCores, free.Marker, TickSeconds))
            {
                Log("build finished, " + Span(build.Last) + ", mode " + mode);
                lastBuild = build.Last;
            }
            if (mode == Mode.Auto && boost.Step(Math.Max(load, view.GpuLoad), TickSeconds, mains)) pending = true;
            if (mode == Mode.Build)
            {
                buildIdle = build.Active ? 0 : buildIdle + TickSeconds;
                if (buildIdle >= BuildIdleSeconds) { int keep = lastBuild; Choose(Mode.Auto); lastBuild = keep; return; }
            }
            if (retryIn > 0) retryIn -= TickSeconds;
            else if (pending) ApplyNow(load);
            else if ((checkIn -= TickSeconds) <= 0) Check();
            Refresh(load);
            Sample p = new Sample();
            p.Cpu = load; p.Gpu = view.GpuLoad; p.CpuWatts = view.Watts; p.GpuWatts = view.GpuWatts;
            p.CpuTemp = Math.Max(hotCpu, view.Temp); p.GpuTemp = Math.Max(hotGpu, view.GpuTemp);
            hotCpu = hotGpu = 0;
            view.History.Add(p);
            if (view.History.Count > HistoryPoints) view.History.RemoveAt(0);
            if (panel.Visible) panel.Invalidate();
        }

        void ApplyNow(int load)
        {
            try
            {
                using (Laptop l = Laptop.Open())
                {
                    Power.Apply(l, Wanted);
                    Log(mode + (Boosted ? "+boost " : " ") + l.Describe() + " load=" + load + "% unthrottled now=" + free.Active + " total=" + free.Total);
                }
                pending = false; error = null; checkIn = CheckSeconds;
            }
            catch (Exception e) { if (error != e.Message) Log("error: " + e.Message); error = e.Message; retryIn = 10; }
        }

        // The controller or another program may change the mode behind our back.
        void Check()
        {
            checkIn = CheckSeconds;
            try
            {
                using (Laptop l = Laptop.Open())
                {
                    if (l.Holds(Wanted) && Power.CapsHold(Wanted)) { lost = 0; return; }
                    lost++; pending = true;
                    Log("mode was lost: " + l.Describe());
                }
            }
            catch (Exception e) { Log("check: " + e.Message); }
        }

        void Refresh(int load)
        {
            view.Mode = mode; view.GpuLevel = gpuLevel[(int)mode]; view.FanMax = fanMax; view.GpuMaxWatts = Profile.GpuWatts(mode, gpuLevel[(int)mode]); view.Boosted = Boosted; view.Load = load; view.Error = error != null || lost > 3;
            if (watts != null) try { view.Watts = watts.NextValue() / 1000; } catch (Exception) { view.Watts = -1; }
            view.Line1 = error != null ? L.T("Not applied: ", "Не применилось: ") + error
                : lost > 3 ? L.T("Another program changes the mode (Synapse?)", "Режим сбивает другая программа (Synapse?)")
                : build.Active ? L.T("Build running: ", "Идёт сборка: ") + Span(build.Seconds)
                : !mains ? L.T("On battery: no boost", "От батареи: без разгона")
                : mode == Mode.Auto && boost.On ? L.T("Heavy load, boost is on", "Большая нагрузка, разгон включён")
                : mode == Mode.Quiet ? fanMax ? L.T("CPU up to 40 W, fans at full speed", "Процессор до 40 Вт, вентиляторы на полную") : L.T("Least noise, CPU up to 30 W", "Минимум шума, процессор до 30 Вт")
                : mode == Mode.Auto ? fanMax ? L.T("Fans at full speed, boosts by itself", "Вентиляторы на полную, разгон сам") : L.T("Quiet, speeds up under load by itself", "Тихо, под нагрузкой разгоняется сам")
                : mode == Mode.Build ? string.Format(L.T("Waiting for a build, CPU up to {0} W", "Жду сборку, процессор до {0} Вт"), Profile.Watts(mode))
                : L.T("CPU and GPU at full power", "Процессор и видеокарта на полную");
            view.Cooling = guard.Trim || (guard.Level > 0 && !fanMax);
            view.Line2 = guard.Trim ? L.T("Very hot: power is reduced for a while", "Очень горячо: мощность временно снижена") : view.Cooling ? guard.Level == 2 ? L.T("Hot: fans at full speed until it cools down", "Горячо: вентиляторы на полную, пока не остынет") : L.T("Warm: faster fans until it cools down", "Тепло: вентиляторы ускорены, пока не остынет")
                : build.Active && mode != Mode.Build ? L.T("Press BUILD to give it more power", "Нажми «СБОРКА», чтобы дать больше мощности")
                : lastBuild > 0 ? L.T("Last build: ", "Прошлая сборка: ") + Span(lastBuild)
                : mode == Mode.Build ? L.T("Returns to AUTO after 10 minutes without a build", "10 минут без сборки, и вернётся «АВТО»") : "";
            for (int i = 0; i < items.Length; i++) items[i].Checked = (int)mode == i;
            string tip = Name(mode) + ": " + (view.Temp > 0 ? view.Temp + "°C, " : "") + L.T("CPU ", "ЦП ") + load + "%" + (view.Watts < 0 ? "" : string.Format(", {0:0} ", view.Watts) + L.T("W", "Вт"));
            icon.Text = view.Error ? L.T("Blade Control: error", "Blade Control: есть ошибка") : tip;
            Paint(view.Error ? Color.Gray : Boosted ? Color.OrangeRed : mode == Mode.Quiet ? Color.SteelBlue : Color.LimeGreen);
            if (!panel.Visible) return;
            view.AutoStart = AutostartOn();
            if (speed != null) try { view.Ghz = speed.NextValue() * BaseGhz / 100; } catch (Exception) { view.Ghz = -1; }
            view.MaxGhz = mains ? Profile.Ghz(mode) : -1;
            view.MaxWatts = !mains ? -1 : view.Watts > Profile.Watts(mode) + 2 ? Profile.PeakWatts(mode) : Profile.Watts(mode); // the first seconds of a load get more
            panel.Invalidate();
        }

        static string Span(int s) { return s < 3600 ? string.Format("{0}:{1:00}", s / 60, s % 60) : string.Format("{0}:{1:00}:{2:00}", s / 3600, s / 60 % 60, s % 60); }

        void Paint(Color c)
        {
            if (current != null && c == currentColor) return;
            Icon old = current;
            using (Bitmap b = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(b))
                using (SolidBrush f = new SolidBrush(c))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.FillEllipse(Brushes.Black, 1, 1, 30, 30);
                    g.FillEllipse(f, 5, 5, 22, 22);
                }
                current = Icon.FromHandle(b.GetHicon());
            }
            currentColor = c;
            icon.Icon = current;
            if (panel != null) panel.Icon = current;
            if (old != null) { Native.DestroyIcon(old.Handle); old.Dispose(); }
        }

        static bool AutostartOn()
        {
            using (RegistryKey r = Registry.CurrentUser.OpenSubKey(RunKey)) return r != null && r.GetValue(RunName) != null;
        }

        static void ToggleAutostart()
        {
            using (RegistryKey r = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (r.GetValue(RunName) != null) r.DeleteValue(RunName);
                else r.SetValue(RunName, "\"" + Application.ExecutablePath + "\" --tray");
            }
        }

        void Quit()
        {
            timer.Stop(); live.Stop();
            free.Step(false, false);
            SystemEvents.PowerModeChanged -= OnPower;
            try { using (Laptop l = Laptop.Open()) { Profile w = Profile.Of(Mode.Auto, false, 1, 0); w.CapP = w.CapE = 0; Power.Apply(l, w); } } catch (Exception e) { Log(e.Message); }
            icon.Visible = false;
            ExitThread();
        }

        void Log(string s)
        {
            try
            {
                string f = Path.Combine(dir, "blade-control.log");
                if (File.Exists(f) && new FileInfo(f).Length > 200000) File.Delete(f);
                File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + s + Environment.NewLine, Encoding.UTF8);
            }
            catch (Exception) { }
        }
    }
}
#endif
