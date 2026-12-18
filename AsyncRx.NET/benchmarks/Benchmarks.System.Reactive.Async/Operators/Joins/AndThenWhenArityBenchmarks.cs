// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Reactive.Linq;
using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Async.Infrastructure;

namespace Benchmarks.System.Reactive.Async.Operators.Joins
{
    /// <summary>
    /// S1 (variant sweep): join patterns over more than two sources, built with the generated
    /// <c>AsyncPattern.And</c> chain: <c>When(a.And(b).And(c).Then(...))</c> with a synchronous and a
    /// <c>ValueTask</c> selector, and the chain to eight sources with the 8-argument selector. Each position has its
    /// own cold source of N, built once in <see cref="Setup"/>.
    /// </summary>
    /// <remarks>
    /// A source named twice in a plan has one join observer and one subscription, so the positions must be
    /// distinct objects (see <see cref="AndThenWhenBenchmarks"/>). The cold sources push every element inside
    /// <c>SubscribeAsync</c>, so each source's join observer queues all N elements before the next source is
    /// subscribed, and only the last source's elements complete a match: the rows include O(N) buffering in
    /// every position but the last.
    /// </remarks>
    [BenchmarkCategory("Joins")]
    public class AndThenWhenArityBenchmarks : OperatorVariantBenchmarkBase
    {
        private IAsyncObservable<int>[] _s = null!;

        [GlobalSetup]
        public void Setup()
        {
            _s = new IAsyncObservable<int>[8];
            for (var i = 0; i < _s.Length; i++)
            {
                _s[i] = BenchmarkSources.Range(N);
            }
        }

        [Benchmark]
        public ValueTask When_And3()
        {
            var s = _s;
            return AsyncObservable.When(s[0].And(s[1]).And(s[2]).Then(static (x, y, z) => x + y + z)).SubscribeConsumeAsync(Consumer);
        }

        [Benchmark]
        public ValueTask When_And3_Async()
        {
            var s = _s;
            return AsyncObservable.When(s[0].And(s[1]).And(s[2]).Then(static (x, y, z) => new ValueTask<int>(x + y + z))).SubscribeConsumeAsync(Consumer);
        }

        [Benchmark]
        public ValueTask When_And8()
        {
            var s = _s;
            return AsyncObservable.When(
                    s[0].And(s[1]).And(s[2]).And(s[3]).And(s[4]).And(s[5]).And(s[6]).And(s[7])
                        .Then(static (a, b, c, d, e, f, g, h) => a + b + c + d + e + f + g + h))
                .SubscribeConsumeAsync(Consumer);
        }
    }
}
