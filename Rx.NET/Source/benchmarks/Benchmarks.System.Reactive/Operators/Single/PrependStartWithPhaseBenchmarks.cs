// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Single
{
    /// <summary>
    /// S4: <c>Prepend(0)</c> against <c>StartWith(0)</c> on <c>Empty</c>, split into phases. The two produce the same
    /// sequence but are built differently: <c>Prepend</c> is one <c>AppendPrepend</c> operator, while
    /// <c>StartWith</c> is <c>values.ToObservable(scheduler).Concat(source)</c>, and its subscription goes through
    /// <c>ImmediateScheduler</c>, which allocates an <c>AsyncLockScheduler</c> per call. <c>Prepend</c> is the
    /// baseline.
    /// </summary>
    /// <remarks>
    /// Each operator has three rows: the plain name builds, subscribes and drains; <c>_Create</c> only builds the
    /// query and returns it unsubscribed; <c>_Subscribe</c> subscribes to and drains a query built in
    /// <c>[GlobalSetup]</c>. So the Ratio column shows where <c>StartWith</c>'s extra cost lies. There is no N: each
    /// row emits one value. <see cref="AppendPrependStartWithBenchmarks"/> compares the two over an N-element source.
    /// </remarks>
    [BenchmarkCategory("Single")]
    public class PrependStartWithPhaseBenchmarks : BenchmarkBase
    {
        private IObservable<int> _prepend = default!;
        private IObservable<int> _startWith = default!;

        [GlobalSetup]
        public void Setup()
        {
            _prepend = Observable.Empty<int>().Prepend(0);
            _startWith = Observable.Empty<int>().StartWith(0);
        }

        [Benchmark(Baseline = true)]
        public void Prepend() => Observable.Empty<int>().Prepend(0).SubscribeConsume(Consumer);

        [Benchmark]
        public IObservable<int> Prepend_Create() => Observable.Empty<int>().Prepend(0);

        [Benchmark]
        public void Prepend_Subscribe() => _prepend.SubscribeConsume(Consumer);

        [Benchmark]
        public void StartWith() => Observable.Empty<int>().StartWith(0).SubscribeConsume(Consumer);

        [Benchmark]
        public IObservable<int> StartWith_Create() => Observable.Empty<int>().StartWith(0);

        [Benchmark]
        public void StartWith_Subscribe() => _startWith.SubscribeConsume(Consumer);
    }
}
