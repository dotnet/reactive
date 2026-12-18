<#
.SYNOPSIS
Runs the AsyncRx benchmark suite and stamps the results into baselines/<date>-<shortsha>[-label]/.

.DESCRIPTION
A thin wrapper over the Rx.NET suite's tools\capture-baseline.ps1, pointed at
Benchmarks.System.Reactive.Async with -ProjectDir. Captures land in AsyncRx.NET\benchmarks\baselines\
together with the environment they were measured on. See that script for the details.

Refuses to run with uncommitted changes unless -AllowDirty is passed.

For an A/B comparison, capture both sides with -ExtraArgs @('--launchCount','3'), so that the
confidence interval includes the variance between processes; that script explains why.

.EXAMPLE
tools\capture-baseline.ps1 -Filter *SelectBenchmarks* -Framework net11.0

.EXAMPLE
tools\capture-baseline.ps1 -Filter *SelectBenchmarks* -Label before -ExtraArgs @('--launchCount','3')

.EXAMPLE
tools\capture-baseline.ps1 -Filter * -Label pre-spike -ExtraArgs @('--runtimes','net10.0','net11.0')
#>
[CmdletBinding()]
param(
    [string] $Filter = '*',
    [string] $Framework = 'net11.0',
    [string] $Label,
    [string[]] $ExtraArgs = @(),
    [switch] $AllowDirty,
    [switch] $Force
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Built one segment at a time so the path uses the platform's separator. (Windows PowerShell 5.1's
# Join-Path takes one child path only.)
$shared = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $PSScriptRoot))
foreach ($segment in 'Rx.NET', 'Source', 'benchmarks', 'tools', 'capture-baseline.ps1') {
    $shared = Join-Path $shared $segment
}
$project = Join-Path (Split-Path -Parent $PSScriptRoot) 'Benchmarks.System.Reactive.Async'

& $shared -ProjectDir $project @PSBoundParameters
