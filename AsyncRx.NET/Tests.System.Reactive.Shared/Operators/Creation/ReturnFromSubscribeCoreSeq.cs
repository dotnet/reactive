// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

namespace Tests.System.Reactive.Shared;

/// <summary>
/// A sequence built on the library's observable base class whose subscribe logic delivers one
/// element and completes, as a leaf.
/// </summary>
/// <remarks>
/// <c>Seq.Return</c> is one of the library's operators. This one derives from
/// <c>ObservableBase&lt;T&gt;</c> or <c>AsyncObservableBase&lt;T&gt;</c>, as a library user's own
/// observable may, so that an exception the observer throws at the element comes back out of
/// the subscribe logic and meets the base class's handling of a failure to subscribe.
/// </remarks>
public sealed class ReturnFromSubscribeCoreSeq<T>(T value) : Seq<T>
{
    /// <summary>The element delivered by the subscribe logic.</summary>
    public T Value => value;

    /// <inheritdoc/>
    protected override Realized<Seq<T>> AcceptCore(ISeqVisitor visitor) =>
        visitor.ReturnFromSubscribeCore(this);

    /// <inheritdoc/>
    public override string ToString() => $"Seq.ReturnFromSubscribeCore({value})";
}
