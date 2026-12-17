// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Reactive.Concurrency;
using System.Reactive.Linq;
using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Async.Infrastructure;

namespace Benchmarks.System.Reactive.Async.Operators.Concurrency
{
    /// <summary>
    /// S4 (no N sweep): the dispose scheduler of the <c>SubscribeOn</c> overload that takes two schedulers. Each row
    /// subscribes to a source that never produces an element, disposes the subscription, and waits until the disposal
    /// has reached the source. The rows differ only in the dispose scheduler, so the difference between them is the
    /// cost of handing the disposal to the task pool.
    /// </summary>
    /// <remarks>
    /// Both rows subscribe on the immediate scheduler on purpose. <c>SubscribeOn</c> sets up the scheduled disposal
    /// after the source's <c>SubscribeAsync</c> returns. With a task-pool subscribe, the caller cannot tell when that
    /// has happened, and a disposal that comes too early can cancel it. With an immediate subscribe, it has happened by
    /// the time <c>SubscribeAsync</c> returns.
    /// </remarks>
    [BenchmarkCategory("Concurrency")]
    public class SubscribeOnDisposeBenchmarks : BenchmarkBase
    {
        private readonly DisposalSource _source = new();

        [Benchmark]
        public ValueTask Dispose_Immediate() => SubscribeAndDisposeAsync(ImmediateAsyncScheduler.Instance);

        [Benchmark]
        [BenchmarkCategory("CrossThread")]
        public ValueTask Dispose_TaskPool() => SubscribeAndDisposeAsync(TaskPoolAsyncScheduler.Default);

        private async ValueTask SubscribeAndDisposeAsync(IAsyncScheduler disposeScheduler)
        {
            _source.Disposed.Reset();
            var subscription = await _source.SubscribeOn(ImmediateAsyncScheduler.Instance, disposeScheduler).SubscribeNoWaitAsync(Consumer).ConfigureAwait(false);
            await subscription.DisposeAsync().ConfigureAwait(false);
            await _source.Disposed.WaitAsync().ConfigureAwait(false);
        }

        /// <summary>Never produces an element, and signals when its subscription is disposed. It is its own subscription.</summary>
        private sealed class DisposalSource : IAsyncObservable<int>, IAsyncDisposable
        {
            public CompletionSignal Disposed { get; } = new();

            public ValueTask<IAsyncDisposable> SubscribeAsync(IAsyncObserver<int> observer) => new(this);

            public ValueTask DisposeAsync()
            {
                Disposed.Set();
                return default;
            }
        }
    }
}
