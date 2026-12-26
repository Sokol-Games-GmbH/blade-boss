// Blade Control: tray tool for Razer Blade 16 (2023), RZ09-0483, USB 1532:029F.
// Copyright (c) 2026 Sokol Games GmbH, MIT License.
// HID protocol facts come from https://github.com/tdakhran/razer-ctl (see README).
// Built with the in-box .NET Framework compiler (C# 5): no newer syntax here.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

[assembly: System.Reflection.AssemblyTitle("Blade Control")]
[assembly: System.Reflection.AssemblyProduct("Blade Control")]
[assembly: System.Reflection.AssemblyCompany("Sokol Games GmbH")]
[assembly: System.Reflection.AssemblyCopyright("Copyright (c) 2026 Sokol Games GmbH, MIT License")]
[assembly: System.Reflection.AssemblyVersion(BladeControl.App.Version)]
[assembly: System.Reflection.AssemblyInformationalVersion(BladeControl.App.Version)]

namespace BladeControl
{
    // The only place with the version number: window, exe properties, `blade-cli version`, tools/release.sh.
    static class App { public const string Version = "1.0.0"; }

    // Interface language: Russian on a Russian Windows, English everywhere else, or the choice from the tray menu.
    static class L
    {
        public static bool Ru = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru";
        public static string T(string en, string ru) { return Ru ? ru : en; }
    }

    // What this program runs on, for the window header.
    static class Machine
    {
        const string Hw = @"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\";
        static string Reg(string key, string name) { return Convert.ToString(Registry.GetValue(Hw + key, name, "")).Trim(); }
        public static string Sku { get { return Reg("BIOS", "SystemSKU"); } }
        public static bool Supported { get { return Sku.StartsWith("RZ09-0483"); } }
        public static string Model
        {
            get
            {
                string m = Reg("BIOS", "SystemProductName");
                int i = m.IndexOf(" - RZ");
                if (i > 0) m = m.Substring(0, i);
                return "Razer " + m + (Supported ? " 2023" : "");
            }
        }
        public static string Cpu
        {
            get
            {
                string n = Reg(@"CentralProcessor\0", "ProcessorNameString");
                System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(n, @"i\d-\w+|Ultra \d \w+|Ryzen .*?\d{4}\w*");
                return m.Success ? m.Value : n;
            }
        }
    }

    enum Mode { Quiet, Auto, Build, Max }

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
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
    }

    // One request = one 90-byte feature report (plus report id) and its answer.
    sealed class Laptop : IDisposable
    {
        const ushort Vid = 0x1532, Pid = 0x029F;
        const int ReportLen = 91;
        readonly SafeFileHandle handle;
        // The controller answers a repeated id from its memory without doing the work,
        // so ids must not restart from the same number in every run.
        static byte nextId = (byte)Guid.NewGuid().GetHashCode();

        Laptop(SafeFileHandle h) { handle = h; }
        public void Dispose() { handle.Dispose(); }

        public static Laptop Open()
        {
            if (!Machine.Supported) throw new InvalidOperationException(L.T("this is not a Razer Blade 16 2023", "это не Razer Blade 16 2023"));
            foreach (string path in HidPaths())
            {
                if (path.IndexOf("vid_1532&pid_029f", StringComparison.OrdinalIgnoreCase) < 0) continue;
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
            if (!Native.HidD_GetAttributes(h, ref a) || a.Vid != Vid || a.Pid != Pid) return 0;
            IntPtr p;
            if (!Native.HidD_GetPreparsedData(h, out p)) return 0;
            try { Native.HidCaps c; Native.HidP_GetCaps(p, out c); return c.FeatureLen; }
            finally { Native.HidD_FreePreparsedData(p); }
        }

        static List<string> HidPaths()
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
                byte id = nextId++;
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
            for (int i = 0; i < args.Length; i++)
                if (r[i] != args[i]) throw new IOException(string.Format(L.T("command {0:X4} was not confirmed", "команда {0:X4} не подтверждена"), command));
        }

        // perf: 0 balanced, 5 silent, 4 custom. fan: 0 auto, 1 manual.
        public byte[] GetPerf(byte zone) { byte[] r = Send(0x0D82, 0, zone, 0, 0); return new byte[] { r[2], r[3] }; }
        public byte GetBoost(byte cluster) { return Send(0x0D87, 0, cluster, 0)[2]; }
        public byte[] Read(int command, byte[] args) // diagnostics; only commands of the "get" kind
        {
            if ((command & 0x80) == 0) throw new ArgumentException(L.T("read commands only", "только команды чтения"));
            return Send(command, args);
        }
        public int GetFanTarget(byte zone) { return Send(0x0D81, 0, zone, 0)[2] * 100; }

        // Fans always stay automatic: this program never sets a fixed fan speed.
        public void SetPerf(byte perf) { Set(0x0D02, 1, 1, perf, 0); Set(0x0D02, 1, 2, perf, 0); }
        public void SetBoost(byte cpu, byte gpu)
        {
            if (cpu > 3 || gpu > 2) throw new ArgumentOutOfRangeException("boost");
            if (GetPerf(1)[0] != 4 || GetPerf(2)[0] != 4) throw new InvalidOperationException(L.T("custom mode is required", "нужен режим custom"));
            Set(0x0D07, 0, 1, cpu); Set(0x0D07, 0, 2, gpu);
        }

        public void SetFanMax(bool on) { Set(0x070F, on ? (byte)2 : (byte)0); } // full speed or automatic, never a fixed low speed
        // Fixed speed, high only: if the program dies, the fans stay fast, not slow.
        public void SetFanFixed(byte perf, int rpm)
        {
            if (rpm < 3400 || rpm > 5000) throw new ArgumentOutOfRangeException("rpm");
            for (byte z = 1; z <= 2; z++) { Set(0x0D02, 1, z, perf, 1); Set(0x0D01, 0, z, (byte)(rpm / 100)); }
        }
        public bool GetFanMax() { return Send(0x078F, 0)[0] == 2; }
        public int[] GetTemps() { byte[] r = Send(0x0D85, 0, 0, 0); return new int[] { r[1], r[2] }; } // CPU, GPU, degrees C
        public int GetFanRpm(byte zone) { return Send(0x0D88, 0, zone, 0, 0)[2] * 100; }

        public bool Holds(Profile w)
        {
            if (GetFanMax() != w.Fan) return false;
            for (byte z = 1; z <= 2; z++) { byte[] r = GetPerf(z); if (r[0] != w.Perf || r[1] != (w.Rpm > 0 ? 1 : 0)) return false; if (w.Rpm > 0 && GetFanTarget(z) != w.Rpm) return false; }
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
                    if (w.Rpm > 0) SetFanFixed(w.Perf, w.Rpm);
                    SetFanMax(w.Fan);
                    Thread.Sleep(150);
                    if (Holds(w)) return;
                    last = L.T("the mode did not hold", "режим не удержался");
                }
                catch (Exception e) { last = e.Message; }
                Thread.Sleep(100);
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
        // Limits measured with tools/limits.sh: steady and short-term CPU power, fastest core.
        public static int Watts(Mode m) { return m == Mode.Quiet ? 30 : m == Mode.Auto ? 60 : m == Mode.Build ? 85 : 110; }
        public static int PeakWatts(Mode m) { return m == Mode.Quiet ? 40 : m == Mode.Auto ? 90 : m == Mode.Build ? 95 : 115; }
        public static double Ghz(Mode m) { return m == Mode.Quiet ? 3.2 : m == Mode.Auto ? 4.0 : m == Mode.Build ? 4.4 : 4.6; }
        public static int GpuWatts(Mode m, int level) { return m == Mode.Quiet ? 120 : level == 0 ? 125 : level == 1 ? 135 : 145; } // steady, full load
        public static byte DefaultGpu(Mode m) { return m == Mode.Max ? (byte)2 : m == Mode.Auto ? (byte)1 : (byte)0; }

        // gpu: 0 low, 1 middle, 2 high; caps the peak power of the graphics card, silent mode has its own cap
        public const int FastRpm = 4200;

        // cooling: 0 the laptop decides, 1 fast, 2 full speed. The controller obeys both only in custom mode,
        // so take the custom step closest in CPU power.
        public Profile Trimmed() // emergency: full fans are not enough
        {
            Profile p = this;
            p.CapP = Math.Min(CapP, 4000); p.CapE = 3400;
            return p;
        }

        public static Profile Of(Mode m, bool boosted, byte gpu, int cooling)
        {
            Profile p = Of(m, boosted, gpu);
            // One busy core at 4.8 GHz takes 51-54 W and jumps past 90 C; at 4.0 GHz it is 32 W (tools/limits.sh).
            p.CapP = m == Mode.Quiet ? 3200 : m == Mode.Auto ? 4000 : m == Mode.Build ? 4400 : 4600; // one core without a cap: 5.3 GHz, up to 79 W and 96 C
            p.CapE = m == Mode.Build ? 3700 : 0; // full load: 86 W instead of 110 W for 8% of speed (tools/caps.sh)
            if (cooling == 0) return p;
            if (cooling == 1) p.Rpm = FastRpm; else p.Fan = true;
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

        static Guid Sub = new Guid("54533251-82be-4824-96c1-47b60b740d00"), CapE = new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e100"), CapP = new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e101");

        static Guid Scheme()
        {
            IntPtr p;
            if (Native.PowerGetActiveScheme(IntPtr.Zero, out p) != 0) throw new IOException(L.T("no power plan", "нет плана питания"));
            try { return (Guid)Marshal.PtrToStructure(p, typeof(Guid)); } finally { Native.LocalFree(p); }
        }

        public static bool CapsHold(Profile w)
        {
            Guid s = Scheme(); uint a, b;
            return Native.PowerReadACValueIndex(IntPtr.Zero, ref s, ref Sub, ref CapP, out a) == 0 && Native.PowerReadACValueIndex(IntPtr.Zero, ref s, ref Sub, ref CapE, out b) == 0
                && a == w.CapP && b == w.CapE;
        }

        // Frequency caps live in the Windows power plan (mains only) and survive this program: Quit() removes them.
        public static void SetCaps(Profile w)
        {
            if (CapsHold(w)) return;
            Guid s = Scheme();
            uint rc = Native.PowerWriteACValueIndex(IntPtr.Zero, ref s, ref Sub, ref CapP, (uint)w.CapP) | Native.PowerWriteACValueIndex(IntPtr.Zero, ref s, ref Sub, ref CapE, (uint)w.CapE);
            rc |= Native.PowerSetActiveScheme(IntPtr.Zero, ref s);
            if (rc != 0) throw new IOException(L.T("Windows refused the clock cap, code ", "windows не приняла потолок частоты, код ") + rc);
        }

        public static void Apply(Laptop l, Profile w)
        {
            SetCaps(w);
            uint rc = Native.PowerSetActiveOverlayScheme(w.Saver ? Saver : w.Best ? Best : Normal);
            l.Apply(w);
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

    // Keeps the laptop cool in every mode: hot means faster fans at once, cool for a while means back to quiet.
    sealed class FanGuard
    {
        public const int Hot = 90, Warm = 84, Calm = 78, GpuHot = 83, GpuWarm = 78, GpuCalm = 74;
        const int WarmSeconds = 5, NotEnoughSeconds = 40, CalmSeconds = 20;
        const int TooHot = 95, TooHotSeconds = 5, TrimEnd = 82, TrimEndSeconds = 30;
        int warm, cooler, calm, tooHot, trimCalm;
        public int Level; // 0 the laptop decides, 1 fast, 2 full speed
        public bool Trim; // full speed is not enough: cut the power for a while
        public bool Step(int cpu, int gpu, int seconds) // true when Level changed
        {
            if (cpu <= 0) return false; // no reading
            int before = Level;
            bool trimBefore = Trim;
            tooHot = cpu >= TooHot ? tooHot + seconds : 0;
            trimCalm = cpu < TrimEnd ? trimCalm + seconds : 0;
            if (tooHot >= TooHotSeconds) Trim = true;
            else if (trimCalm >= TrimEndSeconds) Trim = false;
            bool isWarm = cpu >= Warm || gpu >= GpuWarm;
            warm = isWarm ? warm + seconds : 0;
            cooler = isWarm ? 0 : cooler + seconds;
            calm = cpu < Calm && gpu < GpuCalm ? calm + seconds : 0;
            if (cpu >= Hot || gpu >= GpuHot) { Level = 2; cooler = calm = 0; }
            else if (Level == 0 && warm >= WarmSeconds) { Level = 1; warm = 0; }
            else if (Level == 1 && warm >= NotEnoughSeconds) Level = 2;
            else if (Level == 2 && cooler >= CalmSeconds) { Level = 1; calm = 0; }
            else if (Level == 1 && calm >= CalmSeconds) Level = 0;
            return Level != before || Trim != trimBefore;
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

    static class Program
    {
        [STAThread]
        static int Main(string[] a)
        {
#if CLI
            return Cli(a);
#else
            bool first;
            using (EventWaitHandle show = new EventWaitHandle(false, EventResetMode.AutoReset, "BladeControl.Show"))
            using (Mutex m = new Mutex(true, "BladeControl.Tray", out first))
            {
                if (!first) { show.Set(); return 0; } // already running: ask it to open its window
                // The fans must react at once even when every core is busy.
                Process self = Process.GetCurrentProcess();
                self.PriorityClass = ProcessPriorityClass.High;
                Native.SetProcessInformation(self.Handle, 4, new int[] { 1, 1, 0 }, 12);
                Native.SetProcessDPIAware();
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
            string c = a.Length > 0 ? a[0] : "status";
            try
            {
                if (c == "burn") { Burn(int.Parse(a[1]), a.Length > 2 && a[2] == "hiqos"); return 0; }
                if (c == "version") { Console.WriteLine(App.Version); return 0; }
                if (c == "selftest") return SelfTest();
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
                    if (c == "set") { Mode m = (Mode)Enum.Parse(typeof(Mode), a[1], true); Power.Apply(l, Profile.Of(m, a.Length > 2 || m == Mode.Build || m == Mode.Max, Profile.DefaultGpu(m), 0)); }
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
                    else if (c != "status") { Console.WriteLine("status | set quiet|auto|build|max [boost] | raw perf [cpu gpu] | burn seconds | selftest"); return 2; }
                    Console.WriteLine(l.Describe() + " overlay=" + Power.Overlay() + " mains=" + Power.OnMains);
                }
                return 0;
            }
            catch (Exception e) { Console.WriteLine("ERROR " + e.GetType().Name + ": " + e.Message); return 1; }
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
            Profile q = Profile.Of(Mode.Auto, false, 0, 0);
            Check("calm auto stays balanced with any gpu level", q.Perf == 0 && Profile.Of(Mode.Auto, false, 2, 0).Perf == 0);
            q = Profile.Of(Mode.Auto, true, 0, 0);
            Check("auto under load takes the chosen gpu level", q.Perf == 4 && q.Cpu == 2 && q.Gpu == 0 && q.Best);
            q = Profile.Of(Mode.Build, true, 2, 0);
            Check("a build takes the chosen gpu level", q.Perf == 4 && q.Cpu == 3 && q.Gpu == 2 && q.Best);
            Check("quiet ignores the gpu level", Profile.Of(Mode.Quiet, false, 2, 0).Perf == 5);
            q = Profile.Of(Mode.Quiet, false, 2, 2);
            Check("full fans in quiet: custom, lowest power", q.Fan && q.Perf == 4 && q.Cpu == 0 && q.Gpu == 0 && q.Saver);
            q = Profile.Of(Mode.Auto, false, 2, 2);
            Check("full fans in calm auto keep its cpu power", q.Fan && q.Perf == 4 && q.Cpu == 1 && q.Gpu == 2 && !q.Best);
            q = Profile.Of(Mode.Build, true, 0, 2);
            Check("full fans do not change a build", q.Fan && q.Perf == 4 && q.Cpu == 3 && q.Gpu == 0);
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
            Check("5 s of 96 C cuts it", g.Step(96, 60, 1) && g.Trim);
            for (int i = 0; i < 29; i++) g.Step(80, 60, 1);
            Check("and it returns after 30 s below 82 C", g.Trim && g.Step(80, 60, 1) && !g.Trim);
            Check("the cut never raises a cap", Profile.Of(Mode.Quiet, false, 0, 2).Trimmed().CapP == 3200 && Profile.Of(Mode.Max, true, 2, 2).Trimmed().CapP == 4000);
            g = new FanGuard(); g.Step(95, 60, 1);
            Check("no reading changes nothing", !g.Step(-1, 0, 1) && g.Level == 2);
            Profile f = Profile.Of(Mode.Quiet, false, 0, 1);
            Check("fast fans in quiet: custom, lowest power, fixed speed", f.Perf == 4 && f.Cpu == 0 && f.Rpm == Profile.FastRpm && !f.Fan && f.CapP == 3200);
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
