// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Multiple
{
    /// <summary>
    /// S1: the <c>Merge</c> overload with a concurrency cap subscribes to at most 4 inner sequences at a time,
    /// queueing the rest — a distinct code path from the unbounded array/nested Merge. The N inner sequences
    /// are built in <c>[GlobalSetup]</c> and arrive before any of them emits, so 4 are live and N - 4 are queued; each one
    /// that completes lets the next in. Total emitted work stays ~constant across N (inner size <c>1,000,000 / N</c>).
    /// </summary>
    [BenchmarkCategory("Multiple")]
    public class MergeMaxConcurrencyBenchmarks : OperatorBenchmarkBase
    {
        private int _innerSize;
        private PushSource<int>[] _inners = default!;
        private IObservable<IObservable<int>> _outer = default!;

        [GlobalSetup]
        public void Setup()
        {
            _innerSize = 1_000_000 / N;
            _inners = Pump.CreateSources(N);
            _outer = new ArraySource<IObservable<int>>(_inners);
        }

        [Benchmark]
        public void Merge_MaxConcurrency()
        {
            _outer.Merge(4).SubscribeConsume(Consumer);
            _inners.PushOneByOne(_innerSize);
        }
    }
}
