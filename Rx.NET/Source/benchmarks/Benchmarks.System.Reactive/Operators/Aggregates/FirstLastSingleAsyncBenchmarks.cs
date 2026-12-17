// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Aggregates
{
    /// <summary>
    /// S1: the non-blocking <c>*Async</c> element selectors (each returns a single-value observable).
    /// <c>Last*</c> drains the stream; <c>Single*</c> uses a predicate matching exactly one element (so it must scan
    /// the whole stream to confirm uniqueness). <c>First*</c> stops at the first element, so it is in
    /// <see cref="EarlyTerminationBenchmarks"/>, which has no N sweep.
    /// </summary>
    [BenchmarkCategory("Aggregates")]
    public class FirstLastSingleAsyncBenchmarks : OperatorBenchmarkBase
    {
        [Benchmark]
        public void LastAsync() => BenchmarkSources.Range(1, N).LastAsync().SubscribeConsume(Consumer);

        [Benchmark]
        public void LastOrDefaultAsync() => BenchmarkSources.Range(1, N).LastOrDefaultAsync().SubscribeConsume(Consumer);

        [Benchmark]
        public void SingleAsync() => BenchmarkSources.Range(1, N).SingleAsync(static v => v == 1).SubscribeConsume(Consumer);

        [Benchmark]
        public void SingleOrDefaultAsync() => BenchmarkSources.Range(1, N).SingleOrDefaultAsync(static v => v == 1).SubscribeConsume(Consumer);
    }
}
