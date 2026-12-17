// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Linq;
using System.Reactive.Concurrency;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Reactive.Subjects;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Overhead
{
    /// <summary>
    /// What remains of the historic broad comparison grid (predates the per-operator suite): a raw <c>for</c> loop
    /// (the class baseline) and LINQ-to-Objects alongside the Rx pipelines that have no identical counterpart in a
    /// dedicated class — chained operators (<c>SelectSelect</c>, <c>WhereWhere</c>), the over-sized-source variants
    /// (<c>Where</c> over 2N, <c>WhereWhere</c> over 4N, <c>TakeLast</c> over 2N, <c>Concat</c> of N + N/2), the
    /// <c>SelectMany</c> cross-map,
    /// subject push, <c>Amb</c> with the winner second, <c>Timeout</c>, <c>TakeUntil(Never)</c>,
    /// <c>CurrentThreadScheduler</c> recursion and <c>Repeat().ToList()</c>. They are kept for continuity and
    /// so the Ratio column shows Rx overhead against the raw loop in one table. Nothing here is the sole coverage of
    /// an operator: pipelines duplicated exactly by a dedicated class were removed, and the ones that were unique
    /// were moved out (nested <c>Concat</c>/<c>Merge</c> to <c>NestedConcatMergeBenchmarks</c>, n-ary <c>Amb</c> to
    /// <c>AmbBenchmarks</c>, <c>Collect</c> to <c>CollectBenchmarks</c>). <c>SelectManyCrossMap</c> pins total work at
    /// ~1M elements, so for it N reads as fan-out width, not element count.
    /// </summary>
    /// <remarks>
    /// The <c>ns/N</c> and <c>B/N</c> columns divide by N, which is not the source size in every row. <c>Where</c>
    /// and <c>TakeLast</c> read 2N source elements and <c>WhereWhere</c> reads 4N; each delivers N to the consumer,
    /// as the baseline does, so for these rows the columns are per <i>output</i> element and include the cost of
    /// the source elements that are filtered out or dropped. <c>Concat</c> reads and delivers N + N/2 (rounded
    /// up), so its columns are 1.5 times its per-element cost. The Ratio column compares equal output counts for
    /// all rows except <c>Concat</c>. The sizes are those of the historic grid.
    /// </remarks>
    [BenchmarkCategory("Overhead")]
    public class ComparisonBenchmarks : OperatorBenchmarkBase
    {
        // The scheduled action reads the Consumer field, so it captures this. Built once here, it keeps the
        // CurrentThreadSchedulerRepeated row from allocating a delegate per scheduled item.
        private readonly Func<IScheduler, int, IDisposable> _consumeScheduled;

        public ComparisonBenchmarks()
        {
            _consumeScheduled = (_, v) =>
            {
                Consumer.Consume(v);
                return Disposable.Empty;
            };
        }

        [Benchmark(Baseline = true)]
        public void ForLoopBaseLine()
        {
            var n = N;
            for (var i = 0; i < n; i++)
            {
                Consumer.Consume(i);
            }
        }

        [Benchmark]
        public void EnumerableBaseLine()
        {
            foreach (var v in Enumerable.Range(1, N))
            {
                Consumer.Consume(v);
            }
        }

        [Benchmark]
        public void SelectSelect() =>
            BenchmarkSources.Range(1, N)
                .Select(static v => v + 1)
                .Select(static v => v + 1)
                .SubscribeConsume(Consumer);

        [Benchmark]
        public void Where() =>
            BenchmarkSources.Range(1, 2 * N)
                .Where(static v => (v & 1) != 0)
                .SubscribeConsume(Consumer);

        [Benchmark]
        public void WhereWhere() =>
            BenchmarkSources.Range(1, 4 * N)
                .Where(static v => (v & 1) != 0)
                .Where(static v => (v & 2) != 0)
                .SubscribeConsume(Consumer);

        [Benchmark]
        public void TakeUntil() =>
            BenchmarkSources.Range(1, N)
                .TakeUntil(Observable.Never<int>())
                .SubscribeConsume(Consumer);

        [Benchmark]
        public void Concat()
        {
            var m = N - N / 2;

            Observable.Concat(
                    BenchmarkSources.Range(1, N),
                    BenchmarkSources.Range(1, m))
                .SubscribeConsume(Consumer);
        }

        [Benchmark]
        public void SelectManyCrossMap()
        {
            var m = 1000 * 1000 / N;

            BenchmarkSources.Range(1, N).SelectMany(v => BenchmarkSources.Range(v, m))
                .SubscribeConsume(Consumer);
        }

        [Benchmark]
        public void AsyncSubjectPush()
        {
            var subj = new AsyncSubject<int>();
            subj.SubscribeConsume(Consumer);

            var n = N;
            for (var i = 0; i < n; i++)
            {
                subj.OnNext(i);
            }

            subj.OnCompleted();
        }

        [Benchmark]
        public void SubjectPush()
        {
            var subj = new Subject<int>();
            subj.SubscribeConsume(Consumer);

            var n = N;
            for (var i = 0; i < n; i++)
            {
                subj.OnNext(i);
            }

            subj.OnCompleted();
        }

        [Benchmark]
        public void AmbTwo() =>
            Observable.Never<int>().Amb(BenchmarkSources.Range(1, N))
                .SubscribeConsume(Consumer);

        /// <summary>
        /// <c>Timeout</c> on its default scheduler (<c>DefaultScheduler</c>). Every element cancels the pending
        /// timeout and starts a real runtime timer, so the row includes the platform timer queue. With a one-hour
        /// due time no timer ever fires, so nothing runs on another thread and the row is not in the
        /// <c>CrossThread</c> category. <c>TimeoutBenchmarks</c> measures <c>Timeout</c> in virtual time.
        /// </summary>
        [Benchmark]
        public void Timeout() =>
            BenchmarkSources.Range(1, N)
                .Timeout(TimeSpan.FromHours(1))
                .SubscribeConsume(Consumer);

        [Benchmark]
        public void CurrentThreadSchedulerRepeated()
        {
            var n = N;
            var scheduler = CurrentThreadScheduler.Instance;
            var action = _consumeScheduled;
            for (var i = 0; i < n; i++)
            {
                scheduler.Schedule(i, action);
            }
        }

        [Benchmark]
        public void TakeLast() =>
            BenchmarkSources.Range(1, 2 * N).TakeLast(N)
                .SubscribeConsume(Consumer);

        [Benchmark]
        public void ToList() =>
            BenchmarkSources.Repeat(1, N).ToList()
                .SubscribeConsume(Consumer);
    }
}
