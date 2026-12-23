// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

// Test-basis: docs/design/Design/Replay_ja.md

#nullable enable

using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.ReplayableActions.Objects;
using Ukai.TestDoubles;
using Ukai.TestUtils;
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

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [Category("IgnoreCI")]
        [LoadScene(ParallelActionTestScenePath)]
        [TimeScale(1.0f)]
        [Timeout(10000)]
        public async Task ReplayActionAsync_InFastReplayRange_SwipesAtCapturedSpeedMultipliedByFastReplayTimeScale(
            [Values(50, 100)] int percent)
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster
            var swipeTarget = await FindDraggableImageAsync();
            var config = CaptureDataUtil.CreateReplayConfig(CreateSwipeEntries(2), fastReplayTimeScale: 2,
                fastReplayPercent: percent);

            await ReplayController.Instance.StartReplayAsync(config);

            var actual = swipeTarget.GetComponent<SpyDrag>().DragDurations.First();
            Assert.That(actual, Is.EqualTo(0.15f).Within(0.06f));
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [Category("IgnoreCI")]
        [LoadScene(ParallelActionTestScenePath)]
        [TimeScale(1.0f)]
        [Timeout(10000)]
        public async Task ReplayActionAsync_FastReplayIsOff_SwipesAtCapturedSpeed(
            [Values(0f, 0.5f, 1f, 2f)] float timeScale)
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster
            var swipeTarget = await FindDraggableImageAsync();
            Time.timeScale = timeScale;
            var config = CaptureDataUtil.CreateReplayConfig(CreateSwipeEntries(1), fastReplayTimeScale: 2,
                fastReplayPercent: 100);
            config.FastReplay = false;

            await ReplayController.Instance.StartReplayAsync(config);

            var actual = swipeTarget.GetComponent<SpyDrag>().DragDurations.First();
            Assert.That(actual, Is.EqualTo(0.3f).Within(0.06f));
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [Category("IgnoreCI")]
        [LoadScene(ParallelActionTestScenePath)]
        [TimeScale(1.0f)]
        [Timeout(10000)]
        public async Task ReplayActionAsync_UseTimeScaleIsFalse_SwipesAtCapturedSpeed(
            [Values(0f, 0.5f, 1f, 2f)] float timeScale)
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster
            var swipeTarget = await FindDraggableImageAsync();
            Time.timeScale = timeScale;
            var config = CaptureDataUtil.CreateReplayConfig(CreateSwipeEntries(1), fastReplayTimeScale: 2,
                fastReplayPercent: 100);
            config.UseTimeScale = false;

            await ReplayController.Instance.StartReplayAsync(config);

            var actual = swipeTarget.GetComponent<SpyDrag>().DragDurations.First();
            Assert.That(actual, Is.EqualTo(0.3f).Within(0.06f));
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [Category("IgnoreCI")]
        [LoadScene(ParallelActionTestScenePath)]
        [TimeScale(1.0f)]
        [Timeout(10000)]
        public async Task ReplayActionAsync_AfterFastReplayRange_SwipesAtCapturedSpeed(
            [Values(0, 50)] int percent)
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster
            var swipeTarget = await FindDraggableImageAsync();
            var config = CaptureDataUtil.CreateReplayConfig(CreateSwipeEntries(2), fastReplayTimeScale: 2,
                fastReplayPercent: percent);

            await ReplayController.Instance.StartReplayAsync(config);

            var actual = swipeTarget.GetComponent<SpyDrag>().DragDurations.Last();
            Assert.That(actual, Is.EqualTo(0.3f).Within(0.06f));
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [LoadScene(ParallelActionTestScenePath)]
        [TimeScale(0f)]
        [Timeout(10000)]
        public async Task ReplayActionAsync_TimeScaleIsZero_SwipeCompletesAtDropPosition()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster
            var swipeTarget = await FindDraggableImageAsync();
            var config = CaptureDataUtil.CreateReplayConfig(CreateSwipeEntries(1), fastReplayTimeScale: 1,
                fastReplayPercent: 0);
            config.FastReplay = false;

            await ReplayController.Instance.StartReplayAsync(config);

            var actual = RectTransformUtility.WorldToScreenPoint(null, swipeTarget.transform.position);
            Assert.That(actual, Is.EqualTo(new Vector2(300f, 100f)).Using(s_dropPositionComparer));
        }

        [Test]
        [Category("Integration")]
        [Category("IgnoreCI")]
        [LoadScene(ParallelActionTestScenePath)]
        [TimeScale(1.0f)]
        [Timeout(10000)]
        public async Task ReplayActionAsync_InFastReplayRangeAndDurationIsZero_SwipesAtOperatorDefaultSpeed()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster
            var swipeTarget = await FindDraggableImageAsync();
            var config = CaptureDataUtil.CreateReplayConfig(CreateSwipeEntries(1, duration: 0f), fastReplayTimeScale: 2,
                fastReplayPercent: 100);

            await ReplayController.Instance.StartReplayAsync(config);

            // 200 px at the default 1200 px/s
            var actual = swipeTarget.GetComponent<SpyDrag>().DragDurations.Single();
            Assert.That(actual, Is.EqualTo(200f / 1200f).Within(0.08f));
        }

        [Test]
        [Category("Integration")]
        [Category("IgnoreCI")]
        [LoadScene(ParallelActionTestScenePath)]
        [TimeScale(1.0f)]
        [Timeout(10000)]
        public async Task ReplayActionAsync_FastReplayIsOff_InputsOtherThanDistanceAndDurationDoNotAffectSwipeSpeed(
            [Values] bool useTimeScale, [Values(0, 100)] int percent,
            [Values] bool fixedAspectRatio)
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster
            var swipeTarget = await FindDraggableImageAsync();
            var config = CaptureDataUtil.CreateReplayConfig(CreateSwipeEntries(1, fixedAspectRatio: fixedAspectRatio),
                fastReplayTimeScale: 2,
                fastReplayPercent: percent);
            config.FastReplay = false;
            config.UseTimeScale = useTimeScale;

            await ReplayController.Instance.StartReplayAsync(config);

            var actual = swipeTarget.GetComponent<SpyDrag>().DragDurations.First();
            Assert.That(actual, Is.EqualTo(0.3f).Within(0.06f));
        }

        [Test]
        [Category("Integration")]
        [Category("IgnoreCI")]
        [LoadScene(ParallelActionTestScenePath)]
        [TimeScale(1.0f)]
        [Timeout(10000)]
        public async Task ReplayActionAsync_UseTimeScaleIsFalse_InputsOtherThanDistanceAndDurationDoNotAffectSwipeSpeed(
            [Values(0, 100)] int percent, [Values] bool fixedAspectRatio)
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster
            var swipeTarget = await FindDraggableImageAsync();
            var config = CaptureDataUtil.CreateReplayConfig(CreateSwipeEntries(1, fixedAspectRatio: fixedAspectRatio),
                fastReplayTimeScale: 2,
                fastReplayPercent: percent);
            config.UseTimeScale = false;

            await ReplayController.Instance.StartReplayAsync(config);

            var actual = swipeTarget.GetComponent<SpyDrag>().DragDurations.First();
            Assert.That(actual, Is.EqualTo(0.3f).Within(0.06f));
        }

        [Test]
        [Category("Integration")]
        [Category("IgnoreCI")]
        [LoadScene(ParallelActionTestScenePath)]
        [TimeScale(1.0f)]
        [Timeout(10000)]
        public async Task
            ReplayActionAsync_AfterFastReplayRange_InputsOtherThanDistanceAndDurationDoNotAffectSwipeSpeed(
                [Values] bool fixedAspectRatio)
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster
            var swipeTarget = await FindDraggableImageAsync();
            var config = CaptureDataUtil.CreateReplayConfig(CreateSwipeEntries(2, fixedAspectRatio: fixedAspectRatio),
                fastReplayTimeScale: 2,
                fastReplayPercent: 50);

            await ReplayController.Instance.StartReplayAsync(config);

            var actual = swipeTarget.GetComponent<SpyDrag>().DragDurations.Last();
            Assert.That(actual, Is.EqualTo(0.3f).Within(0.06f));
        }

        [Test]
        [Category("Integration")]
        [Category("IgnoreCI")]
        [LoadScene(ParallelActionTestScenePath)]
        [TimeScale(1.0f)]
        [Timeout(10000)]
        public async Task ReplayActionAsync_InFastReplayRange_FixedAspectRatioDoesNotAffectSwipeSpeed(
            [Values] bool fixedAspectRatio)
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster
            var swipeTarget = await FindDraggableImageAsync();
            var config = CaptureDataUtil.CreateReplayConfig(CreateSwipeEntries(1, fixedAspectRatio: fixedAspectRatio),
                fastReplayTimeScale: 2,
                fastReplayPercent: 100);

            await ReplayController.Instance.StartReplayAsync(config);

            var actual = swipeTarget.GetComponent<SpyDrag>().DragDurations.First();
            Assert.That(actual, Is.EqualTo(0.15f).Within(0.06f));
        }

        [Test]
        [Category("Integration")]
        [LoadScene(ParallelActionTestScenePath)]
        [TimeScale(0f)]
        [Timeout(10000)]
        public async Task ReplayActionAsync_TimeScaleIsZero_DurationAndFixedAspectRatioDoNotAffectCompletion(
            [Values(0f, 0.3f)] float duration, [Values] bool fixedAspectRatio)
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster
            var swipeTarget = await FindDraggableImageAsync();
            var entries = CreateSwipeEntries(1, duration, fixedAspectRatio);
            var config = CaptureDataUtil.CreateReplayConfig(entries, fastReplayTimeScale: 1, fastReplayPercent: 0);
            config.FastReplay = false;

            await ReplayController.Instance.StartReplayAsync(config);

            var actual = RectTransformUtility.WorldToScreenPoint(null, swipeTarget.transform.position);
            Assert.That(actual, Is.EqualTo(new Vector2(300f, 100f)).Using(s_dropPositionComparer));
        }

        [Test]
        [Category("Integration")]
        [Category("IgnoreCI")]
        [LoadScene(ParallelActionTestScenePath)]
        [TimeScale(1.0f)]
        [Timeout(10000)]
        public async Task ReplayActionAsync_CapturedSpeedIsUnderOnePixelPerSecond_SwipesAtOnePixelPerSecond()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster
            var swipeTarget = await FindDraggableImageAsync();
            var entries = CreateSwipeEntries(1, duration: 1f, distance: 0.5f);
            var config = CaptureDataUtil.CreateReplayConfig(entries, fastReplayTimeScale: 1, fastReplayPercent: 0);

            await ReplayController.Instance.StartReplayAsync(config);

            // Loose against frame hitches: it only has to tell the default speed apart
            var actual = swipeTarget.GetComponent<SpyDrag>().DragDurations.Single();
            Assert.That(actual, Is.EqualTo(0.5f).Within(0.25f));
        }

        private static ReplayableAction[] CreateSwipeEntries(int count, float duration = 0.3f,
            bool fixedAspectRatio = false, float distance = 200f) => Enumerable.Repeat<ReplayableAction>(new SwipeAction
        {
            SwipeTarget = new ReplayableObject(name: "DraggableImage", path: "/Canvas/DraggableImage"),
            BeginPosition = new Vector2(100f, 100f),
            EndPosition = new Vector2(100f + distance, 100f),
            Duration = duration,
            FixedAspectRatio = fixedAspectRatio,
        }, count).ToArray();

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
