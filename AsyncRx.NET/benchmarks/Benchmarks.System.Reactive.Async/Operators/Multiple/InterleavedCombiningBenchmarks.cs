// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Reactive.Linq;
using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;

using Benchmarks.System.Reactive.Async.Infrastructure;

namespace Benchmarks.System.Reactive.Async.Operators.Multiple
{
    /// <summary>
    /// Hot: the combining operators with two <see cref="PushSource{T}"/>s pushed alternately (left, right, left,
    /// ...), N/2 pushes each. Cold sources run one after the other, so they never exercise the interleaved path
    /// (Zip pairing immediately, CombineLatest emitting on both sides). Each push is awaited, so the interleaving
    /// is deterministic without virtual time. Every row uses the same driver,
    /// <see cref="Pump.RunHotPairAsync{TResult}"/>: the pushes, then both sources complete. <see cref="ZipBenchmarks"/>
    /// measures Zip's cold shape, in which the pairing queue grows to N.
    /// </summary>
    [BenchmarkCategory("Multiple")]
    public class InterleavedCombiningBenchmarks
    {
        [Params(1_000, 10_000, 100_000)]
        public int N;

        private readonly Consumer _consumer = new();

        [Benchmark]
        public ValueTask Zip()
        {
            var a = new PushSource<int>();
            var b = new PushSource<int>();
            return RunAsync(a.Zip(b, static (x, y) => x + y), a, b);
        }

        [Benchmark]
        public ValueTask CombineLatest()
        {
            var a = new PushSource<int>();
            var b = new PushSource<int>();
            return RunAsync(a.CombineLatest(b, static (x, y) => x + y), a, b);
        }

        [Benchmark]
        public ValueTask WithLatestFrom()
        {
            var a = new PushSource<int>();
            var b = new PushSource<int>();
            return RunAsync(a.WithLatestFrom(b, static (x, y) => x + y), a, b);
        }

        [Benchmark]
        public ValueTask Merge()
        {
            var a = new PushSource<int>();
            var b = new PushSource<int>();
            return RunAsync(new ArrayAsyncSource<IAsyncObservable<int>>(new IAsyncObservable<int>[] { a, b }).Merge(), a, b);
        }

        [Benchmark]
        public ValueTask Amb()
        {
            var a = new PushSource<int>();
            var b = new PushSource<int>();
            return RunAsync(a.Amb(b), a, b);
        }

        private ValueTask RunAsync(IAsyncObservable<int> pipeline, PushSource<int> a, PushSource<int> b) =>
            pipeline.RunHotPairAsync(a, b, N / 2, _consumer);
    }
}
