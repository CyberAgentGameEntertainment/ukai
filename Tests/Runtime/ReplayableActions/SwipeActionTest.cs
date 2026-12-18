// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.ReplayableActions.Objects;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Utils;

namespace Ukai.ReplayableActions
{
    [TestFixture]
    public class SwipeActionTest
    {
        private const string ParallelActionTestScenePath = "../../Scenes/ParallelActionTest.unity";

        // The error of Vector2EqualityComparer is relative to the larger magnitude, so an error of 1f, as in the
        // round-trip tests, would accept both the per-axis and the short-side-ratio drop positions.
        private static readonly Vector2EqualityComparer s_dropPositionComparer = new(0.01f);

        [SetUp]
        public void SetUp()
        {
            // The singleton outlives each test, and a replay in an earlier fixture leaves its state there.
            ReplayController.DisposeInstance();
        }

        [Test]
        [CreateScene]
        public void Constructor_PropertiesSets()
        {
            var frameCount = Time.frameCount;
            var unscaledTime = Time.unscaledTime;

            var parentName = "Parent";
            var parent = new GameObject(parentName);

            var swipeTargetName = "Constructor test toggle";
            var swipeTargetPath = $"/{parentName}/{swipeTargetName}";
            var swipeTarget = GameObject.CreatePrimitive(PrimitiveType.Cube);
            swipeTarget.name = swipeTargetName;
            swipeTarget.transform.SetParent(parent.transform);
            swipeTarget.transform.position = Vector3.zero; // decoy

            var beginPosition = new Vector2(-200, -100);
            var endPosition = new Vector2(100, 200);
            var duration = 0.2f;
            var durationFrames = 6;

            var actual = new SwipeAction(swipeTarget, beginPosition, endPosition, duration, durationFrames);

            Assert.That(actual.FrameCount, Is.EqualTo(frameCount));
            Assert.That(actual.UnscaledTime, Is.EqualTo(unscaledTime));
            Assert.That(actual.Screenshot, Is.Null);
            Assert.That(actual.SwipeTarget, Is.TypeOf<ReplayableObject>());
            Assert.That(actual.BeginPosition, Is.EqualTo(beginPosition));
            Assert.That(actual.EndPosition, Is.EqualTo(endPosition));
            Assert.That(actual.Duration, Is.EqualTo(duration));
            Assert.That(actual.DurationFrames, Is.EqualTo(durationFrames));

            var actualObject = (ReplayableObject)actual.SwipeTarget;
            Assert.That(actualObject.Name, Is.EqualTo(swipeTargetName));
            Assert.That(actualObject.Path, Is.EqualTo(swipeTargetPath));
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
            var swipeTarget = result.GameObject;
            var beginPosition = result.RaycastResult.screenPosition;
            var endPosition = new Vector2(400, 300);
            var duration = 0.2f;
            var durationFrames = 6;
            var action = new SwipeAction(swipeTarget, beginPosition, endPosition, duration, durationFrames);

            // Serialize
            await CaptureController.DisposeInstanceAsync();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { FilePath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await captureController.CaptureActionAsync(action, false);
            await captureController.StopCaptureAsync();

            // Deserialize
            ReplayController.DisposeInstance();
            var replayConfig = new Config { FilePath = path, LogException = true };
            var replayController = ReplayController.Instance;
            await replayController.StartReplayAsync(replayConfig);

            var actual = RectTransformUtility.WorldToScreenPoint(null, swipeTarget.transform.position);
            Assert.That(actual, Is.EqualTo(endPosition).Using(new Vector2EqualityComparer(1f)));
        }
    
        [TestCase("", TestName = "{m}(absent)")]
        [TestCase("fixedAspectRatio: false\n", TestName = "{m}(false)")]
        [Category("Acceptance")]
        public void YamlFixedAspectRatioKeyIsAbsentOrFalse_FixedAspectRatioIsFalse(string fixedAspectRatioKey)
        {
            var actual = (SwipeAction)new Config().DeserializeFromString<ReplayableAction>(
                CreateSwipeActionYaml(fixedAspectRatioKey));

            Assert.That(actual.FixedAspectRatio, Is.False);
        }

        [Test]
        public void YamlFixedAspectRatioKeyIsTrue_FixedAspectRatioIsTrue()
        {
            var actual = (SwipeAction)new Config().DeserializeFromString<ReplayableAction>(
                CreateSwipeActionYaml("fixedAspectRatio: true\n"));

            Assert.That(actual.FixedAspectRatio, Is.True);
        }

        // GameView resolution cannot be controlled in a player build. Editor only.
        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene(ParallelActionTestScenePath)]
        public async Task ReplayActionAsync_FixedAspectRatioIsFalse_SwipeTargetIsDroppedAtEndPositionScaledPerAxis()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster
            var swipeTarget = await FindDraggableImageAsync();
            var sut = CreateSwipeAction(fixedAspectRatio: false);

            await sut.ReplayActionAsync(CreateReplayControllerCapturedOn600X480());

            var actual = RectTransformUtility.WorldToScreenPoint(null, swipeTarget.transform.position);
            Assert.That(actual, Is.EqualTo(new Vector2(200f, 75f)).Using(s_dropPositionComparer));
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene(ParallelActionTestScenePath)]
        public async Task
            ReplayActionAsync_FixedAspectRatioIsTrue_SwipeTargetIsDroppedAtEndPositionScaledByShortSideRatio()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster
            var swipeTarget = await FindDraggableImageAsync();
            var sut = CreateSwipeAction(fixedAspectRatio: true);

            await sut.ReplayActionAsync(CreateReplayControllerCapturedOn600X480());

            var actual = RectTransformUtility.WorldToScreenPoint(null, swipeTarget.transform.position);
            Assert.That(actual, Is.EqualTo(new Vector2(183.33f, 75f)).Using(s_dropPositionComparer));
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

        // A duration of 0 makes the drag operator fall back to its default speed.
        private static SwipeAction CreateSwipeAction(bool fixedAspectRatio) => new()
        {
            SwipeTarget = new ReplayableObject(name: "DraggableImage", path: "/Canvas/DraggableImage"),
            BeginPosition = new Vector2(200f, 100f),
            EndPosition = new Vector2(300f, 150f),
            FixedAspectRatio = fixedAspectRatio,
        };

        private static string CreateSwipeActionYaml(string fixedAspectRatioKey) => $@"!SwipeAction
swipeTarget: !ReplayableObject
  name: SwipeTarget
  path: /SwipeTarget
beginPosition: [0, 0]
endPosition: [0, 0]
{fixedAspectRatioKey}notes: null
frameCount: 0
unscaledTime: 0
screenshot: null
duration: 0
durationFrames: 0
";
    }
}
