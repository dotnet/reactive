// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Multiple
{
    /// <summary>
    /// S1: <c>CombineLatest</c> emits the combination whenever either source produces, once both have a value. The
    /// two sources are pushed in turn, so 2N - 1 combinations are emitted.
    /// (Reimplemented cleanly — the old benchmark delegated to a unit test and measured its assertions.)
    /// </summary>
    [BenchmarkCategory("Multiple")]
    public class CombineLatestBenchmarks : OperatorBenchmarkBase
    {
        private readonly PushSource<int>[] _sources = Pump.CreateSources(2);

        [Benchmark]
        public void CombineLatest()
        {
            Observable.CombineLatest(_sources[0], _sources[1], static (a, b) => a + b).SubscribeConsume(Consumer);
            _sources.PushInTurn(2, N);
        }
    }
}
