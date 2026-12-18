// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Lifecycle
{
    /// <summary>
    /// Decomposes a pipeline's cost into construction vs subscription+drain (the legacy Prepend_Create/_Subscribe
    /// technique). <c>_Full</c> (baseline) does everything; <c>_Create</c> only builds the operator chain (returns
    /// it unsubscribed); <c>_Subscribe</c> subscribes and drains a pipeline pre-built in <c>[GlobalSetup]</c>. The
    /// Ratio isolates producer-construction from per-subscription sink allocation + per-element cost.
    /// </summary>
    /// <remarks>
    /// <c>_Create</c> does the same constant work at every N, so the class sweeps only two points instead of the
    /// full throughput range: N = 1, where subscription and construction dominate <c>_Full</c>, and N = 1,000,
    /// where per-element cost does. The full <c>Select</c> sweep is in <c>SelectBenchmarks</c>. The <c>ns/N</c>
    /// and <c>B/N</c> columns do not apply to <c>_Create</c>; read its Mean and Allocated columns instead.
    /// </remarks>
    [BenchmarkCategory("Lifecycle")]
    public class ConstructionBenchmarks : BenchmarkBase
    {
        [Params(1, 1_000)]
        public int N;

        private IObservable<int> _prebuilt = default!;

        [GlobalSetup]
        public void Setup() => _prebuilt = BenchmarkSources.Range(1, N).Select(static v => v + 1);

        [Benchmark(Baseline = true)]
        public void Select_Full() => BenchmarkSources.Range(1, N).Select(static v => v + 1).SubscribeConsume(Consumer);

        [Benchmark]
        public IObservable<int> Select_Create() => BenchmarkSources.Range(1, N).Select(static v => v + 1);

        [Benchmark]
        public void Select_Subscribe() => _prebuilt.SubscribeConsume(Consumer);
    }
}
