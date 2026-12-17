// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Multiple
{
    /// <summary>
    /// S1: <c>WithLatestFrom</c> combines each element of the first source with the latest of the second. The two
    /// are pushed in turn, the second first, so it changes before every element of the first and N results are emitted.
    /// </summary>
    [BenchmarkCategory("Multiple")]
    public class WithLatestFromBenchmarks : OperatorBenchmarkBase
    {
        private readonly PushSource<int>[] _sources = Pump.CreateSources(2);

        [Benchmark]
        public void WithLatestFrom()
        {
            _sources[1].WithLatestFrom(_sources[0], static (a, b) => a + b).SubscribeConsume(Consumer);
            _sources.PushInTurn(2, N);
        }
    }
}
