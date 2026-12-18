// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Reactive.Linq;
using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Async.Infrastructure;

namespace Benchmarks.System.Reactive.Async.Operators.StandardSequence
{
    /// <summary>
    /// S1 (variant sweep): the index-taking overloads of Select, Where, SkipWhile and TakeWhile, synchronous and
    /// <c>ValueTask</c>-returning. The indexed SelectMany overloads are in <see cref="SelectManyOverloadBenchmarks"/>.
    /// </summary>
    /// <remarks>
    /// The <c>TakeWhile</c> predicates pass every element, so the predicate runs N times. The <c>SkipWhile</c>
    /// predicates split at N/2: <c>SkipWhile</c> stops calling its predicate once it first returns false, so the
    /// predicate runs N/2 + 1 times. Those predicates depend on N, so they are built once in <c>[GlobalSetup]</c> and
    /// the measured region allocates no delegate for them.
    /// </remarks>
    [BenchmarkCategory("StandardSequence")]
    public class IndexedOperatorBenchmarks : OperatorVariantBenchmarkBase
    {
        private Func<int, int, bool> _inFirstHalf = default!;
        private Func<int, int, ValueTask<bool>> _inFirstHalfAsync = default!;

        [GlobalSetup]
        public void Setup()
        {
            var half = N / 2;
            _inFirstHalf = (v, i) => i < half;
            _inFirstHalfAsync = (v, i) => new ValueTask<bool>(i < half);
        }

        [Benchmark]
        public ValueTask Select_Indexed() =>
            BenchmarkSources.Range(N).Select(static (v, i) => v + i).SubscribeConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask Select_Indexed_Async() =>
            BenchmarkSources.Range(N).Select(static (v, i) => new ValueTask<int>(v + i)).SubscribeConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask Where_Indexed() =>
            BenchmarkSources.Range(N).Where(static (v, i) => (i & 1) == 0).SubscribeConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask Where_Indexed_Async() =>
            BenchmarkSources.Range(N).Where(static (v, i) => new ValueTask<bool>((i & 1) == 0)).SubscribeConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask SkipWhile_Indexed() =>
            BenchmarkSources.Range(N).SkipWhile(_inFirstHalf).SubscribeConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask SkipWhile_Indexed_Async() =>
            BenchmarkSources.Range(N).SkipWhile(_inFirstHalfAsync).SubscribeConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask TakeWhile_Indexed() =>
            BenchmarkSources.Range(N).TakeWhile(static (v, i) => i >= 0).SubscribeConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask TakeWhile_Indexed_Async() =>
            BenchmarkSources.Range(N).TakeWhile(static (v, i) => new ValueTask<bool>(i >= 0)).SubscribeConsumeAsync(Consumer);
    }
}
