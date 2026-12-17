// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Multiple
{
    /// <summary>
    /// S1: <c>Amb</c> races two sources; a pushed source wins over <c>Never</c>. The push starts after every source has
    /// been subscribed, so each row makes and tears down its losing subscriptions. <c>Amb_Three</c> is the n-ary
    /// (<c>params</c>) overload with the winner last, so there are two losing <c>Never</c> subscriptions. (Moved here from
    /// the legacy <c>ComparisonBenchmarks</c> grid, where it was <c>AmbThree</c>.)
    /// </summary>
    [BenchmarkCategory("Multiple")]
    public class AmbBenchmarks : OperatorBenchmarkBase
    {
        private readonly PushSource<int> _source = new();

        [Benchmark]
        public void Amb()
        {
            _source.Amb(Observable.Never<int>()).SubscribeConsume(Consumer);
            _source.PushUntilUnsubscribed(N);
        }

        [Benchmark]
        public void Amb_Three()
        {
            Observable.Amb(Observable.Never<int>(), Observable.Never<int>(), _source).SubscribeConsume(Consumer);
            _source.PushUntilUnsubscribed(N);
        }
    }
}
