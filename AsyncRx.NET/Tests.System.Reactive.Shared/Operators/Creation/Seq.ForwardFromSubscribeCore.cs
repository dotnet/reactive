// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

namespace Tests.System.Reactive.Shared;

public static partial class Seq
{
    /// <summary>
    /// Describes a sequence built on the library's observable base class whose subscribe logic
    /// subscribes the observer to another sequence.
    /// </summary>
    /// <typeparam name="T">The type of the elements in the sequence.</typeparam>
    /// <param name="source">The sequence the subscribe logic subscribes the observer to.</param>
    /// <remarks>
    /// Builds a <see cref="ForwardFromSubscribeCoreSeq{T}"/>, which each target materializes
    /// through
    /// <see cref="ISeqVisitor.ForwardFromSubscribeCore{T}(ForwardFromSubscribeCoreSeq{T})"/>.
    /// </remarks>
    public static Seq<T> ForwardFromSubscribeCore<T>(Seq<T> source) =>
        new ForwardFromSubscribeCoreSeq<T>(source);
}
