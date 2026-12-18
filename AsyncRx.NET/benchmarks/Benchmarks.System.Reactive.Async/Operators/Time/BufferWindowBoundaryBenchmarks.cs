// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Reactive.Linq;
using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;

using Benchmarks.System.Reactive.Async.Infrastructure;

namespace Benchmarks.System.Reactive.Async.Operators.Time
{
    /// <summary>
    /// Hot: <c>Buffer</c> and <c>Window</c> closed by a second observable rather than by time or count. The boundary
    /// <see cref="PushSource{T}"/> fires after every 16th element. The closing-selector forms resubscribe to the
    /// boundary source for every buffer or window. Windows are flattened through <c>Merge</c>.
    /// </summary>
    [BenchmarkCategory("Time", "Hot")]
    public class BufferWindowBoundaryBenchmarks
    {
        [Params(1_000, 10_000, 100_000)]
        public int N;

        private readonly Consumer _consumer = new();

        [Benchmark]
        public ValueTask Buffer_Boundaries()
        {
            var source = new PushSource<int>();
            var boundary = new PushSource<int>();
            return RunAsync(source.Buffer(boundary), source, boundary);
        }

        [Benchmark]
        public ValueTask Buffer_ClosingSelector()
        {
            var source = new PushSource<int>();
            var boundary = new PushSource<int>();
            return RunAsync(source.Buffer(() => boundary), source, boundary);
        }

        [Benchmark]
        public ValueTask Window_Boundaries()
        {
            var source = new PushSource<int>();
            var boundary = new PushSource<int>();
            return RunAsync(source.Window(boundary).Merge(), source, boundary);
        }

        [Benchmark]
        public ValueTask Window_ClosingSelector()
        {
            var source = new PushSource<int>();
            var boundary = new PushSource<int>();
            return RunAsync(source.Window(() => boundary).Merge(), source, boundary);
        }

        private ValueTask RunAsync<TResult>(IAsyncObservable<TResult> pipeline, PushSource<int> source, PushSource<int> boundary)
        {
            var sink = Sinks.For<TResult>(_consumer);
            return RunProtocolAsync(pipeline, source, boundary, N, sink, sink.Completion);
        }

        /// <summary>
        /// The protocol every row runs, shared with <see cref="SelfCheck"/>: push 0..n-1 into
        /// <paramref name="source"/> with a boundary after every 16th element, then complete the source. Completing
        /// the source emits the last buffer or window and completes the output, so no final boundary is needed.
        /// </summary>
        /// <remarks>
        /// Every <see cref="PushSource{T}"/> call runs inline, so the protocol is synchronous and
        /// <paramref name="done"/> must already be set when it ends. If it is not, the row throws instead of waiting
        /// for a completion that nothing would deliver.
        /// </remarks>
        internal static async ValueTask RunProtocolAsync<TResult>(
            IAsyncObservable<TResult> pipeline,
            PushSource<int> source,
            PushSource<int> boundary,
            int n,
            IAsyncObserver<TResult> observer,
            CompletionSignal done)
        {
            await pipeline.SubscribeAsync(observer).ConfigureAwait(false);

            for (var i = 0; i < n; i++)
            {
                await source.OnNextAsync(i).ConfigureAwait(false);
                if ((i & 15) == 15)
                {
                    await boundary.OnNextAsync(i).ConfigureAwait(false);
                }
            }

            await source.OnCompletedAsync().ConfigureAwait(false);
            if (!done.IsSet)
            {
                throw new InvalidOperationException("The pipeline did not complete when its source completed.");
            }

            await done.WaitAsync().ConfigureAwait(false);
        }
    }
}
