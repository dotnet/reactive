// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Diagnostics;
using System.Reactive.Linq;
using System.Threading.Tasks;

namespace Benchmarks.System.Reactive.Async.Infrastructure
{
    public static partial class SelfCheck
    {
        private static async Task RunInfrastructureChecksAsync()
        {
            // AndThenWhenBenchmarks and AndThenWhenArityBenchmarks rely on this: a plan subscribes once per distinct
            // source object, so a source named in two positions is subscribed once and paired with itself.
            await Check("Joins: a.And(b) subscribes each source once and delivers N", async () =>
            {
                var a = new SubscriptionCountingSource<int>(BenchmarkSources.Range(N));
                var b = new SubscriptionCountingSource<int>(BenchmarkSources.Range(N));
                var o = new CountingAsyncObserver<int>();
                await AsyncObservable.When(a.And(b).Then(static (x, y) => x + y)).SubscribeAwaitAsync(o, o.Completion);
                return a.Subscriptions == 1 && b.Subscriptions == 1
                    ? Expect(o, N, completed: true)
                    : $"subscriptions a={a.Subscriptions} b={b.Subscriptions} (expected 1 each)";
            });

            await Check("Joins: an 8-source plan subscribes each source once and delivers N", async () =>
            {
                var s = new SubscriptionCountingSource<int>[8];
                for (var i = 0; i < s.Length; i++)
                {
                    s[i] = new SubscriptionCountingSource<int>(BenchmarkSources.Range(N));
                }

                var o = new CountingAsyncObserver<int>();
                await AsyncObservable.When(
                        s[0].And(s[1]).And(s[2]).And(s[3]).And(s[4]).And(s[5]).And(s[6]).And(s[7])
                            .Then(static (a, b, c, d, e, f, g, h) => a + b + c + d + e + f + g + h))
                    .SubscribeAwaitAsync(o, o.Completion);
                foreach (var source in s)
                {
                    if (source.Subscriptions != 1)
                    {
                        return $"a source was subscribed {source.Subscriptions} times (expected 1)";
                    }
                }

                return Expect(o, N, completed: true);
            });

            await Check("Joins: s.And(s) subscribes the shared source once", async () =>
            {
                var s = new SubscriptionCountingSource<int>(BenchmarkSources.Range(N));
                var o = new CountingAsyncObserver<int>();
                await AsyncObservable.When(s.And(s).Then(static (x, y) => x + y)).SubscribeAwaitAsync(o, o.Completion);
                return s.Subscriptions == 1 ? Expect(o, N, completed: true) : $"subscriptions {s.Subscriptions} (expected 1)";
            });

            await Check("Joins: a.And(b) over two hot sources pushed alternately delivers N", async () =>
            {
                var a = new PushSource<int>();
                var b = new PushSource<int>();
                var o = new CountingAsyncObserver<int>();
                await AsyncObservable.When(a.And(b).Then(static (x, y) => x + y)).SubscribeAsync(o);
                await Pump.PushPairsAsync(a, b, N);
                await a.OnCompletedAsync();
                await b.OnCompletedAsync();
                await o.Completion.WaitAsync();
                return Expect(o, N, completed: true);
            });

            // Without this, an S3 pipeline that started to fail part-way would be measured as a fast row.
            await Check("Virtual time: an unexpected error fails the run, and allowErrors consumes it", async () =>
            {
                var consumer = new BenchmarkDotNet.Engines.Consumer();
                var sink = Sinks.For<int>(consumer);
                try
                {
                    await VirtualTimeDriver.RunTimedAsync(N, PeriodTicks, sink, sink.Completion, 0,
                        static (s, _, _) => s.Select(static int (int v) => v == 3 ? throw new InvalidOperationException("unexpected") : v));
                    return "RunTimedAsync returned normally after the pipeline failed";
                }
                catch (UnexpectedBenchmarkErrorException)
                {
                }

                var sourceSink = Sinks.For<long>(consumer);
                try
                {
                    await VirtualTimeDriver.RunSourceAsync(sourceSink, sourceSink.Completion, 0,
                        static (sch, _) => AsyncObservable.Throw<long>(new InvalidOperationException("unexpected"), sch));
                    return "RunSourceAsync returned normally after the source failed";
                }
                catch (UnexpectedBenchmarkErrorException)
                {
                }

                // The shape of TimeoutBenchmarks.Timeout_Error, which opts in.
                var allowed = Sinks.For<int>(consumer, allowErrors: true);
                await VirtualTimeDriver.RunTimedAsync(N, PeriodTicks, allowed, allowed.Completion, 0,
                    static (s, sch, _) => s.Timeout(TimeSpan.FromTicks(PeriodTicks / 2), sch));
                return null;
            });

            // A second live subscription used to replace the first observer silently, which could hang a hot run.
            await Check("PushSource rejects a second live subscription and accepts one after disposal", async () =>
            {
                var source = new PushSource<int>();
                var first = await source.SubscribeAsync(new CountingAsyncObserver<int>());
                try
                {
                    await source.SubscribeAsync(new CountingAsyncObserver<int>());
                    return "a second live subscription was accepted";
                }
                catch (InvalidOperationException)
                {
                }

                await first.DisposeAsync();
                var o = new CountingAsyncObserver<int>();
                await source.SubscribeAsync(o);
                await source.PushAndCompleteAsync(N);
                return Expect(o, N, completed: true);
            });

            await Check("PushSource subscribed twice by one pipeline fails instead of hanging", async () =>
            {
                var source = new PushSource<int>();
                try
                {
                    await source.CombineLatest(source, static (a, b) => a + b).RunHotAsync(source, N, new BenchmarkDotNet.Engines.Consumer());
                    return "the pipeline ran";
                }
                catch (Exception ex) when (ex is InvalidOperationException || ex.InnerException is InvalidOperationException)
                {
                    // CombineLatest reports the subscribe failure as an error, so it arrives wrapped by the sink.
                    return null;
                }
            });

            // An abandoned pipeline that terminated later would otherwise complete the next invocation's sink.
            await Check("Sinks.For throws when the previous subscription never terminated, then recovers", async () =>
            {
                var consumer = new BenchmarkDotNet.Engines.Consumer();
                var abandoned = new PushSource<int>();
                await abandoned.Select(static v => v).SubscribeAsync(Sinks.For<int>(consumer));
                try
                {
                    Sinks.For<int>(consumer);
                    return "Sinks.For handed out the sink again while its previous subscription was live";
                }
                catch (InvalidOperationException)
                {
                }

                var live = new PushSource<int>();
                var sink = Sinks.For<int>(consumer);
                await live.Select(static v => v).SubscribeAsync(sink);
                await abandoned.OnCompletedAsync(); // completes the dropped observer, not the new one
                if (sink.Completion.IsSet)
                {
                    return "the abandoned pipeline's late completion reached the new sink";
                }

                await live.OnCompletedAsync();
                await sink.Completion.WaitAsync();
                await BenchmarkSources.Range(N).SubscribeConsumeAsync(consumer);
                return null;
            });

            // Every count check relies on this: a pipeline that broke the protocol would otherwise pass on its count.
            await Check("CountingAsyncObserver reports OnNext after a terminal and a second terminal", async () =>
            {
                var late = new CountingAsyncObserver<int>();
                await late.OnNextAsync(1);
                await late.OnCompletedAsync();
                await late.OnNextAsync(2);
                if (late.Count != 1 || late.Error is not ObserverProtocolViolationException || Expect(late, 1, completed: true) == null)
                {
                    return $"OnNext after completion: {Describe(late)}";
                }

                var twice = new CountingAsyncObserver<int>();
                await twice.OnCompletedAsync();
                await twice.OnErrorAsync(new InvalidOperationException());
                return twice.Completed && twice.Error is ObserverProtocolViolationException
                    ? null
                    : $"second terminal: {Describe(twice)}";
            });

            await RunSmokeAsync();
        }

        /// <summary>
        /// Runs every benchmark in the assembly briefly (see <see cref="BenchmarkSmokeRun"/>) and reports each one
        /// that throws, hangs or fails its sink. It has its own guard per benchmark, so it does not use
        /// <see cref="Check"/>, whose guard covers one check.
        /// </summary>
        private static async Task RunSmokeAsync()
        {
            var stopwatch = Stopwatch.StartNew();
            var (classes, benchmarks, failures) = await BenchmarkSmokeRun.RunAsync(typeof(SelfCheck).Assembly).ConfigureAwait(false);
            foreach (var failure in failures)
            {
                _failures++;
                Console.WriteLine($"  FAIL  Smoke run: {failure}");
            }

            Console.WriteLine(
                $"  {(failures.Count == 0 ? "PASS" : "FAIL")}  Smoke run: {benchmarks - failures.Count} of {benchmarks} benchmarks in {classes} classes " +
                $"ran {BenchmarkSmokeRun.Invocations} invocations at their first [Params] values ({stopwatch.ElapsedMilliseconds} ms)");
        }

        /// <summary>Forwards to a source and counts the calls to <see cref="SubscribeAsync"/>.</summary>
        private sealed class SubscriptionCountingSource<T> : IAsyncObservable<T>
        {
            private readonly IAsyncObservable<T> _inner;

            public SubscriptionCountingSource(IAsyncObservable<T> inner) => _inner = inner;

            public int Subscriptions { get; private set; }

            public ValueTask<IAsyncDisposable> SubscribeAsync(IAsyncObserver<T> observer)
            {
                Subscriptions++;
                return _inner.SubscribeAsync(observer);
            }
        }
    }
}
