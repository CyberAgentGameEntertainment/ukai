// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.ReplayableActions.Objects;
using Ukai.ReplayableActions.Utils;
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
        [Test]
        [CreateScene]
        public void Constructor_PropertiesSets()
        {
            ParallelActionHelper.ResetActionId();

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
        public async Task EndAction_WithNote_ModProperties()
        {
            var expectedPosition = new Vector2(100, 200);
            var expectedNotes = "notes in the end action";
            var expectedDuration = 0.2f;

            var gameObject = new GameObject();
            var beginPosition = new Vector2(-200, -100);
            var sut = new DragAction(gameObject, beginPosition, "notes");

            // The elapsed time is the value under test: Duration is the wall clock between the action's
            // construction and EndAction, so there is no transition to wait for.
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
        public async Task EndAction_WithoutNote_ModProperties()
        {
            var expectedPosition = new Vector2(100, 200);
            var expectedNotes = "notes in the start action";
            var expectedDuration = 0.2f;

            var gameObject = new GameObject();
            var beginPosition = new Vector2(-200, -100);
            var sut = new DragAction(gameObject, beginPosition, expectedNotes);

            // The elapsed time is the value under test: Duration is the wall clock between the action's
            // construction and EndAction, so there is no transition to wait for.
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
        [Category("Acceptance")]
        public async Task CreateCancelAction_AfterFramesAdvanced_ReturnsCancelActionOfSameActionIdAtCurrentFrame()
        {
            var sut = new DragAction(new GameObject(), new Vector2(-200, -100), "notes");
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();

            var actual = sut.CreateCancelAction();

            Assert.That(actual, Is.TypeOf<DragAction>());
            var actualDrag = (DragAction)actual;
            Assert.That(actualDrag.ActionId, Is.EqualTo(sut.ActionId), "ActionId");
            Assert.That(actualDrag.ActionPhase, Is.EqualTo(ParallelActionPhase.Cancel), "ActionPhase");
            Assert.That(actualDrag.FrameCount, Is.EqualTo(Time.frameCount), "FrameCount");
            Assert.That(actualDrag.UnscaledTime, Is.EqualTo(Time.unscaledTime), "UnscaledTime");
            Assert.That(actualDrag.DragTarget, Is.EqualTo(sut.DragTarget), "DragTarget");
            Assert.That(actualDrag.BeginPosition, Is.EqualTo(sut.BeginPosition), "BeginPosition");
            Assert.That(actualDrag.Notes, Is.EqualTo(sut.Notes), "Notes");
        }

        [Test]
        [CreateScene]
        [Category("Acceptance")]
        public async Task CreateCancelAction_AfterFramesAdvanced_DoesNotModifyStartAction()
        {
            var sut = new DragAction(new GameObject(), new Vector2(-200, -100), "notes");
            var expectedFrameCount = sut.FrameCount;
            var expectedUnscaledTime = sut.UnscaledTime;
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();

            sut.CreateCancelAction();

            Assert.That(sut.ActionPhase, Is.EqualTo(ParallelActionPhase.Start), "ActionPhase");
            Assert.That(sut.FrameCount, Is.EqualTo(expectedFrameCount), "FrameCount");
            Assert.That(sut.UnscaledTime, Is.EqualTo(expectedUnscaledTime), "UnscaledTime");
            Assert.That(sut.Notes, Is.EqualTo("notes"), "Notes");
        }

        [Test]
        [Category("Integration")]
        [GameViewResolution(GameViewResolution.VGA)]
        [LoadScene("../../Scenes/DragTest.unity")]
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
            // construction and EndAction, so there is no transition to wait for.
#pragma warning disable UTF4004
            await Awaitable.WaitForSecondsAsync(duration);
#pragma warning restore UTF4004
            action.EndAction(endPosition);
            await captureController.CaptureActionAsync(action, false);
            await captureController.StopCaptureAsync();

            // Deserialize
            ReplayController.DisposeInstance();
            var replayConfig = new Config { FilePath = path, LogException = true };
            var replayController = ReplayController.Instance;
            await replayController.StartReplayAsync(replayConfig);

            var actual = RectTransformUtility.WorldToScreenPoint(null, dragTarget.transform.position);
            Assert.That(actual, Is.EqualTo(endPosition).Using(new Vector2EqualityComparer(1f)));
        }
    }
}
