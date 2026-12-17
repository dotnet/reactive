// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.StandardSequence
{
    /// <summary>
    /// S1: <c>Cast</c> and <c>OfType</c> over a boxed (<c>object</c>) source. The N ints are boxed once in
    /// <c>[GlobalSetup]</c> and replayed by an <see cref="ArraySource{T}"/>, so the measured region contains the cast/type-test
    /// per element but no per-element boxing.
    /// </summary>
    [BenchmarkCategory("StandardSequence")]
    public class CastOfTypeBenchmarks : OperatorBenchmarkBase
    {
        private ArraySource<object> _boxed = default!;

        [GlobalSetup]
        public void Setup()
        {
            var boxed = new object[N];
            for (var i = 0; i < boxed.Length; i++)
            {
                boxed[i] = i + 1;
            }

            _boxed = new ArraySource<object>(boxed);
        }

        [Benchmark]
        public void Cast() => _boxed.Cast<int>().SubscribeConsume(Consumer);

        [Benchmark]
        public void OfType() => _boxed.OfType<int>().SubscribeConsume(Consumer);
    }
}
