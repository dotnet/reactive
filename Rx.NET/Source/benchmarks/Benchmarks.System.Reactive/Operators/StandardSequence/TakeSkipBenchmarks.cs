// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.StandardSequence
{
    /// <summary>
    /// S1: the count/predicate-based Take/Skip family (the time-based variants live under Operators/Time).
    /// Every row is offered 2N elements. <c>Take</c> and <c>TakeWhile</c> unsubscribe part-way, which stops the source.
    /// </summary>
    [BenchmarkCategory("StandardSequence")]
    public class TakeSkipBenchmarks : OperatorBenchmarkBase
    {
        private readonly PushSource<int> _source = new();

        private Func<int, bool> _upToN = default!;

        // The predicate depends on N, so it is built once here: the measured region then allocates no delegate for it.
        [GlobalSetup]
        public void Setup()
        {
            var n = N;
            _upToN = v => v <= n;
        }

        [Benchmark]
        public void Take()
        {
            _source.Take(N).SubscribeConsume(Consumer);
            _source.PushUntilUnsubscribed(2 * N);
        }

        [Benchmark]
        public void Skip() => BenchmarkSources.Range(1, 2 * N).Skip(N).SubscribeConsume(Consumer);

        [Benchmark]
        public void TakeWhile()
        {
            _source.TakeWhile(_upToN).SubscribeConsume(Consumer);
            _source.PushUntilUnsubscribed(2 * N);
        }

        [Benchmark]
        public void SkipWhile()
        {
            BenchmarkSources.Range(1, 2 * N).SkipWhile(_upToN).SubscribeConsume(Consumer);
        }
    }
}
