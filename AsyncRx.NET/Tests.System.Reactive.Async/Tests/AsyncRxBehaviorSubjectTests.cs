// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

using System.Reactive.Linq;
using System.Reactive.Subjects;

using Microsoft.Reactive.Testing.Async;

using Tests.System.Reactive.Shared;
using Tests.System.Reactive.Shared.Scenarios;

namespace Tests.System.Reactive.Async.Tests;

/// <summary>
/// The shared <c>BehaviorSubjectTests</c> on AsyncRx.NET, plus the argument checks and the
/// unsubscription tests over its own subjects.
/// </summary>
/// <remarks>
/// The two argument-checking originals over <c>SequentialBehaviorAsyncSubject</c>: a null observer
/// or error is refused as the original expects.
/// </remarks>
public abstract class AsyncRxBehaviorSubjectTests(ExecutionShape shape) : BehaviorSubjectTests
{
    protected override IRxTarget Target { get; } = new AsyncRxTarget(shape);

    [TestMethod]
    public async Task Subscribe_ArgumentChecking()
    {
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(
            async () => await new SequentialBehaviorAsyncSubject<int>(1).SubscribeAsync(null!));
    }

    [TestMethod]
    public async Task OnError_ArgumentChecking()
    {
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(
            async () => await new SequentialBehaviorAsyncSubject<int>(1).OnErrorAsync(null!));
    }

    [TestMethod]
    public async Task Dispose_DuringCompletion()
    {
        var subject = new SequentialBehaviorAsyncSubject<int>(1);
        var observer = new EqualsCallbackObserver();
        var subscription = await subject.SubscribeAsync(observer);

        // Unsubscribing looks the observer up with Equals, so this completes the subject between
        // the lookup and the removal. The completion has to wait for the removal: the timeout only
        // lets the removal go on, and the test does not fail if it is too short.
        Task? completion = null;
        observer.OnEquals = () =>
        {
            completion = Task.Run(async () => await subject.OnCompletedAsync());
            completion.Wait(TimeSpan.FromMilliseconds(250));
        };

        await subscription.DisposeAsync();

        Assert.IsNotNull(completion);
        await completion;

        Assert.IsFalse(subject.HasObservers);
    }

    [TestMethod]
    public async Task Dispose_OtherSubscriptionWhileReceivingCurrentValue()
    {
        var subject = new SequentialBehaviorAsyncSubject<int>(1);
        var first = await subject.SubscribeAsync(AsyncObserver.Create<int>(_ => default, _ => default, () => default));

        var second = await subject.SubscribeAsync(AsyncObserver.Create<int>(_ => first.DisposeAsync(), _ => default, () => default))
            .AsTask().WaitAsync(TimeSpan.FromSeconds(10));
        await second.DisposeAsync();

        Assert.IsFalse(subject.HasObservers);
    }

    private sealed class EqualsCallbackObserver : IAsyncObserver<int>
    {
        public Action? OnEquals { get; set; }

        public ValueTask OnNextAsync(int value) => default;

        public ValueTask OnErrorAsync(Exception error) => default;

        public ValueTask OnCompletedAsync() => default;

        public override bool Equals(object? obj)
        {
            OnEquals?.Invoke();
            return ReferenceEquals(this, obj);
        }

        public override int GetHashCode() => 0;
    }
}

[TestClass]
public sealed class AsyncRxBehaviorSubjectTests_SynchronousCompletion() : AsyncRxBehaviorSubjectTests(ExecutionShape.SynchronousCompletion);

[TestClass]
public sealed class AsyncRxBehaviorSubjectTests_ForcedYield() : AsyncRxBehaviorSubjectTests(ExecutionShape.ForcedYield);
