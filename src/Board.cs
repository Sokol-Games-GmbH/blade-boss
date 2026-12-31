// The numbers that blade-sensors.exe (admin rights) hands over to the window (no admin rights): a small piece of shared memory.
using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Security.AccessControl;
using System.Security.Principal;

namespace BladeBoss
{
    static class Board
    {
        const string Name = @"Local\BladeBoss.Sensors";
        const int Cells = 16, Old = 30000; // ms: older numbers are not shown

        // Cells: 0 the time of the reading (Environment.TickCount), 1 the chipset, 2 how many memory sticks, 3... the sticks. Degrees C, -1: no reading.
        public static MemoryMappedFile Create()
        {
            MemoryMappedFileSecurity s = new MemoryMappedFileSecurity();
            s.AddAccessRule(new AccessRule<MemoryMappedFileRights>(WindowsIdentity.GetCurrent().User, MemoryMappedFileRights.Read, AccessControlType.Allow)); // the window runs as the same user
            s.AddAccessRule(new AccessRule<MemoryMappedFileRights>(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), MemoryMappedFileRights.FullControl, AccessControlType.Allow));
            return MemoryMappedFile.CreateNew(Name, Cells * 4, MemoryMappedFileAccess.ReadWrite, MemoryMappedFileOptions.None, s, HandleInheritability.None);
        }

        public static void Write(MemoryMappedFile m, int chipset, int[] sticks)
        {
            int[] all = new int[Cells]; all[0] = Environment.TickCount; all[1] = chipset; all[2] = Math.Min(sticks.Length, Cells - 3);
            Array.Copy(sticks, 0, all, 3, all[2]);
            using (MemoryMappedViewAccessor v = m.CreateViewAccessor()) v.WriteArray(0, all, 0, Cells);
        }

        public static int[] Read() // {chipset, stick, stick...}, null: blade-sensors is not installed or does not run
        {
            try
            {
                int[] all = new int[Cells];
                using (MemoryMappedFile m = MemoryMappedFile.OpenExisting(Name, MemoryMappedFileRights.Read))
                using (MemoryMappedViewAccessor v = m.CreateViewAccessor(0, Cells * 4, MemoryMappedFileAccess.Read)) v.ReadArray(0, all, 0, Cells);
                return Parse(all, Environment.TickCount);
            }
            catch (Exception) { return null; }
        }

        public static int[] Parse(int[] all, int now)
        {
            int age = unchecked(now - all[0]);
            if (age < 0 || age > Old || all[2] < 0 || all[2] > Cells - 3) return null;
            int[] r = new int[all[2] + 1]; r[0] = all[1]; Array.Copy(all, 3, r, 1, all[2]);
            return r;
        }

        public static int Stick(int word) // register 0x31 of the SPD5118 chip: 11 bits with a sign, a quarter of a degree each
        {
            int t = word >> 2 & 0x7FF; if (t > 0x3FF) t -= 0x800;
            return word < 0 ? -1 : Sane((int)Math.Round(t / 4.0, MidpointRounding.AwayFromZero));
        }

        public static int Chipset(long raw, long route) // route 1: older chipsets, half degrees from -50; route 2: whole degrees, bit 9 says that the number is valid
        {
            int t = (int)(raw & 0x1FF);
            if (t == 0 || t == 0x1FF) return -1;
            return route == 1 ? Sane(t / 2 - 50) : (raw & 0x200) != 0 ? Sane(t) : -1;
        }

        static int Sane(int t) { return t > 0 && t < 150 ? t : -1; }
    }
}
