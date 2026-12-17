// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Multiple
{
    /// <summary>
    /// S1: N-ary <c>CombineLatest</c> across a varying number of cold sources — the variadic
    /// <c>IList</c>-selector overload, whose sink tracks a per-source "has latest" array (a distinct code path
    /// from the specialised binary overload in <see cref="CombineLatestBenchmarks"/>). Total emitted work is held
    /// ~constant: each source emits <c>1,000,000 / Sources</c> elements.
    /// </summary>
    /// <remarks>
    /// The sources are cold <c>Range</c>s on the default <c>CurrentThreadScheduler</c>, so they interleave element
    /// by element on the shared trampoline. That interleaving is what makes the operator re-combine on every
    /// change, so the sources are deliberately not synchronous: an <see cref="ArraySource{T}"/> would run each
    /// source to completion inside <c>Subscribe</c>, and only the last source would produce output. The price is
    /// that each element also pays for <c>Range</c>'s per-element reschedule and for the trampoline queue, a
    /// binary heap holding about one item per source (O(log k) per element). Read the sweep as
    /// <c>CombineLatest</c> plus trampoline fan-in, not as per-source bookkeeping alone.
    /// </remarks>
    [BenchmarkCategory("Multiple")]
    public class CombineLatestManyBenchmarks
    {
        [Params(2, 4, 8, 16)]
        public int Sources;

        private readonly Consumer _consumer = new();
        private IObservable<int>[] _sources = default!;

        [GlobalSetup]
        public void Setup()
        {
            var per = 1_000_000 / Sources;
            _sources = new IObservable<int>[Sources];
            for (var i = 0; i < Sources; i++)
            {
                _sources[i] = Observable.Range(i * per, per);
            }
        }

        [Benchmark]
        public void CombineLatest() =>
            Observable.CombineLatest(_sources, static (IList<int> values) => values.Count).SubscribeConsume(_consumer);
    }
}
