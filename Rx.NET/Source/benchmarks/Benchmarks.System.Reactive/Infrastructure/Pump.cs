// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

namespace Benchmarks.System.Reactive.Infrastructure
{
    /// <summary>Plain loops that push into <see cref="PushSource{T}"/> instances.</summary>
    public static class Pump
    {
        /// <summary>Creates <paramref name="count"/> sources, one for each input of a combining operator.</summary>
        public static PushSource<int>[] CreateSources(int count)
        {
            var sources = new PushSource<int>[count];
            for (var i = 0; i < sources.Length; i++)
            {
                sources[i] = new PushSource<int>();
            }

            return sources;
        }

        /// <summary>
        /// Pushes <c>1..n</c>, then completes the source. Stops as soon as the operator unsubscribes, the way a
        /// producer that honours cancellation would.
        /// </summary>
        public static void PushUntilUnsubscribed(this PushSource<int> source, int n)
        {
            for (var i = 1; i <= n && source.IsSubscribed; i++)
            {
                source.OnNext(i);
            }

            source.OnCompleted();
        }

        /// <summary>
        /// Pushes <c>1..n</c> into each source and completes it before moving on to the next. For operators that hold
        /// back later sources until an earlier one completes.
        /// </summary>
        public static void PushOneByOne(this PushSource<int>[] sources, int n)
        {
            foreach (var source in sources)
            {
                for (var i = 1; i <= n; i++)
                {
                    source.OnNext(i);
                }

                source.OnCompleted();
            }
        }

        /// <summary>
        /// Pushes <c>1..n</c> into each of the first <paramref name="count"/> sources, in turn: every source gets a
        /// value before any source gets the next one. Then completes them in the same order.
        /// </summary>
        public static void PushInTurn(this PushSource<int>[] sources, int count, int n)
        {
            for (var i = 1; i <= n; i++)
            {
                for (var s = 0; s < count; s++)
                {
                    sources[s].OnNext(i);
                }
            }

            for (var s = 0; s < count; s++)
            {
                sources[s].OnCompleted();
            }
        }
    }
}
