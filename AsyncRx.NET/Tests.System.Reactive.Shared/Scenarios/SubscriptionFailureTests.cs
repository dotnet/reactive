// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

namespace Tests.System.Reactive.Shared.Scenarios;

/// <summary>
/// Shared scenarios for what happens to an exception raised while subscribing.
/// </summary>
/// <remarks>
/// <para>
/// These have no originals in Rx.NET's suite; Rx.NET's behaviour is the oracle. Three rules are
/// pinned. A failure of the source's own subscribe logic is delivered to the observer as
/// <c>OnError</c>, and the subscribe call returns normally: the <c>SubscribeCoreThrows_*</c>
/// tests, over <c>Seq.ThrowOnSubscribeCore</c>, a source derived from the library's observable
/// base class (the raw source that <c>SubscribeSafe</c> guards is
/// <see cref="ObservableSafetyTests"/>' subject). An exception thrown by the observer's own
/// handler during a notification delivered inside the subscribe call is not fed back to that
/// observer as an error, and reaches the caller of subscribe: the <c>HandlerThrows_*</c> tests,
/// which supply an <c>OnError</c> handler beside the throwing one so that the two outcomes can
/// be told apart. The <c>_BaseDerivedSource</c> ones are over <c>Seq.ReturnFromSubscribeCore</c>,
/// where the handler's exception comes back out of the subscribe logic of a source that reports
/// that logic's failures, and has to be told from one. And once the observer has received a terminal notification, a failure of the
/// subscribe logic has nowhere to be reported and reaches the caller:
/// <c>SubscribeCoreThrows_AfterCompleting</c>. That holds under an operator that outlives the
/// source too, where the final observer is still live and could have been sent the failure:
/// <c>SubscribeCoreThrows_AfterCompleting_Concat</c> and <c>_Merge</c>.
/// </para>
/// <para>
/// The <c>HandlerThrows_*_Directly_ReleasesSubscription</c> tests are about a handler that
/// throws after the subscribe call has returned. The observer's <c>OnNext</c>,
/// <c>OnCompleted</c> or <c>OnError</c> handler throws, and the base class releases the
/// subscription its subscribe logic returned. The tests are over
/// <c>Seq.ForwardFromSubscribeCore</c>, a base-derived source that subscribes to a hot one,
/// whose subscription log shows the release.
/// </para>
/// <para>
/// Every <c>HandlerThrows_*</c> test here says <c>Directly</c> because the handler throws from
/// the call itself. That is the only way a handler can fail in Rx.NET. In AsyncRx.NET an
/// observer's method can also return a task that faults, and the library has to treat the two
/// alike. The AsyncRx.NET suite has the <c>ThroughTask</c> and <c>AfterSuspending</c>
/// counterparts beside these.
/// </para>
/// <para>
/// <c>Create</c> is not among the sources here. Its callback's failures and its treatment of a
/// throwing handler follow the task-based <c>Create</c> of Rx.NET, which the <c>Create</c>
/// scenarios cover.
/// </para>
/// </remarks>
public abstract class SubscriptionFailureTests : SharedReactiveTest
{
    [TestMethod]
    public async Task SubscribeCoreThrows_Direct()
    {
        var ex = new Exception();

        var xs = Seq.ThrowOnSubscribeCore<int>(ex);

        var err = default(Exception);
        var d = await xs.SubscribeAsync(
            Scheduler, x => Assert.Fail(), ex_ => err = ex_, () => Assert.Fail());

        Assert.AreSame(ex, err);

        await d.DisposeAsync();
    }

    [TestMethod]
    public async Task SubscribeCoreThrows_UnderOperators()
    {
        var ex = new Exception();

        var xs = Seq.ThrowOnSubscribeCore<int>(ex);

        var res = xs.Where(x => true).Select(x => x);

        var err = default(Exception);
        var d = await res.SubscribeAsync(
            Scheduler, x => Assert.Fail(), ex_ => err = ex_, () => Assert.Fail());

        Assert.AreSame(ex, err);

        await d.DisposeAsync();
    }

    [TestMethod]
    public void SubscribeCoreThrows_Scheduled()
    {
        var ex = new Exception();

        var scheduler = Scheduler;

        var res = scheduler.Start(() =>
            Seq.ThrowOnSubscribeCore<int>(ex)
        );

        res.Messages.AssertEqual(
            OnError<int>(200, ex)
        );
    }

    [TestMethod]
    public void SubscribeCoreThrows_Merge()
    {
        var ex = new Exception();

        var scheduler = Scheduler;

        var xs = scheduler.CreateHotObservable(
            OnNext(210, 42),
            OnNext(220, 43),
            OnCompleted<int>(250)
        );

        var ys = Seq.ThrowOnSubscribeCore<int>(ex);

        var res = scheduler.Start(() =>
            xs.Merge(ys)
        );

        res.Messages.AssertEqual(
            OnError<int>(200, ex)
        );

        xs.Subscriptions.AssertEqual(
            Subscribe(200, 200)
        );
    }

    [TestMethod]
    public void SubscribeCoreThrows_ConcatSecond()
    {
        var ex = new Exception();

        var scheduler = Scheduler;

        var xs = scheduler.CreateHotObservable(
            OnNext(210, 42),
            OnNext(220, 43),
            OnCompleted<int>(250)
        );

        var ys = Seq.ThrowOnSubscribeCore<int>(ex);

        var res = scheduler.Start(() =>
            xs.Concat(ys)
        );

        res.Messages.AssertEqual(
            OnNext(210, 42),
            OnNext(220, 43),
            OnError<int>(250, ex)
        );

        xs.Subscriptions.AssertEqual(
            Subscribe(200, 250)
        );
    }

    [TestMethod]
    public async Task SubscribeCoreThrows_AfterCompleting()
    {
        var ex = new InvalidOperationException();

        var xs = Seq.CompleteThenThrowOnSubscribeCore<int>(ex);

        var completed = 0;
        var err = default(Exception);

        var thrown = await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
            await xs.SubscribeAsync(
                Scheduler, x => Assert.Fail(), ex_ => err = ex_, () => completed++));

        Assert.AreSame(ex, thrown);
        Assert.AreEqual(1, completed);
        Assert.IsNull(err);
    }

    [TestMethod]
    public async Task SubscribeCoreThrows_AfterCompleting_Concat()
    {
        var ex = new InvalidOperationException();

        var res = Seq.CompleteThenThrowOnSubscribeCore<int>(ex).Concat(Seq.Never<int>());

        var err = default(Exception);

        var thrown = await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
            await res.SubscribeAsync(
                Scheduler, x => Assert.Fail(), ex_ => err = ex_, () => Assert.Fail()));

        Assert.AreSame(ex, thrown);
        Assert.IsNull(err);
    }

    [TestMethod]
    public async Task SubscribeCoreThrows_AfterCompleting_Merge()
    {
        var ex = new InvalidOperationException();

        var res = Seq.Never<int>().Merge(Seq.CompleteThenThrowOnSubscribeCore<int>(ex));

        var err = default(Exception);

        var thrown = await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
            await res.SubscribeAsync(
                Scheduler, x => Assert.Fail(), ex_ => err = ex_, () => Assert.Fail()));

        Assert.AreSame(ex, thrown);
        Assert.IsNull(err);
    }

    [TestMethod]
    public async Task HandlerThrows_OnNext_Directly()
    {
        var ex = new InvalidOperationException();

        var err = default(Exception);

        var thrown = await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
            await Seq.Return(1).SubscribeAsync(
                Scheduler, x => throw ex, ex_ => err = ex_, () => Assert.Fail()));

        Assert.AreSame(ex, thrown);
        Assert.IsNull(err);
    }

    [TestMethod]
    public async Task HandlerThrows_OnNext_Directly_UnderOperators()
    {
        var ex = new InvalidOperationException();

        var err = default(Exception);

        var thrown = await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
            await Seq.Return(1).Where(x => true).Select(x => x).SubscribeAsync(
                Scheduler, x => throw ex, ex_ => err = ex_, () => Assert.Fail()));

        Assert.AreSame(ex, thrown);
        Assert.IsNull(err);
    }

    [TestMethod]
    public async Task HandlerThrows_OnNext_Directly_BaseDerivedSource()
    {
        var ex = new InvalidOperationException();

        var err = default(Exception);

        var thrown = await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
            await Seq.ReturnFromSubscribeCore(1).SubscribeAsync(
                Scheduler, x => throw ex, ex_ => err = ex_, () => Assert.Fail()));

        Assert.AreSame(ex, thrown);
        Assert.IsNull(err);
    }

    [TestMethod]
    public async Task HandlerThrows_OnNext_Directly_BaseDerivedSource_UnderOperators()
    {
        var ex = new InvalidOperationException();

        var err = default(Exception);

        var thrown = await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
            await Seq.ReturnFromSubscribeCore(1).Where(x => true).Select(x => x).SubscribeAsync(
                Scheduler, x => throw ex, ex_ => err = ex_, () => Assert.Fail()));

        Assert.AreSame(ex, thrown);
        Assert.IsNull(err);
    }

    [TestMethod]
    public async Task HandlerThrows_OnCompleted_Directly()
    {
        var ex = new InvalidOperationException();

        var err = default(Exception);

        var thrown = await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
            await Seq.Empty<int>().SubscribeAsync(
                Scheduler, x => Assert.Fail(), ex_ => err = ex_, () => throw ex));

        Assert.AreSame(ex, thrown);
        Assert.IsNull(err);
    }

    [TestMethod]
    public async Task HandlerThrows_OnError_Directly()
    {
        var sourceError = new Exception();
        var ex = new InvalidOperationException();

        var errors = new List<Exception>();

        var thrown = await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
            await Seq.Throw<int>(sourceError).SubscribeAsync(
                Scheduler,
                x => Assert.Fail(),
                ex_ =>
                {
                    errors.Add(ex_);
                    throw ex;
                },
                () => Assert.Fail()));

        Assert.AreSame(ex, thrown);
        Assert.HasCount(1, errors);
        Assert.AreSame(sourceError, errors[0]);
    }

    [TestMethod]
    public void HandlerThrows_OnNext_Directly_ReleasesSubscription()
    {
        var ex = new InvalidOperationException();

        var xs = Scheduler.CreateHotObservable(
            OnNext(210, 1),
            OnCompleted<int>(250)
        );

        // The element handler throws from the call itself and not through a task it returns.
        Scheduler.ScheduleAbsolute(200, async () =>
            await Seq.ForwardFromSubscribeCore(xs).SubscribeAsync(
                Scheduler, x => throw ex, ex_ => Assert.Fail(), () => Assert.Fail()));

        var thrown = Assert.ThrowsExactly<InvalidOperationException>(() => Scheduler.Start());

        Assert.AreSame(ex, thrown);

        xs.Subscriptions.AssertEqual(
            Subscribe(200, 210)
        );
    }

    [TestMethod]
    public void HandlerThrows_OnCompleted_Directly_ReleasesSubscription()
    {
        var ex = new InvalidOperationException();

        var xs = Scheduler.CreateHotObservable(
            OnNext(210, 1),
            OnCompleted<int>(250)
        );

        // The completion handler throws from the call itself and not through a task it returns.
        Scheduler.ScheduleAbsolute(200, async () =>
            await Seq.ForwardFromSubscribeCore(xs).SubscribeAsync(
                Scheduler, x => { }, ex_ => Assert.Fail(), () => throw ex));

        var thrown = Assert.ThrowsExactly<InvalidOperationException>(() => Scheduler.Start());

        Assert.AreSame(ex, thrown);

        xs.Subscriptions.AssertEqual(
            Subscribe(200, 250)
        );
    }

    [TestMethod]
    public void HandlerThrows_OnError_Directly_ReleasesSubscription()
    {
        var sourceError = new Exception();
        var ex = new InvalidOperationException();

        var xs = Scheduler.CreateHotObservable(
            OnNext(210, 1),
            OnError<int>(250, sourceError)
        );

        // The error handler throws from the call itself and not through a task it returns.
        Scheduler.ScheduleAbsolute(200, async () =>
            await Seq.ForwardFromSubscribeCore(xs).SubscribeAsync(
                Scheduler, x => { }, ex_ => throw ex, () => Assert.Fail()));

        var thrown = Assert.ThrowsExactly<InvalidOperationException>(() => Scheduler.Start());

        Assert.AreSame(ex, thrown);

        xs.Subscriptions.AssertEqual(
            Subscribe(200, 250)
        );
    }
}
