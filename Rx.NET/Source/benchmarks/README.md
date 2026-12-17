# Rx.NET benchmark suite

Infrastructure for measuring Rx.NET performance, built to support before/after comparisons during
performance work (e.g. the .NET 10 modernization spike).

| Folder | Purpose |
|---|---|
| `Benchmarks.System.Reactive/` | The BenchmarkDotNet microbenchmark suite (the operator classes under `Operators/<Category>/`, shared infrastructure under `Infrastructure/`). Each folder is also the `[BenchmarkCategory]`, mostly mirroring the `Observable.*.cs` source files, plus `Experimental` (`ObservableEx`) and `Queryable` (`Qbservable`). |
| `Rx.WorkloadHarness/` | A long-running console host for system-level telemetry (`dotnet-counters` / `dotnet-trace` / `dotnet-monitor`) — the steady-state GC/thread-pool view microbenchmarks can't give. |
| `tools/` | `capture-baseline.ps1` and `compare-results.ps1` — the A/B workflow (see below). |
| `baselines/`, `traces/` | Local run outputs. **Gitignored** — keep them locally or publish as CI artifacts. |

## Categories

Every class is in the category named after its `Operators/` folder. Rows that hand work to another
thread are also in the `CrossThread` category: `ObserveOnBenchmarks`, `SubscribeOnBenchmarks`,
`ScalarSchedulerBenchmarks`, `HotPullNextBenchmarks`, and the `Start` and `ToAsync` rows of
`AsyncFactoryBenchmarks`. Their timings depend on thread-pool and OS scheduling, so they vary more
from run to run than the single-threaded rows, and they cannot be compared across machines with
different core counts. `HotPullNextBenchmarks` in particular runs a producer that spins on a second
core for the whole measurement. Run them on their own with `--anyCategories CrossThread`, and treat a
difference in them with more suspicion than one elsewhere in an A/B comparison. The BenchmarkDotNet
command line can select a category but not exclude one, so `--anyCategories` with the other
categories, or a `--filter` list, is the way to leave them out.

`Concurrency` is a folder, not a marker for this behaviour: `SynchronizationContextBenchmarks` posts
inline and `SynchronizeBenchmarks` is a single-threaded pipeline, so neither is in `CrossThread`.
`ComparisonBenchmarks.Timeout` starts a real timer per element but none ever fires, so it does not
cross threads either.

## Scenario archetypes

Every benchmark class follows one of four shapes:

- **S1 throughput** — synchronous pipelines, swept over `N` = 1…1,000,000 elements (`OperatorBenchmarkBase`). The sources call
  `OnNext` in a plain loop, so a row measures the operator and not its source. `Observable.Range`, `Repeat`,
  `Generate` and `ToObservable` schedule every element on the `CurrentThreadScheduler` trampoline (about 100 ns and 64 B each, against
  about 3 ns for a whole `Select` pipeline), so they appear only in the rows that measure them as sources:
  `RangeBenchmarks`, `RepeatBenchmarks`, `RepeatInfiniteBenchmarks`, `GenerateBenchmarks`, `ToObservableBenchmarks`
  and `Merge_Trampoline`.
  - `BenchmarkSources` holds the cold sources, which run to completion inside `Subscribe`.
  - `PushSource<T>` is pushed after the subscription is made. Operators that stop early use it, because they can
    cancel it, and so do operators that combine sources which must be live together (`Zip`, `CombineLatest` and so on),
    whose sources `Pump.PushInTurn` pushes one element at a time in turn.

  Classes covering further overloads of an operator whose main overload is already swept in full use
  `OperatorVariantBenchmarkBase`, a reduced sweep of `N` = 1, 1,000 and 1,000,000, to keep run time down.
  Rows that stop at the first element (`FirstAsync`, `FirstOrDefaultAsync` and `IsEmpty`) are in
  `EarlyTerminationBenchmarks`, which has no N sweep. The blocking `First` and `FirstOrDefault` keep the sweep: over a
  cold source they drain the whole source, which finishes inside `Subscribe`.
  Where an overload needs a pre-typed source (e.g. `IObservable<decimal>` for the typed aggregates),
  `ArraySource<T>` pushes a pre-built array so no conversion runs in the measured region.
- **S2 hot push** — a pumped `Subject<T>` exercising the per-element `OnNext` dispatch path.
- **S3 temporal** — time-based operators driven in *virtual time* (`HistoricalScheduler` /
  `PeriodicVirtualScheduler`), so even dense timelines complete in microseconds of wall clock with
  zero timing noise. Operators with a periodic path (`Interval`, `Timer`, `Sample`, `Buffer(time)`,
  `Window(time)`) use `PeriodicVirtualScheduler`, a benchmark-owned scheduler that implements
  `ISchedulerPeriodic`, so the rows measure the operator's `ISchedulerPeriodic` path rather than the
  stopwatch-emulated fallback. It rejects a period of zero or less. Each benchmark instance reuses
  one scheduler of each kind (`ReuseScheduler()` / `ReusePeriodicScheduler()` in `BenchmarkBase`)
  rather than constructing one per invocation: a new scheduler allocates about 16.5 KB, which would
  dominate the small-N rows. The clock is not reset between invocations; each one drains the
  scheduler with `Start()`, and the next throws if any work was left queued. Every temporal class
  inherits a `Source_Baseline` benchmark (the shared virtual-time source on the reused
  `HistoricalScheduler`, no operator) as its baseline, so the Ratio column reads as operator cost over
  source + scheduler cost at the same N — e.g. 1.3 means the operator adds ~30% on top of driving the
  timeline. In the `Density`-swept classes the baseline repeats per density with the same result.
- **S4 subscription/lifecycle** — construction, subscription, and disposal costs in isolation.

Results are consumed through a shared `Consumer` sink (defeating dead-code elimination); async
pipelines block on real completion (`SubscribeBlocking`). `MemoryDiagnoser` is applied globally, so
allocation is a first-class column everywhere, alongside per-element `ns/N` (mean time / N) and
`B/N` (allocated bytes / N) columns for classes with an `N` parameter. `SubscribeConsume` reuses
one observer per `Consumer`, so the sink adds no per-call allocation to the Allocated column. The
sinks consume only expected errors: the shared `FaultingSource.BenchmarkError`, or any error in a row
that passes `allowErrors: true` (such as `Timeout_Throws`). Any other error makes the benchmark throw
`UnexpectedBenchmarkErrorException`, so a library change that made a pipeline fail early shows as a
failed run, not as a speed-up.

Classes use BenchmarkDotNet's default auto-tuned job, with one exception: `HotPullNextBenchmarks.Next`
measures N blocking pulls against a free-running producer thread (the producer pushes until the N
pulls are done). `Next` only sees values that arrive while a pull is blocked, so draining a finite
producer would observe anywhere from 0 to N values. Each pull is a cross-thread wake-up, so this class
uses a fixed Monitoring job (3 launches × 20 iterations); expect more variance than elsewhere.

`RxBenchmarkConfig` pins the GC mode for every job, whichever `--job` is chosen: workstation GC with
background GC off (`Server=False`, `Concurrent=False`, shown in the summary's `Job=` line and recorded in
the exported job characteristics). Single-launch confidence intervals leave out launch-to-launch variance,
so for A/B captures you can pass `--job AB` instead of adding `--launchCount 3` by hand: it is the default
auto-tuned job with 3 launches, and the other command-line options still apply on top of it.

Reading the per-element columns:

- Small-N rows are dominated by fixed subscription/setup cost, so `ns/N` and `B/N` only converge
  to the true steady-state per-element cost as N grows (e.g. `Select`: 136 `B/N` at N=1, which is
  its fixed 136 B per subscription, falling to 0 as N grows). Read the large-N rows for per-element cost; read the
  small-N rows for per-subscription overhead.
- A `B/N` that stays flat as N grows means the operator allocates *per element* — the primary
  zero-allocation target the columns exist to surface.
- For fan-out classes (SelectMany/Merge/Switch cross-map variants), `N` is the fan-out width with
  total work pinned, so the figures read as per-subscription rather than per-element.
- The columns are display-only; the exported JSON keeps raw statistics, and `compare-results.ps1`
  recomputes per-element values itself.

## Running

```powershell
cd Benchmarks.System.Reactive

# Everything (long!) on .NET 10
dotnet run -c Release -f net10.0 -- --filter *

# One class / one category
dotnet run -c Release -f net10.0 -- --filter *SelectBenchmarks*
dotnet run -c Release -f net10.0 -- --anyCategories Time

# Cross-runtime comparison in one table
dotnet run -c Release -f net10.0 -- --filter *SelectBenchmarks* --runtimes net472 net10.0 net11.0

# Fast sanity pass (no statistics — just checks benchmarks execute)
dotnet run -c Release -f net10.0 -- --filter * --job Dry
```

Opt-in profiling (layered on the shared config per run):

```powershell
dotnet run -c Release -f net10.0 -- --filter *Merge* --profiler ETW    # Windows, elevated: ETW traces
dotnet run -c Release -f net10.0 -- --filter *Merge* --profiler EP     # cross-platform EventPipe
dotnet run -c Release -f net10.0 -- --filter *Select* --disasm         # JIT disassembly
```

Note: the project targets `net472;net10.0;net11.0`. `System.Reactive` targets `net472` and `net10.0`
(plus `netstandard2.0` and Windows-specific TFMs) but not `net11.0`, so net11 runs execute the
net10-compiled assembly on the newer runtime: they show JIT/runtime gains only. Building needs the
.NET 11 SDK. Product code-path changes need a same-TFM before/after comparison, which is what the
tools below provide.

## Before/after workflow (A/B)

```powershell
# 1. On the baseline commit:
tools\capture-baseline.ps1 -Filter *SelectBenchmarks* -Framework net10.0 -ExtraArgs @('--launchCount','3')

# 2. Check out the candidate commit (or apply your change), then:
tools\capture-baseline.ps1 -Filter *SelectBenchmarks* -Framework net10.0 -ExtraArgs @('--launchCount','3')

# 3. Compare the two stamped folders:
tools\compare-results.ps1 -Baseline baselines\2026-07-01-abc1234 -Candidate baselines\2026-07-02-def5678
```

Use `--launchCount 3` (as above) for A/B captures, and the same arguments on both sides. BenchmarkDotNet's
confidence interval covers the measurements it took, and with the default single launch they all come from one
process. The interval therefore leaves out the variance between processes (code layout, tiered JIT timing), and
two single-launch captures of the same commit can differ by more than it allows: in one such pair of
`TakeSkipBenchmarks.Take` captures, `compare-results.ps1` reported 5 of 7 rows as regressions. With three launches
the interval is computed over all of them. Three launches triple the run time, so narrow `-Filter` to the classes
the change touches.

Both scripts run under PowerShell 7 (`pwsh`) and Windows PowerShell 5.1 (`powershell.exe`); 5.1 parses full-suite
reports too (a 5.2-million-character report was checked). If the execution policy blocks them, run them as
`pwsh -File tools\compare-results.ps1 ...` or `powershell -ExecutionPolicy Bypass -File ...`. They have only been
run on Windows so far.

`capture-baseline.ps1` runs the suite, stamps results into `baselines/<date>-<shortsha>[-label]/results/`
(full JSON + GitHub markdown + CSV per class), and records the environment (commit, branch,
`dotnet --info`) alongside. `environment.json` records the machine name (`machine`) and, after the run, the
hardware profile BenchmarkDotNet reports for the host (`hardware`: processor, core counts, architecture, OS,
runtime); `compare-results.ps1` warns when two captures differ in any of these. It also records the active
Windows power plan (`powerPlan`, null off Windows or if `powercfg` fails) and any runtime settings that change tiering, PGO,
ReadyToRun use or the GC (`DOTNET_` or `COMPlus_` followed by `Tiered`, `TC_`, `ReadyToRun`, `OSR`, `JitEnable`
or `gc`, for example `DOTNET_gcServer`) in `runtimeEnvironment`. Check these match before trusting a comparison.
It refuses to stamp a dirty working tree unless `-AllowDirty` is passed. It also refuses to write into a capture
folder that already exists, so two runs are never mixed: pass `-Label` to keep both, or `-Force` to replace the old
one. `environment.json` has a `status` of `running`, `complete` or `failed`, so a capture that stopped part of the
way through says so. When the run fails, the cases that produced no statistics are listed in `failed-cases.txt`
in the capture folder and in `environment.json` (`failedCases`); the other results are kept.

`compare-results.ps1` matches benchmarks across the two result sets by type, method and parameter values
(`SelectBenchmarks.Select(N: 1000)`), plus the runtime when either capture holds several runtimes. The
namespace and the rest of the job (launch, warmup and iteration counts) are not part of the match, and rows
that match nothing are listed. It classifies each matched row as regression / improvement / unchanged using a
ratio threshold (default 2%) plus the reported confidence intervals, and writes a markdown report sorted
worst-regression-first. Allocation increases and decreases are listed separately. An allocation change is
reported only when it is larger than both 4 B and 0.5% of the baseline (`-AllocToleranceBytes`,
`-AllocTolerancePercent`), because thread-pool and timer rows vary by a few bytes from run to run. It refuses a
capture whose status is not `complete` unless `-AllowIncomplete` is passed.

The script exits with code 0 by default, whatever it finds. To use it as a gate, pass `-FailOnAllocIncrease`
(exit code 1 when any row allocates more) and/or `-FailOnRegression` (exit code 1 when any row is a timing
regression). A gate that had nothing to compare, for example because no benchmark names match, also exits with
code 1. Allocation is near-deterministic, so `-FailOnAllocIncrease` is the dependable gate; treat the timing
classification as advisory.

## Workload harness (steady-state telemetry)

```powershell
cd Rx.WorkloadHarness
dotnet run -c Release -f net10.0 -- buffer --rate-ms 1          # runs until Ctrl+C, prints its PID
dotnet-counters monitor -p <pid> System.Runtime                 # from a second terminal
```

Workloads: `buffer` (default; allocates a `List` per batch as a visible GC signal), `select`,
`merge`, `groupby`. Use `--seconds N` for a bounded run.
