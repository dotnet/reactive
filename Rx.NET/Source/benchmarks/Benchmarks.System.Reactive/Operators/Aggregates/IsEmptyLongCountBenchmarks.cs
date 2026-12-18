// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Aggregates
{
    /// <summary>
    /// S1: <c>LongCount</c>, which drains the stream. <c>IsEmpty</c> stops at the first element, so it is in
    /// <see cref="EarlyTerminationBenchmarks"/>, which has no N sweep.
    /// </summary>
    [BenchmarkCategory("Aggregates")]
    public class IsEmptyLongCountBenchmarks : OperatorBenchmarkBase
    {
        [Benchmark]
        public void LongCount() => BenchmarkSources.Range(1, N).LongCount().SubscribeConsume(Consumer);
    }
}
