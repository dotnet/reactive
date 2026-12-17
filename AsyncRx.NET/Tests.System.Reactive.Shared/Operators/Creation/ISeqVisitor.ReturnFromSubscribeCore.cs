// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

namespace Tests.System.Reactive.Shared;

public partial interface ISeqVisitor
{
    /// <summary>
    /// Materializes a <see cref="ReturnFromSubscribeCoreSeq{T}"/> as an observable derived from
    /// the target's observable base class whose subscribe logic delivers one element and completes.
    /// </summary>
    /// <remarks>Built by <see cref="Seq.ReturnFromSubscribeCore{T}(T)"/>.</remarks>
    Realized<Seq<T>> ReturnFromSubscribeCore<T>(ReturnFromSubscribeCoreSeq<T> seq);
}
