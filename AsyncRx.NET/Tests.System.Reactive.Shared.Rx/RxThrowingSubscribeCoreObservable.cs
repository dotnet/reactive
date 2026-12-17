// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

using System.Reactive;

namespace Tests.System.Reactive.Shared.Rx;

/// <summary>An <c>ObservableBase</c>-derived observable whose <c>SubscribeCore</c> throws.</summary>
/// <remarks>
/// Optionally completes the observer first. Realizes <see cref="ThrowOnSubscribeCoreSeq{T}"/> on
/// this target.
/// </remarks>
internal sealed class RxThrowingSubscribeCoreObservable<T>(Exception error, bool completeFirst)
    : ObservableBase<T>
{
    protected override IDisposable SubscribeCore(IObserver<T> observer)
    {
        if (completeFirst)
        {
            observer.OnCompleted();
        }

        throw error;
    }
}
