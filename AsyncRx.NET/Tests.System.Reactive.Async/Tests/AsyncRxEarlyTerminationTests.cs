// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System.Reactive;
using System.Reactive.Concurrency;
using System.Reactive.Linq;
using System.Runtime.ExceptionServices;

namespace Tests.System.Reactive.Async.Tests;

[TestClass]
public sealed class AsyncRxEarlyTerminationTests
{
    [TestMethod]
    [DataRow("ElementAt", 3)]
    [DataRow("First", 1)]
    [DataRow("FirstPredicate", 3)]
    [DataRow("FirstAsyncPredicate", 3)]
    public async Task CompletedSelectionDoesNotThrow(string operation, int expected)
    {
        var source = AsyncObservable.Range(1, 10, ImmediateAsyncScheduler.Instance);
        var selection = operation switch
        {
            "ElementAt" => source.ElementAt(2),
            "First" => source.First(),
            "FirstPredicate" => source.First(x => x >= 3),
            "FirstAsyncPredicate" => source.First(x => new ValueTask<bool>(x >= 3)),
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };

        var thrown = 0;
        var threadId = Environment.CurrentManagedThreadId;
        var values = new List<int>();
        var errors = new List<Exception>();
        var completed = 0;

        void OnException(object? sender, FirstChanceExceptionEventArgs args)
        {
            if (Environment.CurrentManagedThreadId == threadId &&
                (args.Exception is ArgumentOutOfRangeException || args.Exception is InvalidOperationException))
            {
                thrown++;
            }
        }

        AppDomain.CurrentDomain.FirstChanceException += OnException;
        try
        {
            await using var subscription = await selection.SubscribeAsync(AsyncObserver.Create<int>(
                value => { values.Add(value); return default; },
                error => { errors.Add(error); return default; },
                () => { completed++; return default; }));
        }
        finally
        {
            AppDomain.CurrentDomain.FirstChanceException -= OnException;
        }

        CollectionAssert.AreEqual(new[] { expected }, values);
        Assert.HasCount(0, errors);
        Assert.AreEqual(1, completed);
        Assert.AreEqual(0, thrown);
    }
}
