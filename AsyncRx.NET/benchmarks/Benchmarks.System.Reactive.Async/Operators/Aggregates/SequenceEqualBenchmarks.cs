// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Collections.Generic;
using System.Reactive.Linq;
using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Async.Infrastructure;

namespace Benchmarks.System.Reactive.Async.Operators.Aggregates
{
    /// <summary>
    /// S1 (gated sweep): <c>SequenceEqual</c> over two equal sources of N, with the default and an explicit
    /// comparer. It takes an <c>AsyncGate</c> per element from either side.
    /// </summary>
    /// <remarks>
    /// The cold rows measure the buffered case. <c>SequenceEqual</c> subscribes to the first source and then the
    /// second, and the cold <c>Range</c> pushes all N elements inside <c>SubscribeAsync</c>, so every left element
    /// is queued before the right source starts: the queue grows to N (about 8.4 B per element, 8.39 MB at
    /// N = 1,000,000) and each right element then dequeues one. <c>SequenceEqual_Interleaved</c> pushes the two
    /// sides alternately into <see cref="PushSource{T}"/>s, so each left element is matched as soon as its right
    /// partner arrives and the queue never holds more than one element (about 1 KB per invocation, whatever N is).
    /// </remarks>
    [BenchmarkCategory("Aggregates")]
    public class SequenceEqualBenchmarks : GatedOperatorBenchmarkBase
    {
        [Benchmark]
        public ValueTask SequenceEqual_Interleaved()
        {
            var a = new PushSource<int>();
            var b = new PushSource<int>();
            return a.SequenceEqual(b).RunHotPairAsync(a, b, N, Consumer);
        }

        [Benchmark]
        public ValueTask SequenceEqual() =>
            BenchmarkSources.Range(N).SequenceEqual(BenchmarkSources.Range(N)).SubscribeConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask SequenceEqual_Comparer() =>
            BenchmarkSources.Range(N).SequenceEqual(BenchmarkSources.Range(N), EqualityComparer<int>.Default).SubscribeConsumeAsync(Consumer);
    }
}
