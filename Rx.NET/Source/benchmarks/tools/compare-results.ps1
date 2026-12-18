<#
.SYNOPSIS
Compares two benchmark result sets (BenchmarkDotNet full-JSON exports) and reports
regressions and improvements.

.DESCRIPTION
Matches benchmarks across the two folders by type, method and parameter values, for example
'SelectBenchmarks.Select(N: 1000)'. The namespace is not part of the match, and neither is the job,
apart from its runtime: two captures made with different launch, warmup or iteration counts still
match. When either capture holds several runtimes (from '--runtimes'), rows match only on the same
runtime and the report names it ('SelectBenchmarks.Select(N: 1000) @ .NET 10.0'); a job with no
runtime of its own counts as the host runtime. Two single-runtime captures match by name even when
their runtimes differ, with a warning. Rows that match nothing are listed in the report and printed.

Each match is classified on mean time:

  - Unchanged    : |ratio - 1| <= threshold, or the two confidence intervals overlap
  - Regression   : candidate slower beyond the threshold and outside the noise
  - Improvement  : candidate faster beyond the threshold and outside the noise

BenchmarkDotNet leaves the confidence interval empty when a case has too few measurements, for example
with --job Dry or a single iteration. A row with no interval on either side is classified on the
threshold alone, and is marked "missing" in the CI column of the report, with a count in the summary.

The confidence intervals are BenchmarkDotNet's. With the default single launch they describe the noise
within one process only, not the variance between processes, so two captures of one commit can differ by
more than the intervals suggest. Capture both sides with -ExtraArgs @('--launchCount','3') (see
capture-baseline.ps1), and treat the timing classification as advisory.

Allocation changes (BytesAllocatedPerOperation) are reported separately, as increases and decreases.
Allocations are near-deterministic, so a change there is signal even when timing is noisy. Rows that
use the thread pool, timers or Task.Yield vary by a few bytes from run to run, so a change is reported
only when it is larger than both -AllocToleranceBytes (default 4) and -AllocTolerancePercent (default
0.5) of the baseline. Allocation is checked even for rows whose timing is not comparable.

The exit code is 0 by default. -FailOnRegression makes it 1 when any row is a timing regression, and
-FailOnAllocIncrease makes it 1 when any row is an allocation increase; the report is written either way.
A gate with nothing to check does not pass: the exit code is also 1 when -FailOnRegression finds no row whose
time can be compared, or -FailOnAllocIncrease finds no row with an allocation figure on both sides.

Each folder must be a capture that capture-baseline.ps1 completed: a folder whose environment.json
status is "running" or "failed" is refused, unless -AllowIncomplete is passed. A folder without
environment.json (not made by capture-baseline.ps1) gives a warning. So do two captures whose machine
name (from environment.json) or host processor, core counts, architecture, OS or runtime version (from
the reports' HostEnvironmentInfo) differ.

Writes a markdown report (worst regression first) and prints a summary.

.EXAMPLE
tools\compare-results.ps1 -Baseline baselines\2026-07-01-abc1234 -Candidate baselines\2026-07-02-def5678

.EXAMPLE
tools\compare-results.ps1 -Baseline old -Candidate new -ThresholdPercent 5 -OutFile compare.md

.EXAMPLE
tools\compare-results.ps1 -Baseline old -Candidate new -FailOnAllocIncrease
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Baseline,
    [Parameter(Mandatory)] [string] $Candidate,
    [double] $ThresholdPercent = 2.0,
    [string] $OutFile,
    [double] $AllocToleranceBytes = 4,
    [double] $AllocTolerancePercent = 0.5,
    [switch] $AllowIncomplete,
    # Exit with code 1 when any row is classified as a timing regression, or when no row's time can be compared.
    [switch] $FailOnRegression,
    # Exit with code 1 when any row allocates more than the allocation tolerance allows, or when no row's
    # allocation can be compared.
    [switch] $FailOnAllocIncrease
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$inv = [System.Globalization.CultureInfo]::InvariantCulture

# Reads a JSON number that may be absent. BenchmarkDotNet writes "" for an interval it could not compute,
# and [double]"" would be 0, so empty, null and NaN all become $null.
function ConvertTo-OptionalDouble([object] $value) {
    if ($null -eq $value) { return $null }
    if ($value -is [string]) {
        if ([string]::IsNullOrWhiteSpace($value)) { return $null }
        $parsed = 0.0
        if (-not [double]::TryParse($value, [System.Globalization.NumberStyles]::Float, $inv, [ref]$parsed)) { return $null }
        $value = $parsed
    }
    $number = [double]$value
    if ([double]::IsNaN($number)) { return $null }
    return $number
}

# Reduces a runtime description to the part that identifies it for matching. A job made by '--runtimes'
# names '.NET 10.0'; the host reports '.NET 10.0.16 (10.0.16, 10.0.1626.57010)'. Both become '.NET 10.0'.
# Only one .NET Framework can be installed, so every .NET Framework version becomes '.NET Framework'.
function ConvertTo-RuntimeName([string] $runtime) {
    if (-not $runtime) { return $null }
    $runtime = $runtime.Trim()
    if ($runtime -match '^\.NET Framework\b') { return '.NET Framework' }
    if ($runtime -match '^(?<name>\.NET( Core)? \d+\.\d+)') { return $Matches['name'] }
    return $runtime
}

function Load-Results([string] $folder) {
    if (-not (Test-Path $folder)) { throw "Folder not found: $folder" }

    # What the capture ran on: the machine name from environment.json, and the hardware, OS and runtime that
    # BenchmarkDotNet records in each report's HostEnvironmentInfo (taken from the first report).
    $machine = [ordered]@{ Machine = $null }

    $environmentFile = Join-Path $folder 'environment.json'
    if (Test-Path $environmentFile) {
        $environment = Get-Content $environmentFile -Raw | ConvertFrom-Json
        if ($environment.PSObject.Properties['machine']) { $machine.Machine = $environment.machine }
        # Captures made before the status field existed have no status; they are treated as complete.
        if ($environment.PSObject.Properties['status'] -and $environment.status -ne 'complete') {
            $why = if ($environment.PSObject.Properties['failure']) { ": $($environment.failure)" } else { '' }
            if (-not $AllowIncomplete) {
                throw "$folder is a capture with status '$($environment.status)'$why. Its results are partial. Capture it again, or pass -AllowIncomplete."
            }

            Write-Warning "$folder has status '$($environment.status)'$why; using its partial results (-AllowIncomplete)."
            if ($environment.PSObject.Properties['failedCases'] -and @($environment.failedCases).Count -gt 0) {
                $failedCases = @($environment.failedCases)
                $listed = ($failedCases | Select-Object -First 10) -join '; '
                $more = if ($failedCases.Count -gt 10) { " and $($failedCases.Count - 10) more" } else { '' }
                Write-Warning "$($failedCases.Count) case(s) in $folder produced no statistics and are missing from the comparison: $listed$more. Full list: $(Join-Path $folder 'failed-cases.txt')."
            }
        }
    }
    else {
        Write-Warning "$folder has no environment.json, so it was not made by capture-baseline.ps1. Check that its runs are comparable."
    }

    $files = Get-ChildItem -Path $folder -Recurse -Filter '*-report-full.json'
    if (-not $files) { throw "No *-report-full.json files under $folder" }

    $rows = [System.Collections.Generic.List[object]]::new()
    foreach ($file in $files) {
        $doc = Get-Content $file.FullName -Raw | ConvertFrom-Json
        if ($machine.Count -eq 1 -and $doc.PSObject.Properties['HostEnvironmentInfo'] -and $null -ne $doc.HostEnvironmentInfo) {
            foreach ($name in 'ProcessorName', 'PhysicalCoreCount', 'LogicalCoreCount', 'Architecture', 'OsVersion', 'RuntimeVersion') {
                $machine[$name] = if ($doc.HostEnvironmentInfo.PSObject.Properties[$name]) { $doc.HostEnvironmentInfo.$name } else { $null }
            }
        }

        $hostRuntime = $null
        if ($doc.PSObject.Properties['HostEnvironmentInfo'] -and $doc.HostEnvironmentInfo.PSObject.Properties['RuntimeVersion']) {
            $hostRuntime = ConvertTo-RuntimeName $doc.HostEnvironmentInfo.RuntimeVersion
        }

        foreach ($b in $doc.Benchmarks) {
            $n = $null
            if ($b.Parameters) {
                # BDN joins multiple parameters with '&' (e.g. 'Density=Boundary&N=100')
                foreach ($pair in ($b.Parameters -split '[&,]\s*')) {
                    $kv = $pair -split '=', 2
                    if ($kv.Length -eq 2 -and $kv[0].Trim() -eq 'N') {
                        $parsed = 0L
                        if ([long]::TryParse($kv[1].Trim(), [ref]$parsed)) { $n = $parsed }
                    }
                }
            }

            $stats = $b.Statistics
            if ($null -eq $stats) { continue }   # failed/skipped case

            $allocated = $null
            if ($b.PSObject.Properties['Memory'] -and $null -ne $b.Memory) {
                $allocated = $b.Memory.BytesAllocatedPerOperation
            }

            # The name is FullName without the namespace: 'Type.Method(params)'. Moving a class to
            # another namespace or folder therefore does not break matching.
            $fullName = [string]$b.FullName
            $name = $fullName
            if ($b.PSObject.Properties['Namespace'] -and $b.Namespace -and $name.StartsWith("$($b.Namespace).", [StringComparison]::Ordinal)) {
                $name = $name.Substring(([string]$b.Namespace).Length + 1)
            }

            # Of the job, only the runtime takes part in matching. The rest of the job (launch, warmup
            # and iteration counts, run strategy, the random 'Job-XXXXXX' id) describes how a case was
            # measured, not what was measured. A job made by '--runtimes' names its runtime in
            # DisplayInfo ('Type.Method: <job>(Runtime=.NET 10.0, ...) [params]'); any other job runs on
            # the host runtime. The job settings, without the random id, are kept for the rare rows that
            # would otherwise share a key (see ConvertTo-ResultMaps).
            $runtime = $hostRuntime
            $jobSettings = ''
            if ($b.PSObject.Properties['DisplayInfo'] -and $b.DisplayInfo -match '^[^:]+:\s*(?<job>.+?)(\s*\[[^\]]*\])?$') {
                $job = $Matches['job']
                $jobSettings = ($job -replace '^Job-[A-Z0-9]+', '').Trim()
                if ($job -match 'Runtime=(?<runtime>[^,)]+)') {
                    $runtime = ConvertTo-RuntimeName $Matches['runtime']
                }
            }

            $ciLower = $null
            $ciUpper = $null
            if ($stats.PSObject.Properties['ConfidenceInterval'] -and $null -ne $stats.ConfidenceInterval) {
                $ciLower = ConvertTo-OptionalDouble $stats.ConfidenceInterval.Lower
                $ciUpper = ConvertTo-OptionalDouble $stats.ConfidenceInterval.Upper
            }

            $rows.Add([pscustomobject]@{
                Name      = $name
                Qualified = $fullName
                Runtime   = $runtime
                Job       = $jobSettings
                Mean      = ConvertTo-OptionalDouble $stats.Mean
                CiLower   = $ciLower
                CiUpper   = $ciUpper
                Allocated = $allocated
                N         = $n
            })
        }
    }

    return [pscustomobject]@{ Rows = $rows; Machine = $machine }
}

# Builds the two lookups used for matching. The key is 'Type.Method(params)', plus ' @ <runtime>' when either
# capture holds more than one runtime. A key that two rows of one capture would share (two classes with one
# name in different namespaces, or a class with its own [SimpleJob] also run with '--job Short') is
# replaced, in both captures, by the full name with the namespace plus the job settings. The same rule
# applies on both sides, so those rows still match each other.
function ConvertTo-ResultMaps([object[]] $baseRows, [object[]] $candRows, [bool] $withRuntime) {
    $sides = @(
        @{ Rows = $baseRows; Folder = $Baseline },
        @{ Rows = $candRows; Folder = $Candidate })

    $collisions = @{}
    foreach ($side in $sides) {
        $seen = @{}
        foreach ($row in $side.Rows) {
            $key = if ($withRuntime) { '{0} @ {1}' -f $row.Name, $row.Runtime } else { $row.Name }
            $row | Add-Member -NotePropertyName FullName -NotePropertyValue $key -Force
            if ($seen.ContainsKey($key)) { $collisions[$key] = $true } else { $seen[$key] = $true }
        }
    }

    $maps = foreach ($side in $sides) {
        $map = @{}
        foreach ($row in $side.Rows) {
            $key = $row.FullName
            if ($collisions.ContainsKey($key)) {
                $key = if ($withRuntime) { '{0} @ {1}' -f $row.Qualified, $row.Runtime } else { $row.Qualified }
                if ($row.Job) { $key = '{0} [{1}]' -f $key, $row.Job }
                $row.FullName = $key
            }

            if ($map.ContainsKey($key)) {
                Write-Warning "Duplicate benchmark key '$key' in $($side.Folder); keeping the last result."
            }
            $map[$key] = $row
        }
        , $map
    }

    return , @($maps)
}

function Format-Num([object] $value, [string] $format = 'N1') {
    if ($null -eq $value) { return '-' }
    return ([double]$value).ToString($format, $inv)
}

$baseLoad = Load-Results $Baseline
$candLoad = Load-Results $Candidate
$baseRows = $baseLoad.Rows
$candRows = $candLoad.Rows

# Timings from two machines, or from one machine whose hardware or OS changed, are not an A/B comparison.
# A field missing on either side (an older capture) is not reported as a difference.
$machineDifferences = [System.Collections.Generic.List[string]]::new()
foreach ($name in $baseLoad.Machine.Keys) {
    $baseValue = $baseLoad.Machine[$name]
    $candValue = if ($candLoad.Machine.Contains($name)) { $candLoad.Machine[$name] } else { $null }
    if ($null -ne $baseValue -and $null -ne $candValue -and "$baseValue" -ne "$candValue") {
        $machineDifferences.Add("$name '$baseValue' vs '$candValue'")
    }
}
if ($machineDifferences.Count -gt 0) {
    Write-Warning "The captures come from different machines or environments: $($machineDifferences -join '; '). Timing differences include the environment, not only the code."
}
$baseRuntimes = @($baseRows | ForEach-Object { $_.Runtime } | Sort-Object -Unique)
$candRuntimes = @($candRows | ForEach-Object { $_.Runtime } | Sort-Object -Unique)

# Two single-runtime captures match by name alone, so that one runtime can be compared with another
# (for example a net10.0 capture against a net11.0 capture). When either capture holds several runtimes,
# rows match only on the same runtime.
$matchOnRuntime = ($baseRuntimes.Count -gt 1) -or ($candRuntimes.Count -gt 1)
if (-not $matchOnRuntime -and ($baseRuntimes -join ',') -ne ($candRuntimes -join ',')) {
    Write-Warning "The captures ran on different runtimes: baseline $($baseRuntimes -join ', '), candidate $($candRuntimes -join ', '). The comparison includes the runtime difference."
}

$maps = ConvertTo-ResultMaps $baseRows $candRows $matchOnRuntime
$baseMap = $maps[0]
$candMap = $maps[1]
$threshold = $ThresholdPercent / 100.0

$regressions = [System.Collections.Generic.List[object]]::new()
$improvements = [System.Collections.Generic.List[object]]::new()
$unchanged = [System.Collections.Generic.List[object]]::new()
$allocIncreases = [System.Collections.Generic.List[object]]::new()
$allocDecreases = [System.Collections.Generic.List[object]]::new()
# Matched rows where either Mean is missing, or the baseline Mean is not positive: no ratio can be computed, so they are listed apart.
$notComparable = [System.Collections.Generic.List[string]]::new()
# Matched rows where either side has no confidence interval, so the threshold alone classified them.
$noInterval = 0
# Matched rows with an allocation figure on both sides.
$allocCompared = 0

foreach ($name in ($baseMap.Keys | Where-Object { $candMap.ContainsKey($_) })) {
    $b = $baseMap[$name]
    $c = $candMap[$name]
    $timeComparable = -not ($null -eq $b.Mean -or $null -eq $c.Mean -or $b.Mean -le 0)
    $ratio = if ($timeComparable) { $c.Mean / $b.Mean } else { $null }

    # With no interval on one side there is no noise check: the threshold alone decides.
    $hasInterval = ($null -ne $b.CiLower) -and ($null -ne $b.CiUpper) -and ($null -ne $c.CiLower) -and ($null -ne $c.CiUpper)
    $ciOverlap = $hasInterval -and ($c.CiLower -le $b.CiUpper) -and ($b.CiLower -le $c.CiUpper)

    $row = [pscustomobject]@{
        FullName      = $name
        BaseMean      = $b.Mean
        CandMean      = $c.Mean
        Ratio         = $ratio
        WithinNoise   = $ciOverlap
        Interval      = if (-not $hasInterval) { 'missing' } elseif ($ciOverlap) { 'overlap' } else { 'separate' }
        BaseAllocated = $b.Allocated
        CandAllocated = $c.Allocated
        N             = $c.N
    }

    # Allocation does not depend on the timing, so it is checked for every matched row, including those
    # whose time cannot be compared.
    if ($null -ne $b.Allocated -and $null -ne $c.Allocated) {
        $allocCompared++
        $allocDelta = [double]$c.Allocated - [double]$b.Allocated
        $allocLimit = [math]::Max($AllocToleranceBytes, [double]$b.Allocated * $AllocTolerancePercent / 100.0)
        if ($allocDelta -gt $allocLimit) {
            $allocIncreases.Add($row)
        }
        elseif (-$allocDelta -gt $allocLimit) {
            $allocDecreases.Add($row)
        }
    }

    if (-not $timeComparable) {
        $notComparable.Add($name)
        continue
    }

    if (-not $hasInterval) { $noInterval++ }

    # The small allowance keeps a change of exactly the threshold unchanged: 102 / 100 - 1 is slightly more than
    # 0.02 in floating point.
    if ([math]::Abs($ratio - 1) -le ($threshold + 1e-9) -or $ciOverlap) {
        $unchanged.Add($row)
    }
    elseif ($ratio -gt 1) {
        $regressions.Add($row)
    }
    else {
        $improvements.Add($row)
    }
}

$onlyBase = @($baseMap.Keys | Where-Object { -not $candMap.ContainsKey($_) } | Sort-Object)
$onlyCand = @($candMap.Keys | Where-Object { -not $baseMap.ContainsKey($_) } | Sort-Object)

function ConvertTo-MarkdownTable([object[]] $rows) {
    $lines = [System.Collections.Generic.List[string]]::new()
    $lines.Add('| Benchmark | Base Mean (ns) | Cand Mean (ns) | Ratio | CI | ns/N (cand) | Base B/op | Cand B/op |')
    $lines.Add('|---|---:|---:|---:|---|---:|---:|---:|')
    foreach ($r in $rows) {
        $perElement = if ($null -ne $r.N -and $r.N -gt 0) { Format-Num ($r.CandMean / $r.N) 'N2' } else { '-' }
        $lines.Add(('| {0} | {1} | {2} | {3} | {4} | {5} | {6} | {7} |' -f
            $r.FullName,
            (Format-Num $r.BaseMean),
            (Format-Num $r.CandMean),
            (Format-Num $r.Ratio 'N3'),
            $r.Interval,
            $perElement,
            (Format-Num $r.BaseAllocated 'N0'),
            (Format-Num $r.CandAllocated 'N0')))
    }
    return $lines
}

$report = [System.Collections.Generic.List[string]]::new()
$report.Add('# Benchmark comparison')
$report.Add('')
$report.Add("- **Baseline:** $Baseline")
$report.Add("- **Candidate:** $Candidate")
if ($machineDifferences.Count -gt 0) {
    $report.Add("- **Different environments:** $($machineDifferences -join '; ')")
}
$report.Add("- **Runtimes:** baseline $($baseRuntimes -join ', '); candidate $($candRuntimes -join ', ')$(if ($matchOnRuntime) { ' (rows match on runtime)' })")
$report.Add("- **Threshold:** $ThresholdPercent% (plus confidence-interval overlap check)")
$report.Add("- **Allocation tolerance:** more than $AllocToleranceBytes B and more than $AllocTolerancePercent% of the baseline")
$report.Add("- Matched: $($regressions.Count + $improvements.Count + $unchanged.Count + $notComparable.Count), regressions: $($regressions.Count), improvements: $($improvements.Count), unchanged: $($unchanged.Count), not comparable: $($notComparable.Count)")
if ($noInterval -gt 0) {
    $report.Add("- **No confidence interval:** $noInterval matched row(s) have no interval on one or both sides (CI column 'missing'), so the threshold alone classified them. BenchmarkDotNet computes no interval for --job Dry or a single iteration.")
}
$report.Add('')

$report.Add("## Regressions ($($regressions.Count))")
$report.Add('')
if ($regressions.Count -gt 0) {
    $report.AddRange([string[]](ConvertTo-MarkdownTable ($regressions | Sort-Object Ratio -Descending)))
} else { $report.Add('None.') }
$report.Add('')

$report.Add("## Improvements ($($improvements.Count))")
$report.Add('')
if ($improvements.Count -gt 0) {
    $report.AddRange([string[]](ConvertTo-MarkdownTable ($improvements | Sort-Object Ratio)))
} else { $report.Add('None.') }
$report.Add('')

$report.Add("## Allocation increases ($($allocIncreases.Count))")
$report.Add('')
if ($allocIncreases.Count -gt 0) {
    $report.AddRange([string[]](ConvertTo-MarkdownTable ($allocIncreases | Sort-Object { [double]$_.CandAllocated - [double]$_.BaseAllocated } -Descending)))
} else { $report.Add('None.') }
$report.Add('')

$report.Add("## Allocation decreases ($($allocDecreases.Count))")
$report.Add('')
if ($allocDecreases.Count -gt 0) {
    $report.AddRange([string[]](ConvertTo-MarkdownTable ($allocDecreases | Sort-Object { [double]$_.CandAllocated - [double]$_.BaseAllocated })))
} else { $report.Add('None.') }
$report.Add('')

if ($notComparable.Count -gt 0) {
    $report.Add("## Not comparable ($($notComparable.Count))")
    $report.Add('')
    $report.Add('One Mean of these rows is missing, or the baseline Mean is not positive, so no ratio is computed. Their allocations are still checked.')
    $report.Add('')
    foreach ($name in ($notComparable | Sort-Object)) { $report.Add("- $name") }
    $report.Add('')
}
if ($onlyBase.Count -gt 0) {
    $report.Add("## Only in baseline ($($onlyBase.Count))")
    $report.Add('')
    foreach ($name in $onlyBase) { $report.Add("- $name") }
    $report.Add('')
}
if ($onlyCand.Count -gt 0) {
    $report.Add("## Only in candidate ($($onlyCand.Count))")
    $report.Add('')
    foreach ($name in $onlyCand) { $report.Add("- $name") }
    $report.Add('')
}

if (-not $OutFile) {
    $baseName = Split-Path -Leaf ($Baseline.TrimEnd('\', '/'))
    $OutFile = Join-Path $Candidate "compare-vs-$baseName.md"
}
$report | Out-File -FilePath $OutFile -Encoding utf8

Write-Host ("Matched {0} benchmarks: {1} regressions, {2} improvements, {3} unchanged, {4} not comparable; {5} allocation increases, {6} allocation decreases; {7} only-in-baseline, {8} only-in-candidate." -f
    ($regressions.Count + $improvements.Count + $unchanged.Count + $notComparable.Count),
    $regressions.Count, $improvements.Count, $unchanged.Count, $notComparable.Count,
    $allocIncreases.Count, $allocDecreases.Count, $onlyBase.Count, $onlyCand.Count)
if ($regressions.Count + $improvements.Count + $unchanged.Count + $notComparable.Count -eq 0) {
    Write-Warning 'No benchmark is in both captures, so nothing was compared. Check that both used the same filter and that no class was renamed.'
}
if ($notComparable.Count -gt 0) {
    Write-Warning "$($notComparable.Count) matched benchmark(s) have a missing Mean, or a baseline Mean that is not positive, and are listed under 'Not comparable' in the report."
}
if ($noInterval -gt 0) {
    Write-Warning "$noInterval matched benchmark(s) have no confidence interval (for example from --job Dry), so the $ThresholdPercent% threshold alone classified them."
}
Write-Host "Report: $OutFile"

if ($regressions.Count -gt 0) {
    Write-Host ''
    Write-Host 'Worst regressions:'
    $regressions | Sort-Object Ratio -Descending | Select-Object -First 10 | ForEach-Object {
        Write-Host ("  {0}  x{1}" -f $_.FullName, $_.Ratio.ToString('N3', $inv))
    }
}

# Unmatched rows are often a sign that the two captures were run with different filters or runtimes,
# so they are printed as well as listed in the report.
foreach ($unmatched in @(@{ Title = 'Only in baseline'; Names = $onlyBase }, @{ Title = 'Only in candidate'; Names = $onlyCand })) {
    if ($unmatched.Names.Count -eq 0) { continue }
    Write-Host ''
    Write-Host "$($unmatched.Title) ($($unmatched.Names.Count)):"
    $unmatched.Names | Select-Object -First 10 | ForEach-Object { Write-Host "  $_" }
    if ($unmatched.Names.Count -gt 10) { Write-Host "  ... and $($unmatched.Names.Count - 10) more in the report." }
}

if ($allocIncreases.Count -gt 0) {
    Write-Host ''
    Write-Host 'Largest allocation increases (B/op):'
    $allocIncreases | Sort-Object { [double]$_.CandAllocated - [double]$_.BaseAllocated } -Descending | Select-Object -First 10 | ForEach-Object {
        Write-Host ("  {0}  {1} -> {2}" -f $_.FullName, (Format-Num $_.BaseAllocated 'N0'), (Format-Num $_.CandAllocated 'N0'))
    }
}

# The exit code is 0 unless a -FailOn switch is given and its condition is met, so the script can gate a
# pipeline step. A gate that had nothing to check fails too: a wrong filter or a renamed class must not look
# like a pass. Both conditions are checked before exiting, so the console names every reason.
$failures = [System.Collections.Generic.List[string]]::new()
if ($FailOnRegression -and $regressions.Count -gt 0) {
    $failures.Add("$($regressions.Count) timing regression(s)")
}
if ($FailOnRegression -and ($regressions.Count + $improvements.Count + $unchanged.Count) -eq 0) {
    $failures.Add('no benchmark time could be compared')
}
if ($FailOnAllocIncrease -and $allocIncreases.Count -gt 0) {
    $failures.Add("$($allocIncreases.Count) allocation increase(s)")
}
if ($FailOnAllocIncrease -and $allocCompared -eq 0) {
    $failures.Add('no benchmark allocation could be compared')
}
if ($failures.Count -gt 0) {
    Write-Host ''
    Write-Host "FAILED: $($failures -join ' and ')."
    exit 1
}
exit 0
