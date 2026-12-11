// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

using System.Reactive.Disposables;
using System.Threading.Tasks;

namespace System.Reactive.Linq
{
    public static partial class AsyncObservable
    {
        internal static class CreateAsyncObservable<TResult>
        {
            private sealed class AsyncObservableImpl<TSource> : OperatorAsyncObservableBase<TResult>
            {
                private readonly IAsyncObservable<TSource> _source;
                private readonly Func<IAsyncObservable<TSource>, IAsyncObserver<TResult>, ValueTask<IAsyncDisposable>> _subscribeAsync;

                public AsyncObservableImpl(IAsyncObservable<TSource> source, Func<IAsyncObservable<TSource>, IAsyncObserver<TResult>, ValueTask<IAsyncDisposable>> subscribeAsync)
                {
                    _source = source ?? throw new ArgumentNullException(nameof(source));
                    _subscribeAsync = subscribeAsync ?? throw new ArgumentNullException(nameof(subscribeAsync));
                }

                protected override ValueTask<IAsyncDisposable> SubscribeAsyncCore(IAsyncObserver<TResult> observer)
                {
                    if (observer == null)
                        throw new ArgumentNullException(nameof(observer));

                    return _subscribeAsync(_source, observer);
                }
            }

            private sealed class AsyncObservableImpl<TSource, TState> : OperatorAsyncObservableBase<TResult>
            {
                private readonly TState _state;
                private readonly IAsyncObservable<TSource> _source;
                private readonly Func<IAsyncObservable<TSource>, TState, IAsyncObserver<TResult>, ValueTask<IAsyncDisposable>> _subscribeAsync;

                public AsyncObservableImpl(IAsyncObservable<TSource> source, TState state, Func<IAsyncObservable<TSource>, TState, IAsyncObserver<TResult>, ValueTask<IAsyncDisposable>> subscribeAsync)
                {
                    _state = state;
                    _source = source ?? throw new ArgumentNullException(nameof(source));
                    _subscribeAsync = subscribeAsync ?? throw new ArgumentNullException(nameof(subscribeAsync));
                }

                protected override ValueTask<IAsyncDisposable> SubscribeAsyncCore(IAsyncObserver<TResult> observer)
                {
                    if (observer == null)
                        throw new ArgumentNullException(nameof(observer));

                    return _subscribeAsync(_source, _state, observer);
                }
            }

            internal static IAsyncObservable<TResult> From<TSource>(IAsyncObservable<TSource> source, Func<IAsyncObservable<TSource>, IAsyncObserver<TResult>, ValueTask<IAsyncDisposable>> subscribeAsync)
            {
                return new AsyncObservableImpl<TSource>(source, subscribeAsync);
            }

            // The operators' own observables without a source: SubscribeAsync runs the subscribe
            // function to completion and returns what it returns, so that when it completes the
            // operator's subscriptions to its sources are in place. Distinct from the public
            // Create (Create.cs), whose callback is started and left to run.
            internal static IAsyncObservable<TResult> From(Func<IAsyncObserver<TResult>, ValueTask<IAsyncDisposable>> subscribeAsync)
            {
                if (subscribeAsync == null)
                    throw new ArgumentNullException(nameof(subscribeAsync));

                return new AsyncObservable<TResult>(subscribeAsync);
            }

            internal static IAsyncObservable<TResult> From<TSource, TState>(IAsyncObservable<TSource> source, TState state, Func<IAsyncObservable<TSource>, TState, IAsyncObserver<TResult>, ValueTask<IAsyncDisposable>> subscribeAsync)
            {
                return new AsyncObservableImpl<TSource, TState>(source, state, subscribeAsync);
            }
        }

        internal static IAsyncObservable<TResult> Create<TSource, TResult>(IAsyncObservable<TSource> source, Func<IAsyncObservable<TSource>, IAsyncObserver<TResult>, ValueTask<IAsyncDisposable>> subscribeAsync)
        {
            return CreateAsyncObservable<TResult>.From(source, subscribeAsync);
        }

        internal static IAsyncObservable<TSource> Create<TSource, TState>(IAsyncObservable<TSource> source, TState state, Func<IAsyncObservable<TSource>, TState, IAsyncObserver<TSource>, ValueTask<IAsyncDisposable>> subscribeAsync)
        {
            return CreateAsyncObservable<TSource>.From(source, state, subscribeAsync);
        }

        internal static IAsyncObservable<TSource> Create<TSource>(IAsyncObservable<TSource> source, Func<IAsyncObservable<TSource>, IAsyncObserver<TSource>, ValueTask<IAsyncDisposable>> subscribeAsync)
        {
            return Create<TSource, TSource>(source, subscribeAsync);
        }

        public static ValueTask<IAsyncDisposable> SubscribeSafeAsync<T>(this IAsyncObservable<T> source, IAsyncObserver<T> observer)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));
            if (observer == null)
                throw new ArgumentNullException(nameof(observer));

            // The library's own observables are not safeguarded, as Rx.NET's SubscribeSafe does
            // not safeguard its ObservableBase and producers: an exception from one of them
            // during subscription is a fault in the subscriber's own handlers (the source's are
            // already delivered as OnError), and it has to reach the caller of SubscribeAsync
            // rather than be turned into a second OnError that a finished observer ignores.
            if (source is AsyncObservableBase<T>)
            {
                return source.SubscribeAsync(observer);
            }

            return CoreAsync();

            async ValueTask<IAsyncDisposable> CoreAsync()
            {
                try
                {
                    return await source.SubscribeAsync(observer).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    await observer.OnErrorAsync(ex).ConfigureAwait(false);

                    return AsyncDisposable.Nop;
                }
            }
        }
    }
}
