# NVIDIA driver, global "Power management mode". Usage: gpu-power-mode.ps1 [show|default|max]
# default = remove the override (factory value), max = "Prefer maximum performance".
param([string]$Do = 'show')
[Console]::OutputEncoding = [Text.Encoding]::UTF8
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class Drs {
 const uint Id = 0x1057EB71; const int Size = 12320;
 [DllImport("nvapi64.dll", EntryPoint="nvapi_QueryInterface", CallingConvention=CallingConvention.Cdecl)] static extern IntPtr Q(uint id);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int F0();
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int F1(out IntPtr a);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int F2(IntPtr a);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int F3(IntPtr a, out IntPtr b);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FGet(IntPtr s, IntPtr p, uint id, byte[] d, ref uint x);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FSet(IntPtr s, IntPtr p, byte[] d, uint x, uint y);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FDef(IntPtr s, IntPtr p, uint id);
 static T G<T>(uint id) { IntPtr f = Q(id); if (f == IntPtr.Zero) throw new Exception("no function " + id.ToString("X")); return (T)(object)Marshal.GetDelegateForFunctionPointer(f, typeof(T)); }
 static void Ok(string n, int rc) { if (rc != 0) throw new Exception(n + " rc=" + rc); }
 public static string Run(string what) {
  Ok("init", G<F0>(0x0150E828)());
  IntPtr s, p; Ok("session", G<F1>(0x0694D52E)(out s));
  try {
   Ok("load", G<F2>(0x375DBD6B)(s)); Ok("profile", G<F3>(0x617BFF9F)(s, out p));
   if (what == "default") { Ok("restore", G<FDef>(0x53F0381E)(s, p, Id)); Ok("save", G<F2>(0xFCBC7E14)(s)); }
   if (what == "max") {
    byte[] d = new byte[Size]; BitConverter.GetBytes(Size | (1 << 16)).CopyTo(d, 0); BitConverter.GetBytes(Id).CopyTo(d, 4100); BitConverter.GetBytes(1).CopyTo(d, 8220);
    Ok("set", G<FSet>(0x577DD202)(s, p, d, 0, 0)); Ok("save", G<F2>(0xFCBC7E14)(s));
   }
   byte[] r = new byte[Size]; BitConverter.GetBytes(Size | (1 << 16)).CopyTo(r, 0); uint x = 0;
   int rc = G<FGet>(0x73BF8338)(s, p, Id, r, ref x);
   return rc == -160 ? "no override (factory default)" : "rc=" + rc + " value=" + BitConverter.ToUInt32(r, 8220) + " (0 adaptive, 1 maximum, 5 optimal) predefined=" + BitConverter.ToUInt32(r, 4112) + "/" + BitConverter.ToUInt32(r, 4116);
  } finally { G<F2>(0xDAD9CFF8)(s); }
 }
}
'@
try { [Drs]::Run($Do) } catch { "FAILED: $($_.Exception.InnerException.Message)"; exit 1 }
