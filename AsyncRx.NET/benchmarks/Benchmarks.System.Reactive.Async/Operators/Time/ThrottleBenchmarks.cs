// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Reactive.Linq;
using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Async.Infrastructure;

namespace Benchmarks.System.Reactive.Async.Operators.Time
{
    /// <summary>
    /// S3 (temporal) flagship benchmark. <c>N</c> elements are pushed <c>PeriodTicks</c> apart on a
    /// <see cref="Microsoft.Reactive.Testing.Async.TestAsyncScheduler"/>, so even a huge <c>Dense</c> window costs no wall-clock waiting.
    /// The <c>Density</c> knob varies the window-vs-arrival relationship that drives the Throttle hot path: in
    /// Sparse every element's timer fires and the element passes; in Dense every push cancels and reschedules the
    /// timer, and only the last element passes. Throttle takes an <c>AsyncGate</c> per element and per timer
    /// callback.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The library cancels a pending timer by throwing, so in Dense each push throws two
    /// <c>TaskCanceledException</c>s inside the library (1,998 at N = 1,000). That is most of the Dense cost, which is
    /// about ten times <see cref="TemporalBenchmarkBase.Source_Baseline"/> against under three times for Sparse.
    /// Sparse and Boundary throw none. The rows measure this library behaviour as it is.
    /// </para>
    /// <para>
    /// Boundary measures the same path as Sparse. Each element's timer is due at the tick of the next push, and it
    /// was scheduled first, so it fires before that push and every element passes. With a fixed arrival period
    /// Throttle has only these two behaviours: a window one tick longer would make every push cancel, as in Dense.
    /// </para>
    /// </remarks>
    [BenchmarkCategory("Time")]
    public class ThrottleBenchmarks : RateWindowBenchmarkBase
    {
        [Benchmark]
        public ValueTask Throttle() =>
            RunTimedAsync(Window, static (source, scheduler, window) => source.Throttle(window, scheduler));
    }
}
