// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Reactive.Subjects;
using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Async.Infrastructure;

namespace Benchmarks.System.Reactive.Async.Operators.Binding
{
    /// <summary>
    /// A late subscriber to a replay subject with a buffer of <see cref="BufferSize"/>, filled with
    /// <see cref="FillCount"/> elements and completed once in <c>[GlobalSetup]</c>. Each invocation subscribes and
    /// receives the <see cref="BufferSize"/> buffered elements plus completion. No N sweep: the replay is the same
    /// size whatever the subject was filled with.
    /// </summary>
    [BenchmarkCategory("Binding")]
    public class LateSubscriberBoundedBenchmarks : BenchmarkBase
    {
        /// <summary>The replay buffer size.</summary>
        public const int BufferSize = 16;

        /// <summary>The number of elements pushed into the subject before any measured subscription.</summary>
        public const int FillCount = 1_000;

        private SequentialReplayAsyncSubject<int> _bounded = default!;

        [GlobalSetup]
        public void Setup()
        {
            _bounded = new SequentialReplayAsyncSubject<int>(BufferSize);
            _bounded.PushAndCompleteAsync(FillCount).AsTask().GetAwaiter().GetResult();
        }

        [Benchmark]
        public ValueTask SequentialReplayBounded_LateSubscribe() => _bounded.SubscribeConsumeAsync(Consumer);
    }
}
