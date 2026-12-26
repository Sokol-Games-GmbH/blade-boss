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
        public string Hardware = "", Update = "", Note = ""; // Update: the newer version, Note: the answer to a click on the version
        public readonly List<Sample> History = new List<Sample>(); // one per tick, collected with the window closed too
    }

    // Drawn by hand in layout units; k turns them into pixels of the screen the window is on.
    sealed class Panel : Form
    {
        static readonly Color Back = Color.FromArgb(10, 10, 10), Card = Color.FromArgb(24, 24, 24), Hover = Color.FromArgb(40, 40, 40), Edge = Color.FromArgb(56, 56, 56),
            Green = Color.FromArgb(68, 214, 44), Dim = Color.FromArgb(184, 184, 184), Off = Color.FromArgb(110, 110, 110), Red = Color.FromArgb(255, 110, 95), Blue = Color.FromArgb(100, 178, 255);
        const int W = 440, H = 774, M = 22, Inner = W - 2 * M; // no text smaller than 14 units
        float k;
        readonly View v;
        readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        readonly Rectangle[] modes = { new Rectangle(22, 427, 193, 60), new Rectangle(225, 427, 193, 60), new Rectangle(22, 497, 193, 60), new Rectangle(225, 497, 193, 60) };
        readonly Rectangle[] levels = { new Rectangle(150, 573, 84, 40), new Rectangle(242, 573, 84, 40), new Rectangle(334, 573, 84, 40) };
        readonly Rectangle[] fans = { new Rectangle(150, 621, 130, 40), new Rectangle(288, 621, 130, 40) };
        readonly Rectangle close = new Rectangle(W - 48, 0, 48, 48), auto = new Rectangle(22, 725, 396, 36), version = new Rectangle(172, 12, 52, 32), update = new Rectangle(232, 13, 156, 30);
        int hot = -1; // 0..3 modes, 4 close, 5 autostart, 6..8 gpu level, 9..10 fans, 11 version, 12 update
        Point grab; bool dragging;
        public Action<Mode> Chosen; public Action<byte> LevelChosen; public Action<bool> FanChosen; public Action AutoClicked, VersionClicked, UpdateClicked; public Action<Point> Moved;

        public Panel(View view, Icon icon)
        {
            v = view;
            Text = "Blade Control"; Icon = icon;
            FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true; KeyPreview = true; BackColor = Back;
        }

        // The scale of the screen at this point, or less when the window would not fit its height.
        void Rescale(Point where)
        {
            float now = Math.Min(Native.ScaleAt(where), (Screen.FromPoint(where).WorkingArea.Height - 16) / (float)H);
            if (Math.Abs(now - k) < 0.001f) return;
            if (dragging) grab = new Point((int)(grab.X * now / k), (int)(grab.Y * now / k));
            k = now;
            ClientSize = new Size((int)Math.Round(W * k), (int)Math.Round(H * k));
            Invalidate();
        }

        public void Place(Point? saved)
        {
            bool known = false;
            if (saved.HasValue) foreach (Screen s in Screen.AllScreens) known |= s.WorkingArea.Contains(saved.Value);
            Rectangle a = (known ? Screen.FromPoint(saved.Value) : Screen.PrimaryScreen).WorkingArea;
            Rescale(known ? saved.Value : new Point(a.X + a.Width / 2, a.Y + a.Height / 2));
            Location = known ? saved.Value : new Point(a.Right - Width - (int)(12 * k), a.Bottom - Height - (int)(12 * k));
            KeepInside(a);
        }
        void KeepInside(Rectangle a) { Location = new Point(Math.Max(a.X, Math.Min(Left, a.Right - Width)), Math.Max(a.Y, Math.Min(Top, a.Bottom - Height))); }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x02E0) { if (!dragging) Rescale(new Point(Left + Width / 2, Top + Height / 2)); return; } // WM_DPICHANGED
            base.WndProc(ref m);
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
            if (v.Update != "" && update.Contains(l)) return 12;
            if (version.Contains(l)) return 11;
            for (int i = 0; i < 4; i++) if (modes[i].Contains(l)) return i;
            if (v.Mode != Mode.Quiet) for (int i = 0; i < 3; i++) if (levels[i].Contains(l)) return 6 + i;
            for (int i = 0; i < 2; i++) if (fans[i].Contains(l)) return 9 + i;
            return auto.Contains(l) ? 5 : -1;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging)
            {
                Point c = Cursor.Position;
                Rescale(c); // over another screen
                Location = new Point(c.X - grab.X, c.Y - grab.Y);
                return;
            }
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
            if (dragging) { dragging = false; KeepInside(Screen.FromPoint(Cursor.Position).WorkingArea); if (Moved != null) Moved(Location); return; }
            if (e.Button != MouseButtons.Left) return;
            int h = Hit(e.Location);
            if (h == 4) Hide();
            else if (h == 5) { if (AutoClicked != null) AutoClicked(); }
            else if (h == 12) { if (UpdateClicked != null) UpdateClicked(); }
            else if (h == 11) { if (VersionClicked != null) VersionClicked(); }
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
        void Button(Graphics g, Rectangle r, int id, bool on)
        {
            Fill(g, on ? Green : hot == id ? Hover : Card, r);
            if (!on) Frame(g, hot == id ? Green : Edge, r);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.ScaleTransform(k, k);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            Frame(g, Edge, new Rectangle(0, 0, W - 1, H - 1));
            Fill(g, Green, new RectangleF(0, 0, W, 3));

            Say(g, "BLADE CONTROL", 18, true, Green, new RectangleF(M, 14, 150, 28), StringAlignment.Near);
            Say(g, "v" + App.Version, 14, false, hot == 11 ? Color.White : Dim, new RectangleF(version.X, 15, version.Width, 28), StringAlignment.Near);
            if (v.Update != "")
            {
                Fill(g, hot == 12 ? Color.White : Green, update);
                Say(g, L.T("UPDATE TO ", "ОБНОВИТЬ ДО ") + v.Update, 14, true, Color.Black, update, StringAlignment.Center);
            }
            else Say(g, v.Note != "" ? v.Note : hot == 11 ? L.T("check for updates", "проверить обновление") : "", 14, false, Dim, new RectangleF(update.X, 15, update.Width, 28), StringAlignment.Near);
            using (Pen p = new Pen(hot == 4 ? Color.White : Dim, 1.8f)) { g.DrawLine(p, W - 35, 21, W - 22, 34); g.DrawLine(p, W - 22, 21, W - 35, 34); }
            Say(g, v.Hardware, 14, false, Dim, new RectangleF(M, 42, Inner, 20), StringAlignment.Near);

            Meter(g, 22, L.T("PROCESSOR", "ПРОЦЕССОР"), v.Load, v.Temp, v.Watts, v.MaxWatts, v.Ghz, v.MaxGhz);
            Meter(g, 225, L.T("GRAPHICS", "ВИДЕОКАРТА"), v.GpuLoad, v.GpuTemp, v.GpuWatts, v.GpuMaxWatts, v.GpuGhz, v.GpuMaxGhz);
            Graph(g, new Rectangle(M, 234, Inner, 179));

            string[] names = { L.T("QUIET", "ТИХО"), L.T("AUTO", "АВТО"), L.T("WORK", "РАБОТА"), L.T("GAME", "ИГРА") };
            string[] hints = { L.T("reading, video", "чтение, видео"), L.T("everyday use", "на каждый день"), L.T("long heavy tasks", "долгие задачи"), L.T("games, full power", "игры, вся мощность") };
            string[] levelNames = { L.T("LOW", "МИН"), L.T("MID", "СРЕДНЕ"), L.T("HIGH", "МАКС") };
            for (int i = 0; i < 4; i++)
            {
                bool on = (int)v.Mode == i;
                Rectangle r = modes[i];
                Button(g, r, i, on);
                Say(g, names[i], 18, true, on ? Color.Black : Color.White, new RectangleF(r.X, r.Y + 7, r.Width, 25), StringAlignment.Center);
                Say(g, hints[i], 14, false, on ? Color.Black : Dim, new RectangleF(r.X, r.Y + 32, r.Width, 20), StringAlignment.Center);
            }
            bool own = v.Mode == Mode.Quiet; // silent mode limits the card itself
            Say(g, L.T("GRAPHICS", "ВИДЕОКАРТА"), 14, false, Dim, new RectangleF(M, 573, 124, 40), StringAlignment.Near);
            for (int i = 0; i < 3; i++)
            {
                bool on = !own && v.GpuLevel == i;
                Button(g, levels[i], 6 + i, on);
                Say(g, levelNames[i], 15, true, on ? Color.Black : own ? Off : Color.White, levels[i], StringAlignment.Center);
            }
            Say(g, L.T("FANS", "ВЕНТИЛЯТОРЫ"), 14, false, Dim, new RectangleF(M, 620, 124, 20), StringAlignment.Near);
            if (v.Fan1 < 0) Say(g, L.T("no data", "нет данных"), 15, false, Dim, new RectangleF(M, 639, 124, 24), StringAlignment.Near);
            else // one number: the two fans always run within 100-200 rpm of each other
            {
                Say(g, Math.Max(v.Fan1, v.Fan2).ToString(), 20, true, Color.White, new RectangleF(M, 638, 52, 25), StringAlignment.Near);
                Say(g, L.T("rpm", "об/мин"), 14, false, Dim, new RectangleF(M + 53, 641, 66, 22), StringAlignment.Near);
            }
            for (int i = 0; i < 2; i++)
            {
                bool on = v.FanMax == (i == 1);
                Button(g, fans[i], 9 + i, on);
                Say(g, i == 0 ? L.T("AUTO", "АВТО") : L.T("MAX", "МАКС"), 15, true, on ? Color.Black : Color.White, fans[i], StringAlignment.Center);
            }
            Say(g, v.Line1, 15, false, v.Error ? Red : v.Boosted ? Green : Color.White, new RectangleF(M, 673, Inner, 22), StringAlignment.Near);
            Say(g, v.Line2, 15, false, v.Cooling ? Red : Dim, new RectangleF(M, 696, Inner, 22), StringAlignment.Near);

            Say(g, L.T("Start with Windows", "Запускать вместе с Windows"), 15, false, hot == 5 ? Color.White : Dim, new RectangleF(M, 725, 320, 36), StringAlignment.Near);
            Rectangle t = new Rectangle(W - M - 42, 733, 42, 20);
            Fill(g, v.AutoStart ? Green : Edge, t);
            Fill(g, v.AutoStart ? Color.Black : Dim, new RectangleF(v.AutoStart ? t.Right - 18 : t.X + 2, t.Y + 2, 16, 16));
        }

        void Meter(Graphics g, int x, string name, int percent, int temp, double watts, double maxWatts, double ghz, double maxGhz)
        {
            const int Y = 74, Wide = 193, High = 146;
            Fill(g, Card, new Rectangle(x, Y, Wide, High));
            Say(g, name, 14, false, Dim, new RectangleF(x + 14, Y + 9, Wide - 28, 20), StringAlignment.Near);
            Say(g, percent < 0 ? "—" : percent + "%", 36, true, Color.White, new RectangleF(x + 14, Y + 31, 100, 48), StringAlignment.Near);
            if (temp > 0) Say(g, temp + "°C", 23, true, temp >= 90 ? Red : Color.White, new RectangleF(x + 105, Y + 36, Wide - 119, 42), StringAlignment.Far);
            Row(g, x, Y + 84, Wide, watts, "0", L.T("W", "Вт"), maxWatts);
            Row(g, x, Y + 110, Wide, ghz, "0.0", L.T("GHz", "ГГц"), maxGhz);
            Fill(g, Edge, new RectangleF(x, Y + High - 4, Wide, 4));
            if (percent > 0) Fill(g, Green, new RectangleF(x, Y + High - 4, Wide * Math.Min(percent, 100) / 100f, 4));
        }

        void Row(Graphics g, int x, int y, int wide, double now, string format, string unit, double max)
        {
            if (now < 0) return;
            IFormatProvider f = System.Globalization.CultureInfo.GetCultureInfo(L.Ru ? "ru-RU" : "en-US");
            Say(g, now.ToString(format, f) + " " + unit, 17, true, Color.White, new RectangleF(x + 14, y, 90, 24), StringAlignment.Near);
            if (max > 0) Say(g, L.T("max ", "до ") + Math.Max(max, now).ToString(format, f), 15, false, Dim, new RectangleF(x + wide - 88, y, 74, 24), StringAlignment.Far);
        }

        // Ten minutes of load, long enough to look at a benchmark after it ends, and the peaks of the same period.
        void Graph(Graphics g, Rectangle r)
        {
            string cpu = L.T("Processor", "Процессор"), card = L.T("Graphics", "Видеокарта");
            Fill(g, Card, r);
            Say(g, L.T("Load, last 10 minutes", "Нагрузка за 10 минут"), 14, false, Dim, new RectangleF(r.X + 14, r.Y + 9, 170, 20), StringAlignment.Near);
            Say(g, cpu, 14, true, Green, new RectangleF(r.Right - 188, r.Y + 9, 80, 20), StringAlignment.Far);
            Say(g, card, 14, true, Blue, new RectangleF(r.Right - 102, r.Y + 9, 88, 20), StringAlignment.Far);
            Rectangle plot = new Rectangle(r.X, r.Y + 36, r.Width, 56);
            Line(g, plot, Blue, false);
            Line(g, plot, Green, true);
            Fill(g, Edge, new RectangleF(r.X, plot.Bottom, r.Width, 1));

            Sample p = new Sample();
            foreach (Sample x in v.History)
            {
                p.CpuTemp = Math.Max(p.CpuTemp, x.CpuTemp); p.GpuTemp = Math.Max(p.GpuTemp, x.GpuTemp);
                p.CpuWatts = Math.Max(p.CpuWatts, x.CpuWatts); p.GpuWatts = Math.Max(p.GpuWatts, x.GpuWatts);
            }
            Say(g, L.T("Highest values in 10 minutes", "Пиковые значения за 10 минут"), 15, true, Color.White, new RectangleF(r.X + 14, r.Y + 100, r.Width - 28, 22), StringAlignment.Near);
            Peak(g, r, r.Y + 125, Green, cpu, p.CpuTemp, p.CpuWatts);
            Peak(g, r, r.Y + 149, Blue, card, p.GpuTemp, p.GpuWatts);
        }

        void Peak(Graphics g, Rectangle r, int y, Color c, string name, int temp, double watts)
        {
            Fill(g, c, new RectangleF(r.X + 14, y + 6, 10, 10));
            Say(g, name, 15, false, Dim, new RectangleF(r.X + 32, y, 130, 22), StringAlignment.Near);
            Say(g, temp > 0 ? temp + "°C" : "—", 16, true, temp >= 90 ? Red : Color.White, new RectangleF(r.Right - 200, y, 90, 22), StringAlignment.Far);
            Say(g, watts > 0 ? watts.ToString("0") + " " + L.T("W", "Вт") : "—", 16, true, Color.White, new RectangleF(r.Right - 104, y, 90, 22), StringAlignment.Far);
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
            using (Pen p = new Pen(c, 1.5f)) { p.LineJoin = LineJoin.Round; g.DrawLines(p, line); }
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
        const int TickSeconds = 2, CheckSeconds = 10, FirstUpdateCheck = 20, UpdateCheckSeconds = 24 * 3600, UpdateRetrySeconds = 3600;
        public const int HistoryPoints = 600 / TickSeconds;
        readonly double baseGhz = BaseClock();
        static string Name(Mode m) { return m == Mode.Quiet ? L.T("Quiet", "Тихо") : m == Mode.Auto ? L.T("Auto", "Авто") : m == Mode.Work ? L.T("Work", "Работа") : L.T("Game", "Игра"); }
        readonly string dir = DataFolder();
        // One downloaded exe should not scatter files around itself. A copy that already has its settings next to it keeps them there.
        static string DataFolder()
        {
            string near = AppDomain.CurrentDomain.BaseDirectory;
            if (File.Exists(Path.Combine(near, "mode.txt"))) return near;
            return Directory.CreateDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BladeControl")).FullName;
        }
        readonly NotifyIcon icon = new NotifyIcon();
        readonly ToolStripMenuItem[] items = new ToolStripMenuItem[4];
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer(), live = new System.Windows.Forms.Timer();
        readonly FanGuard guard = new FanGuard();
        Laptop sensors; // stays open: read every second
        readonly CpuLoad cpu = new CpuLoad();
        readonly AutoBoost boost = new AutoBoost();
        readonly BuildWatch build = new BuildWatch();
        readonly WorkTimer work = new WorkTimer();
        readonly Unthrottler free = new Unthrottler();
        readonly Gpu gpu = new Gpu();
        readonly View view = new View();
        readonly Panel panel;
        readonly PerformanceCounter watts, speed;
        Mode mode = Mode.Auto;
        readonly byte[] gpuLevel = new byte[4]; // every mode remembers its own
        bool fanMax; // stays on in every mode until switched off
        bool pending = true, mains = Power.OnMains;
        int retryIn, checkIn, lost, lastBuild, hotCpu, hotGpu, updateIn = FirstUpdateCheck, noteFor;
        bool checking;
        string error;
        Icon current; Color currentColor;

        public Tray(WaitHandle show, bool open)
        {
            try { mode = (Mode)Enum.Parse(typeof(Mode), File.ReadAllText(ModeFile).Trim()); } catch (Exception) { }
            if (!Enum.IsDefined(typeof(Mode), mode) || mode == Mode.Work) mode = Mode.Auto; // a long task does not survive a restart
            try { string l = File.ReadAllText(LanguageFile).Trim(); if (l == "ru" || l == "en") L.Ru = l == "ru"; } catch (Exception) { }
            if (Machine.Untested) AskUntested();
            for (int i = 0; i < 4; i++) gpuLevel[i] = Profile.DefaultGpu((Mode)i);
            try { string g = File.ReadAllText(GpuFile).Trim(); for (int i = 0; i < 4; i++) if (g[i] >= '0' && g[i] <= '2') gpuLevel[i] = (byte)(g[i] - '0'); } catch (Exception) { }
            try { fanMax = File.ReadAllText(FanFile).Trim() == "max"; } catch (Exception) { }
            watts = Counter("Energy Meter", "Power", "RAPL_Package0_PKG");
            speed = Counter("Processor Information", "% Processor Performance", "_Total");

            FixAutostart();
            BuildMenu();
            icon.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { if (panel.Visible) panel.Hide(); else Open(); } };
            icon.MouseDown += delegate { icon.ContextMenuStrip.Font = MenuFont(Native.ScaleAt(Cursor.Position)); }; // before the menu opens on the button up
            Paint(Color.FromArgb(68, 214, 44));
            icon.Visible = true;

            view.Hardware = Machine.Model + "  ·  " + Machine.Cpu + (gpu.Name() == "" ? "" : "  ·  " + gpu.Name());
            panel = new Panel(view, current);
            panel.Chosen = Choose;
            panel.LevelChosen = ChooseLevel;
            panel.FanChosen = ChooseFan;
            panel.AutoClicked = delegate { ToggleAutostart(); Refresh(view.Load); };
            panel.VersionClicked = delegate { CheckUpdate(true); };
            panel.UpdateClicked = OpenUpdatePage;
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

        // Asked once. After a yes the controller still has to answer sensibly, every time the program starts.
        void AskUntested()
        {
            string file = Path.Combine(dir, "untested.txt");
            if (!File.Exists(file))
            {
                string q = string.Format(L.T("Blade Control was made and tested on a Razer Blade 16 2023.\n\nYour laptop is {0}. Owners of this model report that the same commands work, but nobody has checked it with this program yet. It will change power limits and fan modes.\n\nDo you want to use it?",
                    "Blade Control сделана и проверена на Razer Blade 16 2023.\n\nУ тебя {0}. Владельцы этой модели пишут, что те же команды на ней работают, но с этой программой её ещё никто не проверял. Программа будет менять ограничения мощности и режимы вентиляторов.\n\nПользоваться?"), Machine.Model);
                if (MessageBox.Show(q, "Blade Control", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                Write(file, "yes");
            }
            Machine.Agreed = true;
            try { using (Laptop l = Laptop.Open()) if (l.Plausible()) { Log("untested model " + Machine.Sku + ", answers look right: " + l.Describe()); return; } }
            catch (Exception e) { Log("untested model " + Machine.Sku + ": " + e.Message); }
            Machine.Agreed = false;
            Machine.Refusal = L.T("this laptop answers differently", "этот ноутбук отвечает иначе");
        }

        static double BaseClock()
        {
            PerformanceCounter c = Counter("Processor Information", "Processor Frequency", "0,0"); // the nominal clock, not the current one
            try { double mhz = c.NextValue(); if (mhz > 500) return mhz / 1000; } catch (Exception) { }
            return 2.2;
        }

        void BuildMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip(), old = icon.ContextMenuStrip;
            if (view.Update != "") menu.Items.Add(L.T("Update to ", "Обновить до ") + view.Update, null, delegate { OpenUpdatePage(); });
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

        // WinForms sizes the menu for the main screen only.
        readonly Dictionary<float, Font> menuFonts = new Dictionary<float, Font>();
        Font MenuFont(float scale)
        {
            Font f;
            if (!menuFonts.TryGetValue(scale, out f)) menuFonts[scale] = f = new Font("Segoe UI", 14 * scale, GraphicsUnit.Pixel);
            return f;
        }

        // Soon after the start, once a day, and when the user clicks the version. Nothing is downloaded or installed.
        void CheckUpdate(bool asked)
        {
            if (checking) return;
            checking = true; updateIn = UpdateRetrySeconds;
            if (asked) Note(L.T("checking...", "проверяю..."), 30);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string found = "";
                try { found = Updates.Latest(); } catch (Exception) { } // no network is normal
                try { panel.BeginInvoke((Action)delegate { UpdateChecked(found, asked); }); } catch (InvalidOperationException) { } // the program is closing
            });
        }

        void UpdateChecked(string found, bool asked)
        {
            checking = false;
            if (found != "")
            {
                updateIn = UpdateCheckSeconds;
                string update = Updates.Newer(found, App.Version) ? found : "";
                if (update != view.Update) { view.Update = update; Log("update: " + (update == "" ? "none" : update)); BuildMenu(); }
            }
            if (asked) Note(found == "" ? L.T("could not check", "не удалось проверить") : L.T("latest version", "последняя версия"), 8);
        }

        void Note(string s, int seconds) { view.Note = s; noteFor = seconds; panel.Invalidate(); }

        void OpenUpdatePage() { try { using (Process.Start(Updates.Page)) { } } catch (Exception e) { Log("browser: " + e.Message); } }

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

        void Open() { if (!panel.Visible) panel.Place(SavedPlace()); panel.Show(); panel.Activate(); Refresh(view.Load); }

        void Choose(Mode m)
        {
            mode = m;
            boost.Reset(); work.Reset(); lost = 0; lastBuild = 0;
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

        bool Boosted { get { return mains && (mode == Mode.Work || mode == Mode.Game || (mode == Mode.Auto && boost.On)); } }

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
            free.Step(help && mode != Mode.Quiet, help && mode == Mode.Work);
            if (build.Step(free.BuildCores, free.Marker, TickSeconds))
            {
                Log("build finished, " + Span(build.Last) + ", mode " + mode);
                lastBuild = build.Last;
            }
            if (mode == Mode.Auto && boost.Step(Math.Max(load, view.GpuLoad), TickSeconds, mains)) pending = true;
            if (mode == Mode.Work && work.Step(build.Active, Math.Max(load, view.GpuLoad), TickSeconds)) { int keep = lastBuild; Choose(Mode.Auto); lastBuild = keep; return; }
            if ((updateIn -= TickSeconds) <= 0) CheckUpdate(false);
            if (noteFor > 0 && (noteFor -= TickSeconds) <= 0) view.Note = "";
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
            view.Mode = mode; view.GpuLevel = gpuLevel[(int)mode]; view.FanMax = fanMax; view.GpuMaxWatts = Machine.Tested ? Profile.GpuWatts(mode, gpuLevel[(int)mode]) : -1; view.Boosted = Boosted; view.Load = load; view.Error = error != null || lost > 3;
            if (watts != null) try { view.Watts = watts.NextValue() / 1000; } catch (Exception) { view.Watts = -1; }
            bool measured = Machine.Tested; // watts are known only for the laptop they were measured on
            view.Line1 = error != null ? L.T("Not applied: ", "Не применилось: ") + error
                : lost > 3 ? L.T("Another program changes the mode (Synapse?)", "Режим сбивает другая программа (Synapse?)")
                : build.Active ? L.T("Build running: ", "Идёт сборка: ") + Span(build.Seconds)
                : !mains ? L.T("On battery: no boost", "От батареи: без разгона")
                : mode == Mode.Auto && boost.On ? L.T("Heavy load, boost is on", "Большая нагрузка, разгон включён")
                : mode == Mode.Quiet && !measured ? L.T("Least noise", "Минимум шума")
                : mode == Mode.Quiet ? fanMax ? L.T("CPU up to 40 W, fans at full speed", "Процессор до 40 Вт, вентиляторы на полную") : L.T("Least noise, CPU up to 30 W", "Минимум шума, процессор до 30 Вт")
                : mode == Mode.Auto ? fanMax ? L.T("Fans at full speed, boosts by itself", "Вентиляторы на полную, разгон сам") : L.T("Quiet, speeds up under load by itself", "Тихо, под нагрузкой разгоняется сам")
                : !measured ? mode == Mode.Work ? L.T("For long tasks", "Для долгих задач") : L.T("Full power", "Вся мощность")
                : mode == Mode.Work ? string.Format(L.T("For long tasks, CPU up to {0} W", "Для долгих задач, процессор до {0} Вт"), Profile.Watts(mode))
                : string.Format(L.T("CPU up to {0} W, graphics up to {1} W", "Процессор до {0} Вт, видеокарта до {1} Вт"), Profile.Watts(mode), Profile.GpuWatts(mode, gpuLevel[(int)mode]));
            view.Cooling = guard.Trim || (guard.Level > 0 && !fanMax);
            view.Line2 = guard.Trim ? L.T("Very hot: power is reduced for a while", "Очень горячо: мощность временно снижена") : view.Cooling ? guard.Level == 2 ? L.T("Hot: fans at full speed until it cools down", "Горячо: вентиляторы на полную, пока не остынет") : L.T("Warm: faster fans until it cools down", "Тепло: вентиляторы ускорены, пока не остынет")
                : build.Active && mode != Mode.Work && mode != Mode.Game ? L.T("Press WORK to give it more power", "Нажми «РАБОТА», чтобы дать больше мощности")
                : lastBuild > 0 ? L.T("Last build: ", "Прошлая сборка: ") + Span(lastBuild)
                : mode == Mode.Work ? L.T("Returns to AUTO after 10 calm minutes", "После 10 спокойных минут вернётся «АВТО»")
                : Machine.Untested ? L.T("This model is not tested yet", "Эта модель ещё не проверена") : "";
            for (int i = 0; i < items.Length; i++) items[i].Checked = (int)mode == i;
            string tip = Name(mode) + ": " + (view.Temp > 0 ? view.Temp + "°C, " : "") + L.T("CPU ", "ЦП ") + load + "%" + (view.Watts < 0 ? "" : string.Format(", {0:0} ", view.Watts) + L.T("W", "Вт"));
            icon.Text = view.Error ? L.T("Blade Control: error", "Blade Control: есть ошибка") : tip;
            Paint(view.Error ? Color.Gray : Boosted ? Color.OrangeRed : mode == Mode.Quiet ? Color.SteelBlue : Color.FromArgb(68, 214, 44));
            if (!panel.Visible) return;
            view.AutoStart = AutostartOn();
            if (speed != null) try { view.Ghz = speed.NextValue() * baseGhz / 100; } catch (Exception) { view.Ghz = -1; }
            view.MaxGhz = mains ? Profile.Ghz(mode) : -1;
            view.MaxWatts = !mains || !measured ? -1 : view.Watts > Profile.Watts(mode) + 2 ? Profile.PeakWatts(mode) : Profile.Watts(mode); // the first seconds of a load get more
            panel.Invalidate();
        }

        static string Span(int s) { return s < 3600 ? string.Format("{0}:{1:00}", s / 60, s % 60) : string.Format("{0}:{1:00}:{2:00}", s / 3600, s / 60 % 60, s % 60); }

        void Paint(Color c)
        {
            if (current != null && c == currentColor) return;
            Icon old = current;
            using (Bitmap b = Logo.Draw(32, c)) current = Icon.FromHandle(b.GetHicon());
            currentColor = c;
            icon.Icon = current;
            if (panel != null) panel.Icon = current;
            if (old != null) { Native.DestroyIcon(old.Handle); old.Dispose(); }
        }

        static bool AutostartOn()
        {
            using (RegistryKey r = Registry.CurrentUser.OpenSubKey(RunKey)) return r != null && r.GetValue(RunName) != null;
        }

        // The exe was moved or replaced by one with another name: autostart must follow it.
        static void FixAutostart()
        {
            using (RegistryKey r = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                string was = r == null ? null : r.GetValue(RunName) as string;
                if (was == null) return;
                string[] p = was.Split('"');
                if (p.Length > 1 && !File.Exists(p[1])) r.SetValue(RunName, "\"" + Application.ExecutablePath + "\" --tray");
            }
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
