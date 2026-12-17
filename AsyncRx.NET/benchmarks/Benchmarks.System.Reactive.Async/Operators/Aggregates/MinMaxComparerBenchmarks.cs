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
    /// S1 (variant sweep): the generic <c>Min</c>/<c>Max</c>, with an explicit comparer and without one. Over
    /// <c>int</c>, <c>.Min()</c> binds the <c>int</c>-specific overload (measured in
    /// <see cref="MinMaxAverageBenchmarks"/>), so the <c>_NoComparer</c> rows name the type argument
    /// (<c>.Min&lt;int&gt;()</c>) to reach the generic overload, which uses <see cref="Comparer{T}.Default"/>.
    /// </summary>
    [BenchmarkCategory("Aggregates")]
    public class MinMaxComparerBenchmarks : OperatorVariantBenchmarkBase
    {
        [Benchmark]
        public ValueTask Min_Generic() =>
            BenchmarkSources.Range(N).Min(Comparer<int>.Default).SubscribeConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask Max_Generic() =>
            BenchmarkSources.Range(N).Max(Comparer<int>.Default).SubscribeConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask Min_Generic_NoComparer() =>
            BenchmarkSources.Range(N).Min<int>().SubscribeConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask Max_Generic_NoComparer() =>
            BenchmarkSources.Range(N).Max<int>().SubscribeConsumeAsync(Consumer);
    }
}
