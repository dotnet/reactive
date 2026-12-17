// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Single
{
    /// <summary>
    /// S4: an N-deep chain <c>Empty().Prepend(0).Append(0).Prepend(1).Append(1)…</c>, with N links of one
    /// <c>Prepend</c> and one <c>Append</c> each. Rx collapses a chained <c>Append</c>/<c>Prepend</c> on the same
    /// scheduler into one operator that holds the values in two linked lists, instead of nesting 2N operators. These
    /// rows guard that optimisation: if it stopped applying, construction would allocate 2N nested operators and
    /// subscription would recurse 2N levels deep.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>Chain_Full</c> (baseline) builds the chain, subscribes and drains it. <c>Chain_Create</c> only builds the
    /// chain and returns it unsubscribed. <c>Chain_Subscribe</c> subscribes to and drains a chain built in
    /// <c>[GlobalSetup]</c>, so it measures the subscription and the 2N emitted values only.
    /// </para>
    /// <para>
    /// N is the chain depth and each link emits two values, so <c>ns/N</c> and <c>B/N</c> read as per link
    /// (two elements). The sweep stops at 10,000 links. The chain uses the default scheduler,
    /// <c>ImmediateScheduler</c>, which is not long-running, so the collapsed operator emits each value with one
    /// recursive <c>Schedule</c> call.
    /// </para>
    /// </remarks>
    [BenchmarkCategory("Single")]
    public class AppendPrependChainBenchmarks : BenchmarkBase
    {
        private IObservable<int> _prebuilt = default!;

        [Params(1, 10, 100, 1_000, 10_000)]
        public int N;

        [GlobalSetup]
        public void Setup() => _prebuilt = Build(N);

        [Benchmark(Baseline = true)]
        public void Chain_Full() => Build(N).SubscribeConsume(Consumer);

        [Benchmark]
        public IObservable<int> Chain_Create() => Build(N);

        [Benchmark]
        public void Chain_Subscribe() => _prebuilt.SubscribeConsume(Consumer);

        private static IObservable<int> Build(int depth)
        {
            var chain = Observable.Empty<int>();
            for (var i = 0; i < depth; i++)
            {
                chain = chain.Prepend(i).Append(i);
            }

            return chain;
        }
    }
}
