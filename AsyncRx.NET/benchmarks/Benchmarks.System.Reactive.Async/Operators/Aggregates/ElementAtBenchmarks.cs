// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Reactive.Linq;
using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Async.Infrastructure;

namespace Benchmarks.System.Reactive.Async.Operators.Aggregates
{
    /// <summary>
    /// S1: <c>ElementAt</c> and <c>ElementAtOrDefault</c> for the last element, so the whole source is scanned.
    /// </summary>
    /// <remarks>
    /// Both terminate on the last element, just before the source completes, so they are driven by
    /// <see cref="Pump.RunUntilDoneAsync{TState, TResult}"/>, which stops once the sink has terminated and never sends
    /// the source's completion. Over the cold <c>Range</c>, that completion would reach an <c>ElementAt</c> observer
    /// that has already terminated. The operator keeps no record of having terminated, so it throws and catches an
    /// <c>ArgumentOutOfRangeException</c> on every call: about 1.5 to 1.8 µs and 232 B, most of the row at N = 1.
    /// <c>ElementAtOrDefault</c> does not throw, but uses the same driver so that the two rows stay like for like.
    /// </remarks>
    [BenchmarkCategory("Aggregates")]
    public class ElementAtBenchmarks : OperatorBenchmarkBase
    {
        [Benchmark]
        public ValueTask ElementAt() =>
            Pump.RunUntilDoneAsync(N, Consumer, N - 1, static (s, index) => s.ElementAt(index));

        [Benchmark]
        public ValueTask ElementAtOrDefault() =>
            Pump.RunUntilDoneAsync(N, Consumer, N - 1, static (s, index) => s.ElementAtOrDefault(index));
    }
}
