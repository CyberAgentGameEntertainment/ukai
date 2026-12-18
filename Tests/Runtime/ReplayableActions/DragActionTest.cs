// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

// Test-basis: Packages/jp.co.cyberagent.ukai/Tests/Runtime/ReplayControllerTest.cs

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
using UnityEngine.TestTools;
using UnityEngine.TestTools.Utils;

namespace Ukai.ReplayableActions
{
    [TestFixture]
    public class DragActionTest
    {
        private const string ParallelActionTestScenePath = "../../Scenes/ParallelActionTest.unity";

        // The error of Vector2EqualityComparer is relative to the larger magnitude, so an error of 1f, as in the
        // round-trip tests, would accept both the per-axis and the short-side-ratio drop positions.
        private static readonly Vector2EqualityComparer s_dropPositionComparer = new(0.01f);
        private static readonly Vector2 s_capturedBeginPosition = new(200f, 100f);
        private static readonly Vector2 s_capturedEndPosition = new(300f, 150f);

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
            var captureConfig = new Config { FilePath = path };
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

        [Test]
        [CreateScene]
        public void CreateEndAction_FixedAspectRatioIsFalse_EndActionFixedAspectRatioIsFalse()
        {
            var sut = new DragAction(new GameObject(), Vector2.zero, fixedAspectRatio: false);

            var actual = sut.CreateEndAction(Vector2.zero);

            Assert.That(actual.FixedAspectRatio, Is.False);
        }

        [Test]
        [CreateScene]
        public void CreateEndAction_FixedAspectRatioIsTrue_EndActionFixedAspectRatioIsTrue()
        {
            var sut = new DragAction(new GameObject(), Vector2.zero, fixedAspectRatio: true);

            var actual = sut.CreateEndAction(Vector2.zero);

            Assert.That(actual.FixedAspectRatio, Is.True);
        }

        [TestCase("", TestName = "{m}(absent)")]
        [TestCase("fixedAspectRatio: false\n", TestName = "{m}(false)")]
        [Category("Acceptance")]
        public void YamlFixedAspectRatioKeyIsAbsentOrFalse_FixedAspectRatioIsFalse(string fixedAspectRatioKey)
        {
            var config = new Config();

            var actualStart = (DragAction)config.DeserializeFromString<ReplayableAction>(
                CreateDragActionYaml("start", fixedAspectRatioKey));
            var actualEnd = (DragAction)config.DeserializeFromString<ReplayableAction>(
                CreateDragActionYaml("end", fixedAspectRatioKey));

            Assert.That(actualStart.FixedAspectRatio, Is.False, "Start entry");
            Assert.That(actualEnd.FixedAspectRatio, Is.False, "End entry");
        }

        [Test]
        public void YamlFixedAspectRatioKeyIsTrue_FixedAspectRatioIsTrue()
        {
            var config = new Config();

            var actualStart = (DragAction)config.DeserializeFromString<ReplayableAction>(
                CreateDragActionYaml("start", "fixedAspectRatio: true\n"));
            var actualEnd = (DragAction)config.DeserializeFromString<ReplayableAction>(
                CreateDragActionYaml("end", "fixedAspectRatio: true\n"));

            Assert.That(actualStart.FixedAspectRatio, Is.True, "Start entry");
            Assert.That(actualEnd.FixedAspectRatio, Is.True, "End entry");
        }

        // GameView resolution cannot be controlled in a player build. Editor only.
        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene(ParallelActionTestScenePath)]
        public async Task ReplayActionAsync_FixedAspectRatioIsFalse_DragTargetIsDroppedAtEndPositionScaledPerAxis()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster
            var dragTarget = await FindDraggableImageAsync();
            var sut = CreateDragAction(fixedAspectRatio: false, endEntryFixedAspectRatio: false);

            await sut.ReplayActionAsync(CreateReplayControllerCapturedOn600X480());

            var actual = RectTransformUtility.WorldToScreenPoint(null, dragTarget.transform.position);
            Assert.That(actual, Is.EqualTo(new Vector2(200f, 75f)).Using(s_dropPositionComparer));
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene(ParallelActionTestScenePath)]
        public async Task
            ReplayActionAsync_FixedAspectRatioIsTrue_DragTargetIsDroppedAtEndPositionScaledByShortSideRatio()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster
            var dragTarget = await FindDraggableImageAsync();
            var sut = CreateDragAction(fixedAspectRatio: true, endEntryFixedAspectRatio: true);

            await sut.ReplayActionAsync(CreateReplayControllerCapturedOn600X480());

            var actual = RectTransformUtility.WorldToScreenPoint(null, dragTarget.transform.position);
            Assert.That(actual, Is.EqualTo(new Vector2(183.33f, 75f)).Using(s_dropPositionComparer));
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [Category("IgnoreCI")]
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene(ParallelActionTestScenePath)]
        [TimeScale(4.0f)]
        public async Task ReplayActionAsync_ScreenSizeDiffersFromCapture_DragLastsEndEntryDuration()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster
            var spyDrag = (await FindDraggableImageAsync()).GetComponent<SpyDrag>();
            var sut = CreateDragAction(fixedAspectRatio: false, endEntryFixedAspectRatio: false,
                endEntryDuration: 2.0f);

            await sut.ReplayActionAsync(CreateReplayControllerCapturedOn600X480());

            var actual = (spyDrag.DragEndTime - spyDrag.DragStartTime) * Time.timeScale;
            Assert.That(actual, Is.EqualTo(2.0f).Within(0.5f));
        }

        [Test]
        [Category("Integration")]
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene(ParallelActionTestScenePath)]
        public async Task ReplayActionAsync_FixedAspectRatioIsFalse_EndEntryFixedAspectRatioDoesNotAffectDropPosition(
            [Values] bool endEntryFixedAspectRatio)
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster
            var dragTarget = await FindDraggableImageAsync();
            var sut = CreateDragAction(fixedAspectRatio: false, endEntryFixedAspectRatio);

            await sut.ReplayActionAsync(CreateReplayControllerCapturedOn600X480());

            var actual = RectTransformUtility.WorldToScreenPoint(null, dragTarget.transform.position);
            Assert.That(actual, Is.EqualTo(new Vector2(200f, 75f)).Using(s_dropPositionComparer));
        }

        [Test]
        [Category("Integration")]
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene(ParallelActionTestScenePath)]
        public async Task ReplayActionAsync_FixedAspectRatioIsTrue_EndEntryFixedAspectRatioDoesNotAffectDropPosition(
            [Values] bool endEntryFixedAspectRatio)
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster
            var dragTarget = await FindDraggableImageAsync();
            var sut = CreateDragAction(fixedAspectRatio: true, endEntryFixedAspectRatio);

            await sut.ReplayActionAsync(CreateReplayControllerCapturedOn600X480());

            var actual = RectTransformUtility.WorldToScreenPoint(null, dragTarget.transform.position);
            Assert.That(actual, Is.EqualTo(new Vector2(183.33f, 75f)).Using(s_dropPositionComparer));
        }

        [Test]
        [Category("Integration")]
        [Category("IgnoreCI")]
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene(ParallelActionTestScenePath)]
        [TimeScale(4.0f)]
        public async Task
            ReplayActionAsync_ScreenSizeDiffersFromCapture_InputsOtherThanEndEntryDurationDoNotAffectDragDuration(
                [Values] bool startEntryFixedAspectRatio, [Values] bool endEntryFixedAspectRatio)
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster
            var spyDrag = (await FindDraggableImageAsync()).GetComponent<SpyDrag>();
            var sut = CreateDragAction(startEntryFixedAspectRatio, endEntryFixedAspectRatio, endEntryDuration: 2.0f);

            await sut.ReplayActionAsync(CreateReplayControllerCapturedOn600X480());

            var actual = (spyDrag.DragEndTime - spyDrag.DragStartTime) * Time.timeScale;
            Assert.That(actual, Is.EqualTo(2.0f).Within(0.5f));
        }

        private static async Task<GameObject> FindDraggableImageAsync()
        {
            var result = await new GameObjectFinder(0.1D).FindByNameAsync("DraggableImage", reachable: false);
            return result.GameObject;
        }

        // The ratios are fixed when InitialCondition is set, so call it after the GameView resolution is applied.
        private static ReplayController CreateReplayControllerCapturedOn600X480()
        {
            var controller = ReplayController.Instance;
            controller.SetupTools(new Config { LogException = true });
            controller.InitialCondition = new InitializeAction { ScreenWidth = 600, ScreenHeight = 480 };
            return controller;
        }

        // An End entry duration of 0 makes the drag operator fall back to its default speed.
        private static DragAction CreateDragAction(bool fixedAspectRatio, bool endEntryFixedAspectRatio,
            float endEntryDuration = 0f)
        {
            var startAction = new DragAction
            {
                DragTarget = new ReplayableObject(name: "DraggableImage", path: "/Canvas/DraggableImage"),
                BeginPosition = s_capturedBeginPosition,
                FixedAspectRatio = fixedAspectRatio,
            };
            var endAction = startAction.CreateEndAction(s_capturedEndPosition);
            endAction.FixedAspectRatio = endEntryFixedAspectRatio;
            endAction.Duration = endEntryDuration;
            startAction.PairedAction = endAction;
            return startAction;
        }

        private static string CreateDragActionYaml(string actionPhase, string fixedAspectRatioKey) => $@"!DragAction
dragTarget: !ReplayableObject
  name: DragTarget
  path: /DragTarget
beginPosition: [0, 0]
endPosition: [0, 0]
{fixedAspectRatioKey}notes: null
frameCount: 0
unscaledTime: 0
screenshot: null
actionId: 0
actionPhase: {actionPhase}
duration: 0
";
    }
}
