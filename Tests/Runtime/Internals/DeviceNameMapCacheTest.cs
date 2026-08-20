// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Ukai.TestDoubles;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ukai.Internals
{
    [TestFixture]
    public class DeviceNameMapCacheTest
    {
        // NUnit's Assert.ThrowsAsync blocks the calling thread while awaiting the delegate's Task,
        // which deadlocks under Unity's SynchronizationContext when the continuation needs to resume
        // on that same (blocked) thread. Awaiting directly in an async Task test method avoids the
        // blocking wait entirely (see TagCandidateCacheTest.CatchAsync for the same idiom).
        private static async Task<TException?> CatchAsync<TException>(Func<UniTask> action)
            where TException : Exception
        {
            try
            {
                await action();
            }
            catch (TException e)
            {
                return e;
            }

            return null;
        }

        // --- GetAsync: backend null / first call ---

        [Test]
        public async Task GetAsync_BackendIsNull_ReturnsEmptyList()
        {
            var sut = new DeviceNameMapCache();

            var actual = await sut.GetAsync(null);

            Assert.That(actual, Is.Empty);
        }

        [Test]
        public async Task GetAsync_FirstCall_ReturnsTheFetchedMapInTheFetchedOrder()
        {
            // Deliberately not sorted by identifier: ConditionsDialog maps dropdown indices to map
            // positions, so the cache must preserve the backend's row order.
            var spyBackend = new SpyBackend
            {
                DeviceNameMapResult = new[] { ("device-2", "Bob"), ("device-1", "Alice") },
            };
            var sut = new DeviceNameMapCache();

            var actual = await sut.GetAsync(spyBackend);

            Assert.That(actual, Is.EqualTo(new[] { ("device-2", "Bob"), ("device-1", "Alice") }));
        }

        [Test]
        public async Task GetAsync_SecondCall_FetchesFromTheBackendOnlyOnce()
        {
            var spyBackend = new SpyBackend { DeviceNameMapResult = new[] { ("device-1", "Alice") } };
            var sut = new DeviceNameMapCache();

            await sut.GetAsync(spyBackend);
            await sut.GetAsync(spyBackend);

            Assert.That(spyBackend.FetchDeviceNameMapAsyncCallCount, Is.EqualTo(1));
        }

        [Test]
        public async Task GetAsync_ConcurrentFirstCalls_FetchesFromTheBackendOnlyOnce()
        {
            var spyBackend = new SpyBackend
            {
                DeviceNameMapResult = new[] { ("device-1", "Alice") },
                FetchDeviceNameMapGate = new UniTaskCompletionSource(),
            };
            var sut = new DeviceNameMapCache();

            var firstTask = sut.GetAsync(spyBackend);
            await UniTask.Yield(); // let the first call reach its (gated) fetch before starting the second
            var secondTask = sut.GetAsync(spyBackend);
            spyBackend.FetchDeviceNameMapGate.TrySetResult();
            await UniTask.WhenAll(firstTask, secondTask);

            Assert.That(spyBackend.FetchDeviceNameMapAsyncCallCount, Is.EqualTo(1));
        }

        [Test]
        public async Task GetAsync_ConcurrentFirstCalls_EveryCallerReceivesTheFetchedMap()
        {
            var spyBackend = new SpyBackend
            {
                DeviceNameMapResult = new[] { ("device-1", "Alice") },
                FetchDeviceNameMapGate = new UniTaskCompletionSource(),
            };
            var sut = new DeviceNameMapCache();

            var firstTask = sut.GetAsync(spyBackend);
            await UniTask.Yield(); // let the first call reach its (gated) fetch before starting the second
            var secondTask = sut.GetAsync(spyBackend);
            spyBackend.FetchDeviceNameMapGate.TrySetResult();
            var (first, second) = await UniTask.WhenAll(firstTask, secondTask);

            Assert.That(first, Is.EqualTo(spyBackend.DeviceNameMapResult), "first caller's map");
            Assert.That(second, Is.EqualTo(spyBackend.DeviceNameMapResult), "second caller's map");
        }

        // --- GetAsync: fetch failure ---

        [Test]
        public async Task GetAsync_FetchFails_ReturnsEmptyList()
        {
            var spyBackend = new SpyBackend { FetchDeviceNameMapAsyncException = new Exception("fetch failed") };
            var sut = new DeviceNameMapCache();

            LogAssert.Expect(LogType.Exception, new Regex("fetch failed"));
            var actual = await sut.GetAsync(spyBackend);

            Assert.That(actual, Is.Empty);
        }

        [Test]
        public async Task GetAsync_FetchFails_LogsTheFailure()
        {
            var spyBackend = new SpyBackend { FetchDeviceNameMapAsyncException = new Exception("fetch failed") };
            var spyLogger = new SpyLogger();
            var sut = new DeviceNameMapCache(spyLogger);

            await sut.GetAsync(spyBackend);

            Assert.That(spyLogger.WasLogCalled, Is.True);
        }

        [Test]
        public async Task GetAsync_CalledAgainAfterAFailedFetch_FetchesFromTheBackendAgain()
        {
            var spyBackend = new SpyBackend { FetchDeviceNameMapAsyncException = new Exception("fetch failed") };
            var sut = new DeviceNameMapCache();

            LogAssert.Expect(LogType.Exception, new Regex("fetch failed"));
            await sut.GetAsync(spyBackend);
            LogAssert.Expect(LogType.Exception, new Regex("fetch failed"));
            await sut.GetAsync(spyBackend);

            Assert.That(spyBackend.FetchDeviceNameMapAsyncCallCount, Is.EqualTo(2));
        }

        [TestCase(true)]  // token already cancelled before the call
        [TestCase(false)] // backend throws mid-fetch
        public async Task GetAsync_FetchIsCancelled_RethrowsOperationCanceledException(bool cancelTokenBeforeCall)
        {
            var spyBackend = new SpyBackend();
            using var cts = new CancellationTokenSource();
            if (cancelTokenBeforeCall)
            {
                cts.Cancel();
            }
            else
            {
                spyBackend.FetchDeviceNameMapAsyncException = new OperationCanceledException();
            }

            var sut = new DeviceNameMapCache();

            var caught = await CatchAsync<OperationCanceledException>(() => sut.GetAsync(spyBackend, cts.Token));

            Assert.That(caught, Is.Not.Null);
        }

        // --- Set ---

        [Test]
        public async Task Set_CacheIsNotPopulated_TheNextGetAsyncResultDoesNotContainTheName()
        {
            var spyBackend = new SpyBackend { DeviceNameMapResult = new[] { ("device-1", "Alice") } };
            var sut = new DeviceNameMapCache();

            sut.Set("device-2", "Bob");
            var actual = await sut.GetAsync(spyBackend);

            Assert.That(actual, Is.EqualTo(new[] { ("device-1", "Alice") }));
        }

        [Test]
        public async Task Set_CacheIsPopulatedWithANewIdentifier_TheNextGetAsyncResultAppendsThatEntry()
        {
            var spyBackend = new SpyBackend { DeviceNameMapResult = new[] { ("device-1", "Alice") } };
            var sut = new DeviceNameMapCache();
            await sut.GetAsync(spyBackend); // populates the cache

            sut.Set("device-2", "Bob");
            var actual = await sut.GetAsync(spyBackend);

            Assert.That(actual, Is.EqualTo(new[] { ("device-1", "Alice"), ("device-2", "Bob") }));
        }

        [Test]
        public async Task Set_CacheIsPopulatedWithAnExistingIdentifier_TheNextGetAsyncResultReplacesThatEntryInPlace()
        {
            var spyBackend = new SpyBackend
            {
                DeviceNameMapResult = new[] { ("device-1", "Alice"), ("device-2", "Bob") },
            };
            var sut = new DeviceNameMapCache();
            await sut.GetAsync(spyBackend); // populates the cache

            sut.Set("device-1", "Carol");
            var actual = await sut.GetAsync(spyBackend);

            // Ordered equality covers all three properties at once: the name is replaced, the entry
            // keeps its original position, and the entry count is unchanged.
            Assert.That(actual, Is.EqualTo(new[] { ("device-1", "Carol"), ("device-2", "Bob") }));
        }

        // --- FindName ---

        [Test]
        public void FindName_IdentifierIsInTheMap_ReturnsThatIdentifiersDeviceName()
        {
            var map = new[] { ("device-1", "Alice"), ("device-2", "Bob") };

            var actual = DeviceNameMapCache.FindName(map, "device-2");

            Assert.That(actual, Is.EqualTo("Bob"));
        }

        private static readonly TestCaseData[] s_findNameMissCases =
        {
            new TestCaseData(Array.Empty<(string, string)>(), "device-1")
                .SetName("FindName_IdentifierIsNotInTheMap_ReturnsEmptyString(empty map)"),
            new TestCaseData(new[] { ("device-1", "Alice") }, "unknown-device")
                .SetName("FindName_IdentifierIsNotInTheMap_ReturnsEmptyString(unknown identifier)"),
            new TestCaseData(new[] { ("device-1", "Alice") }, null)
                .SetName("FindName_IdentifierIsNotInTheMap_ReturnsEmptyString(null identifier)"),
        };

        [TestCaseSource(nameof(s_findNameMissCases))]
        public void FindName_IdentifierIsNotInTheMap_ReturnsEmptyString(
            IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)> map, string? deviceUniqueIdentifier)
        {
            var actual = DeviceNameMapCache.FindName(map, deviceUniqueIdentifier);

            Assert.That(actual, Is.Empty);
        }

        // --- DisposeInstance ---

        [Test]
        public void DisposeInstance_SharedIsAccessedAgain_ReturnsANewInstance()
        {
            var first = DeviceNameMapCache.Shared;

            DeviceNameMapCache.DisposeInstance();
            var second = DeviceNameMapCache.Shared;

            Assert.That(second, Is.Not.SameAs(first));
        }
    }
}
