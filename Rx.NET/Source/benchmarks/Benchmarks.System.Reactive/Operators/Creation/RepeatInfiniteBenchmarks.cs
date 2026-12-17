// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Creation
{
    /// <summary>
    /// S1: <c>Repeat(value)</c>, the infinite form, cut to N elements by <c>Take(N)</c>. The source never completes on
    /// its own, so every row also measures the early disposal that <c>Take</c> sends upstream when it reaches N.
    /// <see cref="RepeatBenchmarks"/> covers the finite <c>Repeat(value, count)</c>.
    /// </summary>
    [BenchmarkCategory("Creation")]
    public class RepeatInfiniteBenchmarks : OperatorBenchmarkBase
    {
        [Benchmark]
        public void Repeat_Infinite() => Observable.Repeat(1).Take(N).SubscribeConsume(Consumer);
    }
}
