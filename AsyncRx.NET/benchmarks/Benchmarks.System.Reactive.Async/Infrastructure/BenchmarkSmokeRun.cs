// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT License.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;

namespace Benchmarks.System.Reactive.Async.Infrastructure
{
    /// <summary>
    /// Runs every <c>[Benchmark]</c> method in the assembly the way BenchmarkDotNet would, but only briefly: one
    /// instance per method, the first value of every <c>[Params]</c> field or property (the smallest, as the
    /// sweeps are declared in ascending order), the <c>[GlobalSetup]</c> methods, two invocations, then the
    /// <c>[GlobalCleanup]</c> methods. Each method runs on a pool thread under a guard, so one that hangs is
    /// reported and the run moves on.
    /// </summary>
    /// <remarks>
    /// It finds rows that throw, hang, or fail the sink's unexpected-error check, and state that does not
    /// survive a second invocation. It cannot find a row that measures the wrong amount of work: that needs a
    /// counting check.
    /// </remarks>
    internal static class BenchmarkSmokeRun
    {
        public static readonly TimeSpan Guard = TimeSpan.FromSeconds(30);

        public const int Invocations = 2;

        public static async Task<(int Classes, int Benchmarks, List<string> Failures)> RunAsync(Assembly assembly)
        {
            var failures = new List<string>();
            var types = assembly.GetTypes()
                .Where(static t => t.IsClass && t.IsPublic && !t.IsAbstract && BenchmarkMethods(t).Any())
                .OrderBy(static t => t.FullName, StringComparer.Ordinal)
                .ToArray();
            var benchmarks = 0;

            foreach (var type in types)
            {
                foreach (var method in BenchmarkMethods(type).OrderBy(static m => m.Name, StringComparer.Ordinal))
                {
                    benchmarks++;
                    var problem = await RunOneAsync(type, method).ConfigureAwait(false);
                    if (problem != null)
                    {
                        failures.Add($"{type.Name}.{method.Name}: {problem}");
                    }
                }
            }

            return (types.Length, benchmarks, failures);
        }

        private static IEnumerable<MethodInfo> BenchmarkMethods(Type type) =>
            type.GetMethods(BindingFlags.Public | BindingFlags.Instance).Where(static m => m.IsDefined(typeof(BenchmarkAttribute), inherit: true));

        private static async Task<string?> RunOneAsync(Type type, MethodInfo method)
        {
            var run = Task.Run(async () =>
            {
                var instance = Activator.CreateInstance(type)!;
                foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (field.GetCustomAttribute<ParamsAttribute>() is { } p)
                    {
                        field.SetValue(instance, p.Values[0]);
                    }
                }

                foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (property.GetCustomAttribute<ParamsAttribute>() is { } p)
                    {
                        property.SetValue(instance, p.Values[0]);
                    }
                }

                ExceptionDispatchInfo? failure = null;
                try
                {
                    await InvokeAllAsync<GlobalSetupAttribute>(type, instance).ConfigureAwait(false);
                    for (var i = 0; i < Invocations; i++)
                    {
                        await AwaitResultAsync(method.Invoke(instance, null)).ConfigureAwait(false);
                    }
                }
                catch (Exception ex)
                {
                    failure = ExceptionDispatchInfo.Capture(ex);
                }

                // Clean up after a failure too. The first exception is the one to report, so one that the cleanup
                // throws is dropped when the benchmark has already failed.
                try
                {
                    await InvokeAllAsync<GlobalCleanupAttribute>(type, instance).ConfigureAwait(false);
                }
                catch (Exception) when (failure != null)
                {
                }

                failure?.Throw();
            });

            try
            {
                var finished = await Task.WhenAny(run, Task.Delay(Guard)).ConfigureAwait(false);
                if (finished != run)
                {
                    return $"did not finish within {Guard.TotalSeconds} s";
                }

                await run.ConfigureAwait(false);
                return null;
            }
            catch (Exception ex)
            {
                var e = ex is TargetInvocationException { InnerException: { } inner } ? inner : ex;
                return e.GetType().Name + ": " + e.Message;
            }
        }

        private static async Task InvokeAllAsync<TAttribute>(Type type, object instance)
            where TAttribute : Attribute
        {
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance).Where(static m => m.IsDefined(typeof(TAttribute), inherit: true)))
            {
                await AwaitResultAsync(method.Invoke(instance, null)).ConfigureAwait(false);
            }
        }

        private static async Task AwaitResultAsync(object? result)
        {
            switch (result)
            {
                case null:
                    return;
                case ValueTask valueTask:
                    await valueTask.ConfigureAwait(false);
                    return;
                case Task task:
                    await task.ConfigureAwait(false);
                    return;
            }

            // ValueTask<T>: await it through AsTask.
            if (result.GetType().GetMethod(nameof(ValueTask<int>.AsTask), Type.EmptyTypes) is { } asTask)
            {
                await ((Task)asTask.Invoke(result, null)!).ConfigureAwait(false);
            }
        }
    }
}
