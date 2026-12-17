// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Multiple
{
    /// <summary>
    /// Combining-category exemplar (S1): <c>Merge</c> across a varying number of cold sources. Total emitted
    /// work is held ~constant: each source emits <c>1,000,000 / Sources</c> elements.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The two rows differ only in the source. In <c>Merge</c> the sources are cold <c>Range</c>s on the default
    /// <c>CurrentThreadScheduler</c>. Each <c>Range</c> step reschedules itself on the shared trampoline, so all
    /// k sources stay live and interleave, and the trampoline queue holds about one item per source. That queue
    /// is a binary heap, so every element costs O(log k) queue work, and with many sources that cost dominates
    /// the row (about 82 ms at 2 sources against 273 ms at 1,000, for the same 1M elements). The row measures
    /// <c>Merge</c> plus trampoline fan-in, not <c>Merge</c>'s per-source bookkeeping.
    /// </para>
    /// <para>
    /// <c>Merge_ArraySource</c> uses <see cref="ArraySource{T}"/> inputs, which push their whole array inside
    /// <c>Subscribe</c> with no scheduler, so the sources run one after another. The row shows <c>Merge</c>'s
    /// own cost: about 15–22 ms per 1M elements whatever the source count, with the per-source bookkeeping
    /// visible in the Allocated column (about 127 B per source).
    /// </para>
    /// </remarks>
    [BenchmarkCategory("Multiple")]
    public class MergeBenchmarks
    {
        [Params(2, 10, 100, 1000)]
        public int Sources;

        private readonly Consumer _consumer = new();
        private IObservable<int>[] _sources = default!;
        private IObservable<int>[] _arraySources = default!;

        [GlobalSetup]
        public void Setup()
        {
            var per = 1_000_000 / Sources;
            _sources = new IObservable<int>[Sources];
            _arraySources = new IObservable<int>[Sources];
            for (var i = 0; i < Sources; i++)
            {
                _sources[i] = Observable.Range(i * per, per);

                var items = new int[per];
                for (var j = 0; j < per; j++)
                {
                    items[j] = i * per + j;
                }

                _arraySources[i] = new ArraySource<int>(items);
            }
        }

        [Benchmark]
        public void Merge() => Observable.Merge(_sources).SubscribeConsume(_consumer);

        [Benchmark]
        public void Merge_ArraySource() => Observable.Merge(_arraySources).SubscribeConsume(_consumer);
    }
}
