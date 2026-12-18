// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Reactive.Concurrency;
using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Time
{
    /// <summary>
    /// S3: the absolute-time <c>SkipUntil</c> / <c>TakeUntil</c> (<c>DateTimeOffset</c>) overloads. The boundary is
    /// the midpoint of the stream. The virtual <see cref="HistoricalScheduler"/> is keyed on <c>DateTimeOffset</c>,
    /// so the boundary is an absolute time, taken from the clock at the start of each invocation: the scheduler is reused
    /// and its clock is never reset.
    /// </summary>
    [BenchmarkCategory("Time")]
    public class SkipUntilTakeUntilBenchmarks : TemporalBenchmarkBase
    {
        private DateTimeOffset Midpoint(HistoricalScheduler scheduler) => scheduler.Now + TimeSpan.FromTicks(MidpointTicks(N));

        [Benchmark]
        public void SkipUntil_Time()
        {
            var scheduler = ReuseScheduler();
            var n = N;
            var period = TimeSpan.FromTicks(PeriodTicks);
            var boundary = Midpoint(scheduler);

            VirtualTimeSource.Timed(scheduler, n, period)
                .SkipUntil(boundary, scheduler)
                .SubscribeConsume(Consumer);

            scheduler.Start();
        }

        [Benchmark]
        public void TakeUntil_Time()
        {
            var scheduler = ReuseScheduler();
            var n = N;
            var period = TimeSpan.FromTicks(PeriodTicks);
            var boundary = Midpoint(scheduler);

            VirtualTimeSource.Timed(scheduler, n, period)
                .TakeUntil(boundary, scheduler)
                .SubscribeConsume(Consumer);

            scheduler.Start();
        }
    }
}
