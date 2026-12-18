// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

// Test-basis: docs/design/Design/MoveOnField_ja.md
// Test-basis: docs/design/IntegrationGuide/MoveOnField_ja.md
// Test-basis: docs/design/IntegrationGuide/Integration_ja.md

#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Ukai.Visualizers;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using TestHelper.UI.GameObjectMatchers;
using Ukai.TestDoubles;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Utils;
using Object = UnityEngine.Object;

namespace Ukai.Components
{
    [TestFixture]
    public static class OnScreenStickMovementReplayerTest
    {
        [TestFixture]
        [Category("Integration")]
        public class CalcAxis
        {
            private static IEnumerable<TestCaseData> CalcAxisTestCases()
            {
                yield return new TestCaseData(new Vector3(0, 1, 0), new Vector3(0, 1, 5), new Vector3(0, 3, -10),
                    new Vector2(0, 1)) { TestName = "Forward returns up" };
                yield return new TestCaseData(new Vector3(0, 1, 0), new Vector3(0, 1, -5), new Vector3(0, 3, -10),
                    new Vector2(0, -1)) { TestName = "Back returns down" };
                yield return new TestCaseData(new Vector3(0, 1, 0), new Vector3(5, 1, 0), new Vector3(0, 3, -10),
                    new Vector2(1, 0)) { TestName = "Right returns right" };
                yield return new TestCaseData(new Vector3(0, 1, 0), new Vector3(-5, 1, 0), new Vector3(0, 3, -10),
                    new Vector2(-1, 0)) { TestName = "Left returns left" };
                yield return new TestCaseData(new Vector3(0, 1, 0), new Vector3(0, 1, 5), new Vector3(10, 3, 0),
                    new Vector2(1, 0)) { TestName = "Forward but camera is right returns right" };
            }

            [TestCaseSource(nameof(CalcAxisTestCases))]
            [CreateScene(unloadOthers: true)]
            public void CalcAxis_ReturnsNormalizedHorizontalDirection(Vector3 src, Vector3 dest, Vector3 cameraPosition,
                Vector2 expectedAxis)
            {
                var srcObject = new GameObject { transform = { position = src } };
                var rabbit = new GameObject { transform = { position = dest } }.AddComponent<Rabbit>();
                var camera = new GameObject { transform = { position = cameraPosition } }.AddComponent<Camera>();
                camera.transform.LookAt(srcObject.transform);

                var sut = new GameObject().AddComponent<OnScreenStickMovementReplayer>();
                sut._rabbit = rabbit;
                sut.Camera = camera;

                var actual = sut.CalcAxis(srcObject);

                Assert.That(actual, Is.EqualTo(expectedAxis)
                    .Using(new Vector2EqualityComparer(0.01f)));
            }
        }

        [TestFixture]
        [Category("Integration")]
        public class MoveToAsync
        {
            private static readonly GameObjectFinder s_finder = new();
            private const string TestScene = "../../Scenes/MoveOnFieldTest.unity";
            private readonly Vector3EqualityComparer _positionComparer = new Vector3EqualityComparer(0.5f);

            private GameObject _capsule;
            private OnScreenStickMovementReplayer _sut;
            private float _timeScaleBeforeTest;

            [SetUp]
            public async Task SetUp()
            {
                _timeScaleBeforeTest = Time.timeScale;
                await Awaitable.NextFrameAsync();

                var capsuleResult = await s_finder.FindByNameAsync("Capsule", reachable: false);
                _capsule = capsuleResult.GameObject;

                var onScreenStickResult = await s_finder.FindByNameAsync("OnScreenStick", reachable: false);
                _sut = onScreenStickResult.GameObject.AddComponent<OnScreenStickMovementReplayer>();
            }

            [TearDown]
            public void TearDown()
            {
                Time.timeScale = _timeScaleBeforeTest;
            }

            private static readonly Vector3 s_destinationAwayFromCapsule = new(0f, 1f, 9f);

            private const float RespawnJumpThreshold = 0.1f;

            private static float HorizontalDistance(Vector3 a, Vector3 b)
            {
                return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
            }

            private CancellationTokenSource StartMoveWithStuckCapsule()
            {
                _capsule.GetComponent<FakeCharacterController>().enabled = false; // the capsule cannot move
                _sut.StuckDetectionInterval = 1.0f;
                _sut.StuckDetermineDistance = 0.1f;

                var cts = new CancellationTokenSource();
                _sut.MoveToAsync(_capsule, s_destinationAwayFromCapsule, 0f, Debug.unityLogger,
                        cancellationToken: cts.Token)
                    .AsUniTask().Forget();
                return cts;
            }

            // Returns the unscaled time elapsed since startTime at which the Rabbit jumped back toward the capsule,
            // or null when it did not jump back before the observation is over.
            private async Task<float?> ObserveRabbitRespawnAsync(float startTime, Func<bool> isObservationOver)
            {
                var rabbit = _sut._rabbit!;
                var lastDistance = HorizontalDistance(rabbit.transform.position, _capsule.transform.position);
                while (!isObservationOver())
                {
                    await Awaitable.NextFrameAsync();
                    var distance = HorizontalDistance(rabbit.transform.position, _capsule.transform.position);
                    if (distance < lastDistance - RespawnJumpThreshold)
                    {
                        return Time.unscaledTime - startTime;
                    }

                    lastDistance = distance;
                }

                return null;
            }

            [Test]
            [LoadScene(TestScene)]
            [Timeout(10000)]
            [Category("IgnoreCI")] // Flaky test: depends on frame timing
            public async Task
                MoveToAsync_StuckAndUnscaledTimeOneFrameShortOfStuckDetectionIntervalElapsed_DoesNotRespawnRabbit()
            {
                var startTime = Time.unscaledTime;
                using var cts = StartMoveWithStuckCapsule();

                var actual = await ObserveRabbitRespawnAsync(startTime,
                    () => Time.unscaledTime - startTime >= 1.0f);
                cts.Cancel();

                // A respawn observed in the frame that reaches the interval is allowed; frames before it are not.
                Assert.That(actual, Is.Null.Or.GreaterThanOrEqualTo(1.0f));
            }

            [Test]
            [LoadScene(TestScene)]
            [Timeout(10000)]
            [Category("Acceptance")]
            [Category("IgnoreCI")] // Flaky test: depends on frame timing
            public async Task
                MoveToAsync_StuckAndUnscaledTimeOfStuckDetectionIntervalPlusOneFrameElapsed_RespawnsRabbit()
            {
                var startTime = Time.unscaledTime;
                using var cts = StartMoveWithStuckCapsule();

                var actual = await ObserveRabbitRespawnAsync(startTime,
                    () => Time.unscaledTime - startTime - Time.unscaledDeltaTime >= 1.0f);
                cts.Cancel();

                Assert.That(actual, Is.Not.Null);
            }

            [Test]
            [LoadScene(TestScene)]
            [Timeout(10000)]
            public async Task
                MoveToAsync_StuckAndUnscaledTimeShorterThanStuckDetectionIntervalElapsed_TimeScaleDoesNotAffectRabbitRespawn(
                    [Values(0.5f, 10f)] float timeScale)
            {
                Time.timeScale = timeScale;
                var startTime = Time.unscaledTime;
                using var cts = StartMoveWithStuckCapsule();

                var actual = await ObserveRabbitRespawnAsync(startTime,
                    () => Time.unscaledTime - startTime >= 0.5f);
                cts.Cancel();

                Assert.That(actual, Is.Null);
            }

            [Test]
            [LoadScene(TestScene)]
            [Timeout(10000)]
            public async Task
                MoveToAsync_StuckAndUnscaledTimeOfStuckDetectionIntervalElapsed_TimeScaleDoesNotAffectRabbitRespawn(
                    [Values(0.5f, 10f)] float timeScale)
            {
                Time.timeScale = timeScale;
                var startTime = Time.unscaledTime;
                using var cts = StartMoveWithStuckCapsule();

                var actual = await ObserveRabbitRespawnAsync(startTime,
                    () => Time.unscaledTime - startTime >= 1.5f);
                cts.Cancel();

                Assert.That(actual, Is.Not.Null);
            }

            [Test]
            [LoadScene(TestScene)]
            [Timeout(10000)]
            [TimeScale(10.0f)]
            [ParametrizedIgnore(0f, 0f)]
            [Category("IgnoreCI")] // Flaky test
            public async Task MoveTo_MoveToDestination([Values(-9f, 0f, 9f)] float x, [Values(-9f, 0f, 9f)] float z)
            {
                var destination = new Vector3(x, 1f, z);
                var duration = 2.0f;

                await _sut.MoveToAsync(_capsule, destination, duration, Debug.unityLogger,
                    new DebugMovementVisualizer());

                Assert.That(_capsule.transform.position, Is.EqualTo(destination).Using(_positionComparer));
            }

            [Test]
            [LoadScene(TestScene)]
            [Timeout(10000)]
            [TimeScale(10.0f)]
            public async Task MoveTo_Cancel_StopMoveWithoutErrors()
            {
                var destination = new Vector3(2f, 1f, -7f);
                var duration = 1.0f;

                using var cts = new CancellationTokenSource();

                _sut.MoveToAsync(_capsule, destination, duration, Debug.unityLogger, new DebugMovementVisualizer(),
                    cts.Token).AsUniTask().Forget();
                // The move is interrupted part-way on purpose, and "part-way" is defined by elapsed time
                // rather than by an observable state, so there is no condition to wait for.
#pragma warning disable UTF4004
                await UniTask.Delay((int)(duration * 500), ignoreTimeScale: false, cancellationToken: cts.Token);
#pragma warning restore UTF4004

                cts.Cancel();
                // no exceptions and errors
            }

            [Test]
            [LoadScene(TestScene)]
            [Timeout(10000)]
            [TimeScale(10.0f)]
            public async Task MoveTo_DestroyComponent_StopMoveWithoutErrors()
            {
                var destination = new Vector3(2f, 1f, -7f);
                var duration = 1.0f;

                _sut.MoveToAsync(_capsule, destination, duration, Debug.unityLogger, new DebugMovementVisualizer())
                    .AsUniTask().Forget();
                // The move is interrupted part-way on purpose, and "part-way" is defined by elapsed time
                // rather than by an observable state, so there is no condition to wait for.
#pragma warning disable UTF4004
                await UniTask.Delay((int)(duration * 500), ignoreTimeScale: false);
#pragma warning restore UTF4004

                Object.DestroyImmediate(_sut);
                // no exceptions and errors
            }

            [Test]
            [LoadScene(TestScene)]
            [Timeout(10000)]
            [TimeScale(10.0f)]
            public async Task MoveTo_DestroyGameObject_StopMoveWithoutErrors()
            {
                var destination = new Vector3(2f, 1f, -7f);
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
            public async Task MoveTo_DestroyRabbit_StopMoveWithoutErrors()
            {
                var destination = new Vector3(2f, 1f, -7f);
                var duration = 1.0f;

                _sut.MoveToAsync(_capsule, destination, duration, Debug.unityLogger, new DebugMovementVisualizer())
                    .AsUniTask().Forget();
                // The move is interrupted part-way on purpose, and "part-way" is defined by elapsed time
                // rather than by an observable state, so there is no condition to wait for.
#pragma warning disable UTF4004
                await UniTask.Delay((int)(duration * 500), ignoreTimeScale: false);
#pragma warning restore UTF4004

                var rabbitResult =
                    await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Rabbit)), reachable: false);
                Object.DestroyImmediate(rabbitResult.GameObject);
                // no exceptions and errors
            }

            [Test]
            [LoadScene(TestScene)]
            [Timeout(10000)]
            [TimeScale(10.0f)]
            [Category("IgnoreCI")]
            public async Task MoveTo_InsertLoadScene_ContinuousReplay()
            {
                var destination = new Vector3(2f, 1f, -7f);
                var duration = 1.0f;
                var visualizer = new DebugMovementVisualizer();

                _sut.MoveToAsync(_capsule, destination, duration, Debug.unityLogger, visualizer).AsUniTask().Forget();
                // The move is interrupted part-way on purpose, and "part-way" is defined by elapsed time
                // rather than by an observable state, so there is no condition to wait for.
#pragma warning disable UTF4004
                await UniTask.Delay((int)(duration * 500), ignoreTimeScale: false);
#pragma warning restore UTF4004

                await SceneManagerHelper.LoadSceneAsync(TestScene);
                await SetUp();

                await _sut.MoveToAsync(_capsule, destination, duration, Debug.unityLogger, visualizer);

                Assert.That(_capsule.transform.position, Is.EqualTo(destination).Using(_positionComparer));
            }

            [Test]
            [LoadScene(TestScene)]
            [Timeout(10000)]
            [TimeScale(10.0f)]
            [Category("IgnoreCI")]
            public async Task MoveTo_NavMeshAgentSetsReferenceNavMeshAgent_UseNavMeshAgent()
            {
                var destination = new Vector3(2f, 1f, -7f);
                var duration = 1.0f;

                var expectedNavMeshAgent = new GameObject().AddComponent<NavMeshAgent>();
                expectedNavMeshAgent.stoppingDistance = 2.0f;
                _sut.ReferenceNavMeshAgent = expectedNavMeshAgent;
                _sut.StoppingDistance = 3.0f;

                await _sut.MoveToAsync(_capsule, destination, duration, Debug.unityLogger,
                    new DebugMovementVisualizer());

                var rabbitResult =
                    await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Rabbit)), reachable: false);
                var actual = rabbitResult.GameObject.GetComponent<NavMeshAgent>();
                Assert.That(actual.stoppingDistance, Is.EqualTo(expectedNavMeshAgent.stoppingDistance));
            }

            [Test]
            [LoadScene(TestScene)]
            [Timeout(10000)]
            [TimeScale(10.0f)]
            public async Task MoveTo_NavMeshAgentOwnedMovingObject_UseNavMeshAgent()
            {
                var destination = new Vector3(2f, 1f, -7f);
                var duration = 1.0f;

                var expectedNavMeshAgent = _capsule.AddComponent<NavMeshAgent>();
                expectedNavMeshAgent.stoppingDistance = 2.0f;
                _sut.StoppingDistance = 3.0f;

                await _sut.MoveToAsync(_capsule, destination, duration, Debug.unityLogger,
                    new DebugMovementVisualizer());

                var rabbitResult =
                    await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Rabbit)), reachable: false);
                var actual = rabbitResult.GameObject.GetComponent<NavMeshAgent>();
                Assert.That(actual.stoppingDistance, Is.EqualTo(expectedNavMeshAgent.stoppingDistance));
            }
        }
    }
}
