// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

namespace Tests.System.Reactive.Shared;

public partial interface ISeqVisitor
{
    /// <summary>
    /// Materializes a <see cref="ForwardFromSubscribeCoreSeq{T}"/> as an observable derived from
    /// the target's observable base class whose subscribe logic subscribes to the source.
    /// </summary>
    /// <remarks>Built by <see cref="Seq.ForwardFromSubscribeCore{T}(Seq{T})"/>.</remarks>
    Realized<Seq<T>> ForwardFromSubscribeCore<T>(ForwardFromSubscribeCoreSeq<T> seq);
}
