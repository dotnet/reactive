// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Linq;
using System.Reactive.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading.Tasks;

using BenchmarkDotNet.Running;

using Benchmarks.System.Reactive.Async.Infrastructure;

namespace Benchmarks.System.Reactive.Async
{
    internal class Program
    {
        private static async Task<int> Main(string[] args)
        {
            var library = typeof(AsyncObservable).Assembly;
            Console.WriteLine("Effective AsyncRx-version: " + library.GetName().Version);

            // System.Reactive.Async ships a net11.0 build and netstandard builds: net11.0 runs the former and net10.0
            // the netstandard2.1 one. Say which, so a run records which product build it measured. This is the host
            // process's build: with --runtimes, each benchmark process loads the build for its own runtime.
            Console.WriteLine("AsyncRx build: " + (library.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName ?? "unknown"));

            if (args.Contains("--verify"))
            {
                return await SelfCheck.RunAsync().ConfigureAwait(false);
            }

            // Auto-discover every public, non-abstract class with [Benchmark] methods in this assembly.
            // Profiling / runtime selection is driven by CLI args (e.g. --filter, -f/--runtimes,
            // --profiler ETW|EP, --disasm, --threading), layered on top of the shared AsyncRxBenchmarkConfig. --job AB
            // is the suite's own job name, so it is taken out here before BenchmarkDotNet parses the rest.
            var benchmarkArgs = AsyncRxBenchmarkConfig.TakeAbJobSwitch(args, out var abJob);
            var summaries = BenchmarkSwitcher
                .FromAssembly(typeof(Program).Assembly)
                .Run(benchmarkArgs, AsyncRxBenchmarkConfig.Create(abJob));

            // A non-zero exit code lets tools/capture-baseline.ps1 reject a run in which a benchmark failed
            // validation, did not build, or threw, rather than keep a baseline with missing rows.
            return summaries.Any(s => s.HasCriticalValidationErrors || s.Reports.Any(r => !r.Success)) ? 1 : 0;
        }
    }
}
