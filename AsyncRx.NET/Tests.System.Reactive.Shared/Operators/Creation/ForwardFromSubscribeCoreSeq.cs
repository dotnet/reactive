// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

namespace Tests.System.Reactive.Shared;

/// <summary>
/// A sequence built on the library's observable base class whose subscribe logic subscribes the
/// observer to another sequence.
/// </summary>
/// <remarks>
/// Derives from <c>ObservableBase&lt;T&gt;</c> or <c>AsyncObservableBase&lt;T&gt;</c>, as a
/// library user's own observable may, and returns the subscription to the other sequence as its
/// own. The base class then holds that subscription, and releases it when the sequence ends, so
/// a testable source underneath shows in its subscription log whether the base class did so.
/// </remarks>
public sealed class ForwardFromSubscribeCoreSeq<T>(Seq<T> source) : Seq<T>
{
    /// <summary>The sequence the subscribe logic subscribes the observer to.</summary>
    public Seq<T> Source => source;

    /// <inheritdoc/>
    protected override Realized<Seq<T>> AcceptCore(ISeqVisitor visitor) =>
        visitor.ForwardFromSubscribeCore(this);

    /// <inheritdoc/>
    public override string ToString() => $"Seq.ForwardFromSubscribeCore({source})";
}
