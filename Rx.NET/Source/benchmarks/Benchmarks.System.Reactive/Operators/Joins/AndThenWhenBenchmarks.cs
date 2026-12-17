// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Joins
{
    /// <summary>
    /// Join-patterns-category exemplar (S1): <c>And</c>/<c>Then</c>/<c>When</c> (the Rx join calculus) pairs
    /// elements from two sources, which are pushed in turn, so at most one element waits for its match.
    /// </summary>
    [BenchmarkCategory("Joins")]
    public class AndThenWhenBenchmarks
    {
        private readonly PushSource<int>[] _sources = Pump.CreateSources(2);

        [Params(100, 1_000, 10_000, 100_000)]
        public int N;

        private readonly Consumer _consumer = new();

        [Benchmark]
        public void When()
        {
            var left = _sources[0];
            var right = _sources[1];

            Observable.When(left.And(right).Then(static (a, b) => a + b))
                .SubscribeConsume(_consumer);
            _sources.PushInTurn(2, N);
        }
    }
}
