// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information. 

#if NETCOREAPP
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Reactive.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ReactiveTests.Tests
{
    /// <summary>
    /// Third-party diagnostic tools (e.g. RxSpy) replace the private <c>s_impl</c> fields of
    /// <see cref="Observable"/> and <see cref="ObservableEx"/> through reflection to intercept
    /// operator composition. These tests make sure that this keeps working.
    /// </summary>
    [TestClass]
    [DoNotParallelize] // Replaces process-wide state that every other test uses.
    public class QueryLanguageInterceptionTest
    {
        [TestMethod]
        public void Observable_ReplacedImpl_IsCalled()
        {
            var calls = Intercept<IQueryLanguage>(typeof(Observable), () =>
            {
                var result = Observable.Return(21).Select(x => x * 2).ToEnumerable().Single();
                Assert.AreEqual(42, result);

                var sum = 0;
#pragma warning disable CS0618 // ForEach is obsolete, but it is the only void-returning operator, so it needs coverage.
                Observable.Range(1, 3).ForEach(x => sum += x);
#pragma warning restore CS0618
                Assert.AreEqual(6, sum);
            });

            CollectionAssert.IsSubsetOf(new[] { "Return", "Select", "ToEnumerable", "Range", "ForEach" }, calls);
        }

        [TestMethod]
        public void ObservableEx_ReplacedImpl_IsCalled()
        {
            var calls = Intercept<IQueryLanguageEx>(typeof(ObservableEx), () =>
            {
                var result = ObservableEx.Let(Observable.Return(42), xs => xs).ToEnumerable().Single();
                Assert.AreEqual(42, result);
            });

            CollectionAssert.Contains(calls, "Let");
        }

        private static string[] Intercept<T>(Type observableType, Action action)
            where T : class
        {
            var field = observableType.GetField("s_impl", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(field);

            var original = (T)field.GetValue(null);
            var proxy = DispatchProxy.Create<T, RecordingProxy>();
            var recorder = (RecordingProxy)(object)proxy;
            recorder.Target = original;

            field.SetValue(null, proxy);
            try
            {
                action();
            }
            finally
            {
                field.SetValue(null, original);
            }

            return recorder.Calls.ToArray();
        }

        public class RecordingProxy : DispatchProxy
        {
            public object Target { get; set; }

            public ConcurrentQueue<string> Calls { get; } = new();

            protected override object Invoke(MethodInfo targetMethod, object[] args)
            {
                Calls.Enqueue(targetMethod.Name);

                try
                {
                    return targetMethod.Invoke(Target, args);
                }
                catch (TargetInvocationException ex)
                {
                    throw ex.InnerException;
                }
            }
        }
    }
}
#endif
