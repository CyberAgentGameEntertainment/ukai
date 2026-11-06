// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.Components;
using Ukai.ReplayableActions.Objects;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using UnityEngine;
using UnityEngine.TestTools.Utils;

namespace Ukai.ReplayableActions
{
    [TestFixture]
    public class MoveActionTest
    {
        private static readonly GameObjectFinder s_finder = new();

        [SetUp]
        public async Task SetUp()
        {
            await CaptureController.DisposeInstanceAsync();
            ReplayController.DisposeInstance();
            // Note: Startでインスタンスを保持しているので、テストシーンのロード直後に破棄
        }

        [Test]
        [CreateScene]
        public void Constructor_PropertiesSets()
        {
            ParallelReplayableAction.ResetActionId();

            var frameCount = Time.frameCount;
            var unscaledTime = Time.unscaledTime;

            var parentName = "Parent";
            var parent = new GameObject(parentName);
            parent.transform.SetPositionAndRotation(new Vector3(1f, 2f, 3f), Quaternion.identity); // decoy

            var moveTargetName = "Constructor test object";
            var moveTargetPath = $"/{parentName}/{moveTargetName}";
            var moveTarget = new GameObject(moveTargetName);
            moveTarget.transform.SetParent(parent.transform);
            moveTarget.transform.SetPositionAndRotation(new Vector3(4f, 5f, 6f), Quaternion.identity); // decoy

            var sut = new MoveAction(moveTarget);

            Assert.That(sut.FrameCount, Is.EqualTo(frameCount));
            Assert.That(sut.UnscaledTime, Is.EqualTo(unscaledTime));
            Assert.That(sut.Screenshot, Is.Null);
            Assert.That(sut.MovingObject, Is.TypeOf<ReplayableObject>());
            Assert.That(sut.MovingObject.Name, Is.EqualTo(moveTargetName));
            Assert.That(sut.MovingObject.Path, Is.EqualTo(moveTargetPath));
            Assert.That(sut.Position, Is.EqualTo(Vector3.zero));
            Assert.That(sut.ActionId, Is.EqualTo(0));
            Assert.That(sut.ActionPhase, Is.EqualTo(ParallelActionPhase.Start));
            Assert.That(sut.Duration, Is.EqualTo(0f));
        }

        [Test]
        [CreateScene]
        [Category("IgnoreCI")]
        [Obsolete]
        public async Task EndAction_ModProperties()
        {
            var expectedPosition = new Vector3(1f, 2f, 3f);
            var expectedDuration = 0.2f;

            var gameObject = new GameObject();
            var sut = new MoveAction(gameObject);

            // The elapsed time is the value under test: Duration is the wall clock between the action's
            // construction and CreateEndAction, so there is no transition to wait for.
#pragma warning disable UTF4004
            await Awaitable.WaitForSecondsAsync(expectedDuration);
#pragma warning restore UTF4004
            sut.EndAction(expectedPosition);

            Assert.That(sut.Position, Is.EqualTo(expectedPosition));
            Assert.That(sut.ActionPhase, Is.EqualTo(ParallelActionPhase.End));
            Assert.That(sut.Duration, Is.EqualTo(expectedDuration).Within(0.05f));
        }

        [Test]
        [CreateScene]
        public void CreateEndAction_ReturnsEndActionOfSameActionId()
        {
            var expectedPosition = new Vector3(1f, 2f, 3f);
            var sut = new MoveAction(new GameObject());

            var actual = sut.CreateEndAction(expectedPosition);

            Assert.That(actual.ActionId, Is.EqualTo(sut.ActionId), "ActionId");
            Assert.That(actual.ActionPhase, Is.EqualTo(ParallelActionPhase.End), "ActionPhase");
            Assert.That(actual.Position, Is.EqualTo(expectedPosition), "Position");
        }

        [Test]
        [CreateScene]
        public void CreateEndAction_DoesNotModifyStartAction()
        {
            var sut = new MoveAction(new GameObject());

            sut.CreateEndAction(new Vector3(1f, 2f, 3f));

            Assert.That(sut.ActionPhase, Is.EqualTo(ParallelActionPhase.Start), "ActionPhase");
            Assert.That(sut.Position, Is.EqualTo(Vector3.zero), "Position");
        }

        [Test]
        [CreateScene]
        public void CreateEndAction_WithoutEndPosition_ThrowsInvalidOperationException()
        {
            var sut = new MoveAction(new GameObject());

            Assert.That(() => sut.CreateEndAction(), Throws.TypeOf<InvalidOperationException>());
        }

        [Test]
        [Category("Integration")]
        [LoadScene("../../Scenes/MoveOnFieldTest.unity")]
        [Timeout(10000)]
        [TimeScale(10.0f)]
        [Category("IgnoreCI")]
        public async Task RoundTripTest_ReplayableCharacterMoveToDestination()
        {
            var capsuleResult = await s_finder.FindByNameAsync("Capsule", reachable: false);
            var capsule = capsuleResult.GameObject;

            await Awaitable.NextFrameAsync();

            var expectedPosition = new Vector3(5f, 1.08f, -1f);
            capsule.transform.position = expectedPosition;
            var action = new MoveAction(capsule.gameObject);

            // Serialize start
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await captureController.CaptureActionAsync(action, false);

            // Serialize end
            // The elapsed time is the value under test: Duration is the wall clock between the action's
            // construction and CreateEndAction, so there is no transition to wait for.
#pragma warning disable UTF4004
            await Awaitable.WaitForSecondsAsync(0.2f);
#pragma warning restore UTF4004
            await captureController.CaptureActionAsync(action.CreateEndAction(expectedPosition), false);
            await captureController.StopCaptureAsync();

            // Put another position
            capsule.transform.position = new Vector3(-5f, 1.08f, -1f);

            // Deserialize
            capsule.AddComponent<NavMeshMovementReplayer>();
            var replayConfig = new Config { FilePath = path, LogException = true };
            var replayController = ReplayController.Instance;
            replayController.SetupTools(new Config { TimeoutSeconds = 0.1f });
            await replayController.StartReplayAsync(replayConfig);

            Assert.That(capsule.transform.position, Is.EqualTo(expectedPosition)
                .Using(new Vector3EqualityComparer(0.01f)));
        }
    }
}
