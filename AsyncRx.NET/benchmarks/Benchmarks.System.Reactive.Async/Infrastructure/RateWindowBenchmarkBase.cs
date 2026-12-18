// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;

using BenchmarkDotNet.Attributes;

namespace Benchmarks.System.Reactive.Async.Infrastructure
{
    /// <summary>
    /// Relationship between an operator's time-window and the source's inter-arrival period. One knob
    /// captures the hot-path variation for rate/window operators without exploding the benchmark matrix.
    /// </summary>
    public enum Regime
    {
        /// <summary>Window &lt; period — elements are spaced further apart than the window (e.g. Throttle: all pass).</summary>
        Sparse,

        /// <summary>Window ≈ period — the boundary case.</summary>
        Boundary,

        /// <summary>Window ≫ period — elements arrive far faster than the window (e.g. Throttle: constant cancel+reschedule).</summary>
        Dense,
    }

    /// <summary>
    /// Base class for rate/window temporal operators (Throttle, Sample, Buffer(time), Window(time)) whose hot
    /// path depends on how the operator's <see cref="Window"/> relates to the source's <see cref="Period"/>.
    /// Adds the <see cref="Density"/> knob and computes the window once per parameter combination.
    /// </summary>
    public abstract class RateWindowBenchmarkBase : TemporalBenchmarkBase
    {
        [Params(Regime.Sparse, Regime.Boundary, Regime.Dense)]
        public Regime Density;

        /// <summary>The source inter-arrival period.</summary>
        protected TimeSpan Period { get; private set; }

        /// <summary>The operator's time window, derived from <see cref="Density"/> relative to <see cref="Period"/>.</summary>
        protected TimeSpan Window { get; private set; }

        [GlobalSetup]
        public void RateWindowSetup()
        {
            Period = TimeSpan.FromTicks(PeriodTicks);
            Window = TimeSpan.FromTicks(WindowTicks(Density, N));
        }

        /// <summary>
        /// The window for <paramref name="density"/> and <paramref name="n"/> elements, in ticks; shared with
        /// <see cref="SelfCheck"/>.
        /// </summary>
        /// <remarks>
        /// Sparse and Dense keep every operator timer off the element ticks, so the result does not depend on how
        /// the scheduler orders work due at the same tick. Dense ends half a period after the last element (due at
        /// <c>PeriodTicks * n</c>), so the whole source falls in one window. Boundary is the one regime that puts
        /// a timer on an element's tick on purpose: the window equals the period, and the same-tick order (work
        /// runs in the order it was scheduled) decides the outcome.
        /// </remarks>
        internal static long WindowTicks(Regime density, int n) => density switch
        {
            Regime.Sparse => PeriodTicks / 2,                       // window = period / 2 (Throttle: every element passes)
            Regime.Boundary => PeriodTicks,                         // window = period → timers land on element ticks
            Regime.Dense => PeriodTicks * n + PeriodTicks / 2,      // window ≫ period → the whole source in one window
            _ => PeriodTicks,
        };
    }
}
