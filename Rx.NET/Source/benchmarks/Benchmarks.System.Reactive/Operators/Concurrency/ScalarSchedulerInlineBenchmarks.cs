// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Reactive.Concurrency;
using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Concurrency
{
    /// <summary>
    /// S4: the scalar factories (<c>Return</c>, <c>Throw</c>) and a single <c>Prepend</c> / <c>Append</c>, with an
    /// explicit scheduler that runs the work on the calling thread: <c>ImmediateScheduler</c> or
    /// <c>CurrentThreadScheduler</c>. The <c>CurrentThread</c> rows are a cheap measure of the trampoline's
    /// per-call cost.
    /// </summary>
    /// <remarks>
    /// <para>
    /// These are the inline counterparts of <see cref="ScalarSchedulerBenchmarks"/>, which covers the schedulers that
    /// run the work on another thread. They use the same blocking sink (<c>SubscribeBlocking</c>, one blocking
    /// observer per call over a reused wait handle) so the two classes' rows can be compared directly. Here the sequence
    /// has already terminated when <c>Subscribe</c> returns, so the wait never blocks.
    /// </para>
    /// <para>
    /// <see cref="Creation.ScalarCreationBenchmarks"/> covers <c>Return</c> and <c>Throw</c> on their default
    /// scheduler with the non-blocking sink.
    /// </para>
    /// </remarks>
    [BenchmarkCategory("Concurrency")]
    public class ScalarSchedulerInlineBenchmarks
    {
        private readonly Consumer _consumer = new();
        private readonly Exception _error = FaultingSource.BenchmarkError;
        private IScheduler _scheduler = default!;

        [Params("Immediate", "CurrentThread")]
        public string Kind = "Immediate";

        [GlobalSetup]
        public void Setup()
        {
            _scheduler = Kind switch
            {
                "Immediate" => ImmediateScheduler.Instance,
                "CurrentThread" => CurrentThreadScheduler.Instance,
                _ => throw new InvalidOperationException("Unknown scheduler " + Kind),
            };
        }

        [Benchmark]
        public void Return() => Observable.Return(1, _scheduler).SubscribeBlocking(_consumer);

        [Benchmark]
        public void Throw() => Observable.Throw<int>(_error, _scheduler).SubscribeBlocking(_consumer);

        [Benchmark]
        public void Prepend() => Observable.Return(1, _scheduler).Prepend(0, _scheduler).SubscribeBlocking(_consumer);

        [Benchmark]
        public void Append() => Observable.Return(1, _scheduler).Append(0, _scheduler).SubscribeBlocking(_consumer);
    }
}
