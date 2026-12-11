// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Ukai.Visualizers;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools.Utils;

namespace Ukai.Components
{
    [TestFixture]
    [Category("Integration")]
    public class NavMeshMovementReplayerTest
    {
        private static readonly GameObjectFinder s_finder = new();
        private const string TestScene = "../../Scenes/MoveOnFieldTest.unity";

        private GameObject _capsule;
        private NavMeshMovementReplayer _sut;

        [SetUp]
        public async Task SetTp()
        {
            await Awaitable.NextFrameAsync();

            var result = await s_finder.FindByNameAsync("Capsule", reachable: false);
            _capsule = result.GameObject;

            _sut = _capsule.AddComponent<NavMeshMovementReplayer>();
        }

        [Test]
        [LoadScene(TestScene)]
        [Timeout(10000)]
        [TimeScale(10.0f)]
        public async Task MoveTo_MoveToDestination()
        {
            var destination = new Vector3(2f, 1.08f, -7f);
            var duration = 2.0f;

            await _sut.MoveToAsync(_capsule, destination, duration, Debug.unityLogger, new DebugMovementVisualizer());

            Assert.That(_capsule.transform.position, Is.EqualTo(destination)
                .Using(new Vector3EqualityComparer(0.01f)));
        }

        [Test]
        [LoadScene(TestScene)]
        [Timeout(10000)]
        [TimeScale(10.0f)]
        [Category("IgnoreCI")]
        public async Task MoveTo_WithDuration_AffectsTravelTime([Values(1.0f, 3.0f)] float duration)
        {
            var destination = new Vector3(2f, 1.08f, -7f);
            var beforeTime = Time.time;

            _sut.GetComponent<NavMeshAgent>().speed = 1.0f; // to lower the min speed

            await _sut.MoveToAsync(_capsule, destination, duration, Debug.unityLogger, new DebugMovementVisualizer());
            var time = Time.time - beforeTime;

            Assert.That(time, Is.InRange(duration, duration + 2f));
        }

        [Test]
        [LoadScene(TestScene)]
        [Timeout(10000)]
        [TimeScale(10.0f)]
        public async Task MoveTo_Cancel_StopMoveWithoutErrors()
        {
            var origin = _capsule.transform.position;
            var destination = new Vector3(2f, 1.08f, -7f);
            var midpoint = Vector3.Lerp(origin, destination, 0.5f); // cancel point
            var duration = 1.0f;

            using var cts = new CancellationTokenSource();

            _sut.MoveToAsync(_capsule, destination, duration, Debug.unityLogger, new DebugMovementVisualizer(),
                    cts.Token)
                .AsUniTask().Forget();
            // The move is interrupted part-way on purpose, and "part-way" is defined by elapsed time
            // rather than by an observable state, so there is no condition to wait for.
#pragma warning disable UTF4004
            await UniTask.Delay((int)(duration * 500), ignoreTimeScale: false, cancellationToken: cts.Token);
#pragma warning restore UTF4004

            cts.Cancel();

            Assert.That(_capsule.transform.position, Is.EqualTo(midpoint)
                .Using(new Vector3EqualityComparer(1.0f)));
        }

        [Test]
        [LoadScene(TestScene)]
        [Timeout(10000)]
        [TimeScale(10.0f)]
        public async Task MoveTo_DestroyComponent_StopMoveWithoutErrors()
        {
            var origin = _capsule.transform.position;
            var destination = new Vector3(2f, 1.08f, -7f);
            var midpoint = Vector3.Lerp(origin, destination, 0.5f); // destroy point
            var duration = 1.0f;

            _sut.MoveToAsync(_capsule, destination, duration, Debug.unityLogger, new DebugMovementVisualizer())
                .AsUniTask().Forget();
            // The move is interrupted part-way on purpose, and "part-way" is defined by elapsed time
            // rather than by an observable state, so there is no condition to wait for.
#pragma warning disable UTF4004
            await UniTask.Delay((int)(duration * 500), ignoreTimeScale: false);
#pragma warning restore UTF4004

            Object.DestroyImmediate(_sut);

            Assert.That(_capsule.transform.position, Is.EqualTo(midpoint)
                .Using(new Vector3EqualityComparer(1.0f)));
        }

        [Test]
        [LoadScene(TestScene)]
        [Timeout(10000)]
        [TimeScale(10.0f)]
        public async Task MoveTo_DestroyGameObject_StopMoveWithoutErrors()
        {
            var destination = new Vector3(2f, 1.08f, -7f);
            var duration = 1.0f;

            _sut.MoveToAsync(_capsule, destination, duration, Debug.unityLogger, new DebugMovementVisualizer())
                .AsUniTask().Forget();
            // The move is interrupted part-way on purpose, and "part-way" is defined by elapsed time
            // rather than by an observable state, so there is no condition to wait for.
#pragma warning disable UTF4004
            await UniTask.Delay((int)(duration * 500), ignoreTimeScale: false);
#pragma warning restore UTF4004

            Object.DestroyImmediate(_capsule);
            // no exceptions and errors
        }

        [Test]
        [LoadScene(TestScene)]
        [Timeout(10000)]
        [TimeScale(10.0f)]
        [Category("IgnoreCI")]
        public async Task MoveTo_InsertLoadScene_ContinuousReplay()
        {
            var destination = new Vector3(2f, 1.08f, -7f);
            var duration = 1.0f;
            var visualizer = new DebugMovementVisualizer();

            _sut.MoveToAsync(_capsule, destination, duration, Debug.unityLogger, visualizer).AsUniTask().Forget();
            // The move is interrupted part-way on purpose, and "part-way" is defined by elapsed time
            // rather than by an observable state, so there is no condition to wait for.
#pragma warning disable UTF4004
            await UniTask.Delay((int)(duration * 500), ignoreTimeScale: false);
#pragma warning restore UTF4004

            await SceneManagerHelper.LoadSceneAsync(TestScene);
            await SetTp();

            await _sut.MoveToAsync(_capsule, destination, duration, Debug.unityLogger, visualizer);

            Assert.That(_capsule.transform.position, Is.EqualTo(destination)
                .Using(new Vector3EqualityComparer(0.01f)));
        }
    }
}
