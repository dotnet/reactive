// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Reactive.Disposables;

namespace Benchmarks.System.Reactive.Infrastructure
{
    /// <summary>
    /// The cold sources for throughput (S1) benchmarks. Each calls <c>OnNext</c> in a plain loop inside
    /// <c>Subscribe</c> and then terminates, so a row measures the operator, not its source.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>Observable.Range</c>, <c>Repeat</c>, <c>Generate</c> and <c>ToObservable</c> schedule every element on the
    /// <c>CurrentThreadScheduler</c> trampoline, at tens of nanoseconds and 64 B per element. That hides the cost of an
    /// operator that takes a few nanoseconds. They are measured as sources in <c>RangeBenchmarks</c>,
    /// <c>RepeatBenchmarks</c>, <c>RepeatInfiniteBenchmarks</c>, <c>GenerateBenchmarks</c>,
    /// <c>ToObservableBenchmarks</c> and the <c>Merge_Trampoline</c> row of <c>MergeBenchmarks</c>.
    /// </para>
    /// <para>
    /// Two things follow from running to completion inside <c>Subscribe</c>. The source cannot be cancelled, because
    /// the operator has no subscription to dispose until the loop has finished; and two such sources run one after the
    /// other, not in turn. Use <see cref="PushSource{T}"/> for an operator that stops early, and for one that combines
    /// sources that are live at the same time.
    /// </para>
    /// </remarks>
    public static class BenchmarkSources
    {
        /// <summary>Emits <c>start..start+count-1</c>, then completes.</summary>
        public static IObservable<int> Range(int start, int count) => new LoopSource(start, count, null);

        /// <summary>Emits <c>start..start+count-1</c>, then sends <paramref name="error"/>.</summary>
        public static IObservable<int> RangeThenError(int start, int count, Exception error) => new LoopSource(start, count, error);

        /// <summary>Emits <paramref name="value"/> <paramref name="count"/> times, then completes.</summary>
        public static IObservable<T> Repeat<T>(T value, int count) => new RepeatSource<T>(value, count);

        private sealed class LoopSource : IObservable<int>
        {
            private readonly int _start;
            private readonly int _count;
            private readonly Exception _error;

            public LoopSource(int start, int count, Exception error)
            {
                _start = start;
                _count = count;
                _error = error;
            }

            public IDisposable Subscribe(IObserver<int> observer)
            {
                var end = _start + _count;
                for (var i = _start; i < end; i++)
                {
                    observer.OnNext(i);
                }

                if (_error != null)
                {
                    observer.OnError(_error);
                }
                else
                {
                    observer.OnCompleted();
                }

                return Disposable.Empty;
            }
        }

        private sealed class RepeatSource<T> : IObservable<T>
        {
            private readonly T _value;
            private readonly int _count;

            public RepeatSource(T value, int count)
            {
                _value = value;
                _count = count;
            }

            public IDisposable Subscribe(IObserver<T> observer)
            {
                for (var i = 0; i < _count; i++)
                {
                    observer.OnNext(_value);
                }

                observer.OnCompleted();
                return Disposable.Empty;
            }
        }
    }
}
