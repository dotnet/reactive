// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Reactive.Concurrency;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Threading.Tasks;

using Benchmarks.System.Reactive.Async.Operators.StandardSequence;

using Microsoft.Reactive.Testing.Async;

namespace Benchmarks.System.Reactive.Async.Infrastructure
{
    public static partial class SelfCheck
    {
        // The Aggregates, StandardSequence, Multiple, Single and Binding benchmarks: each check builds the row's
        // pipeline as the benchmark does and asserts the element count it delivers, so that a row which silently
        // stopped doing its work (an early error, a lost recovery, a dropped combination) fails here.
        private static async Task RunSequenceChecksAsync()
        {
            // EarlyTerminationBenchmarks: the hot source stops once the sink has terminated.
            await Check("Early termination: First over a hot source takes 1 push", async () =>
            {
                var (o, pushes) = await RunUntilDoneCountingAsync(N, static s => s.First());
                return o.Count == 1 && o.Completed && o.Error == null && pushes == 1 ? null : $"{pushes} pushes, {Describe(o)}";
            });

            await Check("Early termination: Single over two elements faults after 2 pushes", async () =>
            {
                var (o, pushes) = await RunUntilDoneCountingAsync(N, static s => s.Single());
                return o.Count == 0 && o.Error is InvalidOperationException && pushes == 2 ? null : $"{pushes} pushes, {Describe(o)}";
            });

            await Check("Early termination: Single over one element delivers it", async () =>
            {
                var (o, pushes) = await RunUntilDoneCountingAsync(1, static s => s.Single());
                return Expect(o, 1, completed: true) ?? (pushes == 1 ? null : $"{pushes} pushes");
            });

            // ElementAtBenchmarks and FirstLastPredicateBenchmarks: the last element, through the hot driver.
            await Check("Early termination: ElementAt(N - 1) over a hot source delivers the last element", async () =>
            {
                long value = 0;
                var (o, pushes) = await RunUntilDoneCountingAsync(N, static s => s.ElementAt(N - 1), v => value = v);
                return value == N && pushes == N ? Expect(o, 1, completed: true) : $"value {value}, {pushes} pushes, {Describe(o)}";
            });

            await Check("SequenceEqual of two cold Range(N) yields true", async () =>
            {
                var result = false;
                var o = new CountingAsyncObserver<bool> { OnValue = v => result = v };
                await BenchmarkSources.Range(N).SequenceEqual(BenchmarkSources.Range(N)).SubscribeAwaitAsync(o, o.Completion);
                return result ? Expect(o, 1, completed: true) : "got false";
            });

            await Check("SequenceEqual of two interleaved hot sources yields true", async () =>
            {
                var a = new PushSource<int>();
                var b = new PushSource<int>();
                var result = false;
                var o = new CountingAsyncObserver<bool> { OnValue = v => result = v };
                await RunHotPairCountingAsync(a.SequenceEqual(b), a, b, N, o);
                return result ? Expect(o, 1, completed: true) : "got false";
            });

            await Check("GroupBy(v & 7) flattened delivers N", async () =>
            {
                var o = new CountingAsyncObserver<int>();
                await BenchmarkSources.Range(N).GroupBy(static v => v & 7).SelectMany(static g => g).SubscribeAwaitAsync(o, o.Completion);
                return Expect(o, N, completed: true);
            });

            await Check("GroupByUntil(v & 7, Never) flattened delivers N", async () =>
            {
                var o = new CountingAsyncObserver<int>();
                await BenchmarkSources.Range(N)
                    .GroupByUntil(static v => v & 7, static _ => AsyncObservable.Never<int>())
                    .SelectMany(static g => g)
                    .SubscribeAwaitAsync(o, o.Completion);
                return Expect(o, N, completed: true);
            });

            // JoinGroupJoinBenchmarks: windows of one and a half periods pair each element with its neighbours.
            await Check("Virtual time: Join delivers 3N - 2 pairs", async () =>
            {
                var o = new CountingAsyncObserver<int>();
                await VirtualTimeDriver.RunTimedPairAsync(N, PeriodTicks, o, o.Completion, 0,
                    static (l, r, sch, _) => JoinGroupJoinBenchmarks.JoinPipeline(l, r, sch));
                return Expect(o, 3 * N - 2, completed: true);
            });

            await Check("Virtual time: GroupJoin flattened delivers 3N - 2 pairs", async () =>
            {
                var o = new CountingAsyncObserver<int>();
                await VirtualTimeDriver.RunTimedPairAsync(N, PeriodTicks, o, o.Completion, 0,
                    static (l, r, sch, _) => JoinGroupJoinBenchmarks.GroupJoinPipeline(l, r, sch));
                return Expect(o, 3 * N - 2, completed: true);
            });

            // InterleavedCombiningBenchmarks: N/2 pushes into each of two sources, alternately.
            await Check("Hot interleaved CombineLatest delivers N - 1", () =>
                HotPair(static (a, b) => a.CombineLatest(b, static (x, y) => x + y), N - 1));

            await Check("Hot interleaved WithLatestFrom delivers N/2 - 1", () =>
                HotPair(static (a, b) => a.WithLatestFrom(b, static (x, y) => x + y), N / 2 - 1));

            await Check("Hot interleaved Zip delivers N/2", () =>
                HotPair(static (a, b) => a.Zip(b, static (x, y) => x + y), N / 2));

            await Check("Hot interleaved Amb delivers N/2", () =>
                HotPair(static (a, b) => a.Amb(b), N / 2));

            // Error recovery (CatchBenchmarks, CatchHandlerBenchmarks, RetryRepeatBenchmarks). A recovery that
            // stopped working would end in the benchmark error, which the benchmark sink accepts, so these checks
            // assert both the count and that the sequence completes without an error.
            await Check("Catch(Range) after Faulting(N) delivers 2N and completes", () =>
                Recovered(FaultingSource.Faulting(N).Catch(BenchmarkSources.Range(N)), 2 * N));

            await Check("Catch(params) over two faulting sources and a Range delivers 3N and completes", () =>
                Recovered(AsyncObservable.Catch(FaultingSource.Faulting(N), FaultingSource.Faulting(N), BenchmarkSources.Range(N)), 3 * N));

            await Check("Catch(handler) after Faulting(N) delivers 2N and completes", () =>
                Recovered(FaultingSource.Faulting(N).Catch((InvalidOperationException _) => BenchmarkSources.Range(N)), 2 * N));

            await Check("Catch(ValueTask handler) after Faulting(N) delivers 2N and completes", () =>
                Recovered(FaultingSource.Faulting(N).Catch((InvalidOperationException _) => new ValueTask<IAsyncObservable<int>>(BenchmarkSources.Range(N))), 2 * N));

            await Check("OnErrorResumeNext(Range) after Range(N) delivers 2N and completes", () =>
                Recovered(BenchmarkSources.Range(N).OnErrorResumeNext(BenchmarkSources.Range(N)), 2 * N));

            await Check("OnErrorResumeNext(Range) after Faulting(N) delivers 2N and completes", () =>
                Recovered(FaultingSource.Faulting(N).OnErrorResumeNext(BenchmarkSources.Range(N)), 2 * N));

            await Check("OnErrorResumeNext(params) delivers 3N and completes", () =>
                Recovered(AsyncObservable.OnErrorResumeNext(FaultingSource.Faulting(N), BenchmarkSources.Range(N), BenchmarkSources.Range(N)), 3 * N));

            await Check("Retry() over two faults then success delivers 3N and completes", () =>
                Recovered(FaultingSource.FaultThenSucceed(N, 2).Retry(), 3 * N));

            await Check("Retry(3) over two faults then success delivers 3N and completes", () =>
                Recovered(FaultingSource.FaultThenSucceed(N, 2).Retry(3), 3 * N));

            await Check("Repeat(3) delivers 3N and completes", () =>
                Recovered(BenchmarkSources.Range(N).Repeat(3), 3 * N));

            // WithLatestFromBenchmarks relies on the second source being subscribed first, so that its one value is
            // there before the first source pushes. Otherwise every element would be dropped.
            await Check("Cold WithLatestFrom(Return) delivers N", async () =>
            {
                var o = new CountingAsyncObserver<int>();
                await BenchmarkSources.Range(N).WithLatestFrom(BenchmarkSources.Return(1), static (a, b) => a + b).SubscribeAwaitAsync(o, o.Completion);
                return Expect(o, N, completed: true);
            });

            // MergeConcatSwitchVariantBenchmarks.
            await Check("Merge(2) of 8 cold Range(N) delivers 8N", async () =>
            {
                var s = BenchmarkSources.Range(N);
                var o = new CountingAsyncObserver<int>();
                await new ArrayAsyncSource<IAsyncObservable<int>>(new[] { s, s, s, s, s, s, s, s }).Merge(2).SubscribeAwaitAsync(o, o.Completion);
                return Expect(o, 8 * N, completed: true);
            });

            await Check("Concat of 4 cold Range(N) delivers 4N", async () =>
            {
                var s = BenchmarkSources.Range(N);
                var o = new CountingAsyncObserver<int>();
                await new ArrayAsyncSource<IAsyncObservable<int>>(new[] { s, s, s, s }).Concat().SubscribeAwaitAsync(o, o.Completion);
                return Expect(o, 4 * N, completed: true);
            });

            // WindowCountBenchmarks.Window_Overlapping_Flattened: windows of 16 opened every 8 elements.
            await Check("Overlapping Window(16, 8) flattened delivers 2N - 8", async () =>
            {
                var o = new CountingAsyncObserver<int>();
                await BenchmarkSources.Range(N).Window(16, 8).Merge().SubscribeAwaitAsync(o, o.Completion);
                return Expect(o, 2 * N - 8, completed: true);
            });

            // RepeatWhenRetryWhenBenchmarks: the second signal completes the handler's Take(2), which completes the
            // result before a third attempt, so each row delivers 2N from two subscriptions and ends without an error.
            await Check("RepeatWhen(signals.Take(2)) delivers 2N from two subscriptions and completes", () =>
                Resubscribed(static source => source.RepeatWhen(static signals => signals.Take(2)), BenchmarkSources.Range(N)));

            await Check("RetryWhen(errors.Take(2)) delivers 2N from two subscriptions and completes", () =>
                Resubscribed(static source => source.RetryWhen(static errors => errors.Take(2)), FaultingSource.Faulting(N)));

            // RefCountAutoConnectBenchmarks.Publish_RefCount_MinObservers2: the first subscriber must not connect.
            await Check("Publish().RefCount(2) connects on the second subscriber, and both receive N", async () =>
            {
                var shared = BenchmarkSources.Range(N).Publish().RefCount(2);
                var first = new CountingAsyncObserver<int>();
                var second = new CountingAsyncObserver<int>();
                var subscription = await shared.SubscribeAsync(first);
                var beforeSecond = first.Count;
                await shared.SubscribeAwaitAsync(second, second.Completion);
                await first.Completion.WaitAsync();
                await subscription.DisposeAsync();
                return beforeSecond == 0 ? Expect(first, N, completed: true) ?? Expect(second, N, completed: true) : $"{beforeSecond} values before the second subscription";
            });

            await Check("Early termination: Any and IsEmpty over a hot source take 1 push", async () =>
            {
                var (any, anyPushes) = await RunUntilDoneCountingAsync(N, static s => s.Any());
                var (empty, emptyPushes) = await RunUntilDoneCountingAsync(N, static s => s.IsEmpty());
                return Expect(any, 1, completed: true) ?? Expect(empty, 1, completed: true)
                    ?? (anyPushes == 1 && emptyPushes == 1 ? null : $"{anyPushes} and {emptyPushes} pushes");
            });

            // TakeSkipBenchmarks.Take.
            await Check("Early termination: Take(N/2) over a hot source delivers N/2 and stops after N/2 pushes", async () =>
            {
                var (o, pushes) = await RunUntilDoneCountingAsync(N, static s => s.Take(N / 2));
                return Expect(o, N / 2, completed: true) ?? (pushes == N / 2 ? null : $"{pushes} pushes");
            });

            // SkipUntilTakeUntilObservableBenchmarks.
            await Check("Hot: SkipUntil(other) triggered halfway delivers N/2", () =>
                TriggeredHalfway(static (source, trigger) => source.SkipUntil(trigger)));

            await Check("Hot: TakeUntil(other) triggered halfway delivers N/2", () =>
                TriggeredHalfway(static (source, trigger) => source.TakeUntil(trigger)));

            // ReplayBenchmarks, ReplayTimeBenchmarks and PublishReplayVariantBenchmarks: the live subscriber receives
            // every element, whatever the buffer, and everything runs inside ConnectAsync.
            await Check("Replay(16) delivers N inside ConnectAsync", () =>
                Connected(BenchmarkSources.Range(N).Replay(16)));

            await Check("Replay(16, scheduler) on the immediate scheduler delivers N inside ConnectAsync", () =>
                Connected(BenchmarkSources.Range(N).Replay(16, ImmediateAsyncScheduler.Instance)));

            await Check("Replay(window) delivers N inside ConnectAsync", () =>
                Connected(BenchmarkSources.Range(N).Replay(TimeSpan.FromDays(1))));

            await Check("Replay(16, window) delivers N inside ConnectAsync", () =>
                Connected(BenchmarkSources.Range(N).Replay(16, TimeSpan.FromDays(1))));

            // LateSubscriberBenchmarks and LateSubscriberBoundedBenchmarks.
            await Check("A late subscriber to a completed replay subject receives N", () =>
                LateSubscriber(new SequentialReplayAsyncSubject<int>(), N));

            await Check("A late subscriber to a completed replay subject with a buffer of 16 receives 16", () =>
                LateSubscriber(new SequentialReplayAsyncSubject<int>(16), 16));
        }

        // Pushes N/2 elements, fires the trigger, pushes the other N/2, then completes the source.
        private static async Task<string?> TriggeredHalfway(Func<PushSource<int>, PushSource<int>, IAsyncObservable<int>> build)
        {
            var source = new PushSource<int>();
            var trigger = new PushSource<int>();
            var o = new CountingAsyncObserver<int>();
            await build(source, trigger).SubscribeAsync(o);
            await source.PushAsync(0, N / 2);
            await trigger.OnNextAsync(0);
            await source.PushAsync(N / 2, N - N / 2);
            await source.OnCompletedAsync();
            return o.Completion.IsSet ? Expect(o, N / 2, completed: true) : "did not complete synchronously";
        }

        private static async Task<string?> Connected(IConnectableAsyncObservable<int> source)
        {
            var o = new CountingAsyncObserver<int>();
            await source.SubscribeAsync(o);
            var connection = await source.ConnectAsync();
            var synchronous = o.Completion.IsSet;
            await o.Completion.WaitAsync();
            await connection.DisposeAsync();
            return synchronous ? Expect(o, N, completed: true) : "did not complete inside ConnectAsync";
        }

        private static async Task<string?> LateSubscriber(SequentialReplayAsyncSubject<int> subject, long expected)
        {
            await subject.PushAndCompleteAsync(N);
            var o = new CountingAsyncObserver<int>();
            await subject.SubscribeAwaitAsync(o, o.Completion);
            return Expect(o, expected, completed: true);
        }

        // Pump.RunUntilDoneAsync with a counting observer: pushes 1..n into a hot source, stopping once the observer
        // has terminated, and returns the observer and the number of pushes made.
        private static async Task<(CountingAsyncObserver<T> Observer, int Pushes)> RunUntilDoneCountingAsync<T>(
            int n, Func<IAsyncObservable<int>, IAsyncObservable<T>> build, Action<T>? onValue = null)
        {
            var source = new PushSource<int>();
            var o = new CountingAsyncObserver<T> { OnValue = onValue };
            await build(source).SubscribeAsync(o);
            var pushes = 0;
            for (var i = 1; i <= n && !o.Completion.IsSet; i++)
            {
                pushes++;
                await source.OnNextAsync(i);
            }

            if (!o.Completion.IsSet)
            {
                await source.OnCompletedAsync();
            }

            await o.Completion.WaitAsync();
            return (o, pushes);
        }

        // Pump.RunHotPairAsync with a counting observer.
        private static async Task RunHotPairCountingAsync<T>(IAsyncObservable<T> pipeline, PushSource<int> a, PushSource<int> b, int count, CountingAsyncObserver<T> o)
        {
            await pipeline.SubscribeAsync(o);
            await Pump.PushPairsAsync(a, b, count);
            await a.OnCompletedAsync();
            await b.OnCompletedAsync();
            await o.Completion.WaitAsync();
        }

        private static async Task<string?> HotPair(Func<PushSource<int>, PushSource<int>, IAsyncObservable<int>> build, long expected)
        {
            var a = new PushSource<int>();
            var b = new PushSource<int>();
            var o = new CountingAsyncObserver<int>();
            await RunHotPairCountingAsync(build(a, b), a, b, N / 2, o);
            return Expect(o, expected, completed: true);
        }

        private static async Task<string?> Resubscribed(Func<IAsyncObservable<int>, IAsyncObservable<int>> build, IAsyncObservable<int> source)
        {
            var subscriptions = 0;
            var counted = AsyncObservable.Defer(() =>
            {
                subscriptions++;
                return source;
            });
            var o = new CountingAsyncObserver<int>();
            await build(counted).SubscribeAwaitAsync(o, o.Completion);
            return Expect(o, 2 * N, completed: true) ?? (subscriptions == 2 ? null : $"{subscriptions} subscriptions");
        }

        private static async Task<string?> Recovered(IAsyncObservable<int> pipeline, long expected)
        {
            var o = new CountingAsyncObserver<int>();
            await pipeline.SubscribeAwaitAsync(o, o.Completion);
            return Expect(o, expected, completed: true);
        }
    }
}
