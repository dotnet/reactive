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
    /// S1 (gated sweep): join patterns. A single-source plan <c>When(a.Then(...))</c> with a synchronous and a
    /// <c>ValueTask</c> selector, <c>When(a.And(b).Then(...))</c> over two distinct cold sources of N, and the
    /// same two-source plan over two hot <see cref="PushSource{T}"/>s. The join observers take an
    /// <c>AsyncGate</c> per element.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every position in a plan needs its own source object. The library keeps one join observer per distinct
    /// source, so <c>s.And(s)</c> subscribes once and pairs each element with itself, which measures a
    /// single-source plan with a wider selector. The cold sources are built once in <see cref="Setup"/>.
    /// </para>
    /// <para>
    /// <c>When_And2</c> includes O(N) buffering: the cold sources push every element inside
    /// <c>SubscribeAsync</c>, so the first source's join observer queues all N elements before the second source
    /// is subscribed, and each element of the second source then matches one queued element.
    /// <c>When_And2_Hot</c> pushes the two sources alternately (see <see cref="Pump.RunHotPairAsync"/>), so
    /// each pair matches as soon as its second element arrives and the queues stay at one element: the
    /// steady-state matching path. Both deliver N results.
    /// </para>
    /// <para>
    /// Patterns over three or more sources (<c>a.And(b).And(c)</c> and longer chains) are measured in
    /// <see cref="AndThenWhenArityBenchmarks"/>.
    /// </para>
    /// </remarks>
    [BenchmarkCategory("Joins")]
    public class AndThenWhenBenchmarks : GatedOperatorBenchmarkBase
    {
        private IAsyncObservable<int> _a = null!;
        private IAsyncObservable<int> _b = null!;

        [GlobalSetup]
        public void Setup()
        {
            _a = BenchmarkSources.Range(N);
            _b = BenchmarkSources.Range(N);
        }

        [Benchmark]
        public ValueTask When_Single() =>
            AsyncObservable.When(_a.Then(static x => x + 1)).SubscribeConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask When_Single_Async() =>
            AsyncObservable.When(_a.Then(static x => new ValueTask<int>(x + 1))).SubscribeConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask When_And2() =>
            AsyncObservable.When(_a.And(_b).Then(static (x, y) => x + y)).SubscribeConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask When_And2_Hot()
        {
            var a = new PushSource<int>();
            var b = new PushSource<int>();
            return AsyncObservable.When(a.And(b).Then(static (x, y) => x + y)).RunHotPairAsync(a, b, N, Consumer);
        }

        [Benchmark]
        public ValueTask When_And2_Hot_Async()
        {
            var a = new PushSource<int>();
            var b = new PushSource<int>();
            return AsyncObservable.When(a.And(b).Then(static (x, y) => new ValueTask<int>(x + y))).RunHotPairAsync(a, b, N, Consumer);
        }
    }
}
