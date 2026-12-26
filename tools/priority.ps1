# Same load with different priority / QoS set from outside, on the current plan. Two rounds.
$ErrorActionPreference = 'Stop'
Add-Type -Namespace W -Name N -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError=true)]
public static extern bool SetProcessInformation(System.IntPtr h, int c, int[] d, int n);
'@
$exe = Join-Path $PSScriptRoot '../bin/blade-cli.exe'
foreach ($round in 1, 2) {
    foreach ($c in 'BelowNormal/auto', 'Normal/auto', 'BelowNormal/high', 'Normal/high') {
        $prio, $qos = $c.Split('/')
        $i = New-Object Diagnostics.ProcessStartInfo($exe, 'burn 10'); $i.UseShellExecute = $false; $i.RedirectStandardOutput = $true
        $p = [Diagnostics.Process]::Start($i); $p.PriorityClass = $prio
        $ok = ''
        if ($qos -eq 'high') { $ok = [W.N]::SetProcessInformation($p.Handle, 4, [int[]](1, 1, 0), 12) }
        $out = $p.StandardOutput.ReadToEnd(); $p.WaitForExit()
        '{0} {1,-18} {2} {3}' -f $round, $c, $ok, $out.Trim()
        Start-Sleep 5
    }
}
