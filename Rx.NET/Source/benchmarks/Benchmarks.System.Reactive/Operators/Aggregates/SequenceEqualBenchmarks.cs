// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Aggregates
{
    /// <summary>
    /// S1: <c>SequenceEqual</c> compares two streams element-by-element; the equal inputs force a full scan.
    /// The streams are pushed in turn, so the operator never queues more than one element.
    /// </summary>
    [BenchmarkCategory("Aggregates")]
    public class SequenceEqualBenchmarks : OperatorBenchmarkBase
    {
        private readonly PushSource<int>[] _sources = Pump.CreateSources(2);

        [Benchmark]
        public void SequenceEqual()
        {
            _sources[0].SequenceEqual(_sources[1]).SubscribeConsume(Consumer);
            _sources.PushInTurn(2, N);
        }
    }
}
