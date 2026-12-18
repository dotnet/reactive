// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Reactive.Linq;
using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Async.Infrastructure;

namespace Benchmarks.System.Reactive.Async.Operators.Time
{
    /// <summary>
    /// S3: <c>Buffer(timeSpan)</c> in virtual time. <c>Density</c> sets the buffer span against the arrival period:
    /// Sparse emits two buffers per element (every other one empty), Boundary one per element plus an empty first
    /// one, and Dense one buffer holding everything. Each tick allocates a list. Buffer(time) takes an
    /// <c>AsyncGate</c> per element and per tick.
    /// </summary>
    /// <remarks>
    /// In Boundary each buffer timer is due at the tick of the next push. It was scheduled first, so it runs first,
    /// and each element lands alone in the following buffer.
    /// </remarks>
    [BenchmarkCategory("Time")]
    public class BufferTimeBenchmarks : RateWindowBenchmarkBase
    {
        [Benchmark]
        public ValueTask Buffer_Time() =>
            RunTimedAsync(Window, static (source, scheduler, window) => source.Buffer(window, scheduler));
    }
}
