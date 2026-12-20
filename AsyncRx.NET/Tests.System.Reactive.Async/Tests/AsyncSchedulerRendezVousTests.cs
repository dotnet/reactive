// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

using System.Reactive.Concurrency;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests.System.Reactive.Async.Tests;

[TestClass]
public sealed class AsyncSchedulerRendezVousTests
{
    [TestMethod]
    public async Task Await_RendezVous_ImmediateAsyncScheduler()
    {
        var resumed = false;

        await ImmediateAsyncScheduler.Instance.RendezVous();
        resumed = true;

        Assert.IsTrue(resumed);
    }

    [TestMethod]
    public async Task Await_RendezVous_TaskPoolAsyncScheduler()
    {
        var resumed = false;

        await TaskPoolAsyncScheduler.Default.RendezVous();
        resumed = true;

        Assert.IsTrue(resumed);
    }
}
