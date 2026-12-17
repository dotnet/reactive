// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Reactive.Concurrency;
using System.Reactive.Disposables;
using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Time
{
    /// <summary>
    /// S4: the one-shot <c>Timer</c> as the subject of measurement — creating, subscribing and firing a single
    /// relative (<c>Timer.Single.Relative</c>) or absolute (<c>Timer.Single.Absolute</c>) timer, which is what
    /// per-element duration selectors pay for. Every invocation reuses this instance's
    /// <see cref="HistoricalScheduler"/> (see <see cref="BenchmarkBase.ReuseScheduler"/>) and drains it with
    /// <c>Start()</c>, so the scheduler's construction is not measured. There is no N: the cost is a fixed
    /// per-subscription figure. The periodic <c>Timer(dueTime, period)</c> is in <see cref="TimerIntervalBenchmarks"/>.
    /// </summary>
    /// <remarks>
    /// <c>Schedule_Baseline</c> schedules and runs one plain action at the same due time, with no Rx operator, so the
    /// Ratio column reads as the timer operator's cost over the scheduler's own per-item cost.
    /// </remarks>
    [BenchmarkCategory("Time")]
    public class TimerOneShotBenchmarks : BenchmarkBase
    {
        private static readonly TimeSpan DueTime = TimeSpan.FromTicks(10);

        [Benchmark(Baseline = true)]
        public void Schedule_Baseline()
        {
            var scheduler = ReuseScheduler();

            scheduler.Schedule(Consumer, DueTime, static (_, consumer) =>
            {
                consumer.Consume(0L);
                return Disposable.Empty;
            });

            scheduler.Start();
        }

        [Benchmark]
        public void Timer_Relative()
        {
            var scheduler = ReuseScheduler();

            Observable.Timer(DueTime, scheduler).SubscribeConsume(Consumer);

            scheduler.Start();
        }

        [Benchmark]
        public void Timer_Absolute()
        {
            var scheduler = ReuseScheduler();

            Observable.Timer(scheduler.Now + DueTime, scheduler).SubscribeConsume(Consumer);

            scheduler.Start();
        }
    }
}
