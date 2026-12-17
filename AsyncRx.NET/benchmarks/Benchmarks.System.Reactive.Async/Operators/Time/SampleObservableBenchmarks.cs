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
    /// Hot: <c>Sample(sampler)</c> where both the source and the sampler are <see cref="PushSource{T}"/>s; the
    /// sampler fires after every fourth element. No virtual time is needed. <c>Sample(sampler)</c> completes the
    /// output at the first sample after the source completes, as Rx's does, so the benchmark fires one final sample.
    /// </summary>
    [BenchmarkCategory("Time", "Hot")]
    public class SampleObservableBenchmarks
    {
        [Params(1_000, 10_000, 100_000)]
        public int N;

        private readonly Consumer _consumer = new();

        [Benchmark]
        public ValueTask Sample_Observable()
        {
            var sink = Sinks.For<int>(_consumer);
            return RunProtocolAsync(new PushSource<int>(), new PushSource<int>(), N, sink, sink.Completion);
        }

        /// <summary>
        /// The row's protocol, shared with <see cref="SelfCheck"/>: push 0..n-1 into <paramref name="source"/> with
        /// a sample after every fourth element, complete the source, then fire one final sample.
        /// </summary>
        /// <remarks>
        /// Every <see cref="PushSource{T}"/> call runs inline, so the protocol is synchronous and
        /// <paramref name="done"/> must already be set when it ends. If it is not, the row throws instead of waiting
        /// for a completion that nothing would deliver.
        /// </remarks>
        internal static async ValueTask RunProtocolAsync(
            PushSource<int> source,
            PushSource<int> sampler,
            int n,
            IAsyncObserver<int> observer,
            CompletionSignal done)
        {
            await source.Sample(sampler).SubscribeAsync(observer).ConfigureAwait(false);

            for (var i = 0; i < n; i++)
            {
                await source.OnNextAsync(i).ConfigureAwait(false);
                if ((i & 3) == 3)
                {
                    await sampler.OnNextAsync(i).ConfigureAwait(false);
                }
            }

            // Sample(sampler) completes at the next sample after the source completes (Rx's Sample(sampler) does the
            // same), so one final tick is needed.
            await source.OnCompletedAsync().ConfigureAwait(false);
            if (!done.IsSet)
            {
                await sampler.OnNextAsync(-1).ConfigureAwait(false);
            }

            if (!done.IsSet)
            {
                throw new InvalidOperationException("The pipeline did not complete at the first sample after its source completed.");
            }

            await done.WaitAsync().ConfigureAwait(false);
        }
    }
}
