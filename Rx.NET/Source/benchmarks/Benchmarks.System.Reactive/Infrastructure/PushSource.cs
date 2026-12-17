// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;

namespace Benchmarks.System.Reactive.Infrastructure
{
    /// <summary>
    /// A source that the benchmark pushes into from a plain loop, for operators that stop early or that combine sources
    /// which are live at the same time (see <see cref="Pump"/>). It is its own subscription and allocates nothing, so
    /// one instance built with the benchmark class serves every invocation.
    /// </summary>
    /// <remarks>
    /// It supports one live subscription at a time and throws on a second, so a pipeline that subscribes one instance
    /// twice fails at once. A terminal notification ends the subscription, as disposing it does, and the source can then
    /// be subscribed again. The subject benchmarks measure the library's own subjects.
    /// </remarks>
    public sealed class PushSource<T> : IObservable<T>, IObserver<T>, IDisposable
    {
        private IObserver<T> _observer;

        /// <summary>True until the subscriber unsubscribes or the source terminates.</summary>
        public bool IsSubscribed => _observer != null;

        public IDisposable Subscribe(IObserver<T> observer)
        {
            if (_observer != null)
            {
                throw new InvalidOperationException(
                    "This PushSource already has a live subscription. Use one PushSource per subscriber, and make sure that every" +
                    " invocation terminates or disposes its subscription.");
            }

            _observer = observer;
            return this;
        }

        public void OnNext(T value) => _observer?.OnNext(value);

        public void OnError(Exception error)
        {
            var observer = _observer;
            _observer = null;
            observer?.OnError(error);
        }

        public void OnCompleted()
        {
            var observer = _observer;
            _observer = null;
            observer?.OnCompleted();
        }

        public void Dispose() => _observer = null;
    }
}
