// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Reactive.Linq;
using System.Threading.Tasks;

using Benchmarks.System.Reactive.Async.Operators.Time;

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
