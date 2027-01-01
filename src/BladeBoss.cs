// Blade Boss: tray tool for Razer Blade laptops. Made and tested on a Blade 16 (2023), RZ09-0483, USB 1532:029F.
// Copyright (c) 2026 Sokol Games GmbH, MIT License.
// HID protocol facts come from https://github.com/tdakhran/razer-ctl (see README).
// Built with the in-box .NET Framework compiler (C# 5): no newer syntax here.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

[assembly: System.Reflection.AssemblyTitle("Blade Boss")]
[assembly: System.Reflection.AssemblyProduct("Blade Boss")]
[assembly: System.Reflection.AssemblyCompany("Sokol Games GmbH")]
[assembly: System.Reflection.AssemblyCopyright("Copyright (c) 2026 Sokol Games GmbH, MIT License")]
[assembly: System.Reflection.AssemblyVersion(BladeBoss.App.Version)]
[assembly: System.Reflection.AssemblyInformationalVersion(BladeBoss.App.Version)]

namespace BladeBoss
{
    // The only place with the version number: window, exe properties, `blade-cli version`, tools/release.sh.
    static class App { public const string Version = "1.5.0"; }

    // Interface language: the language of Windows if the program speaks it, English everywhere else, or the choice from the tray menu.
    static class L
    {
        public static readonly string[] Codes = { "en", "ru", "de", "fr", "es", "pt", "zh", "ja", "ko" };
        public static readonly string[] Names = { "English", "Русский", "Deutsch", "Français", "Español", "Português", "中文", "日本語", "한국어" };
        static readonly string[] numbers = { "en-US", "ru-RU", "de-DE", "fr-FR", "es-ES", "pt-BR", "zh-CN", "ja-JP", "ko-KR" };
        static int now = Of(System.Globalization.CultureInfo.CurrentUICulture);

        public static string Code { get { return Codes[now]; } set { int i = Array.IndexOf(Codes, value); if (i >= 0) now = i; } } // an unknown code changes nothing
        public static IFormatProvider Numbers { get { return System.Globalization.CultureInfo.GetCultureInfo(numbers[now]); } } // 4.4 or 4,4

        // The Chinese here is Simplified. A Windows in Traditional Chinese starts in English, the menu still offers 中文.
        public static int Of(System.Globalization.CultureInfo c)
        {
            if (c.TwoLetterISOLanguageName == "zh" && (c.Name.IndexOf("Hant") >= 0 || c.Name.EndsWith("-TW") || c.Name.EndsWith("-HK") || c.Name.EndsWith("-MO"))) return 0;
            return Math.Max(0, Array.IndexOf(Codes, c.TwoLetterISOLanguageName));
        }

        // English is the key, Russian stands next to it, the other languages are in Texts.cs.
        public static string T(string en, string ru) { return now == 0 ? en : now == 1 ? ru : Texts.Of(en, now - 2); }
    }

    sealed class Model
    {
        public readonly string Sku, Pid, Name; readonly string can; public readonly int MaxRpm;
        public Model(string sku, string pid, string name, string traits, int maxRpm) { Sku = sku; Pid = pid; Name = name; can = traits; MaxRpm = maxRpm; }
        public bool Silent { get { return can.IndexOf('s') >= 0; } }
        public bool Custom { get { return can.IndexOf('c') >= 0; } }
        public bool Gaming { get { return can.IndexOf('g') >= 0; } }
        public bool Boost { get { return can.IndexOf('3') >= 0; } }
        public bool FullFans { get { return can.IndexOf('x') >= 0; } }
        public bool FixedInCustom { get { return can.IndexOf('m') >= 0; } }
        public bool AnySpeed { get { return FixedInCustom || !Custom; } } // a fixed fan speed never costs it the power mode
        public bool NotBothHigh { get { return can.IndexOf('l') >= 0; } }
    }

    // What this program runs on.
    static class Machine
    {
        const string Hw = @"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\";
        static string Reg(string key, string name) { return Convert.ToString(Registry.GetValue(Hw + key, name, "")).Trim(); }
        public static string Sku { get { return Reg("BIOS", "SystemSKU"); } }
        // The first row is the author's laptop, everything about it is measured. The others come from public research (docs/how-it-works.md):
        // the same commands, but nobody has checked them with this program. A longer model number wins over a shorter one.
        // Letters: s silent mode, c custom mode with CPU and GPU levels, g gaming mode instead of it, 3 CPU level "boost",
        // x full fan speed command, m fixed fan speed also in custom mode (the others take it only in balanced and gaming), l CPU and GPU must not both be high. The number is the highest fixed fan speed.
        public static readonly Model[] Known = {
            new Model("RZ09-0483", "029F", "Blade 16 2023", "scx3m", 5000),
            new Model("RZ09-0581", "02E0", "Blade 16 2026", "sclm", 5000), new Model("RZ09-0582", "02E1", "Blade 18 2026", "sc3m", 5200),
            new Model("RZ09-0528", "02C6", "Blade 16 2025", "sclm", 5000), new Model("RZ09-0529", "02C7", "Blade 18 2025", "sc3m", 5200),
            new Model("RZ09-0530", "02C5", "Blade 14 2025", "scl", 5500),
            new Model("RZ09-0508", "02B6", "Blade 14 2024", "scx3", 5400), new Model("RZ09-0510", "02B7", "Blade 16 2024", "scx3", 5200),
            new Model("RZ09-0509", "02B8", "Blade 18 2024", "scx3", 5300),
            new Model("RZ09-0482", "029D", "Blade 14 2023", "scxl", 5000), new Model("RZ09-0484", "02A0", "Blade 18 2023", "scx3", 3800),
            new Model("RZ09-0485", "029E", "Blade 15 2023", "sc3", 5200),
            new Model("RZ09-0427", "028C", "Blade 14 2022", "sc3", 5400), new Model("RZ09-0421", "028A", "Blade 15 2022", "sc3", 5200),
            new Model("RZ09-0423", "028B", "Blade 17 2022", "sc3", 3800),
            new Model("RZ09-0370", "0270", "Blade 14 2021", "c3", 5400), new Model("RZ09-0406", "0279", "Blade 17 2021", "c3", 4300),
            new Model("RZ09-0409", "0276", "Blade 15 2021", "c3", 5200), new Model("RZ09-0367", "026D", "Blade 15 2021", "c3", 5300),
            new Model("RZ09-0368", "026E", "Blade Pro 17 2021", "c3", 4300),
            new Model("RZ09-0369", "026F", "Blade 15 2021", "g", 5400), new Model("RZ09-0410", "027A", "Blade 15 2021", "g", 5400),
            new Model("RZ09-0330", "0253", "Blade 15 2020", "c", 5300), new Model("RZ09-0328", "0255", "Blade 15 2020", "scl", 5500),
            new Model("RZ09-0351", "0268", "Blade 15 2020", "g", 5200), new Model("RZ09-0329", "0256", "Blade Pro 17 2020", "c", 4300),
            new Model("RZ09-03102", "0252", "Blade Stealth 2020", "g", 5500), new Model("RZ09-0327", "0259", "Blade Stealth 2020", "g", 5500),
            new Model("RZ09-0301", "0245", "Blade 15 2019", "c", 5300), new Model("RZ09-0313", "024B", "Blade 15 2019", "c", 5300),
            new Model("RZ09-03135", "024D", "Blade 15 Studio 2019", "c", 5300), new Model("RZ09-0300", "0246", "Blade 15 2019", "g", 5500),
            new Model("RZ09-0288", "023A", "Blade 15 2019", "g", 5300),
            new Model("RZ09-0287", "0234", "Blade Pro 17 2019", "c", 5200), new Model("RZ09-0314", "024C", "Blade Pro 17 2019", "c", 5200),
            new Model("RZ09-0310", "024A", "Blade Stealth 2019", "g", 5500), new Model("RZ09-0281", "0239", "Blade Stealth 2019", "g", 5300),
            new Model("RZ09-0238", "0233", "Blade 15 2018", "g", 5000), new Model("RZ09-0238", "0240", "Blade 15 2018", "g", 5000),
            new Model("RZ09-0270", "023B", "Blade 15 2018", "g", 5300) };

        static Model now; static bool looked;
        public static Model Now { get { if (!looked) { now = Find(Sku, Reg("BIOS", "SystemManufacturer"), Laptop.HidPaths()); looked = true; } return now; } set { now = value; looked = true; } } // set: tests only

        // By the model number from the BIOS. The USB id decides between twins, and replaces the number where the BIOS has none.
        public static Model Find(string sku, string maker, List<string> usb)
        {
            bool numbered = sku.StartsWith("RZ09-");
            if (!numbered && maker.IndexOf("Razer", StringComparison.OrdinalIgnoreCase) < 0) return null;
            Model best = null; bool bestSeen = false;
            foreach (Model m in Known)
            {
                if (numbered && !sku.StartsWith(m.Sku)) continue;
                bool seen = usb.Exists(delegate(string p) { return p.IndexOf("vid_1532&pid_" + m.Pid, StringComparison.OrdinalIgnoreCase) >= 0; });
                if (!numbered && !seen) continue;
                if (best == null || m.Sku.Length > best.Sku.Length || (m.Sku.Length == best.Sku.Length && seen && !bestSeen)) { best = m; bestSeen = seen; }
            }
            return best;
        }

        public static bool Tested { get { return Now == Known[0]; } }
        public static bool Untested { get { return Now != null && Now != Known[0]; } }
        public static bool Agreed; // the owner of an untested laptop said yes, and its controller answers as expected
        public static bool Supported { get { return Tested || (Untested && Agreed); } }
        public static string Refusal = null;
        // What an untested laptop turned out not to have.
        public static bool NoTemps, NoTach, NoFanControl;
        public static string Name
        {
            get
            {
                if (Now != null) return "Razer " + Now.Name;
                string m = Reg("BIOS", "SystemProductName");
                int i = m.IndexOf(" - RZ");
                return "Razer " + (i > 0 ? m.Substring(0, i) : m);
            }
        }

        // The highest clock of every CPU these laptops were sold with, from Intel and AMD. Windows does not tell it.
        static readonly string[] Turbo = {
            "8565U 4600", "8750H 4100", "1065G7 3900", "9750H 4500", "9880H 4800", "1165G7 4700", "10750H 5000", "10870H 5000", "10875H 5100",
            "11800H 4600", "11900H 4900", "11980HK 5000", "12700H 4700", "12800H 4800", "12900H 5000", "12900HK 5000",
            "13700H 5000", "13800H 5200", "13900H 5400", "13900HX 5400", "13950HX 5500", "13980HX 5600", "14900HX 5800",
            "275HX 5400", "285HX 5500", "290HX 5500", "386H 4900", "5900HX 4600", "6900HX 4900", "7940HS 5200", "8945HS 5200", "365 5000", "370 5100" };
        public static int MaxMhz(string cpu) // 0 = unknown: the program then sets no clock cap
        {
            foreach (string t in Turbo)
            {
                string[] p = t.Split(' ');
                if (System.Text.RegularExpressions.Regex.IsMatch(cpu, @"(^|[ -])" + p[0] + "$")) return int.Parse(p[1]);
            }
            return 0;
        }
        static int maxMhz = -1;
        public static int CpuMhz { get { if (maxMhz < 0) maxMhz = MaxMhz(Cpu); return maxMhz; } set { maxMhz = value; } }

        // Windows has a separate clock cap for every kind of cores. The big ones are the last class: 0 where all cores are the same,
        // 1 with small cores (Intel since 2022), 2 where there are three kinds.
        static int big = -1;
        public static int BigCores
        {
            get
            {
                if (big >= 0) return big;
                int size = 0, high = 0;
                Native.GetLogicalProcessorInformationEx(0, IntPtr.Zero, ref size);
                IntPtr b = Marshal.AllocHGlobal(Math.Max(size, 1));
                try
                {
                    if (size > 0 && Native.GetLogicalProcessorInformationEx(0, b, ref size))
                        for (int i = 0; i < size; i += Marshal.ReadInt32(b, i + 4)) high = Math.Max(high, Marshal.ReadByte(b, i + 9));
                }
                finally { Marshal.FreeHGlobal(b); }
                return big = Math.Min(high, 2);
            }
        }

        public static string Cpu
        {
            get
            {
                string n = Reg(@"CentralProcessor\0", "ProcessorNameString");
                System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(n, @"i\d-\w+|Ultra \d \w+|Ryzen (AI )?\d (HX )?\w+");
                return m.Success ? m.Value : n;
            }
        }
    }

    // Asks GitHub for the newest release. It only looks: the user downloads and replaces the program himself.
    static class Updates
    {
        public const string Page = "https://github.com/Sokol-Games-GmbH/blade-boss/releases/latest";
        public static string Api = "https://api.github.com/repos/Sokol-Games-GmbH/blade-boss/releases/latest"; // not const: tests replace it

        public static string Latest() // "" = the answer makes no sense; throws when GitHub can't be reached
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2, not on by default in this .NET
            HttpWebRequest r = (HttpWebRequest)WebRequest.Create(Api);
            r.UserAgent = "BladeBoss/" + App.Version; r.Accept = "application/vnd.github+json";
            r.Timeout = r.ReadWriteTimeout = 10000;
            using (WebResponse a = r.GetResponse())
            using (StreamReader t = new StreamReader(a.GetResponseStream(), Encoding.UTF8)) return Parse(t.ReadToEnd());
        }
        public static string Parse(string json)
        {
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?(\\d+\\.\\d+\\.\\d+)\"");
            return m.Success ? m.Groups[1].Value : "";
        }
        public static bool Newer(string found, string mine)
        {
            Version a, b;
            return Version.TryParse(found, out a) && Version.TryParse(mine, out b) && a > b;
        }
    }

    // The fan: exe icon (assets/blade-boss.ico, made by `blade-cli icon`) and tray icon, where the colour shows the state.
    static class Logo
    {
        static System.Drawing.PointF At(float c, float r, double deg) { return new System.Drawing.PointF((float)(c + r * Math.Cos(deg * Math.PI / 180)), (float)(c + r * Math.Sin(deg * Math.PI / 180))); }

        public static System.Drawing.Bitmap Draw(int size, System.Drawing.Color color)
        {
            System.Drawing.Bitmap b = new System.Drawing.Bitmap(size, size);
            float c = size / 2f, r = size / 2f - size / 64f;
            int blades = size < 40 ? 5 : 7; double step = 360.0 / blades;
            using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(b))
            using (System.Drawing.SolidBrush paint = new System.Drawing.SolidBrush(color), black = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(10, 10, 10)))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.FillEllipse(black, c - r, c - r, 2 * r, 2 * r);
                float inner = r * 0.30f, outer = r * 0.88f;
                for (int i = 0; i < blades; i++)
                    using (System.Drawing.Drawing2D.GraphicsPath p = new System.Drawing.Drawing2D.GraphicsPath())
                    {
                        double a = i * step - 90, turn = 38, wide = step * 0.66;
                        p.AddBezier(At(c, inner, a), At(c, r * 0.52f, a - 6), At(c, r * 0.74f, a + 8), At(c, outer, a + turn));
                        p.AddArc(c - outer, c - outer, 2 * outer, 2 * outer, (float)(a + turn), (float)wide);
                        p.AddBezier(At(c, outer, a + turn + wide), At(c, r * 0.70f, a + 8 + wide), At(c, r * 0.52f, a - 6 + wide), At(c, inner, a + wide));
                        p.CloseFigure();
                        g.FillPath(paint, p);
                    }
                float hub = r * 0.17f;
                g.FillEllipse(paint, c - hub, c - hub, 2 * hub, 2 * hub);
            }
            return b;
        }

        static void WriteDib(Stream s, System.Drawing.Bitmap b)
        {
            BinaryWriter w = new BinaryWriter(s); int n = b.Width;
            w.Write(40); w.Write(n); w.Write(2 * n); w.Write((short)1); w.Write((short)32); for (int i = 0; i < 6; i++) w.Write(0);
            for (int y = n - 1; y >= 0; y--) for (int x = 0; x < n; x++) w.Write(b.GetPixel(x, y).ToArgb());
            w.Write(new byte[(n + 31) / 32 * 4 * n]); // the old 1-bit mask, unused with alpha
            w.Flush();
        }

        public static void SaveIcon(string file)
        {
            int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 256 };
            List<byte[]> pictures = new List<byte[]>();
            foreach (int n in sizes)
                using (System.Drawing.Bitmap b = Draw(n, System.Drawing.Color.FromArgb(68, 214, 44)))
                using (MemoryStream m = new MemoryStream())
                {
                    if (n == 256) b.Save(m, System.Drawing.Imaging.ImageFormat.Png); else WriteDib(m, b); // many programs read only big sizes as png
                    pictures.Add(m.ToArray());
                }
            using (BinaryWriter w = new BinaryWriter(File.Create(file)))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int at = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    w.Write((byte)sizes[i]); w.Write((byte)sizes[i]); w.Write((short)0); w.Write((short)1); w.Write((short)32); // 256 is written as 0
                    w.Write(pictures[i].Length); w.Write(at); at += pictures[i].Length;
                }
                foreach (byte[] p in pictures) w.Write(p);
            }
        }
    }

    enum Mode { Quiet, Auto, Work, Game }

    static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct IfData { public int Size; public Guid Class; public int Flags; public IntPtr Reserved; }
        [StructLayout(LayoutKind.Sequential)]
        public struct HidAttr { public int Size; public ushort Vid; public ushort Pid; public ushort Ver; }
        [StructLayout(LayoutKind.Sequential)]
        public struct HidCaps
        {
            public ushort Usage, UsagePage, InputLen, OutputLen, FeatureLen;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 27)] public ushort[] Rest;
        }

        [DllImport("hid.dll")] public static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll")] public static extern bool HidD_GetAttributes(SafeFileHandle h, ref HidAttr a);
        [DllImport("hid.dll")] public static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
        [DllImport("hid.dll")] public static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll")] public static extern int HidP_GetCaps(IntPtr p, out HidCaps c);
        [DllImport("hid.dll", SetLastError = true)] public static extern bool HidD_SetFeature(SafeFileHandle h, byte[] b, int n);
        [DllImport("hid.dll", SetLastError = true)] public static extern bool HidD_GetFeature(SafeFileHandle h, byte[] b, int n);
        [DllImport("setupapi.dll", SetLastError = true)] public static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr w, int f);
        [DllImport("setupapi.dll", SetLastError = true)] public static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, int i, ref IfData o);
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr s, ref IfData d, IntPtr detail, int size, out int need, IntPtr info);
        [DllImport("setupapi.dll")] public static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern SafeFileHandle CreateFile(string n, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr t);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool GetLogicalProcessorInformationEx(int relation, IntPtr buffer, ref int size);
        [DllImport("kernel32.dll")] public static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        [DllImport("powrprof.dll")] public static extern uint PowerWriteACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, uint value);
        [DllImport("powrprof.dll")] public static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
        [DllImport("powrprof.dll")] public static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);
        [DllImport("powrprof.dll")] public static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
        [DllImport("kernel32.dll")] public static extern IntPtr LocalFree(IntPtr p);
        [DllImport("powrprof.dll")] public static extern uint PowerSetActiveOverlayScheme(Guid g);
        [DllImport("powrprof.dll")] public static extern uint PowerGetActualOverlayScheme(out Guid g);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool SetProcessInformation(IntPtr h, int cls, int[] data, int size);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool GetProcessInformation(IntPtr h, int cls, int[] data, int size);
        [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(int access, bool inherit, int pid);
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] public static extern bool GetProcessTimes(IntPtr h, out long created, out long exited, out long kernel, out long user);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct ProcEntry
        {
            public int Size, Usage, Pid; public IntPtr Heap; public int Module, Threads, Parent, Prio, Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
        }
        [DllImport("kernel32.dll")] public static extern IntPtr CreateToolhelp32Snapshot(int flags, int pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern bool Process32FirstW(IntPtr s, ref ProcEntry e);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern bool Process32NextW(IntPtr s, ref ProcEntry e);
        [DllImport("kernel32.dll")] public static extern int GetPriorityClass(IntPtr h);
        [DllImport("kernel32.dll")] public static extern bool SetPriorityClass(IntPtr h, int cls);
        [StructLayout(LayoutKind.Sequential)] public struct GpuUse { public uint Gpu, Memory; }
        [DllImport("nvml.dll")] public static extern int nvmlInit_v2();
        [DllImport("nvml.dll")] public static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr d);
        [DllImport("nvml.dll", CharSet = CharSet.Ansi)] public static extern int nvmlDeviceGetName(IntPtr d, StringBuilder name, uint size);
        [DllImport("nvml.dll")] public static extern int nvmlDeviceGetTemperature(IntPtr d, int sensor, out uint c);
        [DllImport("nvml.dll")] public static extern int nvmlDeviceGetClockInfo(IntPtr d, int type, out uint mhz);
        [DllImport("nvml.dll")] public static extern int nvmlDeviceGetMaxClockInfo(IntPtr d, int type, out uint mhz);
        [DllImport("nvml.dll")] public static extern int nvmlDeviceGetPowerUsage(IntPtr d, out uint mw);
        [DllImport("nvml.dll")] public static extern int nvmlDeviceGetUtilizationRates(IntPtr d, out GpuUse u);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr c);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(System.Drawing.Point p, uint flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);
        // Every screen has its own scale. Without this Windows stretches a picture made for the main screen, and the text is blurred.
        public static void KnowEveryScreen()
        {
            try { if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return; } catch (EntryPointNotFoundException) { }
            SetProcessDPIAware();
        }
        public static float ScaleAt(System.Drawing.Point p)
        {
            uint x, y;
            try { if (GetDpiForMonitor(MonitorFromPoint(p, 2), 0, out x, out y) == 0) return x / 96f; } catch (Exception) { }
            using (System.Drawing.Graphics g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f;
        }
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
    }

    // Temperature of the drives. Windows tells it without admin rights, the drive is opened without any access to its data.
    static class Drives
    {
        [DllImport("kernel32.dll")] static extern bool DeviceIoControl(SafeFileHandle h, uint code, int[] question, int questionSize, byte[] answer, int answerSize, out int got, IntPtr overlapped);
        const uint Query = 0x2D1400; const int Temperature = 52; // IOCTL_STORAGE_QUERY_PROPERTY, StorageDeviceTemperatureProperty

        public static int[][] Read() // {degrees C, the drive's own limit or -1}, in the order of Windows
        {
            List<int[]> all = new List<int[]>();
            for (int i = 0; i < 8; i++)
                using (SafeFileHandle h = Native.CreateFile(@"\\.\PhysicalDrive" + i, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
                {
                    byte[] b = new byte[512]; int got;
                    if (h.IsInvalid || !DeviceIoControl(h, Query, new int[] { Temperature, 0, 0 }, 12, b, b.Length, out got, IntPtr.Zero)) continue;
                    int[] one = Parse(b, got);
                    if (one != null) all.Add(one);
                }
            return all.ToArray();
        }

        public static int[] Parse(byte[] b, int size) // the limit is at 10, the number of sensors at 12, the first sensor at 24
        {
            if (size < 40 || BitConverter.ToUInt16(b, 12) == 0) return null;
            int now = BitConverter.ToInt16(b, 26), limit = BitConverter.ToInt16(b, 10);
            return now <= 0 || now > 150 ? null : new int[] { now, limit > 0 && limit < 150 ? limit : -1 };
        }
    }

    // Temperature of the graphics memory. NVML does not give it for laptop cards, NVAPI does, also without admin rights.
    // The call is not in NVIDIA's documents; its number and the places of the sensors are the ones LibreHardwareMonitor uses.
    sealed class GpuMemory
    {
        [DllImport("nvapi64.dll", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr nvapi_QueryInterface(uint id);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Start();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Cards([Out] IntPtr[] cards, out int count);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Sensors(IntPtr card, [In, Out] int[] data);
        const int Size = 168, First = 10; // bytes in the block; the temperatures start after the version, the mask and 8 reserved numbers

        readonly int place; readonly uint mask; readonly IntPtr card; readonly Sensors sensors;

        public static int Place(string name) { return name.StartsWith("RTX 50") ? 2 : name.StartsWith("RTX 40") ? 7 : name.StartsWith("RTX 30") ? 9 : -1; } // older cards have no such sensor

        static T Call<T>(uint id) where T : class
        {
            IntPtr p = nvapi_QueryInterface(id);
            return p == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer(p, typeof(T)) as T;
        }

        public GpuMemory(string name)
        {
            place = Place(name);
            if (place < 0) return;
            try
            {
                Start start = Call<Start>(0x0150E828); Cards cards = Call<Cards>(0xE5AC921F); Sensors s = Call<Sensors>(0x65FE3AAD);
                IntPtr[] found = new IntPtr[64]; int count;
                if (start == null || cards == null || s == null || start() != 0 || cards(found, out count) != 0 || count < 1) return;
                card = found[0];
                int bits = 0; while (bits < 31 && Ask(s, 1u << bits) != null) bits++; // the driver refuses a mask with sensors the card does not have
                mask = (1u << bits) - 1;
                if (bits > place) sensors = s;
            }
            catch (Exception) { }
        }

        int[] Ask(Sensors s, uint which)
        {
            int[] data = new int[Size / 4];
            data[0] = Size | 2 << 16; data[1] = (int)which;
            return s(card, data) == 0 ? data : null;
        }

        public int Temp() // degrees C, -1: no reading
        {
            if (sensors == null) return -1;
            int[] data = Ask(sensors, mask);
            int t = data == null ? -1 : (int)Math.Round(data[First + place] / 256.0);
            return t > 0 && t < 150 ? t : -1;
        }
    }

    // One request = one 90-byte feature report (plus report id) and its answer.
    sealed class Laptop : IDisposable
    {
        const ushort Vid = 0x1532;
        const int ReportLen = 91;
        readonly SafeFileHandle handle;
        // The controller answers a repeated id from its memory without doing the work,
        // so ids must not restart from the same number in every run.
        static byte nextId = (byte)Guid.NewGuid().GetHashCode();

        Laptop(SafeFileHandle h) { handle = h; }
        public void Dispose() { handle.Dispose(); }

        public static Laptop Open()
        {
            if (!Machine.Supported) throw new InvalidOperationException(Machine.Refusal ?? L.T("this laptop is not supported", "этот ноутбук не поддерживается"));
            foreach (string path in HidPaths())
            {
                if (path.IndexOf("vid_1532&pid_" + Machine.Now.Pid, StringComparison.OrdinalIgnoreCase) < 0) continue;
                SafeFileHandle h = Native.CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                if (h.IsInvalid) { h.Dispose(); continue; }
                if (FeatureLength(h) == ReportLen) return new Laptop(h);
                h.Dispose();
            }
            throw new InvalidOperationException(L.T("laptop controller not found", "контроллер ноутбука не найден"));
        }

        static int FeatureLength(SafeFileHandle h)
        {
            Native.HidAttr a = new Native.HidAttr();
            a.Size = Marshal.SizeOf(typeof(Native.HidAttr));
            if (!Native.HidD_GetAttributes(h, ref a) || a.Vid != Vid || a.Pid != Convert.ToInt32(Machine.Now.Pid, 16)) return 0;
            IntPtr p;
            if (!Native.HidD_GetPreparsedData(h, out p)) return 0;
            try { Native.HidCaps c; Native.HidP_GetCaps(p, out c); return c.FeatureLen; }
            finally { Native.HidD_FreePreparsedData(p); }
        }

        public static List<string> HidPaths()
        {
            List<string> r = new List<string>();
            Guid g; Native.HidD_GetHidGuid(out g);
            IntPtr set = Native.SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
            try
            {
                for (int i = 0; ; i++)
                {
                    Native.IfData d = new Native.IfData();
                    d.Size = Marshal.SizeOf(typeof(Native.IfData));
                    if (!Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d)) break;
                    int need;
                    Native.SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out need, IntPtr.Zero);
                    if (need <= 0) continue;
                    IntPtr buf = Marshal.AllocHGlobal(need);
                    try
                    {
                        Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                        if (Native.SetupDiGetDeviceInterfaceDetail(set, ref d, buf, need, out need, IntPtr.Zero))
                            r.Add(Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4)));
                    }
                    finally { Marshal.FreeHGlobal(buf); }
                }
            }
            finally { Native.SetupDiDestroyDeviceInfoList(set); }
            return r;
        }

        byte[] Send(int command, params byte[] args)
        {
            string error = "";
            for (int attempt = 0; attempt < 8; attempt++)
            {
                byte[] q = new byte[ReportLen];
                byte id = Machine.Tested ? nextId++ : (byte)(1 + nextId++ % 31); // Synapse stays below 32
                q[2] = id;
                q[6] = (byte)args.Length;
                q[7] = (byte)(command >> 8);
                q[8] = (byte)command;
                Array.Copy(args, 0, q, 9, args.Length);
                byte crc = 0;
                for (int i = 3; i < 89; i++) crc ^= q[i];
                q[89] = crc;
                if (!Native.HidD_SetFeature(handle, q, ReportLen))
                    throw new IOException(L.T("write failed, code ", "запись не прошла, код ") + Marshal.GetLastWin32Error());
                for (int poll = 0; poll < 15; poll++)
                {
                    Thread.Sleep(3);
                    byte[] a = new byte[ReportLen];
                    if (!Native.HidD_GetFeature(handle, a, ReportLen))
                        throw new IOException(L.T("read failed, code ", "чтение не прошло, код ") + Marshal.GetLastWin32Error());
                    if (a[2] != id || a[7] != q[7] || a[8] != q[8]) { error = L.T("busy", "чужой ответ"); continue; } // still busy (old answer) or Synapse's answer
                    if (a[1] == 2) { byte[] r = new byte[80]; Array.Copy(a, 9, r, 0, 80); return r; }
                    if (a[1] == 5) throw new NotSupportedException(string.Format(L.T("command {0:X4} is not supported", "команда {0:X4} не поддерживается"), command));
                    error = L.T("status ", "статус ") + a[1];
                    if (a[1] != 0 && a[1] != 1) break;
                }
                Thread.Sleep(10 + 7 * (attempt % 4));
            }
            throw new IOException(string.Format(L.T("command {0:X4}: {1}", "команда {0:X4}: {1}"), command, error));
        }

        void Set(int command, params byte[] args)
        {
            byte[] r = Send(command, args);
            if (!Machine.Tested) return; // some models answer without repeating the values; Holds() reads them back
            for (int i = 0; i < args.Length; i++)
                if (r[i] != args[i]) throw new IOException(string.Format(L.T("command {0:X4} was not confirmed", "команда {0:X4} не подтверждена"), command));
        }

        // First argument of most 0D commands. Both work on the author's laptop, Synapse sends 1 to the others.
        static byte Bank { get { return Machine.Tested ? (byte)0 : (byte)1; } }

        // perf: 0 balanced, 5 silent, 4 custom, 1 gaming. fan: 0 auto, 1 manual.
        public byte[] GetPerf(byte zone) { byte[] r = Send(0x0D82, Bank, zone, 0, 0); return new byte[] { r[2], r[3] }; }
        public byte GetBoost(byte cluster) { return Send(0x0D87, Bank, cluster, 0)[2]; }
        public byte[] Read(int command, byte[] args) // diagnostics; only commands of the "get" kind
        {
            if ((command & 0x80) == 0) throw new ArgumentException(L.T("read commands only", "только команды чтения"));
            return Send(command, args);
        }
        public int GetFanTarget(byte zone) { return Send(0x0D81, Bank, zone, 0)[2] * 100; }

        public void SetPerf(byte perf) { Set(0x0D02, 1, 1, perf, 0); Set(0x0D02, 1, 2, perf, 0); }
        public void SetBoost(byte cpu, byte gpu)
        {
            if (cpu > 3 || gpu > 2) throw new ArgumentOutOfRangeException("boost");
            if (GetPerf(1)[0] != 4 || GetPerf(2)[0] != 4) throw new InvalidOperationException(L.T("custom mode is required", "нужен режим custom"));
            Set(0x0D07, Bank, 1, cpu); Set(0x0D07, Bank, 2, gpu);
        }

        // Full speed or automatic, never a fixed low speed. The same byte holds other switches (local dimming, full charge): leave them alone.
        public void SetFanMax(bool on)
        {
            if (!Machine.Now.FullFans) return;
            byte was = Send(0x078F, 0)[0], want = (byte)(on ? was | 2 : was & ~2);
            if (want != was) Set(0x070F, want);
        }
        // Fixed speed, high only: if the program dies, the fans stay fast, not slow.
        public void SetFanFixed(byte perf, int rpm)
        {
            if (rpm < 3400 || rpm > (Machine.Tested ? 5000 : 6000)) throw new ArgumentOutOfRangeException("rpm");
            for (byte z = 1; z <= 2; z++) Set(0x0D02, 1, z, perf, 1); // both first: this command puts the other fan back to the laptop's usual fixed speed
            for (byte z = 1; z <= 2; z++) Set(0x0D01, Bank, z, (byte)(rpm / 100));
        }
        // The highest fixed speed: the laptop reports its own limits for the current mode.
        public int FullRpm()
        {
            int rpm = Machine.Now.MaxRpm;
            try { byte[] r = Send(0x0D83, new byte[12]); if (r[6] >= 10 && r[6] <= r[10] && r[10] >= 34 && r[10] <= 60) rpm = r[10] * 100; }
            catch (IOException) { } catch (NotSupportedException) { }
            try { int now = Math.Max(GetFanRpm(1), GetFanRpm(2)); if (now > rpm + 200 && now <= 6000) rpm = now; } // never slower than the laptop itself
            catch (IOException) { } catch (NotSupportedException) { }
            return rpm;
        }
        public bool GetFanMax() { return Machine.Now.FullFans && (Send(0x078F, 0)[0] & 2) != 0; }
        public int[] GetTemps() { if (Machine.NoTemps) return new int[] { -1, -1 }; byte[] r = Send(0x0D85, 0, 0, 0); return new int[] { r[1], r[2] }; } // CPU, GPU, degrees C
        public int GetFanRpm(byte zone) { return Machine.NoTach ? -1 : (Machine.Tested ? Send(0x0D88, 0, zone, 0, 0) : Send(0x0D88, 1, zone, 0))[2] * 100; }

        // Reads only. An untested laptop must answer about its mode, otherwise nothing is written to it. Sensors may be missing.
        public bool Plausible()
        {
            for (byte z = 1; z <= 2; z++) { byte[] p = GetPerf(z); if (p[0] > 7 || p[1] > 1) return false; }
            if (Machine.Now.Custom && GetPerf(1)[0] == 4 && (GetBoost(1) > 4 || GetBoost(2) > 3)) return false;
            if (Machine.Now.FullFans && Send(0x078F, 0)[0] > 15) return false;
            try { int t = GetTemps()[0]; Machine.NoTemps = t < 10 || t > 110; } catch (Exception) { Machine.NoTemps = true; }
            try { Machine.NoTach = GetFanRpm(1) > 7000 || GetFanRpm(2) > 7000; } catch (Exception) { Machine.NoTach = true; }
            return true;
        }

        // On battery the other models have modes of their own: give the fans back and leave the mode alone.
        public void ReleaseFans()
        {
            if (GetFanMax()) SetFanMax(false);
            for (byte z = 1; z <= 2; z++) { byte[] p = GetPerf(z); if (p[1] == 1) Set(0x0D02, 1, z, p[0], 0); }
        }

        static int full; // the fixed speed an untested laptop really got
        static bool Exact(Profile w) { return Machine.Tested || w.Rpm < Machine.Now.MaxRpm; } // otherwise full speed, whatever it is there
        public bool Holds(Profile w)
        {
            if (GetFanMax() != w.Fan) return false;
            int rpm = Exact(w) ? w.Rpm : full;
            for (byte z = 1; z <= 2; z++) { byte[] r = GetPerf(z); if (r[0] != w.Perf || r[1] != (rpm > 0 ? 1 : 0)) return false; if (rpm > 0 && GetFanTarget(z) != rpm) return false; }
            return w.Perf != 4 || (GetBoost(1) == w.Cpu && GetBoost(2) == w.Gpu);
        }

        // The controller sometimes confirms a write and silently returns to the old state: check and repeat.
        public void Apply(Profile w)
        {
            string last = "";
            for (int i = 0; i < 5; i++)
            {
                try
                {
                    if (!w.Fan) SetFanMax(false); // before leaving custom mode, the only one that obeys it
                    SetPerf(w.Perf);
                    if (w.Perf == 4) SetBoost(w.Cpu, w.Gpu);
                    if (w.Rpm > 0) SetFanFixed(w.Perf, Exact(w) ? w.Rpm : full = FullRpm());
                    SetFanMax(w.Fan);
                    Thread.Sleep(150);
                    if (Holds(w)) return;
                    last = L.T("the mode did not hold", "режим не удержался");
                }
                catch (Exception e) { last = e.Message; }
                Thread.Sleep(100);
            }
            if (!Machine.Tested && (w.Rpm > 0 || w.Fan)) // this laptop does not let the fans go: keep its own fan control and the mode
            {
                Machine.NoFanControl = true; w.Rpm = 0; w.Fan = false;
                Apply(w); return;
            }
            throw new IOException(last);
        }

        public string Describe()
        {
            byte[] a = GetPerf(1), b = GetPerf(2);
            string s = string.Format("perf={0}/{1} fanManual={2}/{3} fanMax={4} rpm={5}/{6}", a[0], b[0], a[1], b[1], GetFanMax(), GetFanRpm(1), GetFanRpm(2));
            try { s += string.Format(" cpuBoost={0} gpuBoost={1}", GetBoost(1), GetBoost(2)); }
            catch (Exception e) { s += " boost: " + e.Message; }
            return s;
        }
    }

    // Steady CPU power measured on this laptop: silent ~30 W, balanced ~50 W, custom cpu 2 ~60 W, cpu 3 ~80 W.
    struct Profile
    {
        public byte Perf, Cpu, Gpu; public bool Best, Saver, Fan; public int Rpm, CapP, CapE; // caps in MHz, 0 = none
        // Usual CPU power under a full load (not a limit, only the clock is limited), and the clock cap. The window and README.md show the same numbers.
        // Check them with blade-cli modes.
        public static int Watts(Mode m) { return m == Mode.Quiet ? 30 : m == Mode.Auto ? 60 : m == Mode.Work ? 90 : 110; }
        public static double Ghz(Mode m) { return m == Mode.Quiet ? 3.2 : m == Mode.Auto ? 3.8 : m == Mode.Work ? 4.0 : 4.4; }
        // What the graphics card takes when it is fully busy with the test's load, close to the limit the driver reports. The laptop moves up to
        // 25 W between the processor and the card, so with a busy processor it is less. Auto with Mid or High was not measured.
        public static int GpuWatts(Mode m, int level) { return m == Mode.Quiet || (m == Mode.Auto && level == 0) ? 110 : level == 0 ? 130 : level == 1 ? 145 : 165; }
        // Game is the only mode that starts with everything at full: the graphics card and the fans. Both can be switched back by hand.
        public static byte DefaultGpu(Mode m) { return m == Mode.Game ? (byte)2 : (byte)0; }
        public static byte DefaultFan(Mode m) { return m == Mode.Game ? (byte)1 : (byte)0; }

        // The CPU temperature that cuts the power when it lasts. Game is the laptop's maximum: it keeps its clock and only stays off 100 C,
        // where the processor would slow itself down.
        public static int CutAt(Mode m) { return m == Mode.Game ? 98 : 95; }

        // The fans of a mode: 0 automatic, 1 full speed, 2 and up one of these speeds. It is the lowest speed, heat still raises it.
        // Nothing slower: automatic fans already rest at 2500-3000 rpm, and if the program dies they must stay fast.
        public static readonly int[] Speeds = { 3500, 4000, 4500 };
        public static int Rpms(byte fan) { return fan < 2 ? 0 : Speeds[fan - 2]; }

        // fan.txt: one digit per mode. Version 1.0.0 had one switch for all modes and wrote "max" or "auto".
        public static byte[] Fans(string saved)
        {
            byte[] f = new byte[4]; saved = saved.Trim();
            for (int i = 0; i < 4; i++)
            {
                int digit = saved == "max" ? 1 : saved.Length == 4 ? saved[i] - '0' : -1;
                f[i] = digit >= 0 && digit < 2 + Speeds.Length ? (byte)digit : DefaultFan((Mode)i);
            }
            return f;
        }
        public static string Fans(byte[] f) { return string.Join("", f); }

        // gpu: 0 low, 1 middle, 2 high; caps the peak power of the graphics card, silent mode has its own cap
        public const int FastRpm = 4200;

        // Emergency: full fans are not enough. Game first gives up only its top step, the clocks it can hold with all cores busy.
        public Profile Trimmed(int cut)
        {
            Profile p = this;
            int hold = Machine.Tested ? 4200 : Part(0.76);
            if (cut == 1 && CapP > hold) { p.CapP = hold; return p; }
            if (Machine.Tested) { p.CapP = Math.Min(CapP, 3800); p.CapE = 2800; return p; }
            p.CapP = Math.Min(CapP, Part(0.64)); p.CapE = Part(0.51);
            if (p.Perf == 4) p.Cpu = 0; else if (p.Perf == 1) p.Perf = 0;
            return p;
        }

        // Intel 12th to 14th generation: the small cores are the same kind as on the measured laptop and waste power at the top clock.
        public static bool SmallCoresHot(string cpu) { return System.Text.RegularExpressions.Regex.IsMatch(cpu ?? "", @"i[3579]-1[234]\d{3}"); }

        // The same share of the highest clock as on the author's laptop.
        static int Part(double share) { return (int)(Machine.CpuMhz * share / 100) * 100; }

        // Untested models: the same idea with the modes the laptop has. Here the laptop's own fan control stays on longer,
        // the program steps in only with full speed.
        static Profile For(Model x, Mode m, bool boosted, byte gpu, int cooling, int rpm)
        {
            Profile p = new Profile();
            p.Saver = m == Mode.Quiet; p.Best = boosted && !p.Saver;
            p.CapP = Part(m == Mode.Quiet ? 0.58 : m == Mode.Auto ? 0.69 : m == Mode.Work ? 0.73 : 0.80);
            if (SmallCoresHot(Machine.Cpu)) p.CapE = m == Mode.Quiet ? 0 : Part(0.58);
            else p.CapE = m == Mode.Work ? Part(0.67) : 0; // other small cores were never measured
            if (p.Saver) p.Perf = x.Silent ? (byte)5 : (byte)0;
            else if (boosted && x.Custom) { p.Perf = 4; p.Cpu = (byte)((m == Mode.Auto ? 1 : 2) + (x.Boost ? 1 : 0)); p.Gpu = gpu; }
            else if (boosted && x.Gaming && m == Mode.Game) p.Perf = 1;
            if (!x.AnySpeed) rpm = 0;
            if ((cooling == 2 || rpm > 0) && !Machine.NoFanControl)
            {
                if (cooling < 2 || !x.FullFans)
                {
                    p.Rpm = cooling < 2 ? rpm : x.MaxRpm; // Laptop.FullRpm() asks for the exact number
                    if (p.Perf == 5 || (p.Perf == 4 && !x.FixedInCustom)) { p.Perf = 0; p.Cpu = p.Gpu = 0; } // silent allows less, custom ignores it
                }
                else
                {
                    p.Fan = true; // obeyed only in custom mode
                    if (p.Perf != 4) { p.Cpu = p.Saver ? (byte)0 : (byte)1; p.Gpu = p.Saver ? (byte)0 : gpu; p.Perf = 4; }
                }
            }
            if (x.NotBothHigh && p.Cpu == 2 && p.Gpu == 2) p.Cpu = 1; // Synapse does not offer this pair there
            return p;
        }

        // cooling: 0 the laptop decides, 1 fast, 2 full speed. rpm: the speed chosen by hand, 0 = none.
        public static Profile Of(Mode m, bool boosted, byte gpu, int cooling, int rpm = 0)
        {
            if (Machine.Untested) return For(Machine.Now, m, boosted, gpu, cooling, rpm);
            Profile p = Of(m, boosted, gpu);
            // One busy core at 4.8 GHz takes 51-54 W and jumps past 90 C; at 4.0 GHz it is 32 W (tools/limits.sh).
            p.CapP = (int)Math.Round(Ghz(m) * 1000); // one core without a cap: 5.3 GHz, up to 79 W and 96 C
            p.CapE = m == Mode.Quiet ? 0 : 3200; // without it 8 busy threads take 90 W in Auto and 130 W in Game for almost the same speed
            if (cooling < 2) { p.Rpm = Math.Max(rpm, cooling == 1 ? FastRpm : 0); return p; } // obeyed in every mode
            p.Fan = true; // obeyed only in custom mode: take the custom step closest in CPU power
            if (p.Perf == 5) { p.Perf = 4; p.Cpu = 0; p.Gpu = 0; }
            else if (p.Perf == 0) { p.Perf = 4; p.Cpu = 1; p.Gpu = gpu; }
            return p;
        }

        static Profile Of(Mode m, bool boosted, byte gpu)
        {
            Profile p = new Profile();
            if (m == Mode.Quiet) { p.Perf = 5; p.Saver = true; return p; }
            if (!boosted) return p; // balanced: custom mode spins the fans faster even when idle, so the gpu level waits for a load
            p.Perf = 4; p.Best = true;
            p.Cpu = m == Mode.Auto ? (byte)2 : (byte)3;
            p.Gpu = gpu;
            return p;
        }
    }

    static class Power
    {
        static readonly Guid Saver = new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a");
        static readonly Guid Normal = Guid.Empty;
        static readonly Guid Best = new Guid("ded574b5-45a0-4f42-8737-46345c09c238");

        public static bool OnMains { get { return SystemInformation.PowerStatus.PowerLineStatus != PowerLineStatus.Offline; } }

        public static string Overlay()
        {
            Guid g;
            if (Native.PowerGetActualOverlayScheme(out g) != 0) return "?";
            return g == Saver ? "saver" : g == Best ? "best" : g == Normal ? "normal" : g.ToString();
        }

        static Guid Sub = new Guid("54533251-82be-4824-96c1-47b60b740d00");
        static readonly Guid[] Caps = { new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e100"), new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e101"), new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e102") };

        static Guid Scheme()
        {
            IntPtr p;
            if (Native.PowerGetActiveScheme(IntPtr.Zero, out p) != 0) throw new IOException(L.T("no power plan", "нет плана питания"));
            try { return (Guid)Marshal.PtrToStructure(p, typeof(Guid)); } finally { Native.LocalFree(p); }
        }

        // The cap for one kind of cores, 0 = none.
        public static uint CapFor(int kind, int big, Profile w) { return (uint)(kind == big ? w.CapP : w.CapE); }

        public static bool CapsHold(Profile w)
        {
            Guid s = Scheme(); int big = Machine.BigCores;
            for (int i = 0; i <= big; i++)
            {
                Guid cap = Caps[i]; uint v;
                if (Native.PowerReadACValueIndex(IntPtr.Zero, ref s, ref Sub, ref cap, out v) != 0 || v != CapFor(i, big, w)) return false;
            }
            return true;
        }

        // Frequency caps live in the Windows power plan (mains only) and survive this program: Quit() removes them.
        public static void SetCaps(Profile w)
        {
            if (CapsHold(w)) return;
            Guid s = Scheme(); uint rc = 0; int big = Machine.BigCores;
            for (int i = 0; i <= big; i++) { Guid cap = Caps[i]; rc |= Native.PowerWriteACValueIndex(IntPtr.Zero, ref s, ref Sub, ref cap, CapFor(i, big, w)); }
            rc |= Native.PowerSetActiveScheme(IntPtr.Zero, ref s);
            if (rc != 0) throw new IOException(L.T("Windows refused the clock cap, code ", "windows не приняла потолок частоты, код ") + rc);
        }

        public static void Apply(Laptop l, Profile w)
        {
            SetCaps(w);
            uint rc = Native.PowerSetActiveOverlayScheme(w.Saver ? Saver : w.Best ? Best : Normal);
            if (Machine.Tested || OnMains) l.Apply(w); else l.ReleaseFans();
            if (rc != 0) throw new IOException(L.T("Windows refused the power mode, code ", "windows не приняла режим питания, код ") + rc);
        }
    }

    sealed class CpuLoad
    {
        long idle, total;
        public CpuLoad() { Read(); }
        public int Read()
        {
            long i, k, u;
            Native.GetSystemTimes(out i, out k, out u);
            long t = k + u, dt = t - total, di = i - idle;
            total = t; idle = i;
            return dt <= 0 ? 0 : (int)(100 - 100 * di / dt);
        }
    }

    // Auto: boost after a sustained load, drop it after a sustained calm.
    sealed class AutoBoost
    {
        public const int UpLoad = 60, UpSeconds = 10, DownLoad = 40, DownSeconds = 45;
        int high, low;
        public bool On;
        public void Reset() { high = low = 0; On = false; }
        public bool Step(int load, int seconds, bool mains) // returns true when On changed
        {
            bool before = On;
            if (!mains) { Reset(); return before; }
            high = load >= UpLoad ? high + seconds : 0;
            low = load <= DownLoad ? low + seconds : Math.Max(0, low - 2 * seconds); // short spikes must not hold the boost
            if (!On && high >= UpSeconds) { On = true; low = 0; }
            else if (On && low >= DownSeconds) { On = false; high = 0; }
            return On != before;
        }
    }

    // Work mode ends by itself after ten calm minutes. Any heavy job holds it, a rare spike does not.
    sealed class WorkTimer
    {
        public const int IdleSeconds = 600;
        int calm;
        public void Reset() { calm = 0; }
        public bool Step(bool building, int load, int seconds) // true = time to leave
        {
            calm = building ? 0 : load >= AutoBoost.DownLoad ? Math.Max(0, calm - 2 * seconds) : calm + seconds;
            return calm >= IdleSeconds;
        }
    }

    // Keeps the laptop cool in every mode: hot means faster fans at once, cool for a while means back to quiet.
    sealed class FanGuard
    {
        public const int Hot = 90, Warm = 84, Calm = 78, GpuHot = 83, GpuWarm = 78, GpuCalm = 74;
        const int WarmSeconds = 5, NotEnoughSeconds = 40, CalmSeconds = 20;
        const int TooHotSeconds = 5, TrimEnd = 82, TrimEndSeconds = 30;
        public int TooHot = 95; // the mode sets it, see Profile.CutAt
        int warm, cooler, calm, tooHot, trimCalm;
        public int Level; // 0 the laptop decides, 1 fast, 2 full speed
        public bool Blind; // this laptop has no CPU temperature: watch the graphics card, the laptop watches the CPU itself
        public int Cut; // full speed is not enough: cut the power for a while, 1 a little, 2 more
        public bool Trim { get { return Cut > 0; } }
        public bool Step(int cpu, int gpu, int seconds) // true when Level changed
        {
            if (cpu <= 0 && (!Blind || gpu <= 0)) return false; // no reading
            int before = Level;
            int cutBefore = Cut;
            tooHot = cpu >= TooHot ? tooHot + seconds : 0;
            trimCalm = cpu < TrimEnd ? trimCalm + seconds : 0;
            if (tooHot >= TooHotSeconds) { Cut = Math.Min(2, Cut + 1); tooHot = 0; }
            else if (trimCalm >= TrimEndSeconds) Cut = 0;
            bool isWarm = cpu >= Warm || gpu >= GpuWarm;
            warm = isWarm ? warm + seconds : 0;
            cooler = isWarm ? 0 : cooler + seconds;
            calm = cpu < Calm && gpu < GpuCalm ? calm + seconds : 0;
            if (cpu >= Hot || gpu >= GpuHot) { Level = 2; cooler = calm = 0; }
            else if (Level == 0 && warm >= WarmSeconds) { Level = 1; warm = 0; }
            else if (Level == 1 && warm >= NotEnoughSeconds) Level = 2;
            else if (Level == 2 && cooler >= CalmSeconds) { Level = 1; calm = 0; }
            else if (Level == 1 && calm >= CalmSeconds) Level = 0;
            return Level != before || Cut != cutBefore;
        }
    }

    // Notices builds and times them.
    sealed class BuildWatch
    {
        const int StartSeconds = 6, EndSeconds = 60, WorthNoting = 120;
        int start, calm;
        public bool Active; public int Seconds, Last;
        public bool Step(double cores, bool marker, int seconds) // true when a real build has just ended
        {
            if (!Active)
            {
                start = cores >= 1 && (marker || start > 0) ? start + seconds : 0;
                if (start >= StartSeconds) { Active = true; Seconds = start; calm = start = 0; }
                return false;
            }
            Seconds += seconds;
            calm = cores < 0.5 ? calm + seconds : 0;
            if (calm < EndSeconds) return false;
            Active = false;
            if (Seconds - calm < WorthNoting) return false; // just a script compile
            Last = Seconds - calm;
            return true;
        }
    }

    // Windows parks windowless processes on slow cores (4-6 times slower here). While they work hard,
    // ask it not to; when they calm down, return the setting that was there before.
    sealed class Unthrottler
    {
        const double HeavyCores = 0.7, CalmCores = 0.2;
        const int CalmSeconds = 20, Access = 0x1000 | 0x0200; // query limited + set information
        static readonly HashSet<string> BuildTools = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "Unity.exe", "bee_backend.exe", "il2cpp.exe", "netcorerun.exe", "Unity.ILPP.Runner.exe", "UnityShaderCompiler.exe",
            "clang.exe", "clang++.exe", "lld.exe", "ld.lld.exe", "cl.exe", "link.exe", "dotnet.exe", "csc.exe", "VBCSCompiler.exe",
            "MSBuild.exe", "java.exe", "aapt2.exe", "cargo.exe", "rustc.exe" };
        static readonly HashSet<string> Markers = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "bee_backend.exe", "il2cpp.exe", "clang.exe", "clang++.exe", "aapt2.exe" }; // appear only while something is being built
        // dotnet also runs servers and tests for hours: speed it up, but do not take it for a build
        static readonly HashSet<string> NotABuild = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "dotnet.exe", "csc.exe", "VBCSCompiler.exe", "MSBuild.exe" };
        sealed class Proc { public long Created, Cpu; public int Seen, Calm; public int[] Old; public string Name; public bool Raised; }
        readonly Dictionary<int, Proc> known = new Dictionary<int, Proc>();
        readonly Stopwatch clock = Stopwatch.StartNew();
        double last; int round;
        public int Active, Total;
        public double BuildCores; public bool Marker;

        // raise: also give build tools normal priority (some launchers start everything below normal)
        public void Step(bool enabled, bool raise)
        {
            BuildCores = 0; Marker = false;
            double now = clock.Elapsed.TotalSeconds, dt = Math.Max(now - last, 0.1);
            last = now; round++;
            IntPtr snap = Native.CreateToolhelp32Snapshot(2, 0);
            if (snap == new IntPtr(-1)) return;
            try
            {
                Native.ProcEntry e = new Native.ProcEntry();
                e.Size = Marshal.SizeOf(typeof(Native.ProcEntry));
                for (bool ok = Native.Process32FirstW(snap, ref e); ok; ok = Native.Process32NextW(snap, ref e)) One(e.Pid, e.Name, dt, enabled, raise);
            }
            finally { Native.CloseHandle(snap); }
            List<int> gone = new List<int>();
            Active = 0;
            foreach (KeyValuePair<int, Proc> k in known) { if (k.Value.Seen != round) gone.Add(k.Key); else if (k.Value.Old != null) Active++; }
            foreach (int id in gone) known.Remove(id);
        }

        void One(int pid, string name, double dt, bool enabled, bool raise)
        {
            IntPtr h = Native.OpenProcess(Access, false, pid); // system and elevated processes simply refuse
            if (h == IntPtr.Zero) return;
            try
            {
                long c, x, k, u;
                if (!Native.GetProcessTimes(h, out c, out x, out k, out u)) return;
                Proc p; double cores;
                if (!known.TryGetValue(pid, out p) || p.Created != c)
                {
                    p = new Proc(); p.Created = c; p.Name = name; known[pid] = p;
                    cores = (k + u) / Math.Max((double)(DateTime.UtcNow.ToFileTimeUtc() - c), 1e6);
                }
                else cores = (k + u - p.Cpu) / 1e7 / dt;
                p.Cpu = k + u; p.Seen = round;
                if (BuildTools.Contains(name))
                {
                    if (!NotABuild.Contains(name)) BuildCores += cores;
                    if (Markers.Contains(name)) Marker = true;
                    if (raise && !p.Raised && Native.GetPriorityClass(h) == 0x4000) p.Raised = Native.SetPriorityClass(h, 0x20);
                    else if (!raise && p.Raised) { Native.SetPriorityClass(h, 0x4000); p.Raised = false; }
                }
                if (p.Old == null)
                {
                    if (!enabled || (cores < HeavyCores && !(cores > 0.02 && BuildTools.Contains(name)))) return;
                    int[] old = { 1, 0, 0 };
                    if (!Native.GetProcessInformation(h, 4, old, 12)) return;
                    if ((old[1] & 1) != 0) return; // the program has chosen its own mode: respect it
                    if (Native.SetProcessInformation(h, 4, new int[] { 1, 1, 0 }, 12)) { p.Old = old; p.Calm = 0; Total++; }
                }
                else
                {
                    p.Calm = cores < CalmCores ? p.Calm + (int)Math.Round(dt) : 0;
                    if (!enabled || p.Calm >= CalmSeconds) { Native.SetProcessInformation(h, 4, p.Old, 12); p.Old = null; }
                }
            }
            finally { Native.CloseHandle(h); }
        }
    }

    // The load for the window's test: a fixed scenario of frames, like an active game with a frame rate goal, the same in every run.
    // It runs as a separate process, so a failure in the graphics driver cannot stop the fan control.
    static class GameLoad
    {
        const string Cl = "OpenCL.dll"; // comes with the graphics driver
        [DllImport(Cl)] static extern int clGetPlatformIDs(uint n, IntPtr[] p, out uint got);
        [DllImport(Cl)] static extern int clGetDeviceIDs(IntPtr platform, ulong type, uint n, IntPtr[] d, out uint got);
        [DllImport(Cl)] static extern int clGetDeviceInfo(IntPtr d, uint what, IntPtr size, byte[] v, out IntPtr length);
        [DllImport(Cl)] static extern IntPtr clCreateContext(IntPtr props, uint n, IntPtr[] d, IntPtr notify, IntPtr user, out int err);
        [DllImport(Cl)] static extern IntPtr clCreateCommandQueue(IntPtr context, IntPtr d, ulong props, out int err);
        [DllImport(Cl)] static extern IntPtr clCreateProgramWithSource(IntPtr context, uint count, [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.LPStr)] string[] source, IntPtr lengths, out int err);
        [DllImport(Cl)] static extern int clBuildProgram(IntPtr program, uint n, IntPtr d, string options, IntPtr notify, IntPtr user);
        [DllImport(Cl)] static extern IntPtr clCreateKernel(IntPtr program, string name, out int err);
        [DllImport(Cl)] static extern IntPtr clCreateBuffer(IntPtr context, ulong flags, IntPtr size, IntPtr host, out int err);
        [DllImport(Cl)] static extern int clSetKernelArg(IntPtr kernel, uint index, IntPtr size, ref IntPtr value);
        [DllImport(Cl)] static extern int clEnqueueNDRangeKernel(IntPtr queue, IntPtr kernel, uint dim, IntPtr offset, IntPtr[] global, IntPtr[] local, uint waits, IntPtr wait, IntPtr done);
        [DllImport(Cl)] static extern int clFinish(IntPtr queue);

        const string Kernel = "__kernel void burn(__global float* a){int i=get_global_id(0);float x=a[i]+i*1e-7f;for(int k=0;k<400;k++){x=sin(x)*1.0001f+cos(x*0.5f);}a[i]=x;}";
        [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);

        // Three equal laps of four scenes. The game's threads (half of all) join in steps: a quarter, a half, three quarters with a full pass
        // for the graphics card, then all of them with half a pass.
        static readonly double[] CpuScene = { 0.25, 0.5, 0.75, 1 }, GpuScene = { 1, 1, 1, 0.5 };
        const int Laps = 3;
        public static void Scene(double done, out double cpu, out double gpu) // done: 0..1 of the test
        {
            int i = Math.Min(Laps * 4 - 1, Math.Max(0, (int)(done * Laps * 4))) % 4;
            cpu = CpuScene[i]; gpu = GpuScene[i];
        }

        [DllImport(Cl)] static extern int clFlush(IntPtr queue);

        // The graphics card's part of a frame.
        sealed class CardWork
        {
            public const int MaxItems = 1 << 23;
            IntPtr queue, kernel;
            public static CardWork Open()
            {
                try
                {
                    uint count; IntPtr[] platforms = new IntPtr[8];
                    if (clGetPlatformIDs(8, platforms, out count) != 0) return null;
                    IntPtr device = IntPtr.Zero; bool separate = false;
                    for (int i = 0; i < count; i++)
                    {
                        uint n; IntPtr[] found = new IntPtr[8];
                        if (clGetDeviceIDs(platforms[i], 4, 8, found, out n) != 0) continue; // 4: graphics cards
                        for (int j = 0; j < n; j++)
                        {
                            byte[] b = new byte[256]; IntPtr length;
                            clGetDeviceInfo(found[j], 0x102C, (IntPtr)b.Length, b, out length); // vendor
                            string vendor = Encoding.ASCII.GetString(b, 0, Math.Max(0, (int)length - 1));
                            bool own = vendor.Contains("NVIDIA") || vendor.Contains("Advanced Micro"); // not the graphics inside the processor
                            if (device == IntPtr.Zero || (own && !separate)) { device = found[j]; separate = own; }
                        }
                    }
                    if (device == IntPtr.Zero) return null;
                    int err; CardWork w = new CardWork();
                    IntPtr context = clCreateContext(IntPtr.Zero, 1, new IntPtr[] { device }, IntPtr.Zero, IntPtr.Zero, out err); if (err != 0) return null;
                    w.queue = clCreateCommandQueue(context, device, 0, out err); if (err != 0) return null;
                    IntPtr program = clCreateProgramWithSource(context, 1, new string[] { Kernel }, IntPtr.Zero, out err);
                    if (err != 0 || clBuildProgram(program, 0, IntPtr.Zero, "", IntPtr.Zero, IntPtr.Zero) != 0) return null;
                    w.kernel = clCreateKernel(program, "burn", out err); if (err != 0) return null;
                    IntPtr buffer = clCreateBuffer(context, 1, (IntPtr)(MaxItems * 4), IntPtr.Zero, out err); if (err != 0) return null;
                    clSetKernelArg(w.kernel, 0, (IntPtr)IntPtr.Size, ref buffer);
                    return w.Begin(1024) && w.End() ? w : null; // one small pass proves it works
                }
                catch (Exception) { return null; } // no OpenCL.dll, an old driver
            }
            public bool Begin(int items) { return clEnqueueNDRangeKernel(queue, kernel, 1, IntPtr.Zero, new IntPtr[] { (IntPtr)items }, null, 0, IntPtr.Zero, IntPtr.Zero) == 0 && clFlush(queue) == 0; }
            public bool End() { return clFinish(queue) == 0; }
        }

        // How much one frame asks for. Fixed, like a game on fixed settings: a faster laptop or mode gets more frames out of it.
        const int JobIterations = 210000, FrameItems = 5000000;
        public const int Goal = 240; // more than a Blade 16 2023 gives (about 150), so the FPS shows what the laptop can do; a faster one gets closer

        static void Job(uint[] m, ref uint x, ref double d, int iterations)
        {
            for (int k = 0; k < iterations; k++) { x ^= x << 13; x ^= x >> 17; x ^= x << 5; uint j = x & 0x3ffff; m[j] += x; if ((m[(j * 31) & 0x3ffff] & 1) == 0) x += m[j]; else d = d * 1.0000001 + x; }
        }

        // The test as a game sees it. Every frame is the same work for the threads the scene uses and one pass for the graphics card,
        // and the goal is to show `fps` frames a second: early frames wait.
        // Prints "gpu yes" or "gpu no", then "done", the average frames per second, the 1% low and the number of late frames.
        public static int Run(int seconds, int fps, bool details)
        {
            Process self = Process.GetCurrentProcess();
            self.PriorityClass = ProcessPriorityClass.AboveNormal; // other programs must not spoil the frames, the test measures the laptop
            Native.SetProcessInformation(self.Handle, 4, new int[] { 1, 5, 0 }, 12); // full speed and exact timers, also for a process without a window
            timeBeginPeriod(1);
            Stopwatch probe = Stopwatch.StartNew(); for (int i = 0; i < 5; i++) Thread.Sleep(1);
            double nap = probe.Elapsed.TotalSeconds / 5; // the shortest real sleep: 1-2 ms, or 16 ms when Windows ignores the request; then the frames only spin
            CardWork card = CardWork.Open();
            Console.WriteLine(card == null ? "gpu no" : "gpu yes");
            int count = Math.Max(2, Environment.ProcessorCount / 2); bool quit = false; // a game does not use every thread; the scenes take a quarter to all of these
            ManualResetEventSlim[] go = new ManualResetEventSlim[count - 1];
            CountdownEvent done = new CountdownEvent(1);
            for (int i = 0; i < go.Length; i++)
            {
                ManualResetEventSlim mine = go[i] = new ManualResetEventSlim(false, 2000); int seed = i + 1;
                Thread t = new Thread(delegate()
                {
                    uint[] m = new uint[1 << 18]; uint x = (uint)(seed * 7919 + 1); double d = 1;
                    while (true) { mine.Wait(); mine.Reset(); if (quit) break; Job(m, ref x, ref d, JobIterations); done.Signal(); }
                    GC.KeepAlive(d);
                });
                t.IsBackground = true; t.Start();
            }
            uint[] own = new uint[1 << 18]; uint ox = 1; double od = 1;
            double budget = 1.0 / fps;
            float[] frames = new float[seconds * fps + 1000]; int n = 0, drops = 0;
            double[] sceneWork = new double[12], sceneCard = new double[12]; int[] sceneFrames = new int[12]; double[] sceneTime = new double[12];
            Stopwatch clock = Stopwatch.StartNew(); double shown = 0;
            while (shown < seconds && n < frames.Length)
            {
                double cpu, gpu; Scene(shown / seconds, out cpu, out gpu);
                int scene = Math.Min(11, (int)(shown / seconds * 12));
                int workers = Math.Max(0, Math.Min(go.Length, (int)Math.Round(cpu * count) - 1));
                double began = clock.Elapsed.TotalSeconds;
                bool drawing = card != null && card.Begin((int)(FrameItems * gpu));
                if (workers > 0) { done.Reset(workers); for (int i = 0; i < workers; i++) go[i].Set(); }
                Job(own, ref ox, ref od, JobIterations);
                if (workers > 0) done.Wait();
                double worked = clock.Elapsed.TotalSeconds;
                if (drawing && !card.End()) card = null;
                double ready = clock.Elapsed.TotalSeconds, due = shown + budget;
                if (due - ready > nap + 0.001) Thread.Sleep(Math.Max(1, (int)((due - ready - nap) * 1000)));
                while (clock.Elapsed.TotalSeconds < due) Thread.SpinWait(20);
                double now = clock.Elapsed.TotalSeconds;
                frames[n++] = (float)(now - shown);
                sceneWork[scene] += worked - began; sceneCard[scene] += ready - began; sceneFrames[scene]++; sceneTime[scene] += now - shown;
                shown = now;
            }
            quit = true; foreach (ManualResetEventSlim e in go) e.Set();
            GC.KeepAlive(od);
            double total = 0; for (int i = 0; i < n; i++) total += frames[i];
            Array.Sort(frames, 0, n);
            double late = total / n * 1.5; for (int i = n - 1; i >= 0 && frames[i] > late; i--) drops++; // late: half as long again as the average frame
            int worst = Math.Max(1, n / 100); double slow = 0; for (int i = n - worst; i < n; i++) slow += frames[i];
            if (details) Console.WriteLine("shortest sleep {0:0.0} ms", nap * 1000);
            if (details)
                for (int i = 0; i < 12; i++) if (sceneFrames[i] > 0)
                    Console.WriteLine("scene {0,2}: {1,5:0.0} fps, threads {2,4:0.00} ms, frame ready {3,4:0.00} ms", i, sceneFrames[i] / sceneTime[i], sceneWork[i] / sceneFrames[i] * 1000, sceneCard[i] / sceneFrames[i] * 1000);
            Console.WriteLine("done {0:0} {1:0} {2}", n / total, worst / slow, drops);
            return 0;
        }
    }

    static class Program
    {
        [STAThread]
        static int Main(string[] a)
        {
#if CLI
            return Cli(a);
#else
            if (a.Length == 2 && a[0] == "--load") return GameLoad.Run(int.Parse(a[1]), GameLoad.Goal, false); // the test in the window starts it
            bool first;
            using (EventWaitHandle show = new EventWaitHandle(false, EventResetMode.AutoReset, "BladeBoss.Show"))
            using (Mutex m = new Mutex(true, "BladeBoss.Tray", out first))
            {
                if (!first) { show.Set(); return 0; } // already running: ask it to open its window
                // The fans must react at once even when every core is busy.
                Process self = Process.GetCurrentProcess();
                self.PriorityClass = ProcessPriorityClass.High;
                Native.SetProcessInformation(self.Handle, 4, new int[] { 1, 1, 0 }, 12);
                Native.KnowEveryScreen();
                Application.EnableVisualStyles();
                Application.Run(new Tray(show, a.Length == 0 || a[0] != "--tray"));
            }
            return 0;
#endif
        }

#if CLI
        static int Cli(string[] a)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            Machine.Agreed = true; // a developer tool: every command is typed by hand
            string c = a.Length > 0 ? a[0] : "status";
            try
            {
                if (c == "burn") { Burn(int.Parse(a[1]), a.Length > 2 && a[2] == "hiqos"); return 0; }
                if (c == "version") { Console.WriteLine(App.Version); return 0; }
                if (c == "selftest") return SelfTest();
                if (c == "load") return GameLoad.Run(int.Parse(a[1]), a.Length > 2 ? int.Parse(a[2]) : GameLoad.Goal, true); // the window's test alone, with every scene
                if (c == "modes") return Modes(a.Length > 1 ? int.Parse(a[1]) : 40);
                if (c == "icon") { Logo.SaveIcon(a[1]); return 0; }
                if (c == "child") // is the setting inherited by child processes?
                {
                    int[] st = { 1, 1, 0 };
                    Native.SetProcessInformation(Process.GetCurrentProcess().Handle, 4, st, 12);
                    ProcessStartInfo i = new ProcessStartInfo(Application.ExecutablePath, "burn " + a[1]);
                    i.UseShellExecute = false;
                    Process.Start(i).WaitForExit();
                    return 0;
                }
                if (c == "overlay")
                {
                    Guid g = a[1] == "best" ? new Guid("ded574b5-45a0-4f42-8737-46345c09c238") : a[1] == "saver" ? new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a") : Guid.Empty;
                    Console.WriteLine("rc " + Native.PowerSetActiveOverlayScheme(g) + " now " + Power.Overlay());
                    return 0;
                }
                using (Laptop l = Laptop.Open())
                {
                    if (c == "set") { Mode m = (Mode)Enum.Parse(typeof(Mode), a[1], true); Power.Apply(l, Profile.Of(m, a.Length > 2 || m == Mode.Work || m == Mode.Game, Profile.DefaultGpu(m), 0)); }
                    else if (c == "raw")
                    {
                        Profile w = new Profile(); w.Perf = byte.Parse(a[1]);
                        if (a.Length > 3) { w.Cpu = byte.Parse(a[2]); w.Gpu = byte.Parse(a[3]); }
                        l.Apply(w);
                    }
                    else if (c == "fan" && char.IsDigit(a[1][0])) l.SetFanFixed(l.GetPerf(1)[0], int.Parse(a[1]));
                    else if (c == "fan") l.SetFanMax(a[1] == "max");
                    else if (c == "limits") // limits seconds [threads]: temperature, power and the fastest core once a second
                    {
                        int sec = int.Parse(a[1]), n = a.Length > 2 ? int.Parse(a[2]) : 0;
                        PerformanceCounter w = new PerformanceCounter("Energy Meter", "Power", "RAPL_Package0_PKG", true);
                        PerformanceCounter[] f = new PerformanceCounter[Environment.ProcessorCount];
                        for (int i = 0; i < f.Length; i++) { f[i] = new PerformanceCounter("Processor Information", "% Processor Performance", "0," + i, true); f[i].NextValue(); }
                        PerformanceCounter all = new PerformanceCounter("Processor Information", "% Processor Performance", "_Total", true); all.NextValue(); w.NextValue();
                        DateTime end = DateTime.UtcNow.AddSeconds(sec);
                        int[] st = { 1, 1, 0 }; Native.SetProcessInformation(Process.GetCurrentProcess().Handle, 4, st, 12);
                        Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Normal;
                        for (int i = 0; i < n; i++) { Thread t = new Thread(delegate() { double x = 1; while (DateTime.UtcNow < end) for (int k = 0; k < 200000; k++) x = Math.Sqrt(x * 1.0001 + k); GC.KeepAlive(x); }); t.IsBackground = true; t.Start(); }
                        int row = 0; double peak = 0, sw = 0, sa = 0; string temps = "";
                        while (DateTime.UtcNow < end)
                        {
                            Thread.Sleep(1000); double m = 0; foreach (PerformanceCounter q in f) m = Math.Max(m, q.NextValue());
                            double av = all.NextValue(), wa = w.NextValue() / 1000; int[] tt = l.GetTemps();
                            if (++row * 2 > sec) { sw += wa; sa += av; peak = Math.Max(peak, m); }
                            if (row % 4 == 0) temps += " " + tt[0] + "/" + tt[1];
                        }
                        int half = Math.Max(1, row - sec / 2);
                        Console.WriteLine("threads {0}: {1:0} W, all cores {2:0.0} GHz, fastest core {3:0.0} GHz, temps cpu/gpu{4}", n, sw / half, sa / half * 0.022, peak * 0.022, temps);
                        return 0;
                    }
                    else if (c == "get")
                    {
                        byte[] x = new byte[a.Length - 2];
                        for (int i = 0; i < x.Length; i++) x[i] = Convert.ToByte(a[i + 2], 16);
                        Console.WriteLine(a[1] + ": " + BitConverter.ToString(l.Read(Convert.ToInt32(a[1], 16), x), 0, 12));
                        return 0;
                    }
                    else if (c != "status") { Console.WriteLine("status | set quiet|auto|work|game [boost] | raw perf [cpu gpu] | burn seconds | modes [seconds] | load seconds [fps] | selftest"); return 2; }
                    Console.WriteLine(l.Describe() + " overlay=" + Power.Overlay() + " mains=" + Power.OnMains);
                }
                return 0;
            }
            catch (Exception e) { Console.WriteLine("ERROR " + e.GetType().Name + ": " + e.Message); return 1; }
        }

        // Switches the running program through its modes, loads every core and compares the result with the numbers in the window.
        static int Modes(int seconds)
        {
            EventWaitHandle[] go = new EventWaitHandle[4];
            try { for (int i = 0; i < 4; i++) go[i] = EventWaitHandle.OpenExisting("BladeBoss.Mode." + (Mode)i); }
            catch (WaitHandleCannotBeOpenedException) { Console.WriteLine("Start BladeBoss.exe first, version 1.1.2 or newer."); return 2; }
            if (!Power.OnMains) { Console.WriteLine("Plug the laptop in first."); return 2; }
            Mode before = Mode.Auto; string near = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mode.txt");
            try { before = (Mode)Enum.Parse(typeof(Mode), File.ReadAllText(File.Exists(near) ? near : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BladeBoss\\mode.txt")).Trim()); } catch (Exception) { }
            Console.CancelKeyPress += delegate { go[(int)before].Set(); };
            int[] st = { 1, 1, 0 }; Native.SetProcessInformation(Process.GetCurrentProcess().Handle, 4, st, 12);
            PerformanceCounter w = new PerformanceCounter("Energy Meter", "Power", "RAPL_Package0_PKG", true);
            PerformanceCounter[] f = new PerformanceCounter[Environment.ProcessorCount];
            for (int i = 0; i < f.Length; i++) f[i] = new PerformanceCounter("Processor Information", "% Processor Performance", "0," + i, true);
            double baseGhz = new PerformanceCounter("Processor Information", "Processor Frequency", "0,0", true).NextValue() / 1000.0; // the nominal clock
            bool all = true;
            Console.WriteLine("mode   load    average W  peak W  window says  clock  cap   hottest  result");
            try
            {
                using (Laptop l = Laptop.Open())
                foreach (Mode m in Enum.GetValues(typeof(Mode)))
                for (int kind = 0; kind < 3; kind++)
                {
                    go[(int)Mode.Quiet].Set();
                    for (int i = 0; i < 45 && (i < 8 || l.GetTemps()[0] > 72); i++) Thread.Sleep(1000); // cool down, so the runs are alike
                    go[(int)m].Set(); Thread.Sleep(4000);
                    DateTime end = DateTime.UtcNow.AddSeconds(seconds); int k = kind;
                    for (int i = 0; i < f.Length; i++) { int seed = i; Thread t = new Thread(delegate() { Work(k, seed, end); }); t.IsBackground = true; t.Start(); }
                    w.NextValue(); foreach (PerformanceCounter q in f) q.NextValue();
                    double sum = 0, clock = 0, peak = 0; int n = 0, hot = 0;
                    for (int s = 1; DateTime.UtcNow.AddSeconds(1.2) < end; s++)
                    {
                        Thread.Sleep(1000); double watts = w.NextValue() / 1000, top = 0; foreach (PerformanceCounter q in f) top = Math.Max(top, q.NextValue());
                        peak = Math.Max(peak, watts); hot = Math.Max(hot, l.GetTemps()[0]);
                        if (DateTime.UtcNow > end.AddSeconds(-seconds / 2.0)) { sum += watts; clock += top * baseGhz / 100; n++; }
                    }
                    Thread.Sleep(1500);
                    n = Math.Max(1, n); sum /= n; clock /= n;
                    int limit = m == Mode.Game ? 99 : 95; string bad = "";
                    if (Machine.Tested)
                    {
                        if (clock > Profile.Ghz(m) + 0.15) bad += " clock is above the cap;";
                        if (sum > Profile.Watts(m) * 1.25) bad += " far above the usual power;";
                    }
                    if (hot > limit) bad += " hotter than " + limit + " C;";
                    all &= bad == "";
                    Console.WriteLine("{0,-6} {1,-7} {2,9:0}  {3,6:0}  {4,11}  {5,5:0.0}  {6,-4}  {7,5} C  {8}", m, k == 0 ? "light" : k == 1 ? "code" : "math", sum, peak, Machine.Tested ? Profile.Watts(m).ToString() : "-", clock, Machine.Tested ? Profile.Ghz(m).ToString("0.0") : "-", hot, bad == "" ? "OK" : "CHECK:" + bad);
                }
            }
            finally { go[(int)before].Set(); Thread.Sleep(500); }
            Console.WriteLine((all ? "All modes are fine." : "Something needs a look.") + " Back in " + before + ".");
            return all ? 0 : 1;
        }

        // light: square roots only. code: integers and memory, like a compiler. math: long multiply and add chains.
        static void Work(int kind, int seed, DateTime end)
        {
            uint[] m = new uint[1 << 18]; double[] v = new double[2048]; uint x = (uint)(seed * 7919 + 1); double d = 1;
            for (int i = 0; i < v.Length; i++) v[i] = 1 + i * 1e-6;
            while (DateTime.UtcNow < end)
            {
                if (kind == 0) for (int k = 0; k < 200000; k++) d = Math.Sqrt(d * 1.0001 + k);
                else if (kind == 1) for (int k = 0; k < 100000; k++) { x ^= x << 13; x ^= x >> 17; x ^= x << 5; uint j = x & 0x3ffff; m[j] += x; if ((m[(j * 31) & 0x3ffff] & 1) == 0) x += m[j]; else d = d * 1.0000001 + x; }
                else
                {
                    double a = 1, b = 1, c = 1, e = 1;
                    for (int r = 0; r < 100; r++) for (int i = 0; i + 3 < v.Length; i += 4) { a = a * 0.999 + v[i] * v[i + 1]; b = b * 0.999 + v[i + 1] * v[i + 2]; c = c * 0.999 + v[i + 2] * v[i + 3]; e = e * 0.999 + v[i + 3] * v[i]; }
                    d = a + b + c + e;
                }
            }
            GC.KeepAlive(d); GC.KeepAlive(x);
        }

        // Full load with normal priority; prints work done, so modes can be compared by real speed.
        static void Burn(int seconds, bool highQos)
        {
            if (highQos)
            {
                // ProcessPowerThrottling, EXECUTION_SPEED controlled and off = "never treat me as background"
                int[] st = { 1, 1, 0 };
                Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Normal;
                Console.Write(Native.SetProcessInformation(Process.GetCurrentProcess().Handle, 4, st, 12) ? "[hiqos] " : "[hiqos failed] ");
            }
            PerformanceCounter w = new PerformanceCounter("Energy Meter", "Power", "RAPL_Package0_PKG", true);
            PerformanceCounter f = new PerformanceCounter("Processor Information", "% Processor Performance", "_Total", true);
            w.NextValue(); f.NextValue();
            DateTime end = DateTime.UtcNow.AddSeconds(seconds);
            long blocks = 0;
            Thread[] t = new Thread[Environment.ProcessorCount];
            for (int i = 0; i < t.Length; i++)
            {
                t[i] = new Thread(delegate()
                {
                    double x = 1;
                    while (DateTime.UtcNow < end) { for (int k = 0; k < 200000; k++) x = Math.Sqrt(x * 1.0001 + k); Interlocked.Increment(ref blocks); }
                    GC.KeepAlive(x);
                });
                t[i].Start();
            }
            double sw = 0, sf = 0; int n = 0;
            string trace = "";
            while (DateTime.UtcNow.AddSeconds(1.5) < end)
            {
                Thread.Sleep(1000); double now = w.NextValue() / 1000; sw += now; sf += f.NextValue(); n++;
                if (n % 5 == 0) trace += string.Format(" {0:0}", now);
            }
            foreach (Thread x in t) x.Join();
            Console.WriteLine("priority " + Process.GetCurrentProcess().PriorityClass + ", work/s {0}, {1:0} W, frequency {2:0}% of base", blocks / seconds, sw / Math.Max(n, 1), sf / Math.Max(n, 1));
            Console.WriteLine("   W every 5 s:" + trace);
        }

        // Every model with every button: nothing may leave the program that the laptop does not have.
        static void TestModels()
        {
            Model own = Machine.Now; int ownMhz = Machine.CpuMhz, count = 0; string wrong = "";
            foreach (Model x in Machine.Known)
            {
                if (x == Machine.Known[0]) continue;
                Machine.Now = x; Machine.CpuMhz = 5000;
                foreach (Mode m in Enum.GetValues(typeof(Mode)))
                    for (byte gpu = 0; gpu < 3; gpu++) for (int cooling = 0; cooling < 3; cooling++) for (int bits = 0; bits < 8; bits++) for (byte fan = 0; fan < 5; fan++)
                    {
                        bool boosted = (bits & 1) != 0; Machine.NoFanControl = (bits & 2) != 0;
                        int rpm = Profile.Rpms(fan); bool full = cooling == 2, hand = rpm > 0 && x.AnySpeed && !full; Profile p = Profile.Of(m, boosted, gpu, cooling, rpm); if ((bits & 4) != 0) p = p.Trimmed(2);
                        bool ok = p.Perf == 0 || (p.Perf == 5 && x.Silent) || (p.Perf == 4 && x.Custom) || (p.Perf == 1 && x.Gaming);
                        ok &= p.Cpu <= (x.Boost ? 3 : 2) && p.Gpu <= 2 && !(x.NotBothHigh && p.Cpu == 2 && p.Gpu == 2);
                        ok &= !p.Fan || (x.FullFans && p.Perf == 4);
                        ok &= p.Rpm == 0 || ((hand ? p.Rpm == rpm && rpm < x.MaxRpm : !x.FullFans && p.Rpm == x.MaxRpm) && (p.Perf < 2 || (p.Perf == 4 && x.FixedInCustom)));
                        ok &= ((full || hand) && !Machine.NoFanControl) == (p.Fan || p.Rpm > 0);
                        ok &= !hand || m == Mode.Quiet || p.Perf == ((bits & 4) != 0 ? Profile.Of(m, boosted, gpu, 0).Trimmed(2) : Profile.Of(m, boosted, gpu, 0)).Perf; // the speed alone never takes power away
                        ok &= p.CapP >= 2800 && p.CapP <= 4200 && (p.CapE == 0 || p.CapE <= 3400);
                        count++; if (!ok && wrong == "") wrong = x.Sku + " " + m + " gpu " + gpu + " cooling " + cooling + " bits " + bits + " fan " + fan;
                    }
            }
            Machine.NoFanControl = false;
            Check(count + " settings of " + (Machine.Known.Length - 1) + " other models stay within what they have " + wrong, wrong == "" && count > 10000);
            Machine.CpuMhz = 0;
            Check("an unknown CPU gets no clock cap", Profile.Of(Mode.Quiet, false, 0, 0).CapP == 0 && Profile.Of(Mode.Work, true, 0, 0).Trimmed(2).CapE == 0);
            Machine.Now = own; Machine.CpuMhz = ownMhz;
            List<string> none = new List<string>(), white = new List<string>(); white.Add(@"\\?\hid#vid_1532&pid_0240&mi_02#7");
            Check("models are found by number", Machine.Find("RZ09-0483TEH3", "Razer", none) == Machine.Known[0] && Machine.Find("RZ09-04213EC3", "Razer", none).Pid == "028A");
            Check("the longer number wins", Machine.Find("RZ09-03102E52", "Razer", none).Pid == "0252" && Machine.Find("RZ09-03101E72", "Razer", none).Pid == "024A" && Machine.Find("RZ09-03135E43", "Razer", none).Pid == "024D" && Machine.Find("RZ09-03137E92", "Razer", none).Pid == "024B");
            Check("the USB id tells twins apart and helps without a number", Machine.Find("RZ09-02386W92", "Razer", white).Pid == "0240" && Machine.Find("RZ09-02386W92", "Razer", none).Pid == "0233" && Machine.Find("Default string", "Razer", white).Pid == "0240");
            Check("other laptops stay unsupported", Machine.Find("RZ09-0166", "Razer", white) == null && Machine.Find("", "ASUS", white) == null && Machine.Find("", "Razer", none) == null);
            Check("CPU clocks are found by the whole name", Machine.MaxMhz("i9-13950HX") == 5500 && Machine.MaxMhz("i9-12900H") == 5000 && Machine.MaxMhz("Ultra 9 275HX") == 5400 && Machine.MaxMhz("Ryzen AI 9 HX 370") == 5100 && Machine.MaxMhz("Ryzen AI 9 365") == 5000 && Machine.MaxMhz("Ryzen 9 8945HS") == 5200 && Machine.MaxMhz("i5-1365U") == 0);
            Profile c = Profile.Of(Mode.Work, true, 0, 0);
            Check("each kind of cores gets its own clock cap", Power.CapFor(0, 0, c) == c.CapP && Power.CapFor(0, 1, c) == c.CapE && Power.CapFor(1, 1, c) == c.CapP && Power.CapFor(1, 2, c) == c.CapE && Power.CapFor(2, 2, c) == c.CapP);
            FanGuard g = new FanGuard(); g.Blind = true;
            Check("without a CPU temperature the graphics card still counts", g.Step(-1, 84, 1) && g.Level == 2 && !g.Step(-1, 0, 1));
        }

        static int bad;
        static void Check(string n, bool ok) { Console.WriteLine((ok ? "ok   " : "FAIL ") + n); if (!ok) bad++; }
        static int SelfTest()
        {
            AutoBoost b = new AutoBoost();
            for (int i = 0; i < 4; i++) b.Step(90, 2, true);
            Check("8 s of load does not boost", !b.On);
            b.Step(20, 2, true);
            for (int i = 0; i < 4; i++) b.Step(90, 2, true);
            Check("a pause restarts the countdown", !b.On);
            Check("10 s of load boosts and reports it", b.Step(90, 2, true) && b.On);
            for (int i = 0; i < 100; i++) b.Step(50, 2, true);
            Check("middle load keeps the boost", b.On);
            for (int i = 0; i < 22; i++) b.Step(10, 2, true);
            Check("44 s of calm keeps the boost", b.On);
            Check("46 s of calm drops it", b.Step(10, 2, true) && !b.On);
            for (int i = 0; i < 5; i++) b.Step(90, 2, true);
            for (int i = 0; i < 60; i++) b.Step(i % 10 == 0 ? 90 : 25, 2, true);
            Check("rare spikes do not hold the boost", !b.On);
            for (int i = 0; i < 5; i++) b.Step(90, 2, true);
            Check("unplugging drops it at once", b.On && b.Step(90, 2, false) && !b.On);
            for (int i = 0; i < 50; i++) b.Step(90, 2, false);
            Check("never boosts on battery", !b.On);
            Check("only game starts with the fans and the graphics card at full", Profile.Fans(Profile.Fans("")) == "0001" && Profile.DefaultGpu(Mode.Game) == 2 && Profile.DefaultGpu(Mode.Quiet) + Profile.DefaultGpu(Mode.Auto) + Profile.DefaultGpu(Mode.Work) == 0);
            double sc, sg; string scenes = "";
            for (int i = 0; i < 12; i++) { GameLoad.Scene((i + 0.5) / 12, out sc, out sg); scenes += " " + (int)(sc * 100) + "/" + (int)(sg * 100); }
            GameLoad.Scene(1, out sc, out sg);
            Check("the test plays three equal laps, the processor climbs and then the graphics card rests", scenes == " 25/100 50/100 75/100 100/50 25/100 50/100 75/100 100/50 25/100 50/100 75/100 100/50" && sc == 1 && sg == 0.5);
            Check("each mode keeps its own fan choice", Profile.Fans(Profile.Fans("1010")) == "1010" && Profile.Fans(Profile.Fans("0000")) == "0000");
            Check("fan speeds are remembered too, a broken digit is not", Profile.Fans(Profile.Fans("2340")) == "2340" && Profile.Fans(Profile.Fans("5x01")) == "0001" && Profile.Rpms(0) + Profile.Rpms(1) == 0 && Profile.Rpms(2) == 3500 && Profile.Rpms(4) == 4500);
            Check("the fan choice of version 1.0.0 is understood", Profile.Fans(Profile.Fans("max")) == "1111" && Profile.Fans(Profile.Fans("auto")) == "0001");
            Profile q = Profile.Of(Mode.Auto, false, 0, 0);
            Check("calm auto stays balanced with any gpu level", q.Perf == 0 && Profile.Of(Mode.Auto, false, 2, 0).Perf == 0);
            q = Profile.Of(Mode.Auto, true, 0, 0);
            Check("auto under load takes the chosen gpu level", q.Perf == 4 && q.Cpu == 2 && q.Gpu == 0 && q.Best);
            q = Profile.Of(Mode.Work, true, 2, 0);
            Check("work takes the chosen gpu level", q.Perf == 4 && q.Cpu == 3 && q.Gpu == 2 && q.Best);
            Check("quiet ignores the gpu level", Profile.Of(Mode.Quiet, false, 2, 0).Perf == 5);
            q = Profile.Of(Mode.Quiet, false, 2, 2);
            Check("full fans in quiet: custom, lowest power", q.Fan && q.Perf == 4 && q.Cpu == 0 && q.Gpu == 0 && q.Saver);
            q = Profile.Of(Mode.Auto, false, 2, 2);
            Check("full fans in calm auto keep its cpu power", q.Fan && q.Perf == 4 && q.Cpu == 1 && q.Gpu == 2 && !q.Best);
            q = Profile.Of(Mode.Work, true, 0, 2);
            Check("full fans do not change work", q.Fan && q.Perf == 4 && q.Cpu == 3 && q.Gpu == 0);
            FanGuard g = new FanGuard();
            Check("one reading of 90 C gives full speed at once", g.Step(90, 60, 1) && g.Level == 2);
            for (int i = 0; i < 19; i++) g.Step(80, 60, 1);
            Check("full speed holds for 20 s after cooling", g.Level == 2);
            g.Step(80, 60, 1); Check("then fast", g.Level == 1);
            for (int i = 0; i < 100; i++) g.Step(80, 60, 1);
            Check("80 C keeps fast", g.Level == 1);
            for (int i = 0; i < 20; i++) g.Step(75, 60, 1);
            Check("20 s below 78 C returns to quiet", g.Level == 0);
            for (int i = 0; i < 4; i++) g.Step(86, 60, 1);
            Check("4 s of 86 C is not enough", g.Level == 0);
            g.Step(86, 60, 1); Check("5 s of 86 C gives fast", g.Level == 1);
            for (int i = 0; i < 40; i++) g.Step(86, 60, 1);
            Check("still 86 C after 40 s gives full speed", g.Level == 2);
            g = new FanGuard(); Check("a hot graphics card counts too", g.Step(70, 83, 1) && g.Level == 2);
            for (int i = 0; i < 4; i++) g.Step(96, 60, 1);
            Check("4 s of 96 C does not cut the power", !g.Trim);
            Check("5 s of 96 C cuts it", g.Step(96, 60, 1) && g.Cut == 1);
            FanGuard game = new FanGuard(); game.TooHot = Profile.CutAt(Mode.Game);
            for (int i = 0; i < 300; i++) game.Step(97, 60, 1);
            Check("game keeps its clock at 97 C with full fans", game.Cut == 0 && game.Level == 2 && Profile.CutAt(Mode.Work) == 95 && Profile.CutAt(Mode.Auto) == 95);
            for (int i = 0; i < 4; i++) game.Step(98, 60, 1);
            Check("and gives way only at 98 C", game.Cut == 0 && game.Step(98, 60, 1) && game.Cut == 1);
            for (int i = 0; i < 4; i++) g.Step(96, 60, 1);
            Check("5 s more cut it further", g.Cut == 1 && g.Step(96, 60, 1) && g.Cut == 2);
            for (int i = 0; i < 29; i++) g.Step(80, 60, 1);
            Check("and it returns after 30 s below 82 C", g.Trim && g.Step(80, 60, 1) && !g.Trim);
            Check("the cut never raises a cap", Profile.Of(Mode.Quiet, false, 0, 2).Trimmed(1).CapP == 3200 && Profile.Of(Mode.Game, true, 2, 2).Trimmed(2).CapP == 3800);
            Check("game first drops to what it can hold, work goes straight down", Profile.Of(Mode.Game, true, 2, 2).Trimmed(1).CapP == 4200 && Profile.Of(Mode.Work, true, 0, 2).Trimmed(1).CapP == 3800);
            bool raised = false; foreach (Mode m in Enum.GetValues(typeof(Mode))) { Profile p = Profile.Of(m, true, 0, 2); raised |= p.Trimmed(1).CapP > p.CapP || p.Trimmed(2).CapP > p.CapP || (p.CapE > 0 && p.Trimmed(2).CapE >= p.CapE); }
            Check("the cut lowers the small cores in every mode", !raised);
            Check("small cores are limited only where they are known to be hot", Profile.SmallCoresHot("i9-13950HX") && Profile.SmallCoresHot("i7-12800H") && Profile.SmallCoresHot("i9-14900HX") && !Profile.SmallCoresHot("i7-10750H") && !Profile.SmallCoresHot("i7-11800H") && !Profile.SmallCoresHot("Ultra 9 275HX") && !Profile.SmallCoresHot("Ryzen 9 8945HS"));
            g = new FanGuard(); g.Step(95, 60, 1);
            Check("no reading changes nothing", !g.Step(-1, 0, 1) && g.Level == 2);
            Profile f = Profile.Of(Mode.Quiet, false, 0, 1);
            Check("fast fans in quiet keep its power", f.Perf == 5 && f.Rpm == Profile.FastRpm && !f.Fan && f.CapP == 3200);
            bool kept = true; foreach (Mode m in Enum.GetValues(typeof(Mode))) for (int i = 0; i < 2; i++) foreach (int rpm in Profile.Speeds) { Profile a = Profile.Of(m, i == 1, 1, 0), z = Profile.Of(m, i == 1, 1, 0, rpm); kept &= z.Rpm == rpm && !z.Fan && z.Perf == a.Perf && z.Cpu == a.Cpu && z.Gpu == a.Gpu && z.CapP == a.CapP; }
            Check("a fan speed by hand changes nothing else in any mode", kept);
            Check("heat raises it and never lowers it", Profile.Of(Mode.Auto, true, 0, 1, 3500).Rpm == Profile.FastRpm && Profile.Of(Mode.Auto, true, 0, 1, 4500).Rpm == 4500 && Profile.Of(Mode.Auto, true, 0, 2, 3500).Fan);
            WorkTimer h = new WorkTimer(); bool left = false;
            for (int i = 0; i < 1800; i++) left |= h.Step(false, 70, 2);
            Check("an hour of load that is not a build keeps work mode", !left);
            for (int i = 0; i < 299; i++) left |= h.Step(false, 10, 2);
            Check("598 s of calm keep it", !left);
            Check("600 s of calm end it", h.Step(false, 10, 2));
            h.Reset(); for (int i = 0; i < 1000; i++) left |= h.Step(i % 10 == 0, 10, 2);
            Check("a running build restarts the countdown", !left);
            for (int i = 0; i < 500; i++) left |= h.Step(false, i % 10 == 0 ? 90 : 10, 2);
            Check("rare spikes do not hold it", left);
            Check("the memory sensor has another place in every generation", GpuMemory.Place("RTX 4090") == 7 && GpuMemory.Place("RTX 3070 Ti") == 9 && GpuMemory.Place("RTX 5090") == 2 && GpuMemory.Place("RTX 2080 Super") < 0 && GpuMemory.Place("") < 0);
            byte[] drive = new byte[40]; drive[10] = 82; drive[12] = 1; drive[26] = 56;
            Check("a drive tells its temperature and its limit", Drives.Parse(drive, 40)[0] == 56 && Drives.Parse(drive, 40)[1] == 82 && Drives.Parse(drive, 24) == null && Drives.Parse(new byte[40], 40) == null);
            Check("a memory stick: quarters of a degree, frost and no answer", Board.Stick(0x3C0) == 60 && Board.Stick(0x3A4) == 58 && Board.Stick(0x1FF0) < 0 && Board.Stick(-1) < 0);
            Check("the chipset: both kinds, only valid numbers", Board.Chipset(0x80000231, 2) == 49 && Board.Chipset(0x31, 2) < 0 && Board.Chipset(244, 1) == 72 && Board.Chipset(0x3FF, 2) < 0);
            int[] cells = new int[16]; cells[0] = 1000; cells[1] = 72; cells[2] = 2; cells[3] = 60; cells[4] = 58; int[] seen = Board.Parse(cells, 3000);
            Check("sensors: chipset and sticks arrive, old numbers don't", seen.Length == 3 && seen[0] == 72 && seen[2] == 58 && Board.Parse(cells, 60000) == null && Board.Parse(cells, 0) == null);
            string misfit = Texts.Misfit();
            Check("every text is whole and fits its place in every language" + (misfit == null ? "" : ": " + misfit), misfit == null);
            System.Globalization.CultureInfo tw = new System.Globalization.CultureInfo("zh-TW"), cn = new System.Globalization.CultureInfo("zh-CN"), br = new System.Globalization.CultureInfo("pt-BR"), it = new System.Globalization.CultureInfo("it-IT");
            Check("Windows in a known language starts in it, any other in English", L.Codes[L.Of(cn)] == "zh" && L.Codes[L.Of(br)] == "pt" && L.Of(it) == 0 && L.Of(tw) == 0);
            string spoken = L.Code; L.Code = "de"; string none = "a text nobody translated"; bool german = L.T("Exit", "Выход") != "Exit" && L.T(none, "") == none; L.Code = "xx"; german &= L.Code == "de"; L.Code = spoken;
            Check("a language from the menu is spoken, an unknown code is ignored, a text without a row stays English", german);
            Check("1.10.0 is newer than 1.9.0", Updates.Newer("1.10.0", "1.9.0"));
            Check("the same, an older and a broken version are not updates", !Updates.Newer("1.0.0", "1.0.0") && !Updates.Newer("0.9.9", "1.0.0") && !Updates.Newer("", "1.0.0"));
            Check("the release answer is read", Updates.Parse("{\"url\":\"x\",\"tag_name\": \"v1.2.3\",\"body\":\"\\\"tag_name\\\":\\\"v9.9.9\\\"\"}") == "1.2.3" && Updates.Parse("<html>") == "");
            TestModels();
            BuildWatch w = new BuildWatch();
            for (int i = 0; i < 50; i++) w.Step(8, false, 2);
            Check("load without build tools is not a build", !w.Active);
            for (int i = 0; i < 3; i++) w.Step(4, true, 2);
            Check("a build is noticed in 6 s", w.Active);
            bool ended = false;
            for (int i = 0; i < 297; i++) ended |= w.Step(i % 40 < 20 ? 6 : 0.1, false, 2);
            Check("pauses of 40 s do not end it", w.Active && !ended);
            for (int i = 0; i < 40; i++) ended |= w.Step(0, false, 2);
            Check("it ends after a minute of silence, length " + w.Last, ended && !w.Active && w.Last > 560 && w.Last <= 600);
            for (int i = 0; i < 5; i++) w.Step(4, true, 2);
            ended = false;
            for (int i = 0; i < 40; i++) ended |= w.Step(0, false, 2);
            Check("a short script compile is not reported", !ended && !w.Active);
            return bad;
        }
#endif
    }
}
