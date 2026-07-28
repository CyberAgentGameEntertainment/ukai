// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Linq;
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
    public class TagCandidateCacheTest
    {
        // NUnit's Assert.ThrowsAsync blocks the calling thread while awaiting the delegate's Task,
        // which deadlocks under Unity's SynchronizationContext when the continuation needs to resume
        // on that same (blocked) thread. Awaiting directly in an async Task test method avoids the
        // blocking wait entirely (see BackendBaseTest.CatchAsync for the same idiom).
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
        [Category("Acceptance")]
        public async Task GetAsync_BackendIsNull_ReturnsEmptyList()
        {
            var sut = new TagCandidateCache();

            var actual = await sut.GetAsync(null);

            Assert.That(actual, Is.Empty);
        }

        [Test]
        [Category("Acceptance")]
        public async Task GetAsync_FirstCall_ReturnsTheFetchedVocabulary()
        {
            var spyBackend = new SpyBackend { TagCandidatesResult = new[] { "regression", "ios" } };
            var sut = new TagCandidateCache();

            var actual = await sut.GetAsync(spyBackend);

            Assert.That(actual, Is.EquivalentTo(new[] { "regression", "ios" }));
        }

        [Test]
        [Category("Acceptance")]
        public async Task GetAsync_SecondCall_FetchesFromTheBackendOnlyOnce()
        {
            var spyBackend = new SpyBackend { TagCandidatesResult = new[] { "regression" } };
            var sut = new TagCandidateCache();

            await sut.GetAsync(spyBackend);
            await sut.GetAsync(spyBackend);

            Assert.That(spyBackend.FetchTagCandidatesAsyncCallCount, Is.EqualTo(1));
        }

        [Test]
        public async Task GetAsync_ConcurrentFirstCalls_FetchesFromTheBackendOnlyOnce()
        {
            var spyBackend = new SpyBackend
            {
                TagCandidatesResult = new[] { "regression" },
                FetchTagCandidatesGate = new UniTaskCompletionSource(),
            };
            var sut = new TagCandidateCache();

            var firstTask = sut.GetAsync(spyBackend);
            await UniTask.Yield(); // let the first call reach its (gated) fetch before starting the second
            var secondTask = sut.GetAsync(spyBackend);
            spyBackend.FetchTagCandidatesGate.TrySetResult();
            await UniTask.WhenAll(firstTask, secondTask);

            Assert.That(spyBackend.FetchTagCandidatesAsyncCallCount, Is.EqualTo(1));
        }

        // --- GetAsync: fetch failure ---

        [Test]
        [Category("Acceptance")]
        public async Task GetAsync_FetchFails_ReturnsEmptyList()
        {
            var spyBackend = new SpyBackend { FetchTagCandidatesAsyncException = new Exception("fetch failed") };
            var sut = new TagCandidateCache();

            LogAssert.Expect(LogType.Exception, new Regex("fetch failed"));
            var actual = await sut.GetAsync(spyBackend);

            Assert.That(actual, Is.Empty);
        }

        [Test]
        [Category("Acceptance")]
        public async Task GetAsync_FetchFails_LogsTheFailure()
        {
            var spyBackend = new SpyBackend { FetchTagCandidatesAsyncException = new Exception("fetch failed") };
            var spyLogger = new SpyLogger();
            var sut = new TagCandidateCache(spyLogger);

            await sut.GetAsync(spyBackend);

            Assert.That(spyLogger.WasLogCalled, Is.True);
        }

        [Test]
        [Category("Acceptance")]
        public async Task GetAsync_CalledAgainAfterAFailedFetch_FetchesFromTheBackendAgain()
        {
            var spyBackend = new SpyBackend { FetchTagCandidatesAsyncException = new Exception("fetch failed") };
            var sut = new TagCandidateCache();

            LogAssert.Expect(LogType.Exception, new Regex("fetch failed"));
            await sut.GetAsync(spyBackend);
            LogAssert.Expect(LogType.Exception, new Regex("fetch failed"));
            await sut.GetAsync(spyBackend);

            Assert.That(spyBackend.FetchTagCandidatesAsyncCallCount, Is.EqualTo(2));
        }

        [TestCase(true)] // token already cancelled before the call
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
                spyBackend.FetchTagCandidatesAsyncException = new OperationCanceledException();
            }
            var sut = new TagCandidateCache();

            var caught = await CatchAsync<OperationCanceledException>(
                () => sut.GetAsync(spyBackend, cts.Token));

            Assert.That(caught, Is.Not.Null);
        }

        // --- Add ---

        [Test]
        public async Task Add_CacheIsNotPopulated_DoesNotInjectTagsIntoTheNextGetAsyncResult()
        {
            var spyBackend = new SpyBackend { TagCandidatesResult = new[] { "regression" } };
            var sut = new TagCandidateCache();

            sut.Add(new[] { "not-yet-fetched" });
            var actual = await sut.GetAsync(spyBackend);

            Assert.That(actual, Is.EquivalentTo(new[] { "regression" }));
        }

        [Test]
        public async Task Add_CacheIsPopulated_IncludesTheAddedTagsInTheNextGetAsyncResult()
        {
            var spyBackend = new SpyBackend { TagCandidatesResult = new[] { "regression" } };
            var sut = new TagCandidateCache();
            await sut.GetAsync(spyBackend); // populates the cache

            sut.Add(new[] { "crash-on-boot" });
            var actual = await sut.GetAsync(spyBackend);

            Assert.That(actual, Does.Contain("crash-on-boot"));
        }

        [Test]
        public async Task Add_CacheIsPopulated_KeepsTheCacheSortedAscendingByOrdinal()
        {
            var spyBackend = new SpyBackend { TagCandidatesResult = new[] { "banana" } };
            var sut = new TagCandidateCache();
            await sut.GetAsync(spyBackend); // populates the cache

            sut.Add(new[] { "Apple" });
            var actual = await sut.GetAsync(spyBackend);

            Assert.That(actual, Is.EqualTo(new[] { "Apple", "banana" }));
        }

        [Test]
        public async Task Add_BlankOrDuplicateTags_ExcludesThemFromTheCache()
        {
            var spyBackend = new SpyBackend { TagCandidatesResult = new[] { "regression" } };
            var sut = new TagCandidateCache();
            await sut.GetAsync(spyBackend); // populates the cache

            sut.Add(new[] { null, "", "   ", "regression", "regression" });
            var actual = await sut.GetAsync(spyBackend);

            Assert.That(actual, Does.Not.Contain(null));
            Assert.That(actual, Does.Not.Contain(""));
            Assert.That(actual.Count(tag => tag == "regression"), Is.EqualTo(1));
        }

        [Test]
        public async Task Add_NullTags_LeavesTheCacheUnchanged()
        {
            var spyBackend = new SpyBackend { TagCandidatesResult = new[] { "regression" } };
            var sut = new TagCandidateCache();
            var before = await sut.GetAsync(spyBackend); // populates the cache

            sut.Add(null);
            var after = await sut.GetAsync(spyBackend);

            Assert.That(after, Is.EqualTo(before));
        }
    }
}
