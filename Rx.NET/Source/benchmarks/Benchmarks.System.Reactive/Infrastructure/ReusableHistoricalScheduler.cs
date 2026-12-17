// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Reactive.Concurrency;

namespace Benchmarks.System.Reactive.Infrastructure
{
    /// <summary>
    /// A <see cref="HistoricalScheduler"/> that one benchmark instance reuses for every invocation, and that can
    /// check it has no work left over from the previous one. Behaves exactly like <see cref="HistoricalScheduler"/>
    /// otherwise. See <see cref="BenchmarkBase.ReuseScheduler"/>.
    /// </summary>
    public class ReusableHistoricalScheduler : HistoricalScheduler
    {
        /// <summary>
        /// Throws if any work is still queued. Cancelled items at the head of the queue are discarded on the way,
        /// exactly as <c>Start()</c> would discard them, so the check costs one queue peek when the queue is empty.
        /// </summary>
        public void EnsureIdle()
        {
            if (GetNext() is { } pending)
            {
                throw new InvalidOperationException(
                    "The reused virtual-time scheduler still has work queued for " + pending.DueTime.ToString("O") +
                    " (clock at " + Now.ToString("O") + ") from a previous invocation. Every invocation must drain" +
                    " the scheduler with Start(), or work would leak from one invocation into the next.");
            }
        }
    }
}
