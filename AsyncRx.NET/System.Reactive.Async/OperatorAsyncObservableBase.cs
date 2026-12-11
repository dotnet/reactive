// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

namespace System.Reactive
{
    /// <summary>
    /// Base class for the observables that the library's own operators return.
    /// </summary>
    /// <typeparam name="T">The type of the elements in the sequence.</typeparam>
    /// <remarks>
    /// <para>
    /// An exception from <c>SubscribeAsyncCore</c> is thrown to the caller of
    /// <c>SubscribeAsync</c>, where <see cref="AsyncObservableBase{T}"/> would deliver it to the
    /// observer. This is the division Rx.NET makes between its operators, which do not catch,
    /// and <c>ObservableBase</c>, which does.
    /// </para>
    /// <para>
    /// An operator guards the sources it is given with <c>SubscribeSafeAsync</c> and reports a
    /// failure of its own logic itself. What is left to escape its subscribe is what a source
    /// chose to throw and not report: an exception out of the subscriber's own handler, or a
    /// failure after the source had already terminated. Catching either here would turn it into
    /// an error of the sequence whenever this operator's observer happened still to be live, as
    /// it is when the operator moves on to another source.
    /// </para>
    /// </remarks>
    internal abstract class OperatorAsyncObservableBase<T> : AsyncObservableBase<T>
    {
        private protected sealed override bool ReportsSubscribeFailureToObserver => false;
    }
}
