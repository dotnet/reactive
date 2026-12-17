// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.StandardSequence
{
    /// <summary>
    /// S1 fan-out: the <c>SelectMany</c> overloads beyond the plain observable selector in
    /// <see cref="SelectManyBenchmarks"/>, each a separate nested sink in <c>SelectMany.cs</c>: with a result selector
    /// (<c>ObservableSelector</c> of the three-type-parameter class), indexed (<c>ObservableSelectorIndexed</c>), the
    /// three-callback onNext/onError/onCompleted form (<c>ObservableSelectors</c>), and an <c>IEnumerable</c>-returning
    /// selector (<c>EnumerableSelector</c>, which enumerates inline rather than subscribing). All are cross-mapped like
    /// <see cref="SelectManyBenchmarks"/>: N outer elements each project to an inner sequence of <c>1,000,000 / N</c>,
    /// so total emitted work is ~constant and N reads as the inner-subscription count. The inner size and the inner
    /// array for the enumerable case are built in <c>[GlobalSetup]</c>. So is the enumerable case's selector: that row
    /// allocates so little at N = 1 that a delegate per call would show. The other rows allocate at least 64 MB per call.
    /// </summary>
    [BenchmarkCategory("StandardSequence")]
    public class SelectManyOverloadBenchmarks : OperatorVariantBenchmarkBase
    {
        private int _innerSize;
        private Func<int, IEnumerable<int>> _enumerableSelector;
        private IObservable<int> _empty;

        [GlobalSetup]
        public void Setup()
        {
            _innerSize = 1_000_000 / N;
            var inner = new int[_innerSize];
            for (var i = 0; i < inner.Length; i++)
            {
                inner[i] = i;
            }

            _enumerableSelector = _ => inner;

            _empty = Observable.Empty<int>();
        }

        [Benchmark]
        public void SelectMany_ResultSelector() =>
            BenchmarkSources.Range(1, N)
                .SelectMany(v => BenchmarkSources.Range(v, _innerSize), static (outer, inner) => outer + inner)
                .SubscribeConsume(Consumer);

        [Benchmark]
        public void SelectMany_Indexed() =>
            BenchmarkSources.Range(1, N)
                .SelectMany((v, i) => BenchmarkSources.Range(v + i, _innerSize))
                .SubscribeConsume(Consumer);

        [Benchmark]
        public void SelectMany_Selectors() =>
            BenchmarkSources.Range(1, N)
                .SelectMany(v => BenchmarkSources.Range(v, _innerSize), _ => _empty, () => _empty)
                .SubscribeConsume(Consumer);

        [Benchmark]
        public void SelectMany_Enumerable() =>
            BenchmarkSources.Range(1, N).SelectMany(_enumerableSelector).SubscribeConsume(Consumer);
    }
}
