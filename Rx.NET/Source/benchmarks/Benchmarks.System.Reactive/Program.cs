// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Linq;
using System.Reactive.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using BenchmarkDotNet.Running;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive
{
    internal class Program
    {
        private static int Main(string[] args)
        {
            // Which System.Reactive build this host loaded, as a sanity check on a capture: the version (with the
            // commit, from the informational version) and the target framework that build was compiled for. On
            // net11.0 this shows the net10.0 build, because that is System.Reactive's highest TFM. BenchmarkDotNet
            // runs each benchmark in a child process built for the selected runtime, so with --runtimes the
            // benchmarks themselves may load a different build from the one reported here.
            var rx = typeof(Observable).Assembly;
            Console.WriteLine(
                "System.Reactive " +
                (rx.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? rx.GetName().Version.ToString()) +
                ", built for " + (rx.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName ?? "an unknown framework") +
                ", host running on " + RuntimeInformation.FrameworkDescription);

            // Auto-discover every public, non-abstract class with [Benchmark] methods in this assembly.
            // Profiling / runtime selection is driven by CLI args (e.g. --filter, -f/--runtimes,
            // --profiler ETW|EP, --disasm), layered on top of the shared RxBenchmarkConfig. --job AB is the
            // suite's own job name, so it is taken out here before BenchmarkDotNet parses the rest.
            var benchmarkArgs = RxBenchmarkConfig.TakeAbJobSwitch(args, out var abJob);
            var summaries = BenchmarkSwitcher
                .FromAssembly(typeof(Program).Assembly)
                .Run(benchmarkArgs, RxBenchmarkConfig.Create(abJob));

            // A non-zero exit code lets tools/capture-baseline.ps1 reject a run in which a benchmark failed
            // validation, did not build, or threw, rather than keep a baseline with missing rows.
            return summaries.Any(s => s.HasCriticalValidationErrors || s.Reports.Any(r => !r.Success)) ? 1 : 0;
        }
    }
}
