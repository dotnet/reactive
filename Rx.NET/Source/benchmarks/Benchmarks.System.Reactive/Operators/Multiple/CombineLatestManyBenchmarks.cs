// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Collections.Generic;
using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Multiple
{
    /// <summary>
    /// S1: N-ary <c>CombineLatest</c> across a varying number of sources — the variadic
    /// <c>IList</c>-selector overload, whose sink tracks a per-source "has latest" array (a distinct code path
    /// from the specialised binary overload in <see cref="CombineLatestBenchmarks"/>). Total emitted work is held
    /// ~constant: each source emits <c>1,000,000 / Sources</c> elements.
    /// </summary>
    /// <remarks>
    /// The sources are pushed in turn, so all of them stay live, as they would be in use. A source that ran to
    /// completion inside <c>Subscribe</c> would leave only the last source producing output.
    /// </remarks>
    [BenchmarkCategory("Multiple")]
    public class CombineLatestManyBenchmarks
    {
        [Params(2, 4, 8, 16)]
        public int Sources;

        private readonly Consumer _consumer = new();
        private PushSource<int>[] _sources = default!;
        private int _perSource;

        [GlobalSetup]
        public void Setup()
        {
            _perSource = 1_000_000 / Sources;
            _sources = Pump.CreateSources(Sources);
        }

        [Benchmark]
        public void CombineLatest()
        {
            Observable.CombineLatest(_sources, static (IList<int> values) => values.Count).SubscribeConsume(_consumer);
            _sources.PushInTurn(Sources, _perSource);
        }
    }
}
