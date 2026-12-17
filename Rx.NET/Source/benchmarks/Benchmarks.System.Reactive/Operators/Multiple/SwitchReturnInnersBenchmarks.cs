// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Multiple
{
    /// <summary>
    /// S1: <c>Switch</c> over N single-element inners, <c>Range(1, N).Select(Observable.Return).Switch()</c>. Each
    /// inner is a <c>Return</c> on its default scheduler, <c>ImmediateScheduler</c>, so it emits and completes inside
    /// the outer <c>OnNext</c> before the next switch. N is both the number of inners and the number of elements, so
    /// <c>ns/N</c> and <c>B/N</c> read as the cost of one inner subscription, switch and completion.
    /// </summary>
    /// <remarks>
    /// <see cref="SwitchBenchmarks"/> uses <c>Range</c> inners with total work held near 1,000,000, so inner count and
    /// inner size trade off across its sweep. Here every inner is a <c>Return</c>, which goes through Rx's scalar
    /// <c>Return</c> producer rather than <c>Range</c>. <c>InterleavedCombiningBenchmarks</c> covers an inner
    /// cancelled mid-flight.
    /// </remarks>
    [BenchmarkCategory("Multiple")]
    public class SwitchReturnInnersBenchmarks : OperatorVariantBenchmarkBase
    {
        [Benchmark]
        public void Switch_ReturnInners() =>
            Observable.Range(1, N).Select(static v => Observable.Return(v)).Switch().SubscribeConsume(Consumer);
    }
}
