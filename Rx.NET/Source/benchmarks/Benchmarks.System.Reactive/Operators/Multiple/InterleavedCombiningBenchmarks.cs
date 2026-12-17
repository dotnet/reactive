// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Reactive.Concurrency;
using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Multiple
{
    /// <summary>
    /// S3: the combining operators over two sources that alternate on one virtual clock (left at step, 2·step,
    /// …; right offset by step/2), so both sources are live at the same time.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The cold-<c>Range</c> rows elsewhere also interleave: on the default <c>CurrentThreadScheduler</c> each
    /// <c>Range</c> step reschedules itself on the trampoline, so two <c>Range</c> sources alternate element by
    /// element (<c>Merge</c> sees A0 B0 A1 B1 …, and <c>CombineLatest</c> of two 1,000-element ranges emits
    /// 1,999 values). For <c>Zip</c>, <c>CombineLatest</c>, <c>WithLatestFrom</c> and <c>Merge</c> these rows
    /// therefore exercise the same operator path as the cold rows, and differ mainly in the source: a
    /// virtual-time <c>Generate</c> on a <see cref="HistoricalScheduler"/> instead of the trampoline.
    /// </para>
    /// <para>
    /// <c>Amb_Interleaved</c> and <c>Switch_Interleaved</c> cover paths the cold rows do not reach: <c>Amb</c>
    /// with both sides live and the loser disposed mid-flight, and <c>Switch</c> cancelling each inner sequence
    /// part-way through (at N=100 it emits 103 values, not 400).
    /// </para>
    /// </remarks>
    [BenchmarkCategory("Multiple")]
    public class InterleavedCombiningBenchmarks : TemporalBenchmarkBase
    {
        private IObservable<int> Left(IScheduler scheduler) =>
            VirtualTimeSource.Timed(scheduler, N, TimeSpan.FromTicks(PeriodTicks));

        private IObservable<int> Right(IScheduler scheduler) =>
            VirtualTimeSource.Timed(scheduler, N, TimeSpan.FromTicks(PeriodTicks), TimeSpan.FromTicks(PeriodTicks / 2));

        [Benchmark]
        public void Zip_Interleaved()
        {
            var scheduler = new HistoricalScheduler();
            Observable.Zip(Left(scheduler), Right(scheduler), static (a, b) => a + b).SubscribeConsume(Consumer);
            scheduler.Start();
        }

        [Benchmark]
        public void CombineLatest_Interleaved()
        {
            var scheduler = new HistoricalScheduler();
            Observable.CombineLatest(Left(scheduler), Right(scheduler), static (a, b) => a + b).SubscribeConsume(Consumer);
            scheduler.Start();
        }

        [Benchmark]
        public void WithLatestFrom_Interleaved()
        {
            var scheduler = new HistoricalScheduler();
            Left(scheduler).WithLatestFrom(Right(scheduler), static (a, b) => a + b).SubscribeConsume(Consumer);
            scheduler.Start();
        }

        [Benchmark]
        public void Merge_Interleaved()
        {
            var scheduler = new HistoricalScheduler();
            Observable.Merge(Left(scheduler), Right(scheduler)).SubscribeConsume(Consumer);
            scheduler.Start();
        }

        [Benchmark]
        public void Amb_Interleaved()
        {
            var scheduler = new HistoricalScheduler();
            Left(scheduler).Amb(Right(scheduler)).SubscribeConsume(Consumer);   // both live; right (earlier offset) wins
            scheduler.Start();
        }

        [Benchmark]
        public void Switch_Interleaved()
        {
            var scheduler = new HistoricalScheduler();
            var n = N;
            var period = TimeSpan.FromTicks(PeriodTicks);
            var innerStep = TimeSpan.FromTicks(PeriodTicks / 2);

            // Each inner spans ~2 outer periods, so a new inner arrives while the previous is still emitting →
            // Switch cancels it mid-flight (its defining behaviour), unlike the synchronous cold version.
            VirtualTimeSource.Timed(scheduler, n, period)
                .Select(_ => VirtualTimeSource.Timed(scheduler, 4, innerStep))
                .Switch()
                .SubscribeConsume(Consumer);

            scheduler.Start();
        }
    }
}
