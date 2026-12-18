// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Multiple
{
    /// <summary>
    /// S1: the fixed-arity <c>CombineLatest</c> overloads at 3, 4, 8 and 16 sources. Each arity is a separately
    /// generated <c>CombineLatest&lt;T1, ..., TResult&gt;</c> sink (typed per-source observers and fields), distinct
    /// from the binary sink in <see cref="CombineLatestBenchmarks"/> and the <c>IList</c>-based n-ary sink in
    /// <see cref="CombineLatestManyBenchmarks"/>. The
    /// sources are pushed in turn, so all of them stay live. Total source work is arity × N; compare rows within an
    /// arity, and across arities read it as per-source cost. N is capped at 100,000, where the 16-source row already
    /// pushes 1.6M elements per invocation.
    /// </summary>
    [BenchmarkCategory("Multiple")]
    public class CombineLatestArityBenchmarks : BenchmarkBase
    {
        [Params(1, 1_000, 100_000)]
        public int N;

        private readonly PushSource<int>[] _s = Pump.CreateSources(16);

        [Benchmark]
        public void CombineLatest_3()
        {
            Observable.CombineLatest(_s[0], _s[1], _s[2], static (a, b, c) => a + b + c).SubscribeConsume(Consumer);
            _s.PushInTurn(3, N);
        }

        [Benchmark]
        public void CombineLatest_4()
        {
            Observable.CombineLatest(_s[0], _s[1], _s[2], _s[3], static (a, b, c, d) => a + b + c + d).SubscribeConsume(Consumer);
            _s.PushInTurn(4, N);
        }

        [Benchmark]
        public void CombineLatest_8()
        {
            Observable.CombineLatest(
                    _s[0], _s[1], _s[2], _s[3], _s[4], _s[5], _s[6], _s[7],
                    static (a, b, c, d, e, f, g, h) => a + b + c + d + e + f + g + h)
                .SubscribeConsume(Consumer);
            _s.PushInTurn(8, N);
        }

        [Benchmark]
        public void CombineLatest_16()
        {
            Observable.CombineLatest(
                    _s[0], _s[1], _s[2], _s[3], _s[4], _s[5], _s[6], _s[7],
                    _s[8], _s[9], _s[10], _s[11], _s[12], _s[13], _s[14], _s[15],
                    static (a, b, c, d, e, f, g, h, i, j, k, l, m, n, o, p) =>
                        a + b + c + d + e + f + g + h + i + j + k + l + m + n + o + p)
                .SubscribeConsume(Consumer);
            _s.PushInTurn(16, N);
        }
    }
}
