// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Reactive.Linq;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Single
{
    /// <summary>
    /// S4: <c>StartWith(IEnumerable&lt;T&gt;)</c> over N leading values held in an array, a <see cref="List{T}"/>
    /// and a lazy iterator (not a collection), in front of <c>Empty</c>. The collections are built in
    /// <c>[GlobalSetup]</c>, so only Rx's own work is measured.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>StartWith</c> has two paths: an array is used as it is, and any other sequence is copied with
    /// <c>new List&lt;T&gt;(values).ToArray()</c>. The <see cref="List{T}"/> row takes the copy's
    /// <c>ICollection&lt;T&gt;.CopyTo</c> fast path, and the iterator row grows the list one element at a time. The
    /// copy happens when the query is built, not on subscribe, so the <c>_Create</c> rows (query built and returned
    /// unsubscribed) show it on its own, and the full rows add subscription and the drain of N values.
    /// </para>
    /// <para>
    /// N is the number of leading values, so <c>ns/N</c> and <c>B/N</c> read as per value.
    /// <c>StartWith_Array</c> is the baseline.
    /// </para>
    /// </remarks>
    [BenchmarkCategory("Single")]
    public class StartWithCollectionBenchmarks : BenchmarkBase
    {
        private int[] _array = default!;
        private List<int> _list = default!;
        private IEnumerable<int> _iterator = default!;

        [Params(1, 10, 100, 1_000, 10_000)]
        public int N;

        [GlobalSetup]
        public void Setup()
        {
            _array = new int[N];
            for (var i = 0; i < N; i++)
            {
                _array[i] = i;
            }

            _list = new List<int>(_array);
            _iterator = Iterate(N);
        }

        [Benchmark(Baseline = true)]
        public void StartWith_Array() => Observable.Empty<int>().StartWith(_array).SubscribeConsume(Consumer);

        [Benchmark]
        public void StartWith_List() => Observable.Empty<int>().StartWith(_list).SubscribeConsume(Consumer);

        [Benchmark]
        public void StartWith_Iterator() => Observable.Empty<int>().StartWith(_iterator).SubscribeConsume(Consumer);

        [Benchmark]
        public IObservable<int> StartWith_Array_Create() => Observable.Empty<int>().StartWith(_array);

        [Benchmark]
        public IObservable<int> StartWith_List_Create() => Observable.Empty<int>().StartWith(_list);

        [Benchmark]
        public IObservable<int> StartWith_Iterator_Create() => Observable.Empty<int>().StartWith(_iterator);

        // A plain iterator: not an array, not an ICollection<T>, so StartWith has to enumerate it to copy it.
        private static IEnumerable<int> Iterate(int count)
        {
            for (var i = 0; i < count; i++)
            {
                yield return i;
            }
        }
    }
}
