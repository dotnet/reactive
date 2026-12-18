// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Multiple
{
    /// <summary>
    /// S1: <c>Zip</c> pairs elements positionally from two sources. (Reimplemented cleanly — the old benchmark
    /// delegated to a unit test and measured its assertions.) The two sources are pushed in turn, so each element is
    /// paired as soon as its match arrives and Zip's per-source queue never holds more than one element. The row
    /// measures the pairing path, not queue growth.
    /// </summary>
    [BenchmarkCategory("Multiple")]
    public class ZipBenchmarks : OperatorBenchmarkBase
    {
        private readonly PushSource<int>[] _sources = Pump.CreateSources(2);

        [Benchmark]
        public void Zip()
        {
            Observable.Zip(_sources[0], _sources[1], static (a, b) => a + b).SubscribeConsume(Consumer);
            _sources.PushInTurn(2, N);
        }
    }
}
