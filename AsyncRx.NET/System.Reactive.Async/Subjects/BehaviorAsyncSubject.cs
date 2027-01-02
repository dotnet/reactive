// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

using System.Collections.Generic;
using System.Reactive.Disposables;
using System.Threading;
using System.Threading.Tasks;

namespace System.Reactive.Subjects
{
    public abstract class BehaviorAsyncSubject<T> : IAsyncSubject<T>
    {
        private readonly AsyncGate _gate = new();

        // Every change to this list, and every copy of it, is made under a monitor lock on it.
        // Unsubscribing takes only that lock and not the gate: the gate is held while a new
        // observer receives the current value, and is not re-entrant, so an observer that
        // disposes another subscription at that point would wait for itself.
        private readonly List<IAsyncObserver<T>> _observers = new();

        private T _value;
        private bool _done;
        private Exception _error;

        public BehaviorAsyncSubject(T value)
        {
            _value = value;
        }

        // A snapshot, as Rx.NET's: the count is read without the gate, which is an async lock a
        // synchronous property cannot take.
        public bool HasObservers => _observers.Count > 0;

        public T Value
        {
            get
            {
                var error = _error;

                if (error != null)
                {
                    throw error;
                }

                return _value;
            }
        }

        public bool TryGetValue(out T value)
        {
            var error = _error;

            if (error != null)
            {
                throw error;
            }

            value = _value;
            return true;
        }

        public async ValueTask OnCompletedAsync()
        {
            IAsyncObserver<T>[] observers;

            using (await _gate.LockAsync().ConfigureAwait(false))
            {
                if (_done || _error != null)
                {
                    return;
                }

                _done = true;

                lock (_observers)
                {
                    observers = _observers.ToArray();
                    _observers.Clear();
                }
            }

            await OnCompletedAsyncCore(observers).ConfigureAwait(false);
        }

        protected abstract ValueTask OnCompletedAsyncCore(IEnumerable<IAsyncObserver<T>> observers);

        public async ValueTask OnErrorAsync(Exception error)
        {
            if (error == null)
                throw new ArgumentNullException(nameof(error));

            IAsyncObserver<T>[] observers;

            using (await _gate.LockAsync().ConfigureAwait(false))
            {
                if (_done || _error != null)
                {
                    return;
                }

                _error = error;

                lock (_observers)
                {
                    observers = _observers.ToArray();
                    _observers.Clear();
                }
            }

            await OnErrorAsyncCore(observers, error).ConfigureAwait(false);
        }

        protected abstract ValueTask OnErrorAsyncCore(IEnumerable<IAsyncObserver<T>> observers, Exception error);

        public async ValueTask OnNextAsync(T value)
        {
            IAsyncObserver<T>[] observers;

            using (await _gate.LockAsync().ConfigureAwait(false))
            {
                if (_done || _error != null)
                {
                    return;
                }

                _value = value;

                lock (_observers)
                {
                    observers = _observers.ToArray();
                }
            }

            await OnNextAsyncCore(observers, value).ConfigureAwait(false);
        }

        protected abstract ValueTask OnNextAsyncCore(IEnumerable<IAsyncObserver<T>> observers, T value);

        public async ValueTask<IAsyncDisposable> SubscribeAsync(IAsyncObserver<T> observer)
        {
            if (observer == null)
                throw new ArgumentNullException(nameof(observer));

            bool done;
            Exception error;

            using (await _gate.LockAsync().ConfigureAwait(false))
            {
                done = _done;
                error = _error;

                if (!done && error == null)
                {
                    lock (_observers)
                    {
                        _observers.Add(observer);
                    }

                    await observer.OnNextAsync(_value).ConfigureAwait(false);
                }
            }

            if (error != null)
            {
                await observer.OnErrorAsync(error).ConfigureAwait(false);

                return AsyncDisposable.Nop;
            }
            else if (done)
            {
                await observer.OnCompletedAsync().ConfigureAwait(false);

                return AsyncDisposable.Nop;
            }

            return AsyncDisposable.Create(() =>
            {
                lock (_observers)
                {
                    var i = _observers.LastIndexOf(observer);

                    if (i >= 0)
                    {
                        _observers.RemoveAt(i);
                    }
                }

                return default;
            });
        }
    }
}
