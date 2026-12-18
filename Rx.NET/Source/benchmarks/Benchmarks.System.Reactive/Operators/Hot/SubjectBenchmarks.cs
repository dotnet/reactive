// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Reactive.Subjects;

using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Hot
{
    /// <summary>
    /// S2: raw subject push across the subject variants, with <c>M</c> concurrent subscribers
    /// (0 = dispatch to nobody, the cheapest path; 5 = the multi-subscriber array dispatch).
    /// Complements <see cref="HotSourceBenchmarks"/>, which pumps operators through a single subject.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Two kinds of row. The <c>_Push</c> rows measure a subject's whole life: create it, subscribe M observers, push
    /// N values, complete and dispose. The <c>_PushOnly</c> rows measure only the N pushes: the subject and its M
    /// subscribers are set up in <c>[GlobalSetup]</c>, each subscriber is its own observer instance, and the subject
    /// is never completed, so every invocation pushes into the same live subscriber list.
    /// </para>
    /// <para>
    /// <c>AsyncSubject</c> only stores the latest value until it completes, so its <c>_PushOnly</c> row measures that
    /// store, not a dispatch. The <c>_PushOnly</c> replay row uses a buffer of <see cref="ReplayBufferSize"/>, so its
    /// buffer stays the same size across invocations. The unbounded <c>ReplaySubject_Push</c> row keeps its
    /// full-lifecycle shape, because a long-lived unbounded buffer would grow with every invocation.
    /// </para>
    /// <para>
    /// M=0 is kept. For <c>Subject</c> it measures dispatch to an empty list; for <c>ReplaySubject</c> it is the cost
    /// of buffering alone.
    /// </para>
    /// </remarks>
    [BenchmarkCategory("Hot")]
    public class SubjectBenchmarks
    {
        /// <summary>The buffer size of the long-lived replay subject in <see cref="ReplaySubject_PushOnly"/>.</summary>
        public const int ReplayBufferSize = 16;

        [Params(1_000, 10_000, 100_000)]
        public int N;

        [Params(0, 1, 5)]
        public int M;

        private readonly Consumer _consumer = new();

        private Subject<int> _subject = default!;
        private BehaviorSubject<int> _behaviorSubject = default!;
        private AsyncSubject<int> _asyncSubject = default!;
        private ReplaySubject<int> _replaySubject = default!;
        private IDisposable[] _subscriptions = [];

        [GlobalSetup]
        public void Setup()
        {
            _subject = new Subject<int>();
            _behaviorSubject = new BehaviorSubject<int>(-1);
            _asyncSubject = new AsyncSubject<int>();
            _replaySubject = new ReplaySubject<int>(ReplayBufferSize);

            var subjects = new ISubject<int>[] { _subject, _behaviorSubject, _asyncSubject, _replaySubject };
            _subscriptions = new IDisposable[subjects.Length * M];
            var next = 0;
            foreach (var subject in subjects)
            {
                for (var i = 0; i < M; i++)
                {
                    // A distinct observer per subscription, as M independent subscribers would be.
                    _subscriptions[next++] = subject.Subscribe(new ConsumingObserver<int>(_consumer));
                }
            }
        }

        [GlobalCleanup]
        public void Cleanup()
        {
            foreach (var subscription in _subscriptions)
            {
                subscription.Dispose();
            }

            _subject.Dispose();
            _behaviorSubject.Dispose();
            _asyncSubject.Dispose();
            _replaySubject.Dispose();
        }

        [Benchmark]
        public void Subject_Push() => Push(new Subject<int>());

        [Benchmark]
        public void AsyncSubject_Push() => Push(new AsyncSubject<int>());

        [Benchmark]
        public void BehaviorSubject_Push() => Push(new BehaviorSubject<int>(-1));

        [Benchmark]
        public void ReplaySubject_Push() => Push(new ReplaySubject<int>());

        [Benchmark]
        public void Subject_PushOnly() => PushOnly(_subject);

        [Benchmark]
        public void AsyncSubject_PushOnly() => PushOnly(_asyncSubject);

        [Benchmark]
        public void BehaviorSubject_PushOnly() => PushOnly(_behaviorSubject);

        [Benchmark]
        public void ReplaySubject_PushOnly() => PushOnly(_replaySubject);

        private void Push<TSubject>(TSubject subject)
            where TSubject : ISubject<int>
        {
            var m = M;
            var subscriptions = new IDisposable[m];
            for (var i = 0; i < m; i++)
            {
                subscriptions[i] = subject.SubscribeConsume(_consumer);
            }

            var n = N;
            for (var i = 0; i < n; i++)
            {
                subject.OnNext(i);
            }

            subject.OnCompleted();

            for (var i = 0; i < m; i++)
            {
                subscriptions[i].Dispose();
            }
        }

        private void PushOnly<TSubject>(TSubject subject)
            where TSubject : ISubject<int>
        {
            var n = N;
            for (var i = 0; i < n; i++)
            {
                subject.OnNext(i);
            }
        }
    }
}
