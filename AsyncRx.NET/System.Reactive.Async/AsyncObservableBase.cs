// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

using System.Threading.Tasks;

namespace System.Reactive
{
    public abstract class AsyncObservableBase<T> : IAsyncObservable<T>
    {
        public async ValueTask<IAsyncDisposable> SubscribeAsync(IAsyncObserver<T> observer)
        {
            if (observer == null)
                throw new ArgumentNullException(nameof(observer));

            var autoDetach = new AutoDetachAsyncObserver(observer);

            IAsyncDisposable subscription;

            if (!ReportsSubscribeFailureToObserver)
            {
                subscription = await SubscribeAsyncCore(autoDetach).ConfigureAwait(false);
            }
            else
            {
                try
                {
                    subscription = await SubscribeAsyncCore(autoDetach).ConfigureAwait(false);
                }
                catch (Exception exception)
                {
                    // A failure to subscribe is reported to the observer's OnErrorAsync and not
                    // thrown to the caller, as Rx.NET's ObservableBase.Subscribe does. A
                    // subscription made later on the observer's behalf (the next source of
                    // Concat, say) has no caller to throw to, and an operator subscribing to
                    // several sources has to hear of the failure to release the others.
                    //
                    // Two cases reach the caller instead. An exception that came out of the
                    // observer itself, during a notification delivered inside
                    // SubscribeAsyncCore, is the subscriber's own failure and is not fed back
                    // to it as an error of the sequence. And once the observer has accepted a
                    // terminal notification there is nowhere left to report anything.
                    if (!autoDetach.TryBeginFail())
                    {
                        throw;
                    }

                    await autoDetach.FailAsync(exception).ConfigureAwait(false);

                    return autoDetach;
                }
            }

            await autoDetach.AssignAsync(subscription).ConfigureAwait(false);

            return autoDetach;
        }

        protected abstract ValueTask<IAsyncDisposable> SubscribeAsyncCore(IAsyncObserver<T> observer);

        // Whether SubscribeAsync delivers an exception from SubscribeAsyncCore to the observer.
        // The library's operators turn this off (OperatorAsyncObservableBase), so that such an
        // exception is handled once, by the observable it came from, and one that observable
        // chose to throw is not caught again by each operator above it.
        private protected virtual bool ReportsSubscribeFailureToObserver => true;

        private sealed class AutoDetachAsyncObserver : AsyncObserverBase<T>, IAsyncDisposable
        {
            private readonly IAsyncObserver<T> _observer;
            private readonly object _gate = new();

            private IAsyncDisposable _subscription;
            private ValueTask _task;
            private bool _disposing;

            // Set when a notification's delivery to _observer fails. Terminal notifications need
            // no flag of their own, since accepting one already leaves this observer stopped.
            private volatile bool _observerThrew;

            public AutoDetachAsyncObserver(IAsyncObserver<T> observer)
            {
                _observer = observer;
            }

            // Claims the right to report a subscription failure through FailAsync. Refused if
            // the observer has stopped, is in the middle of a delivery, or has itself thrown.
            public bool TryBeginFail() => !_observerThrew && TryStop();

            public ValueTask FailAsync(Exception error) => OnErrorAsyncCore(error);

            public async ValueTask AssignAsync(IAsyncDisposable subscription)
            {
                var shouldDispose = false;

                lock (_gate)
                {
                    if (_disposing)
                    {
                        shouldDispose = true;
                    }
                    else
                    {
                        _subscription = subscription;
                    }
                }

                if (shouldDispose)
                {
                    await subscription.DisposeAsync().ConfigureAwait(false);
                }
            }

            public async ValueTask DisposeAsync()
            {
                ValueTask task;
                var subscription = default(IAsyncDisposable);

                lock (_gate)
                {
                    //
                    // NB: The postcondition of awaiting the first DisposeAsync call to complete is that all message
                    //     processing has ceased, i.e. no further On*AsyncCore calls will be made. This is achieved
                    //     here by setting _disposing to true, which is checked by the On*AsyncCore calls upon
                    //     entry, and by awaiting the task of any in-flight On*AsyncCore calls.
                    //
                    //     Timing of the disposal of the subscription is less deterministic due to the intersection
                    //     with the AssignAsync code path. However, the auto-detach observer can only be returned
                    //     from the SubscribeAsync call *after* a call to AssignAsync has been made and awaited, so
                    //     either AssignAsync triggers the disposal and an already disposed instance is returned, or
                    //     the user calling DisposeAsync will either encounter a busy observer which will be stopped
                    //     in its tracks (as described above) or it will trigger a disposal of the subscription. In
                    //     both these cases the result of awaiting DisposeAsync guarantees no further message flow.
                    //

                    if (!_disposing)
                    {
                        _disposing = true;

                        task = _task;
                        subscription = _subscription;
                    }
                }

                try
                {
                    //
                    // BUGBUG: This causes grief when an outgoing On*Async call reenters the DisposeAsync method and
                    //         results in the task returned from the On*Async call to be awaited to serialize the
                    //         call to subscription.DisposeAsync after it's done. We need to either detect reentrancy
                    //         and queue up the call to DisposeAsync or follow an when we trigger the disposal without
                    //         awaiting outstanding work (thus allowing for concurrency).
                    //
                    // if (task != null)
                    // {
                    //     await task.ConfigureAwait(false);
                    // }
                    //
                }
                finally
                {
                    if (subscription != null)
                    {
                        await subscription.DisposeAsync().ConfigureAwait(false);
                    }
                }
            }

            protected override async ValueTask OnCompletedAsyncCore()
            {
                // The call is inside the try because the observer may throw from it directly
                // and not through the task it returns. The subscription is released either way.
                try
                {
                    lock (_gate)
                    {
                        if (_disposing)
                        {
                            return;
                        }

                        _task = _observer.OnCompletedAsync();
                    }

                    await _task.ConfigureAwait(false);
                }
                finally
                {
                    await FinishAsync().ConfigureAwait(false);
                }
            }

            protected override async ValueTask OnErrorAsyncCore(Exception error)
            {
                // The call is inside the try because the observer may throw from it directly
                // and not through the task it returns. The subscription is released either way.
                try
                {
                    lock (_gate)
                    {
                        if (_disposing)
                        {
                            return;
                        }

                        _task = _observer.OnErrorAsync(error);
                    }

                    await _task.ConfigureAwait(false);
                }
                finally
                {
                    await FinishAsync().ConfigureAwait(false);
                }
            }

            protected override async ValueTask OnNextAsyncCore(T value)
            {
                try
                {
                    lock (_gate)
                    {
                        if (_disposing)
                        {
                            return;
                        }

                        _task = _observer.OnNextAsync(value);
                    }

                    await _task.ConfigureAwait(false);
                }
                catch
                {
                    // The observer failed, either by throwing from the call or through the
                    // task it returned. It gets no further notifications, so the subscription
                    // is released.
                    _observerThrew = true;
                    await FinishAsync().ConfigureAwait(false);
                    throw;
                }
                finally
                {
                    lock (_gate)
                    {
                        _task = default;
                    }
                }
            }

            private async ValueTask FinishAsync()
            {
                var subscription = default(IAsyncDisposable);

                lock (_gate)
                {
                    if (!_disposing)
                    {
                        _disposing = true;

                        subscription = _subscription;
                    }

                    _task = default;
                }

                if (subscription != null)
                {
                    await subscription.DisposeAsync().ConfigureAwait(false);
                }
            }
        }
    }
}
