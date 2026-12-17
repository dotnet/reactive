// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

using System.Reactive.Linq;

using Microsoft.Reactive.Testing.Async;

using Tests.System.Reactive.Shared;
using Tests.System.Reactive.Shared.Scenarios;

namespace Tests.System.Reactive.Async.Tests;

public abstract class AsyncRxSubscriptionFailureTests(ExecutionShape shape) : SubscriptionFailureTests
{
    protected override IRxTarget Target { get; } = new AsyncRxTarget(shape);

    // The shared HandlerThrows_OnNext_Directly scenarios have handlers that throw synchronously,
    // in either execution shape. Here the handler's task is still running when it is returned
    // and faults afterwards, which only an asynchronous observer can do. The source derives
    // from AsyncObservableBase, which has to tell this from a failure of the source's own.
    [TestMethod]
    public async Task HandlerThrows_OnNext_AfterSuspending()
    {
        var ex = new InvalidOperationException();

        var err = default(Exception);

        var thrown = await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
            await new AsyncRxReturningSubscribeCoreObservable<int>(1).SubscribeAsync(
                async x =>
                {
                    await Task.Yield();
                    throw ex;
                },
                ex_ =>
                {
                    err = ex_;
                    return default;
                },
                () =>
                {
                    Assert.Fail();
                    return default;
                }));

        Assert.AreSame(ex, thrown);
        Assert.IsNull(err);
    }

    [TestMethod]
    public async Task HandlerThrows_OnNext_AfterSuspending_UnderOperators()
    {
        var ex = new InvalidOperationException();

        var err = default(Exception);

        var thrown = await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
            await new AsyncRxReturningSubscribeCoreObservable<int>(1)
                .Where(x => true)
                .Select(x => x)
                .SubscribeAsync(
                    async x =>
                    {
                        await Task.Yield();
                        throw ex;
                    },
                    ex_ =>
                    {
                        err = ex_;
                        return default;
                    },
                    () =>
                    {
                        Assert.Fail();
                        return default;
                    }));

        Assert.AreSame(ex, thrown);
        Assert.IsNull(err);
    }

    // The shared HandlerThrows_*_Directly_ReleasesSubscription scenarios have a handler that
    // throws from the call itself. In these three the call returns normally and the failure is
    // in the task it returns, which only an asynchronous observer can do. AsyncObservableBase
    // releases the subscription in both cases.
    [TestMethod]
    public void HandlerThrows_OnNext_ThroughTask_ReleasesSubscription()
    {
        var ex = new InvalidOperationException();

        var xs = Scheduler.CreateHotObservable(
            OnNext(210, 1),
            OnCompleted<int>(250)
        );

        Scheduler.ScheduleAbsolute(200, async () =>
            await Seq.ForwardFromSubscribeCore(xs).SubscribeAsync(
                Scheduler,
                x => ValueTask.FromException(ex),
                ex_ =>
                {
                    Assert.Fail();
                    return default;
                },
                () =>
                {
                    Assert.Fail();
                    return default;
                }));

        var thrown = Assert.ThrowsExactly<InvalidOperationException>(() => Scheduler.Start());

        Assert.AreSame(ex, thrown);

        xs.Subscriptions.AssertEqual(
            Subscribe(200, 210)
        );
    }

    [TestMethod]
    public void HandlerThrows_OnCompleted_ThroughTask_ReleasesSubscription()
    {
        var ex = new InvalidOperationException();

        var xs = Scheduler.CreateHotObservable(
            OnNext(210, 1),
            OnCompleted<int>(250)
        );

        Scheduler.ScheduleAbsolute(200, async () =>
            await Seq.ForwardFromSubscribeCore(xs).SubscribeAsync(
                Scheduler,
                x => default,
                ex_ =>
                {
                    Assert.Fail();
                    return default;
                },
                () => ValueTask.FromException(ex)));

        var thrown = Assert.ThrowsExactly<InvalidOperationException>(() => Scheduler.Start());

        Assert.AreSame(ex, thrown);

        xs.Subscriptions.AssertEqual(
            Subscribe(200, 250)
        );
    }

    [TestMethod]
    public void HandlerThrows_OnError_ThroughTask_ReleasesSubscription()
    {
        var sourceError = new Exception();
        var ex = new InvalidOperationException();

        var xs = Scheduler.CreateHotObservable(
            OnNext(210, 1),
            OnError<int>(250, sourceError)
        );

        Scheduler.ScheduleAbsolute(200, async () =>
            await Seq.ForwardFromSubscribeCore(xs).SubscribeAsync(
                Scheduler,
                x => default,
                ex_ => ValueTask.FromException(ex),
                () =>
                {
                    Assert.Fail();
                    return default;
                }));

        var thrown = Assert.ThrowsExactly<InvalidOperationException>(() => Scheduler.Start());

        Assert.AreSame(ex, thrown);

        xs.Subscriptions.AssertEqual(
            Subscribe(200, 250)
        );
    }
}

[TestClass]
public sealed class AsyncRxSubscriptionFailureTests_SynchronousCompletion() : AsyncRxSubscriptionFailureTests(ExecutionShape.SynchronousCompletion);

[TestClass]
public sealed class AsyncRxSubscriptionFailureTests_ForcedYield() : AsyncRxSubscriptionFailureTests(ExecutionShape.ForcedYield);
