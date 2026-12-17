// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

namespace Tests.System.Reactive.Shared;

public static partial class Seq
{
    /// <summary>
    /// Describes a sequence built on the library's observable base class whose subscribe logic
    /// delivers one element and completes.
    /// </summary>
    /// <typeparam name="T">The type of the element.</typeparam>
    /// <param name="value">The element delivered by the subscribe logic.</param>
    /// <remarks>
    /// Builds a <see cref="ReturnFromSubscribeCoreSeq{T}"/>, which each target materializes
    /// through <see cref="ISeqVisitor.ReturnFromSubscribeCore{T}(ReturnFromSubscribeCoreSeq{T})"/>.
    /// </remarks>
    public static Seq<T> ReturnFromSubscribeCore<T>(T value) =>
        new ReturnFromSubscribeCoreSeq<T>(value);
}
