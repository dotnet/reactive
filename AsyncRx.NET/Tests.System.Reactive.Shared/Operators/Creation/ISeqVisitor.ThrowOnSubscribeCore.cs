// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

namespace Tests.System.Reactive.Shared;

public partial interface ISeqVisitor
{
    /// <summary>
    /// Materializes a <see cref="ThrowOnSubscribeCoreSeq{T}"/> as an observable derived from the
    /// target's observable base class whose subscribe logic throws.
    /// </summary>
    /// <remarks>
    /// Built by <see cref="Seq.ThrowOnSubscribeCore{T}(Exception)"/> and
    /// <see cref="Seq.CompleteThenThrowOnSubscribeCore{T}(Exception)"/>.
    /// </remarks>
    Realized<Seq<T>> ThrowOnSubscribeCore<T>(ThrowOnSubscribeCoreSeq<T> seq);
}
