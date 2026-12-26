param([int]$Samples = 10)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$paths = '\Processor Information(_Total)\% Processor Performance',
         '\Processor Information(_Total)\% Processor Utility',
         '\Energy Meter(*)\Power',
         '\Thermal Zone Information(*)\Temperature'
$acc = @{}
foreach ($p in $paths) { try { $null = Get-Counter $p -ErrorAction Stop } catch { "no counter: $p"; $paths = $paths | Where-Object { $_ -ne $p } } }
foreach ($set in (Get-Counter $paths -SampleInterval 2 -MaxSamples $Samples -ErrorAction SilentlyContinue)) {
    foreach ($s in $set.CounterSamples) {
        $k = $s.Path.Substring($s.Path.IndexOf('\', 2))
        if (-not $acc.ContainsKey($k)) { $acc[$k] = New-Object System.Collections.ArrayList }
        [void]$acc[$k].Add($s.CookedValue)
    }
}
foreach ($k in ($acc.Keys | Sort-Object)) {
    $m = $acc[$k] | Measure-Object -Average -Minimum -Maximum
    '{0}: avg {1:n1} min {2:n1} max {3:n1}' -f $k, $m.Average, $m.Minimum, $m.Maximum
}
