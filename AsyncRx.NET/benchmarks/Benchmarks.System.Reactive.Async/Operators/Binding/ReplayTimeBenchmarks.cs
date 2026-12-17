// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Reactive.Linq;
using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Async.Infrastructure;

namespace Benchmarks.System.Reactive.Async.Operators.Binding
{
    /// <summary>
    /// S1 (gated sweep): the time-windowed <c>Replay</c> overloads with a one-day window, so every element stays
    /// inside it: a window only, and a 16-element buffer plus a window. Compare with the same rows in
    /// <see cref="ReplayBenchmarks"/> to see the cost of the window.
    /// </summary>
    /// <remarks>
    /// The rows use the overloads without a scheduler. Those timestamp elements with the immediate scheduler and
    /// deliver through the same direct observer as <see cref="ReplayBenchmarks"/>. An overload that takes a scheduler
    /// wraps each subscriber in a scheduled observer, which adds a <c>ScheduleAsync</c> call and a serial-disposable
    /// assignment per element: about 72 B and 100 ns per element with the immediate scheduler, much more than the
    /// window itself (about 1 B per element with the 16-element buffer, about 41 B without). The scheduled path has
    /// its own rows in <see cref="PublishReplayVariantBenchmarks"/>.
    /// </remarks>
    [BenchmarkCategory("Binding")]
    public class ReplayTimeBenchmarks : GatedOperatorBenchmarkBase
    {
        private static readonly TimeSpan Window = TimeSpan.FromDays(1);

        [Benchmark]
        public ValueTask Replay_Window_Connect() =>
            BenchmarkSources.Range(N).Replay(Window).SubscribeConnectConsumeAsync(Consumer);

        [Benchmark]
        public ValueTask Replay_BufferSize_Window_Connect() =>
            BenchmarkSources.Range(N).Replay(16, Window).SubscribeConnectConsumeAsync(Consumer);
    }
}
