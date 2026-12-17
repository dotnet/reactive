// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Threading.Tasks;

namespace Benchmarks.System.Reactive.Async.Infrastructure
{
    /// <summary>
    /// A hot, single-observer source that the benchmark pushes into directly (S2 hot push, S3 temporal, S4
    /// lifecycle). It forwards each call to the one subscribed observer and allocates nothing: the source is its
    /// own subscription handle.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The library subjects copy their observer list on every <c>OnNextAsync</c> (<c>SimpleAsyncSubject</c>) or
    /// take an <c>AsyncGate</c> (Behavior/Replay). Pushing through this type keeps that cost out of operator
    /// benchmarks; <c>SubjectBenchmarks</c> measures the subjects themselves.
    /// </para>
    /// <para>
    /// It supports one live subscription at a time: <see cref="SubscribeAsync"/> throws while an observer is
    /// subscribed, and disposing the subscription detaches it so the source can be subscribed again (as
    /// <c>Repeat</c> and the closing selectors of <c>Buffer</c>/<c>Window</c> do). A pipeline that subscribes one
    /// instance twice, such as <c>src.CombineLatest(src)</c>, therefore fails at once instead of silently dropping
    /// its first observer and hanging the run. Use one instance per subscriber.
    /// </para>
    /// </remarks>
    public sealed class PushSource<T> : IAsyncObservable<T>, IAsyncObserver<T>, IAsyncDisposable
    {
        private IAsyncObserver<T>? _observer;

        public ValueTask<IAsyncDisposable> SubscribeAsync(IAsyncObserver<T> observer)
        {
            if (observer is null)
            {
                throw new ArgumentNullException(nameof(observer));
            }

            if (_observer != null)
            {
                throw new InvalidOperationException(
                    "This PushSource already has a live subscription. It supports one subscriber at a time: use one PushSource per " +
                    "subscriber, or dispose the current subscription before subscribing again.");
            }

            _observer = observer;
            return new ValueTask<IAsyncDisposable>(this);
        }

        public ValueTask OnNextAsync(T value) => _observer?.OnNextAsync(value) ?? default;

        public ValueTask OnErrorAsync(Exception error) => _observer?.OnErrorAsync(error) ?? default;

        public ValueTask OnCompletedAsync() => _observer?.OnCompletedAsync() ?? default;

        public ValueTask DisposeAsync()
        {
            _observer = null;
            return default;
        }
    }
}
