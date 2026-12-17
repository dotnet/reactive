// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

namespace Tests.System.Reactive.Shared;

public static partial class Seq
{
    /// <summary>
    /// Describes a sequence built on the library's observable base class whose subscribe logic
    /// throws.
    /// </summary>
    /// <typeparam name="T">The type of the elements the sequence would carry.</typeparam>
    /// <param name="error">The exception thrown by the subscribe logic.</param>
    /// <remarks>
    /// Builds a <see cref="ThrowOnSubscribeCoreSeq{T}"/>, which each target materializes through
    /// <see cref="ISeqVisitor.ThrowOnSubscribeCore{T}(ThrowOnSubscribeCoreSeq{T})"/>.
    /// </remarks>
    public static Seq<T> ThrowOnSubscribeCore<T>(Exception error) =>
        new ThrowOnSubscribeCoreSeq<T>(error, completeFirst: false);

    /// <summary>
    /// Describes a sequence built on the library's observable base class whose subscribe logic
    /// completes the observer and then throws.
    /// </summary>
    /// <typeparam name="T">The type of the elements the sequence would carry.</typeparam>
    /// <param name="error">The exception thrown by the subscribe logic.</param>
    /// <remarks>
    /// Builds a <see cref="ThrowOnSubscribeCoreSeq{T}"/>, which each target materializes through
    /// <see cref="ISeqVisitor.ThrowOnSubscribeCore{T}(ThrowOnSubscribeCoreSeq{T})"/>.
    /// </remarks>
    public static Seq<T> CompleteThenThrowOnSubscribeCore<T>(Exception error) =>
        new ThrowOnSubscribeCoreSeq<T>(error, completeFirst: true);
}
