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
    /// S1: the count- and predicate-based filters. <c>Take</c> and <c>Skip</c> split at N/2. The <c>TakeWhile</c>
    /// predicates pass every element, so the predicate runs N times. The <c>SkipWhile</c> predicates also split at
    /// N/2: <c>SkipWhile</c> stops calling its predicate once it first returns false, so the predicate runs
    /// N/2 + 1 times and the second half passes through unchecked.
    /// </summary>
    /// <remarks>
    /// The <c>SkipWhile</c> predicates depend on N, so they are built once in <c>[GlobalSetup]</c> and the measured
    /// region allocates no delegate for them.
    /// <para>
    /// Design note: when <c>Take(count)</c> completes early over a cold source that pushes inside
    /// <c>SubscribeAsync</c> (such as <c>Range</c> on the immediate scheduler), the source has not yet returned its
    /// subscription, so it cannot be cancelled. It pushes its remaining N/2 elements into an observer that drops
    /// them. <c>Take</c> is therefore driven by <see cref="Pump.RunUntilDoneAsync{TState, TResult}"/>, which pushes
    /// into a hot source and stops once the sink has terminated, so the row measures only the work <c>Take</c>
    /// needs.
    /// </para>
    /// </remarks>
    [BenchmarkCategory("StandardSequence")]
    public class TakeSkipBenchmarks : OperatorBenchmarkBase
    {
        private Func<int, bool> _inFirstHalf = default!;
        private Func<int, ValueTask<bool>> _inFirstHalfAsync = default!;

        [GlobalSetup]
        public void Setup()
        {
            var half = N / 2;
            _inFirstHalf = v => v <= half;
            _inFirstHalfAsync = v => new ValueTask<bool>(v <= half);
        }

        [Benchmark]
        public ValueTask Take() =>
            Pump.RunUntilDoneAsync(N, Consumer, Math.Max(1, N / 2), static (s, count) => s.Take(count));

        [Benchmark]
        public ValueTask Skip() =>
            BenchmarkSources.Range(N).Skip(N / 2).SubscribeConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask TakeWhile() =>
            BenchmarkSources.Range(N).TakeWhile(static v => v > 0).SubscribeConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask TakeWhile_Async() =>
            BenchmarkSources.Range(N).TakeWhile(static v => new ValueTask<bool>(v > 0)).SubscribeConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask SkipWhile() =>
            BenchmarkSources.Range(N).SkipWhile(_inFirstHalf).SubscribeConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask SkipWhile_Async() =>
            BenchmarkSources.Range(N).SkipWhile(_inFirstHalfAsync).SubscribeConsumeAsync(Consumer);
    }
}
