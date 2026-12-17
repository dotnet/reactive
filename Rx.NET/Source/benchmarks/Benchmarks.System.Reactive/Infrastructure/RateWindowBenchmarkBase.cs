// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;

using BenchmarkDotNet.Attributes;

namespace Benchmarks.System.Reactive.Infrastructure
{
    /// <summary>
    /// Relationship between an operator's time-window and the source's inter-arrival period. One knob
    /// captures the hot-path variation for rate/window operators without exploding the benchmark matrix.
    /// </summary>
    /// <remarks>
    /// The counts in these docs are for the shared source (N elements at ticks period, 2·period, …, N·period)
    /// and were checked at N = 100, 1,000 and 10,000.
    /// </remarks>
    public enum Regime
    {
        /// <summary>
        /// Window = period / 2: elements are spaced further apart than the window. Throttle passes every element
        /// and never cancels a timer; Buffer, Window and Sample see alternate windows empty (2N windows, N of them
        /// empty; N samples).
        /// </summary>
        Sparse,

        /// <summary>
        /// Window = period: one element per window. Buffer and Window produce N + 1 windows, one of them empty, and
        /// Sample fires N times. Every window edge falls on the tick of an element. The edge runs first, so each
        /// element lands in the window that starts on its tick and the first window is empty. The other order would
        /// only move the empty window from the start to the end, so the counts do not depend on it.
        /// <para>
        /// For Throttle this regime is the same as <see cref="Sparse"/>. With a uniform source Throttle has only
        /// two behaviours: a window shorter than the period passes every element, and a longer one cancels every
        /// timer but the last. At window = period the timer armed by each element is due on the same tick as the
        /// next element, and because it was scheduled first it runs first, so every element passes. The result
        /// rests on the virtual scheduler running same-tick work in the order it was scheduled; if that order
        /// changed, Throttle Boundary would behave like <see cref="Dense"/>. Moving the window off the tick
        /// (period ± 1) would only turn the Throttle row into an exact copy of Sparse or Dense.
        /// </para>
        /// </summary>
        Boundary,

        /// <summary>
        /// Window = N·period + period / 2: elements arrive far faster than the window. Throttle cancels and
        /// re-arms its timer on every element and passes only the last; Buffer and Window produce one window
        /// holding all N elements, and Sample fires once. The half-period offset keeps the window edge off the
        /// last element's tick, so the result does not depend on same-tick ordering.
        /// </summary>
        Dense,
    }

    /// <summary>
    /// Base class for rate/window temporal operators (Throttle, Sample, Buffer(time), Window(time)) whose hot
    /// path depends on how the operator's <see cref="Window"/> relates to the source's <see cref="Period"/>.
    /// Adds the <see cref="Density"/> knob and computes the window once per parameter combination. See
    /// <see cref="Regime"/> for what each regime does to each operator.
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
            Window = Density switch
            {
                Regime.Sparse => TimeSpan.FromTicks(PeriodTicks / 2),                      // window < period → every element passes
                Regime.Boundary => TimeSpan.FromTicks(PeriodTicks),                        // window = period → one element per window
                Regime.Dense => TimeSpan.FromTicks(PeriodTicks * N + PeriodTicks / 2),     // one window spans the whole source, edge off the last tick
                _ => TimeSpan.FromTicks(PeriodTicks),
            };
        }
    }
}
