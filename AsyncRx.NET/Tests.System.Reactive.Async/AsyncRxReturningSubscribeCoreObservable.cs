// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

using System.Reactive;
using System.Reactive.Disposables;

using Tests.System.Reactive.Shared;

namespace Tests.System.Reactive.Async;

/// <summary>
/// An <c>AsyncObservableBase</c>-derived observable whose <c>SubscribeAsyncCore</c> delivers
/// one element.
/// </summary>
/// <remarks>
/// Completes the observer after the element. Realizes
/// <see cref="ReturnFromSubscribeCoreSeq{T}"/> on this target.
/// </remarks>
internal sealed class AsyncRxReturningSubscribeCoreObservable<T>(T value) : AsyncObservableBase<T>
{
    protected override async ValueTask<IAsyncDisposable> SubscribeAsyncCore(
        IAsyncObserver<T> observer)
    {
        await observer.OnNextAsync(value);
        await observer.OnCompletedAsync();

        return AsyncDisposable.Nop;
    }
}
