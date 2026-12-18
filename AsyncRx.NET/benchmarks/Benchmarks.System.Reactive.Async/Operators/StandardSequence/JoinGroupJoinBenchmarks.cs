// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Reactive.Linq;
using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Async.Infrastructure;

using Microsoft.Reactive.Testing.Async;

namespace Benchmarks.System.Reactive.Async.Operators.StandardSequence
{
    /// <summary>
    /// S3: the window-join operators, run in virtual time so the overlap is controlled. Both sources are pushed in
    /// step, one value each every <c>PeriodTicks</c>. Each element's window is a virtual <c>Timer</c> of one and a
    /// half periods, so it closes halfway between two arrivals and never on an element's tick. Every left element
    /// pairs with the right elements at its own tick and at the ticks either side: 3N - 2 pairs in all (O(N), not
    /// the O(N²) that open-ended windows would produce). <c>GroupJoin</c> is flattened, so it delivers the same pairs.
    /// </summary>
    /// <remarks>
    /// The Ratio column is against the inherited single-source <c>Source_Baseline</c>. Driving a second source
    /// adds 24 B per invocation and no measurable time, so a two-source baseline would read the same. The duration
    /// selectors capture the per-invocation scheduler: one closure and two delegates per invocation, negligible next
    /// to the join's own allocation (about 10 KB per element).
    /// </remarks>
    [BenchmarkCategory("StandardSequence", "Time")]
    public class JoinGroupJoinBenchmarks : TemporalBenchmarkBase
    {
        /// <summary>The window of every element, in virtual ticks: one and a half push periods.</summary>
        internal const long WindowTicks = PeriodTicks * 3 / 2;

        [Benchmark]
        public ValueTask Join() =>
            RunTimedPairAsync(0, static (left, right, scheduler, _) => JoinPipeline(left, right, scheduler));

        [Benchmark]
        public ValueTask GroupJoin() =>
            RunTimedPairAsync(0, static (left, right, scheduler, _) => GroupJoinPipeline(left, right, scheduler));

        /// <summary>The pipeline of <see cref="Join"/>, shared with SelfCheck.</summary>
        internal static IAsyncObservable<int> JoinPipeline(IAsyncObservable<int> left, IAsyncObservable<int> right, TestAsyncScheduler scheduler) =>
            left.Join(
                right,
                _ => AsyncObservable.Timer(TimeSpan.FromTicks(WindowTicks), scheduler),
                _ => AsyncObservable.Timer(TimeSpan.FromTicks(WindowTicks), scheduler),
                static (l, r) => l + r);

        /// <summary>The pipeline of <see cref="GroupJoin"/>, flattened, shared with SelfCheck.</summary>
        internal static IAsyncObservable<int> GroupJoinPipeline(IAsyncObservable<int> left, IAsyncObservable<int> right, TestAsyncScheduler scheduler) =>
            left.GroupJoin(
                right,
                _ => AsyncObservable.Timer(TimeSpan.FromTicks(WindowTicks), scheduler),
                _ => AsyncObservable.Timer(TimeSpan.FromTicks(WindowTicks), scheduler),
                static (l, rights) => rights)
            .SelectMany(static rights => rights);
    }
}
