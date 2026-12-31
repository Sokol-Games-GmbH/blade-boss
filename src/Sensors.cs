// blade-sensors.exe, the only part of Blade Boss with admin rights. It reads the temperature of the memory sticks and of the chipset
// through the PawnIO driver every 2 seconds and hands the numbers to the window (Board.cs). It only reads, it sets nothing.
// tools/sensors.ps1 installs it. `blade-sensors.exe probe file.txt` writes down what it sees, for a laptop where nothing shows up.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

[assembly: System.Reflection.AssemblyTitle("Blade Boss sensors")]
[assembly: System.Reflection.AssemblyProduct("Blade Boss")]
[assembly: System.Reflection.AssemblyCompany("Sokol Games GmbH")]
[assembly: System.Reflection.AssemblyCopyright("Copyright (c) 2026 Sokol Games GmbH, MIT License")]
[assembly: System.Reflection.AssemblyVersion("1.0.0")]

namespace BladeBoss
{
    // A PawnIO module: a small program signed by the author of the driver. The driver runs nothing else.
    sealed class Module : IDisposable
    {
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] input, int inputSize, byte[] output, int outputSize, out int got, IntPtr overlapped);
        const uint Load = 0xA1B22084, Run = 0xA1B22104;
        readonly SafeFileHandle h;
        public int Error; // of the last call

        public Module(string file)
        {
            h = CreateFile(@"\\?\GLOBALROOT\Device\PawnIO", 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (h.IsInvalid) throw new IOException("the PawnIO driver does not open, error " + Marshal.GetLastWin32Error());
            byte[] code = File.ReadAllBytes(file); int got;
            if (DeviceIoControl(h, Load, code, code.Length, null, 0, out got, IntPtr.Zero)) return;
            Error = Marshal.GetLastWin32Error(); h.Dispose();
            throw new IOException(Path.GetFileName(file) + " does not fit this laptop, error " + Error);
        }

        public long[] Call(string name, int answers, params long[] arguments) // null: it did not work
        {
            byte[] input = new byte[32 + arguments.Length * 8], output = new byte[answers * 8]; int got;
            Encoding.ASCII.GetBytes(name, 0, name.Length, input, 0);
            Buffer.BlockCopy(arguments, 0, input, 32, arguments.Length * 8);
            Error = DeviceIoControl(h, Run, input, input.Length, output, output.Length, out got, IntPtr.Zero) ? 0 : Marshal.GetLastWin32Error();
            if (Error != 0) return null;
            long[] r = new long[answers]; Buffer.BlockCopy(output, 0, r, 0, output.Length);
            return r;
        }

        public void Dispose() { h.Dispose(); }
    }

    // A DDR5 stick carries a chip with a thermometer, SPD5118. It answers on the SMBus at 0x50...0x57, every slot has its own address.
    sealed class SmBus : IDisposable
    {
        // The newer module talks to the controller through memory, the older one through ports. Which one works depends on the laptop.
        public static readonly string[] Files = { "SmbusI801.bin", "SmbusI801-ports.bin" };
        const string Turn = @"Global\Access_SMBUS.HTP.Method"; // HWMonitor, CPU-Z and other programs wait for the same one
        const int Read = 1, Word = 3, Spd5118 = 0x1851;
        public const int Kind = 0, Temperature = 0x31; // registers
        readonly Module m; readonly Mutex turn;
        public readonly List<int> Sticks = new List<int>();
        public int Error { get { return m.Error; } }

        public SmBus(string file)
        {
            m = new Module(file);
            MutexSecurity s = new MutexSecurity(); bool fresh;
            s.AddAccessRule(new MutexAccessRule(new SecurityIdentifier(WellKnownSidType.WorldSid, null), MutexRights.FullControl, AccessControlType.Allow));
            try { turn = new Mutex(false, Turn, out fresh, s); }
            catch (UnauthorizedAccessException) { turn = Mutex.OpenExisting(Turn, MutexRights.Synchronize | MutexRights.Modify); }
            for (int a = 0x50; a < 0x58; a++) if (Ask(a, Kind) == Spd5118) Sticks.Add(a);
        }

        public int Ask(int address, int register) // two bytes, -1: no answer
        {
            bool mine;
            try { mine = turn.WaitOne(1000); } catch (AbandonedMutexException) { mine = true; }
            if (!mine) return -1;
            try { long[] r = m.Call("ioctl_smbus_xfer", 1, address, Read, register, Word); return r == null ? -1 : (int)(r[0] & 0xFFFF); }
            finally { turn.ReleaseMutex(); }
        }

        public void Dispose() { m.Dispose(); turn.Dispose(); }
    }

    static class Reader
    {
        const int Every = 2000, Again = 30000, Patience = 5; // ms, ms, readings in a row

        static int Main(string[] a)
        {
            string home = AppDomain.CurrentDomain.BaseDirectory;
            if (a.Length == 2 && a[0] == "probe") { File.WriteAllText(a[1], Probe(home)); return 0; }
            for (int failed = 0; failed < 10; failed++)
            {
                string problem;
                try { Work(home); failed = 0; problem = "the readings stopped"; } catch (Exception e) { problem = e.Message; }
                try { File.WriteAllText(Path.Combine(home, "last-problem.txt"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + problem); } catch (Exception) { }
                Thread.Sleep(Again); // the driver was not ready yet, or the laptop has just woken up
            }
            return 1;
        }

        static void Work(string home) // returns when nothing answers any more
        {
            string problem = ""; Module pch = null; SmBus bus = null;
            try
            {
                try { pch = new Module(Path.Combine(home, "IntelPCHThermal.bin")); } catch (Exception e) { problem = e.Message; }
                foreach (string file in SmBus.Files)
                {
                    try { bus = new SmBus(Path.Combine(home, file)); } catch (Exception e) { problem += "; " + e.Message; continue; }
                    if (bus.Sticks.Count > 0) break;
                    problem += "; " + file + " sees no DDR5 sticks"; bus.Dispose(); bus = null;
                }
                if (pch == null && bus == null) throw new IOException(problem);

                int n = bus == null ? 0 : bus.Sticks.Count; int[] now = new int[n + 1], missed = new int[n + 1]; // 0: the chipset
                using (MemoryMappedFile board = Board.Create())
                    for (int empty = 0; empty < Patience; Thread.Sleep(Every))
                    {
                        bool any = false;
                        for (int i = 0; i <= n; i++)
                        {
                            int t = i == 0 ? Chipset(pch) : Board.Stick(bus.Ask(bus.Sticks[i - 1], SmBus.Temperature));
                            if (t > 0) { now[i] = t; missed[i] = 0; any = true; } else if (++missed[i] >= Patience) now[i] = -1; // one missed answer is not worth a gap in the window
                        }
                        empty = any ? 0 : empty + 1;
                        if (!any) continue;
                        int[] sticks = new int[n]; Array.Copy(now, 1, sticks, 0, n);
                        Board.Write(board, now[0] == 0 ? -1 : now[0], sticks);
                    }
            }
            finally { if (pch != null) pch.Dispose(); if (bus != null) bus.Dispose(); }
        }

        static int Chipset(Module pch)
        {
            long[] r = pch == null ? null : pch.Call("ioctl_read_raw", 2);
            return r == null ? -1 : Board.Chipset(r[0], r[1]);
        }

        static string Probe(string home)
        {
            StringBuilder s = new StringBuilder();
            foreach (string file in SmBus.Files)
                try
                {
                    using (SmBus b = new SmBus(Path.Combine(home, file)))
                        for (int a = 0x50; a < 0x58; a++)
                        {
                            Stopwatch w = Stopwatch.StartNew(); int kind = b.Ask(a, SmBus.Kind), raw = b.Ask(a, SmBus.Temperature);
                            s.AppendFormat("{0} {1:X2}: kind {2:X4}, temperature {3:X4} = {4} C, {5:0.0} ms, error {6}\r\n", file, a, kind & 0xFFFF, raw & 0xFFFF, Board.Stick(raw), w.Elapsed.TotalMilliseconds, b.Error);
                        }
                }
                catch (Exception e) { s.AppendLine(e.Message); }
            try
            {
                using (Module p = new Module(Path.Combine(home, "IntelPCHThermal.bin")))
                {
                    long[] id = p.Call("ioctl_identity", 5), r = p.Call("ioctl_read_raw", 2);
                    s.AppendFormat("chipset {0:X8}, route {1}, raw {2:X8} = {3} C\r\n", id == null ? 0 : id[1], r == null ? 0 : r[1], r == null ? 0 : r[0], Chipset(p));
                }
            }
            catch (Exception e) { s.AppendLine(e.Message); }
            return s.ToString();
        }
    }
}
