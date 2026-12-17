// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

using System.Reactive;

using Tests.System.Reactive.Shared;

namespace Tests.System.Reactive.Async;

/// <summary>
/// An <c>AsyncObservableBase</c>-derived observable whose <c>SubscribeAsyncCore</c> subscribes
/// the observer to another observable.
/// </summary>
/// <remarks>
/// Returns the subscription to the other observable as its own. Realizes
/// <see cref="ForwardFromSubscribeCoreSeq{T}"/> on this target.
/// </remarks>
internal sealed class AsyncRxForwardingSubscribeCoreObservable<T>(IAsyncObservable<T> source)
    : AsyncObservableBase<T>
{
    protected override ValueTask<IAsyncDisposable> SubscribeAsyncCore(
        IAsyncObserver<T> observer) =>
        source.SubscribeAsync(observer);
}
