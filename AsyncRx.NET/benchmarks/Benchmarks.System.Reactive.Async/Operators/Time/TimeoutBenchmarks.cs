// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Reactive.Linq;
using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Async.Infrastructure;

namespace Benchmarks.System.Reactive.Async.Operators.Time
{
    /// <summary>
    /// S3: <c>Timeout</c> in virtual time. <c>_NeverFires</c> uses a window far longer than the gap between
    /// elements, so every element restarts the timer (the common steady-state cost). <c>_Other</c> fires before the
    /// first element and switches to a fallback source; <c>_Error</c> fires and terminates with a
    /// <c>TimeoutException</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Restarting the timer cancels the previous one, and the library cancels a pending timer by throwing: each
    /// element of <c>_NeverFires</c> throws two <c>TaskCanceledException</c>s inside the library (2,000 at
    /// N = 1,000). That is most of the row's cost, which is about ten times
    /// <see cref="TemporalBenchmarkBase.Source_Baseline"/> at every N. The row measures this library behaviour as it is.
    /// </para>
    /// <para>
    /// <c>_Other</c> and <c>_Error</c> fire half a period after subscription, before the first push. The fire ends the
    /// output, and auto-detach then disposes the source subscription, so the N pushes that follow reach no observer
    /// and the operator handles no element at all. Their operator work (one timer, then one switch or one error) is
    /// the same at every N, and the rest of the row is the driver's N steps, so their ns/N and B/N columns describe
    /// the driver, not <c>Timeout</c>, and they track <see cref="TemporalBenchmarkBase.Source_Baseline"/>. Compare
    /// their Mean with the baseline's to see the operator's fixed cost.
    /// </para>
    /// </remarks>
    [BenchmarkCategory("Time")]
    public class TimeoutBenchmarks : TemporalBenchmarkBase
    {
        [Benchmark]
        public ValueTask Timeout_NeverFires() =>
            RunTimedAsync(0, static (source, scheduler, _) => source.Timeout(TimeSpan.FromTicks(PeriodTicks * 100), scheduler));

        [Benchmark]
        public ValueTask Timeout_Other() =>
            RunTimedAsync(0, static (source, scheduler, _) => source.Timeout(TimeSpan.FromTicks(PeriodTicks / 2), BenchmarkSources.Return(-1), scheduler));

        [Benchmark]
        public ValueTask Timeout_Error() =>
            RunTimedAsync(0, static (source, scheduler, _) => source.Timeout(TimeSpan.FromTicks(PeriodTicks / 2), scheduler), allowErrors: true);
    }
}
