// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;

using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Exporters.Json;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Order;

namespace Benchmarks.System.Reactive.Async.Infrastructure
{
    /// <summary>
    /// The shared BenchmarkDotNet configuration for the whole suite. Wired once in <c>Program</c>,
    /// so individual benchmark classes do not need to repeat <c>[MemoryDiagnoser]</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Memory is a first-class output: <see cref="MemoryDiagnoser"/> surfaces Gen0/1/2 and Allocated
    /// bytes/op, and the full JSON + CSV exporters emit the machine-readable artifacts the
    /// performance-improvement plan is generated from. Opt-in profilers (ETW / EventPipe / disassembly /
    /// threading) are enabled per-run via CLI switches, layered on top of this config.
    /// </para>
    /// <para>
    /// The GC mode is pinned for every job, whichever <c>--job</c> is chosen: workstation GC
    /// (<c>Server=false</c>) with background GC off (<c>Concurrent=false</c>). Left unset, they would come from
    /// whatever defaults the toolchain and environment supply, and a background collection running beside a
    /// measurement adds noise that has nothing to do with the code under test. Pinning them in the config means
    /// two captures always agree on GC mode. BenchmarkDotNet shows both in the job's name, for example
    /// <c>Dry(Concurrent=False, Server=False, ...)</c>, and records them in the exported results.
    /// </para>
    /// <para>
    /// <c>--job AB</c> selects <see cref="AbJob"/>, for before/after captures that
    /// <c>tools/compare-results.ps1</c> will compare. BenchmarkDotNet's own <c>--job</c> names are fixed, so
    /// <see cref="TakeAbJobSwitch"/> removes the switch from the arguments before BenchmarkDotNet parses them.
    /// </para>
    /// </remarks>
    public static class AsyncRxBenchmarkConfig
    {
        /// <summary>The <c>--job</c> value that selects <see cref="AbJob"/>.</summary>
        public const string AbJobName = "AB";

        /// <summary>
        /// BenchmarkDotNet's default auto-tuned job, run in 3 separate processes. One process gives a confidence
        /// interval that ignores launch-to-launch variance (code layout, tiering decisions), so two single-launch
        /// captures of the same commit can disagree by more than their intervals suggest. Three launches let that
        /// variance into the statistics, at three times the run time.
        /// </summary>
        public static Job AbJob { get; } = Job.Default.WithLaunchCount(3).WithId(AbJobName);

        /// <summary>Builds the configuration, with <see cref="AbJob"/> as the base job when <paramref name="abJob"/> is true.</summary>
        public static IConfig Create(bool abJob = false)
        {
            var config = ManualConfig.Create(DefaultConfig.Instance)
                // A mutator is applied to every job that runs, including the one built from --job and the
                // other command-line options, so the GC mode is the same whatever the command line says.
                .AddJob(Job.Default.WithGcServer(false).WithGcConcurrent(false).AsMutator())
                .AddDiagnoser(MemoryDiagnoser.Default)
                // DefaultConfig already provides the GitHub markdown + CSV exporters; only add the full JSON
                // exporter, which is the machine-readable artifact the perf-improvement plan is generated from.
                .AddExporter(JsonExporter.Full)
                .AddColumn(PerElementColumn.Time, PerElementColumn.Allocated)
                .WithOrderer(new DefaultOrderer(SummaryOrderPolicy.FastestToSlowest));

            if (abJob)
            {
                // A default job in the config becomes the base job that the other command-line options
                // (for example --runtimes, --iterationCount) are applied to.
                config.AddJob(AbJob.AsDefault());
            }

            return config;
        }

        /// <summary>
        /// Removes <c>--job AB</c> (or <c>-j AB</c>, <c>--job=AB</c>; any case) from <paramref name="args"/> and
        /// reports whether it was there. Every other argument is passed through unchanged.
        /// </summary>
        public static string[] TakeAbJobSwitch(string[] args, out bool abJob)
        {
            abJob = false;
            var rest = new List<string>(args.Length);
            for (var i = 0; i < args.Length; i++)
            {
                var arg = args[i];
                if ((arg == "--job" || arg == "-j") && i + 1 < args.Length &&
                    string.Equals(args[i + 1], AbJobName, StringComparison.OrdinalIgnoreCase))
                {
                    abJob = true;
                    i++;
                }
                else if (string.Equals(arg, "--job=" + AbJobName, StringComparison.OrdinalIgnoreCase))
                {
                    abJob = true;
                }
                else
                {
                    rest.Add(arg);
                }
            }

            return rest.ToArray();
        }
    }
}
