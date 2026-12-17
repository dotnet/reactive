// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Reactive.Concurrency;
using System.Reactive.Linq;
using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Async.Infrastructure;

namespace Benchmarks.System.Reactive.Async.Operators.Concurrency
{
    /// <summary>
    /// S1 (variant sweep): <c>SubscribeOn</c> with one scheduler (subscribe and dispose on the task pool) and with
    /// separate subscribe (task pool) and dispose (immediate) schedulers. The source then runs on a pool thread, so
    /// both rows are in the <c>CrossThread</c> category.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The two rows do not, in practice, compare the two dispose schedulers. The cold source completes inside the
    /// scheduled subscribe call. That completion disposes the subscription (auto-detach), which cancels the token of
    /// the unit of work that is still awaiting the subscribe, so the await then throws an
    /// <c>OperationCanceledException</c> on the pool thread and the unit of work ends there. The scheduled
    /// disposal is never set up, so the dispose scheduler is not used, and the source subscription is not disposed.
    /// Measured over 2,000 invocations, the source subscription was disposed in under 2% of them, all at N = 1.
    /// </para>
    /// <para>
    /// That exception is thrown after the sink is signalled, so it can overlap the next invocation; at N = 1 it
    /// usually does. Both rows therefore measure subscribe on the pool, delivery, and one exception that races with
    /// the benchmark resuming.
    /// </para>
    /// </remarks>
    [BenchmarkCategory("Concurrency")]
    public class SubscribeOnBenchmarks : OperatorVariantBenchmarkBase
    {
        [Benchmark]
        [BenchmarkCategory("CrossThread")]
        public ValueTask SubscribeOn_TaskPool() =>
            BenchmarkSources.Range(N).SubscribeOn(TaskPoolAsyncScheduler.Default).SubscribeConsumeAsync(Consumer);

        [Benchmark]
        [BenchmarkCategory("CrossThread")]
        public ValueTask SubscribeOn_TaskPool_DisposeImmediate() =>
            BenchmarkSources.Range(N).SubscribeOn(TaskPoolAsyncScheduler.Default, ImmediateAsyncScheduler.Instance).SubscribeConsumeAsync(Consumer);
    }
}
