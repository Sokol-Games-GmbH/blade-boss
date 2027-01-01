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

namespace BladeBoss
{
    sealed class TestResult { public string Setup; public int Cpu, Gpu, Fps, Low; public bool Hot, GpuHot; } // temperatures (-1: no reading), frames a second and the 1% low
    struct Sample { public int Cpu, Gpu, CpuTemp, GpuTemp, Fan; public double CpuWatts, GpuWatts; }

    // What the window shows; filled by Tray every tick.
    sealed class View
    {
        public Mode Mode; public bool Boosted, AutoStart, Error, NoLevels, NoFans, NoSpeeds; // No...: this laptop does not have it
        public byte GpuLevel, Fan, Speed; // Fan: see Profile.Speeds, Speed: the one on the button
        public int Load, Temp = -1; public double Watts = -1, Ghz = -1, MaxWatts = -1, MaxGhz = -1;
        public int GpuLoad = -1, GpuTemp = -1; public double GpuWatts = -1, GpuGhz = -1, GpuMaxWatts = -1, GpuMaxGhz = -1;
        public int[] Board; public int[][] Drives = new int[0][]; // {chipset, memory stick...} or null, {degrees C, limit} for each drive
        public int MemoryTemp = -1, MemoryMhz = -1, MemoryMaxMhz = -1; // of the graphics card
        public int Fan1 = -1, Fan2 = -1;
        public int TestLeft = -1; // seconds, -1: no test is running
        public bool ShowResult; public readonly List<TestResult> Results = new List<TestResult>(); // newest first, shown in place of the graph
        public string Alert = ""; public bool Hot; // Alert: its line is empty until something needs attention
        public string Hardware = "", Update = "", Note = ""; // Update: the newer version, Note: the answer to a click on the version
        public readonly List<Sample> History = new List<Sample>(); // one per tick, collected with the window closed too
    }

    // Drawn by hand in layout units; k turns them into pixels of the screen the window is on.
    sealed class Panel : Form
    {
        internal static readonly Color Back = Color.FromArgb(10, 10, 10), Card = Color.FromArgb(24, 24, 24), Hover = Color.FromArgb(40, 40, 40), Edge = Color.FromArgb(62, 62, 62), Net = Color.FromArgb(34, 34, 34),
            Green = Color.FromArgb(68, 214, 44), Dim = Color.FromArgb(184, 184, 184), Off = Color.FromArgb(105, 105, 105), Red = Color.FromArgb(255, 110, 95), Blue = Color.FromArgb(100, 178, 255);
        const int W = 420, H = 756, M = 24, Inner = W - 2 * M, Col = 180, Second = M + Col + 12; // two columns; no text smaller than 14 units
        const int Low = 234, Step = 25, MemoryHot = 100, SticksHot = 85, ChipsetHot = 90; // Low: the lower part of a card, Step: from row to row. Hot: only the colour, the fans do not listen to it
        float k;
        readonly View v;
        readonly Rectangle[] modes = { new Rectangle(M, 468, Col, 50), new Rectangle(Second, 468, Col, 50), new Rectangle(M, 528, Col, 50), new Rectangle(Second, 528, Col, 50) };
        readonly Rectangle[] levels = { new Rectangle(156, 596, 74, 38), new Rectangle(239, 596, 74, 38), new Rectangle(322, 596, 74, 38) };
        readonly Rectangle[] fans = { new Rectangle(156, 644, 74, 38), new Rectangle(239, 644, 74, 38), new Rectangle(322, 644, 74, 38) };
        readonly Rectangle close = new Rectangle(W - 48, 0, 48, 48), auto = new Rectangle(M, 714, Inner, 32), version = new Rectangle(188, 14, 50, 28), update = new Rectangle(242, 14, 90, 26);
        readonly Rectangle test = new Rectangle(324, 313, 58, 24), back = new Rectangle(246, 313, 70, 24); // the test button never moves
        Bitmap logo;
        int hot = -1; // 0..3 modes, 4 close, 5 autostart, 6..8 gpu level, 9..11 fans, 12 version, 13 update, 14 test or stop, 15 back to the graph
        Point grab; bool dragging;
        public Action<Mode> Chosen; public Action<byte> LevelChosen; public Action<int> FanChosen; public Action AutoClicked, VersionClicked, UpdateClicked, TestClicked, BackClicked; public Action<Point> Moved;

        public Panel(View view, Icon icon)
        {
            v = view;
            Text = "Blade Boss"; Icon = icon;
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

        bool Results { get { return v.ShowResult && v.TestLeft < 0 && v.Results.Count > 0; } }
        static Rectangle Grow(Rectangle r) { r.Inflate(3, 5); return r; } // small buttons are easier to hit

        bool FanWorks(int i) { return i == 0 || (!v.NoFans && (i == 2 || !v.NoSpeeds)); }

        int Hit(Point p)
        {
            Point l = new Point((int)(p.X / k), (int)(p.Y / k));
            if (close.Contains(l)) return 4;
            if (v.Update != "" && v.Note == "" && update.Contains(l)) return 13;
            if (version.Contains(l)) return 12;
            if (Grow(test).Contains(l)) return 14;
            if (Results && Grow(back).Contains(l)) return 15;
            for (int i = 0; i < 4; i++) if (modes[i].Contains(l)) return i;
            if (v.Mode != Mode.Quiet && !v.NoLevels) for (int i = 0; i < 3; i++) if (levels[i].Contains(l)) return 6 + i;
            for (int i = 0; i < 3; i++) if (FanWorks(i) && fans[i].Contains(l)) return 9 + i;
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
            else if (h == 13) { if (UpdateClicked != null) UpdateClicked(); }
            else if (h == 12) { if (VersionClicked != null) VersionClicked(); }
            else if (h == 14) { if (TestClicked != null) TestClicked(); }
            else if (h == 15) { if (BackClicked != null) BackClicked(); }
            else if (h >= 9) { if (FanChosen != null) FanChosen(h - 9); }
            else if (h >= 6) { if (LevelChosen != null) LevelChosen((byte)(h - 6)); }
            else if (h >= 0 && Chosen != null) Chosen((Mode)h);
            Invalidate();
        }

        // A long line loses its last parts, the model name always stays.
        string Fit(Graphics g, string s, float px, float room)
        {
            const string Dot = "  ·  ";
            while (s.LastIndexOf(Dot) > 0 && g.MeasureString(s, Faces.Of(px, false, s), 9999, StringFormat.GenericTypographic).Width > room) s = s.Substring(0, s.LastIndexOf(Dot));
            return s;
        }
        void Say(Graphics g, string s, float px, bool bold, Color c, RectangleF r, StringAlignment h)
        {
            using (SolidBrush b = new SolidBrush(c))
            using (StringFormat f = new StringFormat(StringFormat.GenericTypographic))
            {
                f.Alignment = h; f.LineAlignment = StringAlignment.Center;
                f.FormatFlags |= StringFormatFlags.NoWrap;
                g.DrawString(s, Faces.Of(px, bold, s), b, r, f);
            }
        }
        internal static void Fill(Graphics g, Color c, RectangleF r) { using (SolidBrush b = new SolidBrush(c)) g.FillRectangle(b, r); }
        internal static void Frame(Graphics g, Color c, Rectangle r) { using (Pen p = new Pen(c, 1)) g.DrawRectangle(p, r); }
        void Button(Graphics g, Rectangle r, int id, bool on, bool off, string name, float px)
        {
            Fill(g, on ? Green : hot == id ? Hover : Card, r);
            Frame(g, on || hot == id ? Green : Edge, r);
            Say(g, name, px, true, on ? Color.Black : off ? Off : Color.White, r, StringAlignment.Center);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.ScaleTransform(k, k);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            Frame(g, Edge, new Rectangle(0, 0, W - 1, H - 1));
            Fill(g, Green, new RectangleF(0, 0, W, 3));

            int px = (int)Math.Round(42 * k);
            if (logo == null || logo.Width != px) { if (logo != null) logo.Dispose(); logo = Logo.Draw(px, Green); }
            g.DrawImage(logo, new RectangleF(M - 2, 18, 42, 42));
            Say(g, "BLADE BOSS", 18, true, Green, new RectangleF(74, 14, 112, 26), StringAlignment.Near);
            Say(g, v.Note != "" ? v.Note : "v" + App.Version, 14, false, hot == 12 ? Color.White : Dim, new RectangleF(version.X, 15, 146, 26), StringAlignment.Near);
            if (v.Update != "" && v.Note == "")
            {
                Fill(g, hot == 13 ? Color.White : Green, update);
                Say(g, L.T("UPDATE", "ОБНОВИТЬ"), 14, true, Color.Black, update, StringAlignment.Center);
            }
            using (Pen p = new Pen(hot == 4 ? Color.White : Dim, 1.8f)) { g.DrawLine(p, W - 37, 21, W - 24, 34); g.DrawLine(p, W - 24, 21, W - 37, 34); }
            Say(g, Fit(g, v.Hardware, 14, W - M - 74), 14, false, Dim, new RectangleF(74, 40, W - M - 74, 20), StringAlignment.Near);

            Meter(g, M, L.T("PROCESSOR", "ПРОЦЕССОР"), Green, v.Load, v.Temp, v.Watts, v.MaxWatts, v.Ghz, v.MaxGhz);
            Meter(g, Second, L.T("GRAPHICS", "ВИДЕОКАРТА"), Blue, v.GpuLoad, v.GpuTemp, v.GpuWatts, v.GpuMaxWatts, v.GpuGhz, v.GpuMaxGhz);
            Around(g, M);
            Spot(g, Second, Low, L.T("Memory", "Память"), Degrees(v.MemoryTemp), v.MemoryTemp >= MemoryHot);
            Row(g, Second, Low + Step, v.MemoryMhz / 1000.0, "0.0", L.T("GHz", "ГГц"), L.T("max ", "до "), v.MemoryMaxMhz / 1000.0);
            if (Results) Result(g, new Rectangle(M, 306, Inner, 150)); else Graph(g, new Rectangle(M, 306, Inner, 150));

            string[] names = { L.T("QUIET", "ТИХО"), L.T("AUTO", "АВТО"), L.T("WORK", "РАБОТА"), L.T("GAME", "ИГРА") };
            string[] levelNames = { L.T("LOW", "МИН"), L.T("MID", "СРЕДН"), L.T("HIGH", "МАКС") };
            for (int i = 0; i < 4; i++) Button(g, modes[i], i, (int)v.Mode == i, false, names[i], 17);

            bool own = v.Mode == Mode.Quiet || v.NoLevels; // silent mode limits the card itself
            Say(g, L.T("Graphics", "Видеокарта"), 15, false, Dim, new RectangleF(M, 596, 128, 38), StringAlignment.Near);
            for (int i = 0; i < 3; i++) Button(g, levels[i], 6 + i, !own && v.GpuLevel == i, own, levelNames[i], 15);

            Say(g, L.T("Fans", "Вентиляторы"), 15, false, Dim, new RectangleF(M, 642, 128, 20), StringAlignment.Near);
            // one number: the two fans always run within 100-200 rpm of each other
            Say(g, v.Fan1 < 0 ? "—" : Math.Max(v.Fan1, v.Fan2) + " " + L.T("rpm", "об/мин"), 15, true, Color.White, new RectangleF(M, 663, 128, 20), StringAlignment.Near);
            int chosen = v.Fan == 0 ? 0 : v.Fan == 1 ? 2 : 1;
            if (!FanWorks(chosen)) chosen = 0;
            string[] fanNames = { L.T("AUTO", "АВТО"), Profile.Rpms(v.Speed).ToString(), L.T("MAX", "МАКС") };
            for (int i = 0; i < 3; i++) Button(g, fans[i], 9 + i, chosen == i, !FanWorks(i), fanNames[i], 15);
            for (int i = 0; i < Profile.Speeds.Length; i++) // small marks: this button has steps
                Fill(g, i == v.Speed - 2 ? (chosen == 1 ? Color.Black : FanWorks(1) ? Color.White : Off) : chosen == 1 ? Color.FromArgb(40, 140, 24) : Edge, new RectangleF(fans[1].X + 21 + 12 * i, fans[1].Bottom - 7, 8, 2));

            Say(g, v.Alert, 14, false, v.Error || v.Hot ? Red : Color.White, new RectangleF(M, 691, Inner, 20), StringAlignment.Near);
            Say(g, L.T("Start with Windows", "Запуск с Windows"), 15, false, hot == 5 ? Color.White : Dim, new RectangleF(M, 714, 300, 32), StringAlignment.Near);
            Rectangle t = new Rectangle(W - M - 42, 720, 42, 20);
            Fill(g, v.AutoStart ? Green : Edge, t);
            Fill(g, v.AutoStart ? Color.Black : Dim, new RectangleF(v.AutoStart ? t.Right - 18 : t.X + 2, t.Y + 2, 16, 16));
        }

        void Meter(Graphics g, int x, string name, Color c, int percent, int temp, double watts, double maxWatts, double ghz, double maxGhz)
        {
            Rectangle r = new Rectangle(x, 76, Col, 218);
            Fill(g, Card, r); Frame(g, Edge, r);
            Say(g, name, 14, true, c, new RectangleF(x + 14, 85, Col - 28, 20), StringAlignment.Near);
            Say(g, percent < 0 ? "—" : percent + "%", 33, true, Color.White, new RectangleF(x + 14, 106, 88, 44), StringAlignment.Near);
            if (temp > 0) Say(g, temp + "°C", 21, true, temp >= 90 ? Red : Color.White, new RectangleF(x + 102, 110, Col - 116, 40), StringAlignment.Far);
            Row(g, x, 156, watts, "0", L.T("W", "Вт"), L.T("avg ", "сред. "), maxWatts); // usual power under load, not a limit
            Row(g, x, 181, ghz, "0.0", L.T("GHz", "ГГц"), L.T("max ", "до "), maxGhz);
            Fill(g, Edge, new RectangleF(x, Low - 16, Col, 5)); // the load closes the part of the chip itself, its neighbours are below
            if (percent > 0) Fill(g, c, new RectangleF(x, Low - 16, Col * Math.Min(percent, 100) / 100f, 5));
        }

        // The lower part of a card: what else heats up there. The graphics memory does it also when the card has nothing to do.
        void Spot(Graphics g, int x, int y, string name, string value, bool hot)
        {
            Say(g, name, 15, false, Dim, new RectangleF(x + 14, y, 80, 22), StringAlignment.Near);
            Say(g, value, 17, true, hot ? Red : Color.White, new RectangleF(x + 60, y, Col - 74, 22), StringAlignment.Far);
        }
        static string Degrees(int t) { return t > 0 ? t + "°C" : "—"; }

        // Two rows under the processor: memory sticks and chipset when blade-sensors runs, otherwise the drives.
        void Around(Graphics g, int x)
        {
            int y = Low; int[] b = v.Board; int[][] d = v.Drives; // another thread puts a new list of drives here
            if (b != null && b.Length > 1)
            {
                int top = -1; for (int i = 1; i < b.Length; i++) top = Math.Max(top, b[i]);
                Spot(g, x, y, L.T("Memory", "Память"), b.Length == 3 && b[1] > 0 && b[2] > 0 ? b[1] + "°  " + b[2] + "°C" : Degrees(top), top >= SticksHot); y += Step;
            }
            if (b != null && b[0] > 0) { Spot(g, x, y, L.T("Chipset", "Чипсет"), Degrees(b[0]), b[0] >= ChipsetHot); y += Step; }
            if (y == Low && d.Length == 0) Spot(g, x, y, "SSD", "—", false);
            for (int i = 0; i < d.Length && y <= Low + Step; i++, y += Step) Spot(g, x, y, d.Length > 1 ? "SSD " + (i + 1) : "SSD", Degrees(d[i][0]), d[i][1] > 0 && d[i][0] >= d[i][1]);
            if (y == Low + Step && d.Length == 1 && d[0][1] > 0) Say(g, L.T("max ", "до ") + d[0][1] + "°C", 15, false, Dim, new RectangleF(x + 90, y, Col - 104, 22), StringAlignment.Far);
        }

        // Three fixed columns: number, unit, usual value or limit. Only the digits change, nothing moves.
        void Row(Graphics g, int x, int y, double now, string format, string unit, string word, double max)
        {
            if (now < 0) return;
            IFormatProvider f = L.Numbers;
            Say(g, now.ToString(format, f), 17, true, Color.White, new RectangleF(x + 14, y, 32, 22), StringAlignment.Near);
            Say(g, unit, 15, false, Dim, new RectangleF(x + 47, y, 32, 22), StringAlignment.Near);
            if (max > 0) Say(g, word + max.ToString(format, f), 15, false, Dim, new RectangleF(x + 90, y, Col - 104, 22), StringAlignment.Far);
        }

        // Ten minutes of load, long enough to look at a benchmark after it ends, and the hottest moment of the same period.
        void Graph(Graphics g, Rectangle r)
        {
            Fill(g, Card, r); Frame(g, Edge, r);
            string title = v.TestLeft < 0 ? L.T("Load 10 min", "Нагрузка 10 мин") : string.Format(L.T("Test {0}:{1:00}", "Тест {0}:{1:00}"), v.TestLeft / 60, v.TestLeft % 60);
            Say(g, title, 14, false, v.TestLeft < 0 ? Dim : Color.White, new RectangleF(r.X + 14, r.Y + 8, 170, 20), StringAlignment.Near);
            if (v.TestLeft < 0) Quiet(g, test, 13, L.T("TEST", "ТЕСТ")); else Button(g, test, 13, true, false, L.T("STOP", "СТОП"), 14); // green while the test runs
            Rectangle plot = new Rectangle(r.X + 14, r.Y + 34, r.Width - 28, 80);
            Fill(g, Back, plot);
            for (int i = 1; i < 4; i++) Fill(g, Net, new RectangleF(plot.X, plot.Y + plot.Height * i / 4f, plot.Width, 1)); // 25, 50, 75 %
            for (int i = 1; i < 5; i++) Fill(g, Net, new RectangleF(plot.X + plot.Width * i / 5f, plot.Y, 1, plot.Height)); // two minutes
            Line(g, plot, Blue, false);
            Line(g, plot, Green, true);
            FanLine(g, plot, test.X - 10, r.Y + 8);
            Frame(g, Edge, plot);
            int cpu = 0, card = 0; double watts = 0, cardWatts = 0; // the peaks are not of the same moment
            foreach (Sample x in v.History) { cpu = Math.Max(cpu, x.CpuTemp); card = Math.Max(card, x.GpuTemp); watts = Math.Max(watts, x.CpuWatts); cardWatts = Math.Max(cardWatts, x.GpuWatts); }
            string unit = L.T(" W", " Вт");
            if (cpu > 0) Say(g, L.T("CPU peak ", "Пик ЦП ") + cpu + "°C" + (watts > 0 ? " / " + watts.ToString("0") + unit : ""), 14, true, Green, new RectangleF(r.X + 14, r.Y + 121, 172, 22), StringAlignment.Near);
            if (card > 0) Say(g, L.T("GPU peak ", "Пик видео ") + card + "°C" + (cardWatts > 0 ? " / " + cardWatts.ToString("0") + unit : ""), 14, true, Blue, new RectangleF(r.Right - 186, r.Y + 121, 172, 22), StringAlignment.Far);
        }

        // Calm fans lie low: 2500 rpm is the lowest grid line, 5000 is the top.
        static float FanHeight(int rpm) { return rpm < 2500 ? rpm / 2500f * 0.25f : Math.Min(1, 0.25f + (rpm - 2500) / 2500f * 0.75f); }

        // Fan speed on top of the load, white dots. Laptops that don't report it have no line.
        void FanLine(Graphics g, Rectangle r, int legendRight, int legendY)
        {
            int n = v.History.Count; bool any = false;
            using (Pen p = new Pen(Color.White, 2))
            {
                p.DashPattern = new float[] { 0.1f, 2 }; p.DashCap = DashCap.Round; p.LineJoin = LineJoin.Round;
                List<PointF> part = new List<PointF>();
                for (int i = 0; i <= n; i++)
                {
                    if (i < n && v.History[i].Fan >= 0)
                    {
                        any = true;
                        part.Add(new PointF(r.Right - (n - 1 - i) * r.Width / (float)(Tray.HistoryPoints - 1), r.Bottom - 1 - FanHeight(v.History[i].Fan) * (r.Height - 3)));
                        continue;
                    }
                    if (part.Count > 1) g.DrawLines(p, part.ToArray());
                    part.Clear();
                }
                if (!any) return;
                string word = L.T("Fans", "Вентиляторы"); int width = (int)Math.Ceiling(g.MeasureString(word, Faces.Of(14, false, word), 9999, StringFormat.GenericTypographic).Width) + 3;
                g.DrawLine(p, legendRight - width - 28, legendY + 11, legendRight - width - 6, legendY + 11);
                Say(g, word, 14, false, Color.White, new RectangleF(legendRight - width, legendY, width, 20), StringAlignment.Far);
            }
        }

        // A small button that does not ask for attention.
        void Quiet(Graphics g, Rectangle r, int id, string name)
        {
            Fill(g, hot == id ? Hover : Card, r); Frame(g, hot == id ? Green : Edge, r);
            Say(g, name, 14, true, hot == id ? Color.White : Dim, r, StringAlignment.Center);
        }

        // The last tests in place of the graph: the newest on top, older ones dimmed, so two setups can be compared.
        void Result(Graphics g, Rectangle r)
        {
            Fill(g, Card, r); Frame(g, Edge, r);
            Say(g, L.T("Test result", "Результат теста"), 14, false, Dim, new RectangleF(r.X + 14, r.Y + 8, 160, 20), StringAlignment.Near);
            Quiet(g, back, 14, L.T("GRAPH", "ГРАФИК")); Quiet(g, test, 13, L.T("TEST", "ТЕСТ"));
            int[] x = { 14, 146, 204, 258, 302 }, w = { 128, 50, 50, 46, 56 };
            string[] head = { L.T("Setup", "Режим"), L.T("CPU", "Проц."), L.T("GPU", "Видео"), "FPS", "FPS ↓" }; // the average and the 1% low
            for (int c = 0; c < 5; c++) Say(g, head[c], 14, false, Dim, new RectangleF(r.X + x[c], r.Y + 36, w[c], 20), c == 0 ? StringAlignment.Near : StringAlignment.Far);
            for (int i = 0; i < v.Results.Count; i++)
            {
                TestResult t = v.Results[i]; Color ink = i == 0 ? Color.White : Off; // only the last run stands out
                string[] cell = { t.Setup, t.Cpu > 0 ? t.Cpu + "°C" : "—", t.Gpu > 0 ? t.Gpu + "°C" : "—", t.Fps.ToString(), t.Low.ToString() };
                for (int c = 0; c < 5; c++)
                    Say(g, cell[c], 15, true, (c == 1 && t.Hot) || (c == 2 && t.GpuHot) ? Red : ink, new RectangleF(r.X + x[c], r.Y + 57 + i * 21, w[c], 21), c == 0 ? StringAlignment.Near : StringAlignment.Far);
            }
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
        IntPtr device; bool ok; readonly GpuMemory memory;
        public Gpu() { try { ok = Native.nvmlInit_v2() == 0 && Native.nvmlDeviceGetHandleByIndex_v2(0, out device) == 0; } catch (Exception) { } memory = new GpuMemory(Name()); }
        public string Name()
        {
            StringBuilder b = new StringBuilder(96);
            return ok && Native.nvmlDeviceGetName(device, b, 96) == 0 ? b.ToString().Replace("NVIDIA ", "").Replace("GeForce ", "").Replace(" Laptop GPU", "").Replace(" with Max-Q Design", "") : "";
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
            v.MemoryMhz = Native.nvmlDeviceGetClockInfo(device, 2, out mhz) == 0 ? (int)mhz : -1;
            v.MemoryMaxMhz = Native.nvmlDeviceGetMaxClockInfo(device, 2, out mhz) == 0 ? (int)mhz : -1;
            v.MemoryTemp = memory.Temp();
            v.GpuLoad = Native.nvmlDeviceGetUtilizationRates(device, out u) == 0 ? (int)u.Gpu : -1;
        }
    }

    // Shown once, at the first start: two programs that set the power keep undoing each other's work.
    sealed class Notice : Form
    {
        const int W = 420, M = 24, First = 80, Tall = 25, Row = 24, Key = 44; // First: where the text starts. Tall: a line of the main sentence. Key: the button
        static readonly Rectangle Cross = new Rectangle(W - 48, 0, 48, 48);
        // What to do comes first, as a calm sentence and not as a warning: no capitals, no orders. Then which programs, why, and one more thing.
        // The lines are broken by hand, like the rest of the window: the same at every scale. Every language has its own number of lines.
        readonly string[] main = L.T("Before using Blade Boss, please close\nthe other programs that control\nthe power and the fans.", "Перед началом использования Blade Boss\nнеобходимо закрыть остальные программы,\nконтролирующие питание и вентиляторы.").Split('\n');
        readonly string which = L.T("Razer Synapse, ThrottleStop and similar.", "Razer Synapse, ThrottleStop и подобные.");
        readonly string[] why = L.T("Blade Boss does this itself. Two programs\nat the same time get in each other's way.", "Blade Boss делает это сам. Две программы\nодновременно мешают друг другу.").Split('\n');
        readonly string also = L.T("It is best to turn off their autostart too.", "Их автозапуск тоже лучше отключить.");
        readonly int H; readonly Rectangle ok;
        readonly float k;
        Bitmap logo;
        int hot; // 1 the button, 2 the cross

        public Notice(Icon icon, Point near)
        {
            H = First + main.Length * Tall + 12 + Row + 10 + why.Length * Row + 10 + Row + 20 + Key + M;
            ok = new Rectangle(M, H - M - Key, W - 2 * M, Key);
            Text = "Blade Boss: " + L.T("before you start", "перед началом"); Icon = icon;
            FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true; KeyPreview = true; BackColor = Panel.Back; TopMost = true; ShowInTaskbar = false;
            Rectangle a = Screen.FromPoint(near).WorkingArea; // the middle of the screen the main window is on
            k = Native.ScaleAt(new Point(a.X + a.Width / 2, a.Y + a.Height / 2));
            ClientSize = new Size((int)Math.Round(W * k), (int)Math.Round(H * k));
            Location = new Point(a.X + (a.Width - Width) / 2, a.Y + (a.Height - Height) / 2);
        }

        int Hit(Point p) { Point l = new Point((int)(p.X / k), (int)(p.Y / k)); return ok.Contains(l) ? 1 : Cross.Contains(l) ? 2 : 0; }
        protected override void OnMouseMove(MouseEventArgs e) { int h = Hit(e.Location); if (h != hot) { hot = h; Cursor = h > 0 ? Cursors.Hand : Cursors.Default; Invalidate(); } }
        protected override void OnMouseLeave(EventArgs e) { hot = 0; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { if (e.Button == MouseButtons.Left && Hit(e.Location) > 0) Close(); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Escape || e.KeyCode == Keys.Space) Close(); base.OnKeyDown(e); }
        protected override void Dispose(bool disposing) { if (disposing && logo != null) logo.Dispose(); base.Dispose(disposing); }

        static void Say(Graphics g, string s, float px, bool bold, Color c, RectangleF r, StringAlignment h)
        {
            using (SolidBrush b = new SolidBrush(c))
            using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
            {
                sf.Alignment = h; sf.LineAlignment = StringAlignment.Center; sf.FormatFlags |= StringFormatFlags.NoWrap;
                g.DrawString(s, Faces.Of(px, bold, s), b, r, sf);
            }
        }
        static int Line(Graphics g, string s, float px, bool bold, Color c, int y, int tall) { Say(g, s, px, bold, c, new RectangleF(M, y, W - 2 * M, tall), StringAlignment.Near); return y + tall; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.ScaleTransform(k, k);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            Panel.Frame(g, Panel.Edge, new Rectangle(0, 0, W - 1, H - 1));
            Panel.Fill(g, Panel.Green, new RectangleF(0, 0, W, 3));
            if (logo == null) logo = Logo.Draw((int)Math.Round(42 * k), Panel.Green);
            g.DrawImage(logo, new RectangleF(M - 2, 18, 42, 42));
            Say(g, "BLADE BOSS", 18, true, Panel.Green, new RectangleF(74, 18, 200, 42), StringAlignment.Near); // the name alone: a line under it reads as a part of the logo
            using (Pen p = new Pen(hot == 2 ? Color.White : Panel.Dim, 1.8f)) { g.DrawLine(p, W - 37, 21, W - 24, 34); g.DrawLine(p, W - 24, 21, W - 37, 34); }

            int y = First;
            foreach (string s in main) y = Line(g, s, 17, true, Color.White, y, Tall);
            y = Line(g, which, 16, false, Panel.Green, y + 12, Row);
            y += 10; foreach (string s in why) y = Line(g, s, 16, false, Panel.Dim, y, Row);
            Line(g, also, 16, false, Panel.Dim, y + 10, Row);
            Panel.Fill(g, hot == 1 ? Color.White : Panel.Green, ok);
            Say(g, L.T("GOT IT", "ПОНЯТНО"), 17, true, Color.Black, ok, StringAlignment.Center);
        }
    }

    sealed class Tray : ApplicationContext
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "BladeBoss";
        const int TickSeconds = 2, CheckSeconds = 10, FirstUpdateCheck = 20, UpdateCheckSeconds = 24 * 3600, UpdateRetrySeconds = 3600;
        public const int HistoryPoints = 600 / TickSeconds;
#if QUICK
        const int TestSeconds = 20; // a developer build, to check the test itself
#else
        const int TestSeconds = 300;
#endif
        readonly double baseGhz = BaseClock();
        static string Name(Mode m) { return m == Mode.Quiet ? L.T("Quiet", "Тихо") : m == Mode.Auto ? L.T("Auto", "Авто") : m == Mode.Work ? L.T("Work", "Работа") : L.T("Game", "Игра"); }
        readonly string dir = DataFolder();
        // One downloaded exe should not scatter files around itself. A copy that already has its settings next to it keeps them there.
        static string DataFolder()
        {
            string near = AppDomain.CurrentDomain.BaseDirectory;
            if (File.Exists(Path.Combine(near, "mode.txt"))) return near;
            return Directory.CreateDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BladeBoss")).FullName;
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
        Notice notice;
        readonly PerformanceCounter watts, speed;
        Mode mode = Mode.Auto;
        readonly byte[] gpuLevel = new byte[4]; // every mode remembers its own
        byte[] fan = new byte[4]; readonly byte[] speedOf = { 2, 2, 2, 2 }; // the fans and the number on their middle button, every mode remembers its own
        bool pending = true, mains = Power.OnMains;
        int retryIn, checkIn, lost, hotCpu, hotGpu, updateIn = FirstUpdateCheck, noteFor;
        bool checking;
        string error;
        Icon current; Color currentColor;
        bool drivesBusy; DateTime drivesAt;
        Process test; DateTime testEnd; string testSetup, testSetupPlain; bool testDone;
        int testCard, testCpu, testGpu, testFan, testTicks; int testFps, testLow, testLate; double testWatts, testCardWatts; // testCard: 0 not known yet, 1 loaded, 2 not loaded

        public Tray(WaitHandle show, bool open)
        {
            try { mode = (Mode)Enum.Parse(typeof(Mode), File.ReadAllText(ModeFile).Trim()); } catch (Exception) { }
            if (!Enum.IsDefined(typeof(Mode), mode) || mode == Mode.Work) mode = Mode.Auto; // a long task does not survive a restart
            try { L.Code = File.ReadAllText(LanguageFile).Trim(); } catch (Exception) { } // the choice from the menu, otherwise the language of Windows
            if (Machine.Untested) AskUntested();
            for (int i = 0; i < 4; i++) gpuLevel[i] = Profile.DefaultGpu((Mode)i);
            try { string g = File.ReadAllText(GpuFile).Trim(); for (int i = 0; i < 4; i++) if (g[i] >= '0' && g[i] <= '2') gpuLevel[i] = (byte)(g[i] - '0'); } catch (Exception) { }
            string savedFans = ""; try { savedFans = File.ReadAllText(FanFile); } catch (Exception) { }
            fan = Profile.Fans(savedFans);
            for (int i = 0; i < 4; i++) if (fan[i] >= 2) speedOf[i] = fan[i];
            watts = Counter("Energy Meter", "Power", "RAPL_Package0_PKG");
            speed = Counter("Processor Information", "% Processor Performance", "_Total");

            FixAutostart();
            BuildMenu();
            icon.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { if (panel.Visible) panel.Hide(); else Open(); } };
            icon.MouseDown += delegate { icon.ContextMenuStrip.Font = MenuFont(Native.ScaleAt(Cursor.Position)); }; // before the menu opens on the button up
            Paint(Color.FromArgb(68, 214, 44));
            icon.Visible = true;

            view.Hardware = Machine.Name + "  ·  " + Machine.Cpu + (gpu.Name() == "" ? "" : "  ·  " + gpu.Name());
            panel = new Panel(view, current);
            panel.Chosen = Choose;
            panel.LevelChosen = ChooseLevel;
            panel.FanChosen = ChooseFan;
            panel.AutoClicked = delegate { ToggleAutostart(); Refresh(view.Load); };
            panel.VersionClicked = delegate { CheckUpdate(true); };
            panel.UpdateClicked = OpenUpdatePage;
            panel.TestClicked = ToggleTest;
            panel.BackClicked = delegate { view.ShowResult = false; panel.Invalidate(); };
            panel.Moved = delegate(Point p) { Write(WindowFile, p.X + "," + p.Y); };
            panel.Place(SavedPlace());
            IntPtr force = panel.Handle; // BeginInvoke below needs a real window
            ThreadPool.RegisterWaitForSingleObject(show, delegate { panel.BeginInvoke((Action)Open); }, null, -1, false);

            foreach (Mode each in Enum.GetValues(typeof(Mode))) // blade-cli modes switches the running program
            {
                Mode m = each;
                ThreadPool.RegisterWaitForSingleObject(new EventWaitHandle(false, EventResetMode.AutoReset, "BladeBoss.Mode." + m), delegate { panel.BeginInvoke((Action)delegate { Choose(m); }); }, null, -1, false);
            }

            SystemEvents.PowerModeChanged += OnPower;
            timer.Interval = TickSeconds * 1000;
            timer.Tick += delegate { try { Tick(); } catch (Exception e) { Log("failure: " + e.Message); } };
            live.Interval = 1000;
            live.Tick += delegate { try { Live(); } catch (Exception e) { Log("sensor failure: " + e.Message); } };
            timer.Start(); live.Start();
            Tick();
            if (open) Open();
            ShowNotice();
        }

        string ModeFile { get { return Path.Combine(dir, "mode.txt"); } }
        string GpuFile { get { return Path.Combine(dir, "gpu.txt"); } }
        string FanFile { get { return Path.Combine(dir, "fan.txt"); } }
        string LanguageFile { get { return Path.Combine(dir, "language.txt"); } }
        string WindowFile { get { return Path.Combine(dir, "window.txt"); } }
        string NoticeFile { get { return Path.Combine(dir, "notice.txt"); } }
        void Write(string file, string text) { try { File.WriteAllText(file, text); } catch (Exception e) { Log(e.Message); } }

        // Once, also after an update. Remembered only when the user closes it, not when the program or Windows does.
        void ShowNotice()
        {
            if (!Machine.Supported || File.Exists(NoticeFile)) return; // on any other laptop this program changes nothing
            notice = new Notice(current, panel.Location);
            notice.FormClosed += delegate(object s, FormClosedEventArgs e)
            {
                if (e.CloseReason == CloseReason.UserClosing) { Write(NoticeFile, "seen"); Log("notice closed"); }
                notice.Dispose(); notice = null;
            };
            notice.Show();
        }

        // Asked once. After a yes the controller still has to answer sensibly, every time the program starts.
        void AskUntested()
        {
            string file = Path.Combine(dir, "untested.txt");
            if (!File.Exists(file))
            {
                string q = string.Format(L.T("Your laptop is a {0}. It understands the same commands, but nobody has checked it with this program yet. It will change power limits and fan modes.\n\nDo you want to use it?",
                    "У тебя {0}. Эта модель понимает те же команды, но с этой программой её ещё никто не проверял. Программа будет менять ограничения мощности и режимы вентиляторов.\n\nПользоваться?"), Machine.Name);
                if (MessageBox.Show(q, "Blade Boss", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) { Machine.Refusal = L.T("the answer was No", "выбран ответ «Нет»"); return; }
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
            ToolStripMenuItem language = new ToolStripMenuItem(L.Code == "en" ? "Language" : "Language / " + L.T("Language", "Язык")); // the English word stays: the way back from a language you can't read
            for (int i = 0; i < L.Codes.Length; i++)
            {
                string code = L.Codes[i];
                ToolStripMenuItem one = new ToolStripMenuItem(L.Names[i], null, delegate { Speak(code); });
                one.Checked = code == L.Code;
                language.DropDownItems.Add(one);
            }
            menu.Items.Add(language);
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
            if (asked) Note(found == "" ? L.T("no connection", "нет связи") : L.T("latest version", "последняя версия"), 8);
        }

        void Note(string s, int seconds) { view.Note = s; noteFor = seconds; panel.Invalidate(); }

        void OpenUpdatePage() { try { using (Process.Start(Updates.Page)) { } } catch (Exception e) { Log("browser: " + e.Message); } }

        void Speak(string code)
        {
            L.Code = code;
            Write(LanguageFile, code);
            BuildMenu();
            Refresh(view.Load);
            panel.Invalidate();
            if (notice != null) { notice.Dispose(); notice = null; ShowNotice(); } // again in the new language; closed by the program, so not remembered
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
            if (test != null) StopTest("the mode was changed");
            mode = m;
            boost.Reset(); work.Reset(); lost = 0;
            pending = true; retryIn = 0;
            Write(ModeFile, m.ToString());
            Tick();
        }

        void ChooseLevel(byte level)
        {
            if (test != null) StopTest("the graphics level was changed");
            gpuLevel[(int)mode] = level;
            pending = true; retryIn = 0; lost = 0;
            Write(GpuFile, string.Join("", gpuLevel));
            Tick();
        }

        // 0 automatic, 1 the speed on the button and, pressed again, the next one, 2 full speed
        void ChooseFan(int button)
        {
            if (test != null) StopTest("the fans were changed");
            int m = (int)mode;
            if (button == 1 && fan[m] >= 2) speedOf[m] = (byte)(2 + (fan[m] - 1) % Profile.Speeds.Length);
            fan[m] = button == 0 ? (byte)0 : button == 2 ? (byte)1 : speedOf[m];
            pending = true; retryIn = 0; lost = 0;
            Write(FanFile, Profile.Fans(fan));
            Tick();
        }

        // What is set now, the way the buttons call it. plain: in English, for the clipboard and the log.
        string Setup(bool plain)
        {
            string[] level = plain ? new string[] { "Low", "Mid", "High" } : new string[] { L.T("Low", "Мин"), L.T("Mid", "Средн"), L.T("High", "Макс") };
            string name = plain ? mode.ToString() : Name(mode);
            return mode == Mode.Quiet || view.NoLevels ? name : name + " · " + level[gpuLevel[(int)mode]];
        }

        // The test loads the laptop like a game for five minutes with what is set now. Changing the setup stops it.
        void ToggleTest()
        {
            if (test != null) { StopTest("stopped by hand"); return; }
            if (!mains) { Note(L.T("plug in first", "нужна зарядка"), 6); return; }
            Process p = new Process();
            p.StartInfo = new ProcessStartInfo(Application.ExecutablePath, "--load " + TestSeconds);
            p.StartInfo.UseShellExecute = false; p.StartInfo.RedirectStandardOutput = true; p.StartInfo.CreateNoWindow = true;
            p.EnableRaisingEvents = true;
            p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { string line = e.Data; if (line != null) try { panel.BeginInvoke((Action)delegate { TestSaid(p, line); }); } catch (InvalidOperationException) { } };
            p.Exited += delegate { try { p.WaitForExit(); panel.BeginInvoke((Action)delegate { TestEnded(p); }); } catch (Exception) { } }; // WaitForExit: the last lines have arrived
            try { p.Start(); p.BeginOutputReadLine(); }
            catch (Exception e) { Log("test: " + e.Message); Note(L.T("test failed", "тест не запустился"), 6); return; }
            test = p; testEnd = DateTime.UtcNow.AddSeconds(TestSeconds); testDone = false;
            testCard = testCpu = testGpu = testFan = testTicks = 0; testWatts = testCardWatts = 0;
            testSetup = Setup(false); testSetupPlain = Setup(true) + ", fans " + (FanMax ? "max" : Rpm > 0 ? Rpm + " rpm" : "auto");
            view.TestLeft = TestSeconds; view.ShowResult = false;
            Log("test started: " + testSetupPlain);
            Refresh(view.Load);
        }

        void StopTest(string why)
        {
            Process p = test; test = null; view.TestLeft = -1;
            try { p.Kill(); } catch (Exception) { } // TestEnded disposes it
            Log("test ended: " + why);
            Note(L.T("test stopped", "тест остановлен"), 6);
        }

        void TestSaid(Process p, string line)
        {
            if (p != test) return;
            string[] w = line.Split(' ');
            if (line == "gpu yes") testCard = 1;
            else if (line == "gpu no") testCard = 2;
            else if (w.Length == 4 && w[0] == "done" && int.TryParse(w[1], out testFps) && int.TryParse(w[2], out testLow) && int.TryParse(w[3], out testLate)) testDone = true;
            Refresh(view.Load);
        }

        void TestEnded(Process p)
        {
            bool ours = p == test;
            p.Dispose();
            if (!ours) return; // stopped earlier
            test = null; view.TestLeft = -1;
            if (!testDone) { Log("test ended: the load stopped by itself"); Note(L.T("test failed", "тест прервался"), 8); Refresh(view.Load); return; }
            int n = Math.Max(1, testTicks);
            TestResult t = new TestResult();
            t.Setup = testSetup; t.Cpu = testCpu > 0 ? testCpu : -1; t.Gpu = testCard == 1 && testGpu > 0 ? testGpu : -1;
            t.Hot = testCpu >= 98; t.GpuHot = t.Gpu >= 87;
            t.Fps = testFps; t.Low = testLow;
            string full = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}: CPU {1}, {2:0} W; GPU {3}, {4:0} W; fans up to {5} rpm; {6} fps of {7}, 1% low {8}, {9} late frames",
                testSetupPlain, testCpu > 0 ? testCpu + " C" : "no reading", testWatts / n, testCard != 1 ? "not loaded" : testGpu > 0 ? testGpu + " C" : "no reading", testCardWatts / n, testFan, testFps, GameLoad.Goal, testLow, testLate);
            view.Results.Insert(0, t);
            if (view.Results.Count > 3) view.Results.RemoveAt(3);
            view.ShowResult = true;
            Log("test: " + full);
            Refresh(view.Load);
        }

        bool FanMax { get { return fan[(int)mode] == 1; } }
        int Rpm { get { return Profile.Rpms(fan[(int)mode]); } } // chosen by hand, 0: none
        Profile Wanted { get { Profile p = Profile.Of(mode, Boosted, gpuLevel[(int)mode], FanMax ? 2 : guard.Level, Rpm); return guard.Trim ? p.Trimmed(guard.Cut) : p; } }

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
                int[] t = sensors.GetTemps(); cpuTemp = t[0]; gpuTemp = t[1] > 0 ? t[1] : view.GpuTemp;
                int a = sensors.GetFanRpm(1), b = sensors.GetFanRpm(2);
                if (a > 0 || view.Fan1 < 0) view.Fan1 = a; // right after a mode change the controller reports 0 for a moment
                if (b > 0 || view.Fan2 < 0) view.Fan2 = b;
            }
            catch (Exception) { if (sensors != null) sensors.Dispose(); sensors = null; view.Fan1 = view.Fan2 = -1; }
            view.Temp = cpuTemp;
            if (test != null)
            {
                view.TestLeft = Math.Max(0, (int)Math.Ceiling((testEnd - DateTime.UtcNow).TotalSeconds));
                testCpu = Math.Max(testCpu, cpuTemp); testGpu = Math.Max(testGpu, gpuTemp); testFan = Math.Max(testFan, Math.Max(view.Fan1, view.Fan2));
            }
            hotCpu = Math.Max(hotCpu, cpuTemp); hotGpu = Math.Max(hotGpu, gpuTemp);
            guard.Blind = Machine.NoTemps;
            guard.TooHot = Profile.CutAt(mode);
            if (guard.Step(cpuTemp, gpuTemp, 1))
            {
                Log("cooling " + guard.Level + (guard.Trim ? " and power cut " + guard.Cut : "") + ": CPU " + cpuTemp + ", GPU " + gpuTemp);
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
            }
            if (mode == Mode.Auto && boost.Step(Math.Max(load, view.GpuLoad), TickSeconds, mains)) pending = true;
            if (mode == Mode.Work && work.Step(build.Active, Math.Max(load, view.GpuLoad), TickSeconds)) { Choose(Mode.Auto); return; }
            if ((updateIn -= TickSeconds) <= 0) CheckUpdate(false);
            if (noteFor > 0 && (noteFor -= TickSeconds) <= 0) view.Note = "";
            if (retryIn > 0) retryIn -= TickSeconds;
            else if (pending) ApplyNow(load);
            else if ((checkIn -= TickSeconds) <= 0) Check();
            Refresh(load);
            if (test != null && !mains) StopTest("unplugged");
            else if (test != null && view.Watts > 0) { testWatts += view.Watts; testCardWatts += Math.Max(0, view.GpuWatts); testTicks++; }
            Sample p = new Sample();
            p.Cpu = load; p.Gpu = view.GpuLoad; p.CpuWatts = view.Watts; p.GpuWatts = view.GpuWatts;
            p.Fan = view.Fan1 < 0 && view.Fan2 < 0 ? -1 : Math.Max(view.Fan1, view.Fan2);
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
            if (Machine.Untested && !mains) return; // nothing was set there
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

        // Not in this thread: a sleeping drive can take its time, and this one guards the temperature.
        void WatchDrives()
        {
            if (drivesBusy || DateTime.UtcNow < drivesAt) return;
            drivesBusy = true; drivesAt = DateTime.UtcNow.AddSeconds(CheckSeconds);
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { view.Drives = Drives.Read(); panel.BeginInvoke((Action)panel.Invalidate); } catch (Exception) { }
                drivesBusy = false;
            });
        }

        void Refresh(int load)
        {
            view.Mode = mode; view.GpuLevel = gpuLevel[(int)mode]; view.Fan = fan[(int)mode]; view.Speed = speedOf[(int)mode]; view.NoSpeeds = Machine.Untested && !Machine.Now.AnySpeed; view.NoLevels = Machine.Untested && !Machine.Now.Custom; view.NoFans = Machine.NoFanControl; view.GpuMaxWatts = Machine.Tested ? Profile.GpuWatts(mode, gpuLevel[(int)mode]) : -1; view.Boosted = Boosted; view.Load = load; view.Error = error != null || lost > 3;
            if (watts != null) try { view.Watts = watts.NextValue() / 1000; } catch (Exception) { view.Watts = -1; }
            bool measured = Machine.Tested; // watts are known only for the laptop they were measured on
            bool ours = Machine.Tested || (mains && !Machine.NoFanControl); // the fans listen to this program
            bool cut = guard.Trim && !(guard.Cut == 1 && mode == Mode.Game); // the first step in Game is normal work, not an alarm
            view.Hot = cut || (guard.Level == 2 && !FanMax && ours);
            view.Alert = error != null ? L.T("Not applied: ", "Не применилось: ") + error
                : lost > 3 ? L.T("Another program changes the mode (Synapse?)", "Режим сбивает другая программа (Synapse?)")
                : cut ? L.T("Very hot, power is reduced", "Очень горячо, мощность снижена")
                : view.Hot ? L.T("Hot, fans at full speed", "Горячо, вентиляторы на полную")
                : !mains ? L.T("On battery, no boost", "От батареи, без разгона")
                : test == null ? ""
                : testCard == 1 ? string.Format(L.T("Test: goal {0} FPS", "Тест: цель {0} FPS"), GameLoad.Goal)
                : testCard == 2 ? string.Format(L.T("Test: CPU only, goal {0} FPS", "Тест: только процессор, цель {0} FPS"), GameLoad.Goal) : L.T("Test...", "Тест...");
            for (int i = 0; i < items.Length; i++) items[i].Checked = (int)mode == i;
            string tip = Name(mode) + ": " + (view.Temp > 0 ? view.Temp + "°C, " : "") + L.T("CPU ", "ЦП ") + load + "%" + (view.Watts < 0 ? "" : string.Format(", {0:0} ", view.Watts) + L.T("W", "Вт"));
            icon.Text = view.Error ? L.T("Blade Boss: error", "Blade Boss: есть ошибка") : tip;
            Paint(view.Error ? Color.Gray : Boosted ? Color.OrangeRed : mode == Mode.Quiet ? Color.SteelBlue : Color.FromArgb(68, 214, 44));
            if (!panel.Visible) return;
            view.AutoStart = AutostartOn();
            if (speed != null) try { view.Ghz = speed.NextValue() * baseGhz / 100; } catch (Exception) { view.Ghz = -1; }
            view.Board = Board.Read();
            if (view.Board == null || view.Board.Length < 2 || view.Board[0] < 1) WatchDrives(); // both rows are taken otherwise, let the drives sleep
            int cap = measured ? 0 : Profile.Of(mode, false, 0, 0).CapP;
            view.MaxGhz = !mains ? -1 : measured ? Profile.Ghz(mode) : cap > 0 ? cap / 1000.0 : -1;
            view.MaxWatts = !mains || !measured ? -1 : Profile.Watts(mode); // usual power under a full load, not a limit: it depends on the task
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
            if (test != null) StopTest("exit");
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
                string f = Path.Combine(dir, "blade-boss.log");
                if (File.Exists(f) && new FileInfo(f).Length > 200000) File.Delete(f);
                File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + s + Environment.NewLine, Encoding.UTF8);
            }
            catch (Exception) { }
        }
    }
}
#endif
