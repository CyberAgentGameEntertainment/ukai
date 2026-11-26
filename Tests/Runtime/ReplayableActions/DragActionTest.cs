// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.ReplayableActions.Objects;
using Ukai.TestDoubles;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using UnityEngine;
using UnityEngine.TestTools.Utils;

namespace Ukai.ReplayableActions
{
    [TestFixture]
    public class DragActionTest
    {
        [SetUp]
        public void SetUp()
        {
            // The singleton outlives each test: an earlier fixture's replay leaves its ActionSequenceWindow
            // there, and OnError would pause on that window, whose UI the scene unload destroyed.
            ReplayController.DisposeInstance();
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

            var dragTargetName = "Constructor test toggle";
            var dragTargetPath = $"/{parentName}/{dragTargetName}";
            var dragTarget = GameObject.CreatePrimitive(PrimitiveType.Cube);
            dragTarget.name = dragTargetName;
            dragTarget.transform.SetParent(parent.transform);
            dragTarget.transform.position = Vector3.zero; // decoy

            var beginPosition = new Vector2(-200, -100);
            var actual = new DragAction(dragTarget, beginPosition);

            Assert.That(actual.FrameCount, Is.EqualTo(frameCount));
            Assert.That(actual.UnscaledTime, Is.EqualTo(unscaledTime));
            Assert.That(actual.Screenshot, Is.Null);
            Assert.That(actual.DragTarget, Is.TypeOf<ReplayableObject>());
            Assert.That(actual.BeginPosition, Is.EqualTo(beginPosition));

            Assert.That(actual.EndPosition, Is.EqualTo(default(Vector2)));
            Assert.That(actual.ActionId, Is.EqualTo(0));
            Assert.That(actual.ActionPhase, Is.EqualTo(ParallelActionPhase.Start));
            Assert.That(actual.Duration, Is.EqualTo(0f));

            var actualObject = (ReplayableObject)actual.DragTarget;
            Assert.That(actualObject.Name, Is.EqualTo(dragTargetName));
            Assert.That(actualObject.Path, Is.EqualTo(dragTargetPath));
        }

        [Test]
        [CreateScene]
        [Category("IgnoreCI")]
        [Obsolete]
        public async Task EndAction_WithNote_ModProperties()
        {
            var expectedPosition = new Vector2(100, 200);
            var expectedNotes = "notes in the end action";
            var expectedDuration = 0.2f;

            var gameObject = new GameObject();
            var beginPosition = new Vector2(-200, -100);
            var sut = new DragAction(gameObject, beginPosition, "notes");

            // The elapsed time is the value under test: Duration is the wall clock between the action's
            // construction and CreateEndAction, so there is no transition to wait for.
#pragma warning disable UTF4004
            await Awaitable.WaitForSecondsAsync(expectedDuration);
#pragma warning restore UTF4004
            sut.EndAction(expectedPosition, expectedNotes);

            Assert.That(sut.EndPosition, Is.EqualTo(expectedPosition));
            Assert.That(sut.Notes, Is.EqualTo(expectedNotes));
            Assert.That(sut.ActionPhase, Is.EqualTo(ParallelActionPhase.End));
            Assert.That(sut.Duration, Is.EqualTo(expectedDuration).Within(0.05f));
        }

        [Test]
        [CreateScene]
        [Category("IgnoreCI")]
        [Obsolete]
        public async Task EndAction_WithoutNote_ModProperties()
        {
            var expectedPosition = new Vector2(100, 200);
            var expectedNotes = "notes in the start action";
            var expectedDuration = 0.2f;

            var gameObject = new GameObject();
            var beginPosition = new Vector2(-200, -100);
            var sut = new DragAction(gameObject, beginPosition, expectedNotes);

            // The elapsed time is the value under test: Duration is the wall clock between the action's
            // construction and CreateEndAction, so there is no transition to wait for.
#pragma warning disable UTF4004
            await Awaitable.WaitForSecondsAsync(expectedDuration);
#pragma warning restore UTF4004
            sut.EndAction(expectedPosition); // without note

            Assert.That(sut.EndPosition, Is.EqualTo(expectedPosition));
            Assert.That(sut.Notes, Is.EqualTo(expectedNotes));
            Assert.That(sut.ActionPhase, Is.EqualTo(ParallelActionPhase.End));
            Assert.That(sut.Duration, Is.EqualTo(expectedDuration).Within(0.05f));
        }

        [Test]
        [CreateScene]
        public void CreateEndAction_ReturnsEndActionOfSameActionId()
        {
            var expectedPosition = new Vector2(100, 200);
            var sut = new DragAction(new GameObject(), new Vector2(-200, -100));

            var actual = sut.CreateEndAction(expectedPosition);

            Assert.That(actual.ActionId, Is.EqualTo(sut.ActionId), "ActionId");
            Assert.That(actual.ActionPhase, Is.EqualTo(ParallelActionPhase.End), "ActionPhase");
            Assert.That(actual.EndPosition, Is.EqualTo(expectedPosition), "EndPosition");
        }

        [Test]
        [CreateScene]
        public void CreateEndAction_DoesNotModifyStartAction()
        {
            var sut = new DragAction(new GameObject(), new Vector2(-200, -100));

            sut.CreateEndAction(new Vector2(100, 200));

            Assert.That(sut.ActionPhase, Is.EqualTo(ParallelActionPhase.Start), "ActionPhase");
            Assert.That(sut.EndPosition, Is.EqualTo(default(Vector2)), "EndPosition");
        }

        [Test]
        [CreateScene]
        public void CreateEndAction_WithoutEndPosition_ThrowsInvalidOperationException()
        {
            var sut = new DragAction(new GameObject(), new Vector2(-200, -100));

            Assert.That(() => sut.CreateEndAction(), Throws.TypeOf<InvalidOperationException>());
        }

        [Test]
        [Category("Integration")]
        [GameViewResolution(GameViewResolution.VGA)]
        [LoadScene("../../Scenes/DragTest.unity")]
        [TimeScale(10.0f)]
        public async Task RoundTripTest_ReproduceOperation()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster

            var finder = new GameObjectFinder(0.1D);
            var result = await finder.FindByNameAsync("Image");
            var dragTarget = result.GameObject;
            var beginPosition = result.RaycastResult.screenPosition;
            var action = new DragAction(dragTarget, beginPosition);
            var endPosition = new Vector2(400, 300);
            var duration = 0.2f;

            // Serialize strat
            await CaptureController.DisposeInstanceAsync();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await captureController.CaptureActionAsync(action, false);

            // Serialize end
            // The elapsed time is the value under test: Duration is the wall clock between the action's
            // construction and CreateEndAction, so there is no transition to wait for.
#pragma warning disable UTF4004
            await Awaitable.WaitForSecondsAsync(duration);
#pragma warning restore UTF4004
            await captureController.CaptureActionAsync(action.CreateEndAction(endPosition), false);
            await captureController.StopCaptureAsync();

            // Deserialize
            ReplayController.DisposeInstance();
            var replayConfig = new Config { FilePath = path, LogException = true };
            var replayController = ReplayController.Instance;
            await replayController.StartReplayAsync(replayConfig);

            var actual = RectTransformUtility.WorldToScreenPoint(null, dragTarget.transform.position);
            Assert.That(actual, Is.EqualTo(endPosition).Using(new Vector2EqualityComparer(1f)));
        }

        [Test]
        [CreateScene]
        public async Task ReplayActionAsync_DragTargetNotFound_ReportsTimeoutWithoutThrowing()
        {
            var sut = new DragAction
            {
                DragTarget = new ReplayableObject(name: "NotExistDragTarget", path: "/NotExistDragTarget"),
            };
            sut.PairedAction = sut.CreateEndAction(Vector2.zero);
            var spyLogger = new SpyLogger();
            var controller = ReplayController.Instance;
            controller.SetupTools(new Config { TimeoutSeconds = 0.1f, Logger = spyLogger });

            await sut.ReplayActionAsync(controller);

            Assert.That(spyLogger.Logs.Select(x => x.Message), Has.Some.Contains("is not found"));
        }
    }
}
