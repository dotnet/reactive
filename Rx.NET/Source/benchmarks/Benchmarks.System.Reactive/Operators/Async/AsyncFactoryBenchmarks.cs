// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Reactive.Linq;
using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Async
{
    /// <summary>
    /// The async factory bridges (single-shot, so no N sweep — this measures the subscription + async-completion
    /// cost): <c>FromAsync</c>, <c>Start</c>, <c>StartAsync</c>, <c>ToAsync</c>. Every invocation blocks until the
    /// result is delivered (<c>SubscribeBlocking</c>), so the default auto-tuned job measures it correctly.
    /// (<c>FromAsyncPattern</c> is benchmarked separately in <see cref="FromAsyncPatternBenchmarks"/>.)
    /// </summary>
    /// <remarks>
    /// <c>Start</c> and <c>ToAsync</c> run the function on the default scheduler, so each invocation hops to the
    /// thread pool and back; they are also in the <c>CrossThread</c> category. <c>FromAsync</c> and
    /// <c>StartAsync</c> are given already-completed tasks and finish on the calling thread.
    /// </remarks>
    [BenchmarkCategory("Async")]
    public class AsyncFactoryBenchmarks
    {
        private readonly Consumer _consumer = new();

        [Benchmark]
        public void FromAsync() => Observable.FromAsync(static () => Task.FromResult(1)).SubscribeBlocking(_consumer);

        [Benchmark]
        [BenchmarkCategory("CrossThread")]
        public void Start() => Observable.Start(static () => 1).SubscribeBlocking(_consumer);

        [Benchmark]
        public void StartAsync() => Observable.StartAsync(static () => Task.FromResult(1)).SubscribeBlocking(_consumer);

        [Benchmark]
        [BenchmarkCategory("CrossThread")]
        public void ToAsync() => Observable.ToAsync(static () => 1)().SubscribeBlocking(_consumer);
    }
}
