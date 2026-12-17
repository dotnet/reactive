// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

using System.Reactive;

using Tests.System.Reactive.Shared;

namespace Tests.System.Reactive.Async;

/// <summary>
/// An <c>AsyncObservableBase</c>-derived observable whose <c>SubscribeAsyncCore</c> fails.
/// </summary>
/// <remarks>
/// The failure is a synchronous throw when the yield point completes at once, and a faulted
/// task when it suspends, so that the two execution shapes cover both ways an asynchronous
/// subscribe can fail. Optionally completes the observer first. Realizes
/// <see cref="ThrowOnSubscribeCoreSeq{T}"/> on this target.
/// </remarks>
internal sealed class AsyncRxThrowingSubscribeCoreObservable<T>(
    Exception error, bool completeFirst, Func<ValueTask> yieldPoint)
    : AsyncObservableBase<T>
{
    protected override ValueTask<IAsyncDisposable> SubscribeAsyncCore(IAsyncObserver<T> observer)
    {
        if (completeFirst)
        {
            return CompleteThenThrowAsync(observer);
        }

        var yield = yieldPoint();

        if (yield.IsCompletedSuccessfully)
        {
            throw error;
        }

        return ThrowAfterAsync(yield);
    }

    private async ValueTask<IAsyncDisposable> CompleteThenThrowAsync(IAsyncObserver<T> observer)
    {
        await observer.OnCompletedAsync();
        await yieldPoint();

        throw error;
    }

    private async ValueTask<IAsyncDisposable> ThrowAfterAsync(ValueTask yield)
    {
        await yield;

        throw error;
    }
}
