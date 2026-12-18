<#
.SYNOPSIS
Compares two AsyncRx benchmark result sets and reports regressions and improvements.

.DESCRIPTION
A thin wrapper over the Rx.NET suite's tools\compare-results.ps1, which is not specific to either
library: it matches benchmarks by type, method, parameter values and runtime across two folders of
BenchmarkDotNet full-JSON reports. See that script for the classification rules, the allocation report
and the -FailOnRegression and -FailOnAllocIncrease exit codes. The wrapper exits with the shared
script's exit code.

Most rows run synchronously, including the gated operators (an uncontended AsyncGate completes inline),
so the default threshold suits them. Rows that hop to the thread pool (TaskPool, ObserveOn,
SynchronizationContext, yielding consumers) are noisier: read their timings with a wider threshold
(for example -ThresholdPercent 5) and give more weight to the allocation columns.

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
    [switch] $FailOnRegression,
    [switch] $FailOnAllocIncrease
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Built one segment at a time so the path uses the platform's separator. (Windows PowerShell 5.1's
# Join-Path takes one child path only.)
$shared = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $PSScriptRoot))
foreach ($segment in 'Rx.NET', 'Source', 'benchmarks', 'tools', 'compare-results.ps1') {
    $shared = Join-Path $shared $segment
}

& $shared @PSBoundParameters
exit $LASTEXITCODE
