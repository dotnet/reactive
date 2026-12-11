// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

using System.Reactive;
using System.Reactive.Disposables;

namespace Tests.System.Reactive.Shared.Rx;

/// <summary>
/// An <c>ObservableBase</c>-derived observable whose <c>SubscribeCore</c> delivers one element.
/// </summary>
/// <remarks>
/// Completes the observer after the element. Realizes
/// <see cref="ReturnFromSubscribeCoreSeq{T}"/> on this target.
/// </remarks>
internal sealed class RxReturningSubscribeCoreObservable<T>(T value) : ObservableBase<T>
{
    protected override IDisposable SubscribeCore(IObserver<T> observer)
    {
        observer.OnNext(value);
        observer.OnCompleted();

        return Disposable.Empty;
    }
}
