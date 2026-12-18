// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;

using Benchmarks.System.Reactive.Infrastructure;

namespace Benchmarks.System.Reactive.Operators.Creation
{
    /// <summary>
    /// S1: the <c>Task</c>-returning factory overloads. Each <c>Create</c> variant pushes N elements from its subscribe
    /// callback and returns an already-completed task, so completion is observed synchronously (Rx subscribes to a
    /// completed task inline). <c>Create_Task</c> (<c>Func&lt;IObserver, Task&gt;</c>, forwarded to the
    /// cancellation-token form), <c>Create_Task_Disposable</c> (<c>Task&lt;IDisposable&gt;</c>) and
    /// <c>Create_Task_Action</c> (<c>Task&lt;Action&gt;</c>) each run a separate <c>Create*Observable</c> class, distinct
    /// from the synchronous <c>Create</c> in <see cref="CreateBenchmarks"/>. <c>Using_Async</c> is the async
    /// <c>Using(resourceFactoryAsync, observableFactoryAsync)</c>, composed internally from <c>FromAsync</c>,
    /// <c>SelectMany</c>, <c>Using</c> and <c>Merge</c>; its factories return completed tasks, the inner one wrapping an
    /// N-element plain-loop source. All completed tasks are built once in <c>[GlobalSetup]</c>.
    /// </summary>
    [BenchmarkCategory("Creation")]
    public class AsyncCreationBenchmarks : OperatorVariantBenchmarkBase
    {
        private Task<IDisposable> _disposableTask;
        private Task<Action> _actionTask;
        private Task<IDisposable> _resourceTask;
        private Task<IObservable<int>> _observableTask;

        [GlobalSetup]
        public void Setup()
        {
            _disposableTask = Task.FromResult(Disposable.Empty);
            _actionTask = Task.FromResult<Action>(static () => { });
            _resourceTask = Task.FromResult(Disposable.Empty);
            _observableTask = Task.FromResult(BenchmarkSources.Range(1, N));
        }

        // Each delegate reads N and the cached tasks from fields inside its body, so it captures only 'this' and
        // no display class is allocated per invocation (the same pattern as CreateBenchmarks).

        [Benchmark]
        public void Create_Task()
        {
            Observable.Create<int>(observer =>
            {
                var n = N;
                for (var i = 0; i < n; i++)
                {
                    observer.OnNext(i);
                }

                observer.OnCompleted();
                return Task.CompletedTask;
            }).SubscribeConsume(Consumer);
        }

        [Benchmark]
        public void Create_Task_Disposable()
        {
            Observable.Create<int>(observer =>
            {
                var n = N;
                for (var i = 0; i < n; i++)
                {
                    observer.OnNext(i);
                }

                observer.OnCompleted();
                return _disposableTask;
            }).SubscribeConsume(Consumer);
        }

        [Benchmark]
        public void Create_Task_Action()
        {
            Observable.Create<int>(observer =>
            {
                var n = N;
                for (var i = 0; i < n; i++)
                {
                    observer.OnNext(i);
                }

                observer.OnCompleted();
                return _actionTask;
            }).SubscribeConsume(Consumer);
        }

        [Benchmark]
        public void Using_Async() =>
            Observable.Using(_ => _resourceTask, (_, _) => _observableTask).SubscribeConsume(Consumer);
    }
}
