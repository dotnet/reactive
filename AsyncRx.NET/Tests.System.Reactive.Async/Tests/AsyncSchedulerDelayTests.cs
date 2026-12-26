// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

using System.Reactive.Concurrency;

namespace Tests.System.Reactive.Async.Tests;

/// <summary>
/// Tests for the <c>AsyncScheduler.Delay</c> extension methods.
/// </summary>
[TestClass]
public sealed class AsyncSchedulerDelayTests
{
    // Far longer than any test runs, so only cancellation can complete the delay.
    private static readonly TimeSpan LongDelay = TimeSpan.FromMinutes(1);

    // Makes a delay that never completes fail the test instead of hanging it.
    private static readonly TimeSpan HangTimeout = TimeSpan.FromSeconds(5);

    [TestMethod]
    public async Task Delay_Relative_Completes()
    {
        await TaskPoolAsyncScheduler.Default.Delay(TimeSpan.FromMilliseconds(1)).AsTask().WaitAsync(HangTimeout);
    }

    [TestMethod]
    public async Task Delay_Absolute_Completes()
    {
        var scheduler = TaskPoolAsyncScheduler.Default;

        await scheduler.Delay(scheduler.Now.AddMilliseconds(1)).AsTask().WaitAsync(HangTimeout);
    }

    [TestMethod]
    public async Task Delay_Relative_CancelledWhilePending_Throws()
    {
        using var cts = new CancellationTokenSource();

        var delay = TaskPoolAsyncScheduler.Default.Delay(LongDelay, cts.Token).AsTask();
        Assert.IsFalse(delay.IsCompleted);

        cts.Cancel();

        await AssertCancelledAsync(delay, cts.Token);
    }

    [TestMethod]
    public async Task Delay_Absolute_CancelledWhilePending_Throws()
    {
        using var cts = new CancellationTokenSource();
        var scheduler = TaskPoolAsyncScheduler.Default;

        var delay = scheduler.Delay(scheduler.Now + LongDelay, cts.Token).AsTask();
        Assert.IsFalse(delay.IsCompleted);

        cts.Cancel();

        await AssertCancelledAsync(delay, cts.Token);
    }

    [TestMethod]
    public async Task Delay_Relative_AlreadyCancelled_Throws()
    {
        var token = new CancellationToken(canceled: true);

        await AssertCancelledAsync(TaskPoolAsyncScheduler.Default.Delay(LongDelay, token).AsTask(), token);
    }

    [TestMethod]
    public async Task Delay_Absolute_AlreadyCancelled_Throws()
    {
        var token = new CancellationToken(canceled: true);
        var scheduler = TaskPoolAsyncScheduler.Default;

        await AssertCancelledAsync(scheduler.Delay(scheduler.Now + LongDelay, token).AsTask(), token);
    }

    private static async Task AssertCancelledAsync(Task delay, CancellationToken token)
    {
        var ex = await Assert.ThrowsAsync<OperationCanceledException>(() => delay.WaitAsync(HangTimeout));

        Assert.AreEqual(token, ex.CancellationToken);
    }
}
