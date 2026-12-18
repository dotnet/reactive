// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Reactive.Linq;
using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Async.Infrastructure;

namespace Benchmarks.System.Reactive.Async.Operators.Aggregates
{
    /// <summary>
    /// S1 (no N sweep): the element operators and quantifiers whose work does not grow with the source.
    /// <c>First</c>, <c>FirstOrDefault</c>, <c>Any()</c> and <c>IsEmpty</c> stop at the first element.
    /// <c>Single</c> and <c>SingleOrDefault</c> succeed over one element (the <c>_Error</c> rows fault on the
    /// second element). Each row is one subscription, so the result is a per-subscription cost.
    /// </summary>
    /// <remarks>
    /// Every row is driven by <see cref="Pump.RunUntilDoneAsync{TResult}"/>, which pushes into a hot source and
    /// stops once the sink has terminated, the way a producer that honours termination would. A cold source that
    /// pushes inside <c>SubscribeAsync</c> cannot be cancelled before it has returned its subscription, so it would
    /// push its remaining elements into an observer that drops them, and the work would grow with the source length
    /// instead of staying constant.
    /// <para>
    /// The source offers <see cref="SourceLength"/> elements to the early-terminating rows; the operator takes one
    /// (two for the <c>_Error</c> rows), whatever the length. The <c>_Error</c> rows throw and catch one
    /// <c>InvalidOperationException</c> per invocation, which the sink absorbs (<c>allowErrors: true</c>): they
    /// measure the error path. The success rows push exactly one element and then complete, and allow no error.
    /// </para>
    /// <para>
    /// The AsyncRx <c>*Async</c> aliases forward to these operators and are not measured separately.
    /// </para>
    /// </remarks>
    [BenchmarkCategory("Aggregates")]
    public class EarlyTerminationBenchmarks : BenchmarkBase
    {
        /// <summary>The number of elements the source offers to the early-terminating rows.</summary>
        public const int SourceLength = 1_000;

        [Benchmark]
        public ValueTask First() =>
            Pump.RunUntilDoneAsync(SourceLength, Consumer, static s => s.First());

        [Benchmark]
        public ValueTask FirstOrDefault() =>
            Pump.RunUntilDoneAsync(SourceLength, Consumer, static s => s.FirstOrDefault());

        [Benchmark]
        public ValueTask Any() =>
            Pump.RunUntilDoneAsync(SourceLength, Consumer, static s => s.Any());

        [Benchmark]
        public ValueTask IsEmpty() =>
            Pump.RunUntilDoneAsync(SourceLength, Consumer, static s => s.IsEmpty());

        [Benchmark]
        public ValueTask Single() =>
            Pump.RunUntilDoneAsync(1, Consumer, static s => s.Single());

        [Benchmark]
        public ValueTask Single_Error() =>
            Pump.RunUntilDoneAsync(SourceLength, Consumer, static s => s.Single(), allowErrors: true);

        [Benchmark]
        public ValueTask SingleOrDefault() =>
            Pump.RunUntilDoneAsync(1, Consumer, static s => s.SingleOrDefault());

        [Benchmark]
        public ValueTask SingleOrDefault_Error() =>
            Pump.RunUntilDoneAsync(SourceLength, Consumer, static s => s.SingleOrDefault(), allowErrors: true);
    }
}
