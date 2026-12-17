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
    /// A late subscriber to a replay subject that already holds N elements and has completed: each invocation
    /// subscribes and receives the full replay plus completion. The subject is filled once in
    /// <c>[GlobalSetup]</c>; replay does not consume it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A subject with a bounded buffer replays the same number of elements whatever N is, so that row is in
    /// <see cref="LateSubscriberBoundedBenchmarks"/>, which has no N sweep.
    /// </para>
    /// <para>
    /// There is no <c>ConcurrentReplayAsyncSubject</c> row. A late subscription to a completed replay subject runs
    /// the same code for the sequential and concurrent subjects (only the live fan-out differs), so such a row
    /// would duplicate this one. The concurrent fan-out to live subscribers is measured in
    /// <c>Hot/SubjectBenchmarks</c>.
    /// </para>
    /// </remarks>
    [BenchmarkCategory("Binding")]
    public class LateSubscriberBenchmarks : GatedOperatorBenchmarkBase
    {
        private SequentialReplayAsyncSubject<int> _sequential = default!;

        [GlobalSetup]
        public void Setup()
        {
            _sequential = new SequentialReplayAsyncSubject<int>();
            _sequential.PushAndCompleteAsync(N).AsTask().GetAwaiter().GetResult();
        }

        [Benchmark]
        public ValueTask SequentialReplay_LateSubscribe() => _sequential.SubscribeConsumeAsync(Consumer);
    }
}
