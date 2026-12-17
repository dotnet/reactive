// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Collections.Generic;
using System.Reactive.Linq;
using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Async.Infrastructure;

namespace Benchmarks.System.Reactive.Async.Operators.Single
{
    /// <summary>
    /// S1: <c>DistinctUntilChanged</c> over the strictly increasing source <c>1..N</c>: plain, with a key selector
    /// (synchronous and <c>ValueTask</c>), and with a comparer. In the plain and comparer rows every element
    /// passes (N delivered). The key rows use <c>v &gt;&gt; 1</c>, which pairs up neighbouring values, so about
    /// every second element is suppressed (N/2 + 1 delivered, 51 at N = 100). Compare ns/N between the two kinds of
    /// row with that in mind.
    /// </summary>
    [BenchmarkCategory("Single")]
    public class DistinctUntilChangedBenchmarks : OperatorBenchmarkBase
    {
        [Benchmark]
        public ValueTask DistinctUntilChanged() =>
            BenchmarkSources.Range(N).DistinctUntilChanged().SubscribeConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask DistinctUntilChanged_Key() =>
            BenchmarkSources.Range(N).DistinctUntilChanged(static v => v >> 1).SubscribeConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask DistinctUntilChanged_Key_Async() =>
            BenchmarkSources.Range(N).DistinctUntilChanged(static v => new ValueTask<int>(v >> 1)).SubscribeConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask DistinctUntilChanged_Comparer() =>
            BenchmarkSources.Range(N).DistinctUntilChanged(EqualityComparer<int>.Default).SubscribeConsumeAsync(Consumer);
    }
}
