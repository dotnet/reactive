// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

namespace Tests.System.Reactive.Shared;

/// <summary>
/// A sequence built on the library's observable base class whose subscribe logic throws, as a
/// leaf.
/// </summary>
/// <remarks>
/// The counterpart of <see cref="ThrowOnSubscribeSeq{T}"/>, which is a raw implementation of the
/// observable interface that <c>SubscribeSafe</c> guards. This one derives from
/// <c>ObservableBase&lt;T&gt;</c> or <c>AsyncObservableBase&lt;T&gt;</c>, as a library user's own
/// observable may, so that what handles the failure is the base class and nothing else: operators
/// leave a source of this kind unguarded.
/// </remarks>
public sealed class ThrowOnSubscribeCoreSeq<T>(Exception error, bool completeFirst) : Seq<T>
{
    /// <summary>The exception thrown by the subscribe logic.</summary>
    public Exception Error => error;

    /// <summary>
    /// Whether the subscribe logic completes the observer before it throws.
    /// </summary>
    public bool CompleteFirst => completeFirst;

    /// <inheritdoc/>
    protected override Realized<Seq<T>> AcceptCore(ISeqVisitor visitor) =>
        visitor.ThrowOnSubscribeCore(this);

    /// <inheritdoc/>
    public override string ToString() => completeFirst
        ? "Seq.CompleteThenThrowOnSubscribeCore(error)"
        : "Seq.ThrowOnSubscribeCore(error)";
}
