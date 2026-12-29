// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

using System.Reactive.Concurrency;
using System.Reactive.Subjects;

namespace Tests.System.Reactive.Async.Tests;

/// <summary>
/// <c>ConcurrentReplayAsyncSubject</c> notifies its observers concurrently, whichever constructor
/// created it.
/// </summary>
[TestClass]
public sealed class AsyncRxConcurrentReplaySubjectTests
{
    [TestMethod]
    [DataRow("none")]
    [DataRow("bufferSize")]
    [DataRow("scheduler")]
    [DataRow("bufferSize, scheduler")]
    [DataRow("window")]
    [DataRow("window, scheduler")]
    [DataRow("bufferSize, window")]
    [DataRow("bufferSize, window, scheduler")]
    public async Task OnNext_NotifiesObserversConcurrently(string constructorArguments)
    {
        var scheduler = ImmediateAsyncScheduler.Instance;
        var window = TimeSpan.FromMinutes(1);

        var subject = constructorArguments switch
        {
            "none" => new ConcurrentReplayAsyncSubject<int>(),
            "bufferSize" => new ConcurrentReplayAsyncSubject<int>(2),
            "scheduler" => new ConcurrentReplayAsyncSubject<int>(scheduler),
            "bufferSize, scheduler" => new ConcurrentReplayAsyncSubject<int>(2, scheduler),
            "window" => new ConcurrentReplayAsyncSubject<int>(window),
            "window, scheduler" => new ConcurrentReplayAsyncSubject<int>(window, scheduler),
            "bufferSize, window" => new ConcurrentReplayAsyncSubject<int>(2, window),
            "bufferSize, window, scheduler" => new ConcurrentReplayAsyncSubject<int>(2, window, scheduler),
            _ => throw new ArgumentOutOfRangeException(nameof(constructorArguments)),
        };

        var releaseFirst = new TaskCompletionSource();
        var secondNotified = false;

        await subject.SubscribeAsync(_ => new ValueTask(releaseFirst.Task));
        await subject.SubscribeAsync(_ => { secondNotified = true; });

        // The first observer is still busy when OnNextAsync returns, so the second one has been
        // notified by then only if the subject didn't wait for the first.
        var onNext = subject.OnNextAsync(1);

        Assert.IsFalse(onNext.IsCompleted);
        Assert.IsTrue(secondNotified);

        releaseFirst.SetResult();
        await onNext;
    }
}
