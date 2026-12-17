// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Reactive.Linq;
using System.Threading.Tasks;

using Benchmarks.System.Reactive.Async.Operators.Time;

using Microsoft.Reactive.Testing.Async;

namespace Benchmarks.System.Reactive.Async.Infrastructure
{
    /// <summary>
    /// Checks for the rows in <c>Operators/Time</c>: what each row delivers, and that it terminates.
    /// </summary>
    public static partial class SelfCheck
    {
        private static async Task RunTimeChecksAsync()
        {
            // The hot boundary rows run each benchmark's own protocol. N = 1,000 pushes 62 boundaries (after every
            // 16th element), so there are 63 buffers: 62 of 16 and a last one of 8, emitted when the source completes.
            await Check("Hot: Buffer(boundaries) emits boundaries + 1 buffers that sum to N, and completes", () =>
                BoundaryBuffers(static (s, b) => s.Buffer(b)));

            await Check("Hot: Buffer(closingSelector) emits boundaries + 1 buffers that sum to N, and completes", () =>
                BoundaryBuffers(static (s, b) => s.Buffer(() => b)));

            await Check("Hot: Window(boundaries) flattened delivers N and completes", () =>
                BoundaryWindows(static (s, b) => s.Window(b).Merge()));

            await Check("Hot: Window(closingSelector) flattened delivers N and completes", () =>
                BoundaryWindows(static (s, b) => s.Window(() => b).Merge()));

            // One opening before every 16th element: 63 buffers at N = 1,000, the last one closed by the protocol.
            await Check("Hot: Buffer(openings, closingSelector) emits one buffer per opening, summing to N, and completes", async () =>
            {
                var source = new PushSource<int>();
                var openings = new PushSource<int>();
                var closing = new PushSource<int>();
                long total = 0;
                var o = new CountingAsyncObserver<IList<int>> { OnValue = b => total += b.Count };
                await BufferWindowOpeningsBenchmarks.RunProtocolAsync(source.Buffer(openings, _ => closing), source, openings, closing, N, o, o.Completion);
                var expected = (N + 15) / 16;
                return o.Count == expected && total == N && o.Completed && o.Error == null
                    ? null
                    : $"expected {expected} buffers summing to {N}, sum {total}, {Describe(o)}";
            });

            await Check("Hot: Window(openings, closingSelector) flattened delivers N and completes", async () =>
            {
                var source = new PushSource<int>();
                var openings = new PushSource<int>();
                var closing = new PushSource<int>();
                var o = new CountingAsyncObserver<int>();
                await BufferWindowOpeningsBenchmarks.RunProtocolAsync(source.Window(openings, _ => closing).Merge(), source, openings, closing, N, o, o.Completion);
                return Expect(o, N, completed: true);
            });

            // A sample after every fourth element, each catching a new value; the final sample after completion
            // catches none and completes the output.
            await Check("Hot: Sample(sampler) delivers N/4 and completes at the final sample", async () =>
            {
                var o = new CountingAsyncObserver<int>();
                await SampleObservableBenchmarks.RunProtocolAsync(new PushSource<int>(), new PushSource<int>(), N, o, o.Completion);
                return Expect(o, N / 4, completed: true);
            });

            // The rate/window regimes, with the windows the benchmarks use. Sparse and Dense keep every timer off
            // the element ticks; Boundary puts each timer on the next push's tick, where the timer runs first.
            await Check("Virtual time: Buffer(time) per regime emits 2N / N + 1 / 1 buffers that sum to N", () =>
                PerRegime(2 * N, N + 1, 1, static async (window, expected) =>
                {
                    long total = 0;
                    var o = new CountingAsyncObserver<IList<int>> { OnValue = b => total += b.Count };
                    await VirtualTimeDriver.RunTimedAsync(N, PeriodTicks, o, o.Completion, window,
                        static (s, sch, w) => s.Buffer(w, sch));
                    return o.Count == expected && total == N && o.Completed ? null : $"sum {total}, {Describe(o)}";
                }));

            await Check("Virtual time: Window(time) per regime opens 2N / N + 1 / 1 windows and delivers N", () =>
                PerRegime(2 * N, N + 1, 1, static async (window, expected) =>
                {
                    var windows = 0;
                    var o = new CountingAsyncObserver<int>();
                    await VirtualTimeDriver.RunTimedAsync(N, PeriodTicks, o, o.Completion, window,
                        (s, sch, w) => s.Window(w, sch).Select(x => { windows++; return x; }).Merge());
                    return windows == expected && o.Count == N && o.Completed ? null : $"{windows} windows, {Describe(o)}";
                }));

            await Check("Virtual time: Sample(time) per regime delivers N / N / 1", () =>
                PerRegime(N, N, 1, static async (window, expected) =>
                {
                    var o = new CountingAsyncObserver<int>();
                    await VirtualTimeDriver.RunTimedAsync(N, PeriodTicks, o, o.Completion, window,
                        static (s, sch, w) => s.Sample(w, sch));
                    return Expect(o, expected, completed: true);
                }));

            await Check("Virtual time: Throttle(time) per regime delivers N / N / 1", () =>
                PerRegime(N, N, 1, static async (window, expected) =>
                {
                    var o = new CountingAsyncObserver<int>();
                    await VirtualTimeDriver.RunTimedAsync(N, PeriodTicks, o, o.Completion, window,
                        static (s, sch, w) => s.Throttle(w, sch));
                    return Expect(o, expected, completed: true);
                }));

            // SkipTakeTimeBenchmarks: the window is a quarter of the timeline and ends on an element's tick. The
            // operators compare timestamps (>=), so the counts are exact; a change to > would move each by one.
            await Check("Virtual time: SkipLast(a quarter of the timeline) delivers 3N/4", () =>
                Timed(static (s, sch) => s.SkipLast(TimeSpan.FromTicks(PeriodTicks * N / 4), sch), N - N / 4));

            await Check("Virtual time: TakeLast(a quarter of the timeline) delivers N/4", () =>
                Timed(static (s, sch) => s.TakeLast(TimeSpan.FromTicks(PeriodTicks * N / 4), sch, sch), N / 4));

            await Check("Virtual time: TakeLastBuffer(a quarter of the timeline) delivers one list of N/4", async () =>
            {
                var size = -1;
                var o = new CountingAsyncObserver<IList<int>> { OnValue = b => size = b.Count };
                await VirtualTimeDriver.RunTimedAsync(N, PeriodTicks, o, o.Completion, 0,
                    static (s, sch, _) => s.TakeLastBuffer(TimeSpan.FromTicks(PeriodTicks * N / 4), sch));
                return o.Count == 1 && size == N / 4 && o.Completed ? null : $"list size {size}, {Describe(o)}";
            });

            // The other S3 rows, with the windows, delays and timeouts the benchmarks use.
            await Check("Virtual time: Buffer(4 periods, shift 2) emits 501 buffers that sum to 2N - 1", () =>
                TimedBuffers(static (s, sch) => s.Buffer(TimeSpan.FromTicks(PeriodTicks * 4), TimeSpan.FromTicks(PeriodTicks * 2), sch), N / 2 + 1, 2 * N - 1));

            await Check("Virtual time: Buffer(4 periods or 3 elements) emits N/3 + 1 buffers that sum to N", () =>
                TimedBuffers(static (s, sch) => s.Buffer(TimeSpan.FromTicks(PeriodTicks * 4), 3, sch), N / 3 + 1, N));

            await Check("Virtual time: Window(4 periods, shift 2) flattened delivers 2N - 1", () =>
                Timed(static (s, sch) => s.Window(TimeSpan.FromTicks(PeriodTicks * 4), TimeSpan.FromTicks(PeriodTicks * 2), sch).Merge(), 2 * N - 1));

            await Check("Virtual time: Window(4 periods or 3 elements) flattened delivers N", () =>
                Timed(static (s, sch) => s.Window(TimeSpan.FromTicks(PeriodTicks * 4), 3, sch).Merge(), N));

            // The Delay rows end one delay after the last push (at PeriodTicks * N), so the clock shows the delays ran.
            await Check("Virtual time: Delay(DateTimeOffset) delivers N and ends 3.5 periods after the last push", () =>
                TimedWithClock(static (s, sch) => s.Delay(sch.Now.AddTicks(PeriodTicks * 3 + PeriodTicks / 2), sch), N, PeriodTicks * N + PeriodTicks * 3 + PeriodTicks / 2));

            await Check("Virtual time: Delay(selector) delivers N and ends 3 periods after the last push", () =>
                TimedWithClock(static (s, sch) =>
                {
                    var delay = AsyncObservable.Timer(TimeSpan.FromTicks(PeriodTicks * 3), sch);
                    return s.Delay(_ => delay);
                }, N, PeriodTicks * N + PeriodTicks * 3));

            await Check("Virtual time: Delay(subscriptionDelay, selector) delivers N and ends 3 periods after the last push", () =>
                TimedWithClock(static (s, sch) =>
                {
                    var subscriptionDelay = AsyncObservable.Timer(TimeSpan.FromTicks(PeriodTicks / 2), sch);
                    var delay = AsyncObservable.Timer(TimeSpan.FromTicks(PeriodTicks * 3), sch);
                    return s.Delay(subscriptionDelay, _ => delay);
                }, N, PeriodTicks * N + PeriodTicks * 3));

            await Check("Virtual time: DelaySubscription(TimeSpan) delivers N", () =>
                Timed(static (s, sch) => s.DelaySubscription(TimeSpan.FromTicks(PeriodTicks / 2), sch), N));

            await Check("Virtual time: DelaySubscription(DateTimeOffset) delivers N", () =>
                Timed(static (s, sch) => s.DelaySubscription(sch.Now.AddTicks(PeriodTicks / 2), sch), N));

            await Check("Virtual time: Timeout(DateTimeOffset) after the last element delivers N", () =>
                Timed(static (s, sch) => s.Timeout(sch.Now.AddTicks(PeriodTicks * (N + 100)), sch), N));

            // The deadline falls half a period after element N/2 - 1: N/2 elements, then the one-element fallback.
            await Check("Virtual time: Timeout(DateTimeOffset, other) at mid-timeline delivers N/2 + 1", () =>
                Timed(static (s, sch) => s.Timeout(sch.Now.AddTicks(VirtualTimeDriver.MidpointTicks(N, PeriodTicks)), BenchmarkSources.Return(-1), sch), N / 2 + 1));

            await Check("Virtual time: Timeout(selector) that never fires delivers N", () =>
                Timed(static (s, sch) =>
                {
                    var timeout = AsyncObservable.Timer(TimeSpan.FromTicks(PeriodTicks * 100), sch);
                    return s.Timeout(_ => timeout);
                }, N));

            await Check("Virtual time: Timeout(first, selector, other) that never fires delivers N", () =>
                Timed(static (s, sch) =>
                {
                    var timeout = AsyncObservable.Timer(TimeSpan.FromTicks(PeriodTicks * 100), sch);
                    return s.Timeout(timeout, _ => timeout, BenchmarkSources.Return(-1));
                }, N));

            // Fires half a period after subscription, before the first push: only the fallback's element arrives.
            await Check("Virtual time: Timeout(TimeSpan, other) that fires first delivers the fallback's 1", () =>
                Timed(static (s, sch) => s.Timeout(TimeSpan.FromTicks(PeriodTicks / 2), BenchmarkSources.Return(-1), sch), 1));

            await Check("Virtual time: Throttle(selector) of half a period delivers N", () =>
                Timed(static (s, sch) => s.Throttle(_ => AsyncObservable.Timer(TimeSpan.FromTicks(PeriodTicks / 2), sch)), N));

            await Check("Virtual time: Timestamp delivers N", () => Timed(static (s, sch) => s.Timestamp(sch), N));

            await Check("Virtual time: TimeInterval delivers N", () => Timed(static (s, sch) => s.TimeInterval(sch), N));

            await Check("Virtual time: Timer(due, period).Take(N) delivers N", () =>
                Sourced(static sch => AsyncObservable.Timer(TimeSpan.FromTicks(PeriodTicks), TimeSpan.FromTicks(PeriodTicks), sch).Take(N), N));

            await Check("Virtual time: Timer(DateTimeOffset, period).Take(N) delivers N", () =>
                Sourced(static sch => AsyncObservable.Timer(sch.Now.AddTicks(PeriodTicks), TimeSpan.FromTicks(PeriodTicks), sch).Take(N), N));

            await Check("Virtual time: Timer(DateTimeOffset) delivers 1", () =>
                Sourced(static sch => AsyncObservable.Timer(sch.Now.AddTicks(PeriodTicks), sch), 1));

            await Check("Virtual time: Generate with a relative time selector delivers N", () =>
                Sourced(static sch => AsyncObservable.Generate(0, static i => i < N, static i => i + 1, static i => i, static _ => TimeSpan.FromTicks(PeriodTicks), sch), N));

            await Check("Virtual time: Generate with ValueTask callbacks and a relative time selector delivers N", () =>
                Sourced(static sch => AsyncObservable.Generate(
                    0,
                    static i => new ValueTask<bool>(i < N),
                    static i => new ValueTask<int>(i + 1),
                    static i => new ValueTask<int>(i),
                    static _ => new ValueTask<TimeSpan>(TimeSpan.FromTicks(PeriodTicks)),
                    sch), N));

            await Check("Virtual time: Generate with an absolute time selector delivers N", () =>
                Sourced(static sch =>
                {
                    var origin = sch.Now;
                    return AsyncObservable.Generate(0, static i => i < N, static i => i + 1, static i => i, i => origin.AddTicks(PeriodTicks * (i + 1)), sch);
                }, N));

            await Check("Virtual time: Generate with ValueTask callbacks and an absolute time selector delivers N", () =>
                Sourced(static sch =>
                {
                    var origin = sch.Now;
                    return AsyncObservable.Generate(
                        0,
                        static i => new ValueTask<bool>(i < N),
                        static i => new ValueTask<int>(i + 1),
                        static i => new ValueTask<int>(i),
                        i => new ValueTask<DateTimeOffset>(origin.AddTicks(PeriodTicks * (i + 1))),
                        sch);
                }, N));
        }

        private static async Task<string?> TimedBuffers(
            Func<IAsyncObservable<int>, TestAsyncScheduler, IAsyncObservable<IList<int>>> build,
            long expectedBuffers,
            long expectedSum)
        {
            long total = 0;
            var o = new CountingAsyncObserver<IList<int>> { OnValue = b => total += b.Count };
            await VirtualTimeDriver.RunTimedAsync(N, PeriodTicks, o, o.Completion, build, static (s, sch, b) => b(s, sch));
            return o.Count == expectedBuffers && total == expectedSum && o.Completed && o.Error == null
                ? null
                : $"expected {expectedBuffers} buffers summing to {expectedSum}, sum {total}, {Describe(o)}";
        }

        private static async Task<string?> TimedWithClock<TResult>(
            Func<IAsyncObservable<int>, TestAsyncScheduler, IAsyncObservable<TResult>> build,
            long expected,
            long expectedEnd)
        {
            TestAsyncScheduler? scheduler = null;
            var o = new CountingAsyncObserver<TResult>();
            await VirtualTimeDriver.RunTimedAsync(N, PeriodTicks, o, o.Completion, build, (s, sch, b) =>
            {
                scheduler = sch;
                return b(s, sch);
            });
            return Expect(o, expected, completed: true) is { } problem
                ? problem
                : scheduler!.Clock == expectedEnd ? null : $"timeline ended at tick {scheduler.Clock} (expected {expectedEnd})";
        }

        private static async Task<string?> Sourced<TResult>(Func<TestAsyncScheduler, IAsyncObservable<TResult>> build, long expected)
        {
            var o = new CountingAsyncObserver<TResult>();
            await VirtualTimeDriver.RunSourceAsync(o, o.Completion, build, static (sch, b) => b(sch));
            return Expect(o, expected, completed: true);
        }

        // Runs one check per regime with the regime's window and expected count; reports every regime that fails.
        private static async Task<string?> PerRegime(long sparse, long boundary, long dense, Func<TimeSpan, long, Task<string?>> check)
        {
            var problems = new List<string>();
            foreach (var (regime, expected) in new[] { (Regime.Sparse, sparse), (Regime.Boundary, boundary), (Regime.Dense, dense) })
            {
                var problem = await check(TimeSpan.FromTicks(RateWindowBenchmarkBase.WindowTicks(regime, N)), expected);
                if (problem != null)
                {
                    problems.Add($"{regime}: expected {expected}, {problem}");
                }
            }

            return problems.Count == 0 ? null : string.Join("; ", problems);
        }

        private static async Task<string?> BoundaryBuffers(Func<PushSource<int>, PushSource<int>, IAsyncObservable<IList<int>>> build)
        {
            var source = new PushSource<int>();
            var boundary = new PushSource<int>();
            long total = 0;
            var o = new CountingAsyncObserver<IList<int>> { OnValue = b => total += b.Count };
            await BufferWindowBoundaryBenchmarks.RunProtocolAsync(build(source, boundary), source, boundary, N, o, o.Completion);
            var expected = N / 16 + 1;
            return o.Count == expected && total == N && o.Completed && o.Error == null
                ? null
                : $"expected {expected} buffers summing to {N}, sum {total}, {Describe(o)}";
        }

        private static async Task<string?> BoundaryWindows(Func<PushSource<int>, PushSource<int>, IAsyncObservable<int>> build)
        {
            var source = new PushSource<int>();
            var boundary = new PushSource<int>();
            var o = new CountingAsyncObserver<int>();
            await BufferWindowBoundaryBenchmarks.RunProtocolAsync(build(source, boundary), source, boundary, N, o, o.Completion);
            return Expect(o, N, completed: true);
        }
    }
}
