// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

using System.Reactive;

namespace Tests.System.Reactive.Shared.Rx;

/// <summary>
/// An <c>ObservableBase</c>-derived observable whose <c>SubscribeCore</c> subscribes the
/// observer to another observable.
/// </summary>
/// <remarks>
/// Returns the subscription to the other observable as its own. Realizes
/// <see cref="ForwardFromSubscribeCoreSeq{T}"/> on this target.
/// </remarks>
internal sealed class RxForwardingSubscribeCoreObservable<T>(IObservable<T> source)
    : ObservableBase<T>
{
    protected override IDisposable SubscribeCore(IObserver<T> observer) =>
        source.Subscribe(observer);
}
