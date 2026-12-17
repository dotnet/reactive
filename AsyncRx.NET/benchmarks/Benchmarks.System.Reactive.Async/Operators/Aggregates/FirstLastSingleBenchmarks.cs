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
    /// S1: the element operators that scan everything, <c>Last</c> and <c>LastOrDefault</c>. The AsyncRx
    /// <c>*Async</c> aliases forward to these and are not measured separately.
    /// </summary>
    /// <remarks>
    /// <c>First</c>, <c>FirstOrDefault</c>, <c>Single</c> and <c>SingleOrDefault</c> do the same work whatever the
    /// source length, so they are in <see cref="EarlyTerminationBenchmarks"/>, which has no N sweep.
    /// </remarks>
    [BenchmarkCategory("Aggregates")]
    public class FirstLastSingleBenchmarks : OperatorBenchmarkBase
    {
        [Benchmark]
        public ValueTask Last() =>
            BenchmarkSources.Range(N).Last().SubscribeConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask LastOrDefault() =>
            BenchmarkSources.Range(N).LastOrDefault().SubscribeConsumeAsync(Consumer);
    }
}
