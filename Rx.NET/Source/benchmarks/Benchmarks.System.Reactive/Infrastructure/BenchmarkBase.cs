// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Reactive.Concurrency;

using BenchmarkDotNet.Engines;

namespace Benchmarks.System.Reactive.Infrastructure
{
    /// <summary>
    /// The shared root for the benchmark base classes: a single <see cref="Consumer"/> sink whose
    /// dead-code-elimination contract is defined in one place, and the virtual-time schedulers that S3 rows reuse.
    /// The throughput (<see cref="OperatorBenchmarkBase"/>) and temporal (<see cref="TemporalBenchmarkBase"/>)
    /// families each add their own <c>[Params] N</c> sweep on top — those sweeps deliberately differ (temporal is
    /// capped because every element is a scheduler-queue entry), so they cannot share a single <c>N</c>. This type
    /// is <c>abstract</c> so auto-discovery skips it.
    /// </summary>
    public abstract class BenchmarkBase
    {
        /// <summary>The BenchmarkDotNet consumer used to defeat dead-code elimination.</summary>
        protected readonly Consumer Consumer = new();

        private ReusableHistoricalScheduler _scheduler;
        private PeriodicVirtualScheduler _periodicScheduler;

        /// <summary>
        /// This benchmark instance's virtual-time scheduler. Call it once at the start of each invocation, keep the
        /// result in a local, and drain it with <c>Start()</c> before the invocation returns.
        /// </summary>
        /// <remarks>
        /// <para>
        /// A new <see cref="HistoricalScheduler"/> allocates a 1,024-slot queue, about 16.5 KB, and then reallocates
        /// as the queue shrinks while it drains. Constructing one per invocation made the scheduler the largest
        /// allocation in the small-N rows and about 99% of a one-shot timer's. One scheduler per instance pays that
        /// once, outside the measurement.
        /// </para>
        /// <para>
        /// The clock is never reset; each invocation carries on from where the last one stopped. That is safe because
        /// the sources use relative times and absolute due times are taken from <c>scheduler.Now</c>, and because
        /// <c>Start()</c> runs until the queue is empty, so nothing is left for the next invocation. This method
        /// checks the second point on every call (one queue peek) and throws if work is still queued.
        /// </para>
        /// </remarks>
        protected HistoricalScheduler ReuseScheduler()
        {
            var scheduler = _scheduler ??= new ReusableHistoricalScheduler();
            scheduler.EnsureIdle();
            return scheduler;
        }

        /// <summary>
        /// As <see cref="ReuseScheduler"/>, for rows that need the <see cref="ISchedulerPeriodic"/> path: this
        /// instance's <see cref="Infrastructure.PeriodicVirtualScheduler"/>.
        /// </summary>
        protected PeriodicVirtualScheduler ReusePeriodicScheduler()
        {
            var scheduler = _periodicScheduler ??= new PeriodicVirtualScheduler();
            scheduler.EnsureIdle();
            return scheduler;
        }
    }
}
