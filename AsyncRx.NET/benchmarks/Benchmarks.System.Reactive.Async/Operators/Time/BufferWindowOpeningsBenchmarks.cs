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
    /// Hot: <c>Buffer</c> and <c>Window</c> with an openings observable and a closing selector. Three
    /// <see cref="PushSource{T}"/> instances drive them: the source, the openings (pushed before every 16th
    /// element, from element 0) and the closing (pushed after the 16th element of each window). The windows do not
    /// overlap, so one closing source serves every window: each opening subscribes the closing selector's result
    /// again. Windows are flattened through <c>Merge</c>; <c>Buffer</c> is built by the library as
    /// <c>Window(...).SelectMany(w =&gt; w.ToList())</c>.
    /// </summary>
    /// <remarks>
    /// The library defines both operators as a <c>GroupJoin</c> of the openings (left) with the source (right),
    /// which completes when the <i>openings</i> complete and does not complete the open windows. So the benchmark
    /// closes the last window, if it is still open, then completes the source and the openings.
    /// </remarks>
    [BenchmarkCategory("Time", "Hot")]
    public class BufferWindowOpeningsBenchmarks
    {
        [Params(1_000, 10_000, 100_000)]
        public int N;

        private readonly Consumer _consumer = new();

        [Benchmark]
        public ValueTask Buffer_Openings_ClosingSelector()
        {
            var source = new PushSource<int>();
            var openings = new PushSource<int>();
            var closing = new PushSource<int>();
            return RunAsync(source.Buffer(openings, _ => closing), source, openings, closing);
        }

        [Benchmark]
        public ValueTask Window_Openings_ClosingSelector()
        {
            var source = new PushSource<int>();
            var openings = new PushSource<int>();
            var closing = new PushSource<int>();
            return RunAsync(source.Window(openings, _ => closing).Merge(), source, openings, closing);
        }

        private ValueTask RunAsync<TResult>(IAsyncObservable<TResult> pipeline, PushSource<int> source, PushSource<int> openings, PushSource<int> closing)
        {
            var sink = Sinks.For<TResult>(_consumer);
            return RunProtocolAsync(pipeline, source, openings, closing, N, sink, sink.Completion);
        }

        /// <summary>
        /// The protocol every row runs, shared with <see cref="SelfCheck"/>: push 0..n-1 into
        /// <paramref name="source"/>, with an opening before every 16th element and a closing after it, close the last
        /// window if it is still open, then complete the source and the openings.
        /// </summary>
        /// <remarks>
        /// Every <see cref="PushSource{T}"/> call runs inline, so the protocol is synchronous and
        /// <paramref name="done"/> must already be set when it ends. If it is not, the row throws instead of waiting
        /// for a completion that nothing would deliver.
        /// </remarks>
        internal static async ValueTask RunProtocolAsync<TResult>(
            IAsyncObservable<TResult> pipeline,
            PushSource<int> source,
            PushSource<int> openings,
            PushSource<int> closing,
            int n,
            IAsyncObserver<TResult> observer,
            CompletionSignal done)
        {
            await pipeline.SubscribeAsync(observer).ConfigureAwait(false);

            for (var i = 0; i < n; i++)
            {
                if ((i & 15) == 0)
                {
                    await openings.OnNextAsync(i).ConfigureAwait(false);
                }

                await source.OnNextAsync(i).ConfigureAwait(false);

                if ((i & 15) == 15)
                {
                    await closing.OnNextAsync(i).ConfigureAwait(false);
                }
            }

            if (((n - 1) & 15) != 15)
            {
                // The last window is still open.
                await closing.OnNextAsync(-1).ConfigureAwait(false);
            }

            await source.OnCompletedAsync().ConfigureAwait(false);
            await openings.OnCompletedAsync().ConfigureAwait(false);
            if (!done.IsSet)
            {
                throw new InvalidOperationException("The pipeline did not complete when its source and openings completed.");
            }

            await done.WaitAsync().ConfigureAwait(false);
        }
    }
}
