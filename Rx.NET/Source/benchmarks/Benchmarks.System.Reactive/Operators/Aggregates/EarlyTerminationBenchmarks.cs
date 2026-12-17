// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Aggregates
{
    /// <summary>
    /// S1 (no N sweep): <c>FirstAsync</c>, <c>FirstOrDefaultAsync</c> and <c>IsEmpty</c>, which stop at the first
    /// element, so their work does not grow with the source. Each row is one subscription, so the result is a
    /// per-subscription cost.
    /// </summary>
    /// <remarks>
    /// The source offers <see cref="SourceLength"/> elements; the operator takes one and cancels the rest.
    /// </remarks>
    [BenchmarkCategory("Aggregates")]
    public class EarlyTerminationBenchmarks : BenchmarkBase
    {
        private readonly PushSource<int> _source = new();

        /// <summary>The number of elements the source offers.</summary>
        public const int SourceLength = 1_000;

        [Benchmark]
        public void FirstAsync()
        {
            _source.FirstAsync().SubscribeConsume(Consumer);
            _source.PushUntilUnsubscribed(SourceLength);
        }

        [Benchmark]
        public void FirstOrDefaultAsync()
        {
            _source.FirstOrDefaultAsync().SubscribeConsume(Consumer);
            _source.PushUntilUnsubscribed(SourceLength);
        }

        [Benchmark]
        public void IsEmpty()
        {
            _source.IsEmpty().SubscribeConsume(Consumer);
            _source.PushUntilUnsubscribed(SourceLength);
        }
    }
}
