// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

// Test-basis: docs/design/IntegrationGuide/DataFormat_ja.md
// Test-basis: docs/design/Design/Replay_ja.md
// Test-basis: docs/design/UserGuide/UsersGuideTemplate_ja.md

#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Ukai.ReplayableActions;
using Ukai.TestDoubles;
using Ukai.TestUtils;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using TestHelper.UI.GameObjectMatchers;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Utils;

namespace Ukai
{
    [TestFixture]
    public class ReplayControllerTest
    {
        private static readonly GameObjectFinder s_finder = new();
        private const string TestScene = "../Scenes/ButtonTest.unity";

        // Load ParallelAction fixtures as TextAssets rather than project-relative file paths so they
        // are bundled into player builds (test-helper copies [LoadAsset] targets into a temporary
        // Resources folder). A plain path resolves against the working directory, which does not
        // exist in a standalone player and throws DirectoryNotFoundException.
        [LoadAsset("Packages/jp.co.cyberagent.ukai/Tests/TestData/ParallelActionTest.yaml")]
        private TextAsset _parallelActionTest = null!;

        [LoadAsset("Packages/jp.co.cyberagent.ukai/Tests/TestData/ParallelActionTestCancel.yaml")]
        private TextAsset _parallelActionTestCancel = null!;

        [LoadAsset("Packages/jp.co.cyberagent.ukai/Tests/TestData/ParallelActionTestInvalidNoEnd.yaml")]
        private TextAsset _parallelActionTestInvalidNoEnd = null!;

        [LoadAsset("Packages/jp.co.cyberagent.ukai/Tests/TestData/ParallelActionTestInvalidNoStart.yaml")]
        private TextAsset _parallelActionTestInvalidNoStart = null!;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            LoadAssetAttribute.LoadAssets(this);
        }

        // ReplayController reads from Config.FilePath, but in a player build the loaded fixture is an
        // in-memory TextAsset with no backing file. Materialize it to a temporary file so the
        // existing path-based flow works unchanged in both Editor and player.
        private static string Materialize(TextAsset fixture)
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            File.WriteAllText(path, fixture.text);
            return path;
        }

        private static Config CreateConfig()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            File.WriteAllText(path, @"---
!NoteAction
notes: foo
frameCount: 30
unscaledTime: 1.0
screenshot: null
---
!NoteAction
notes: bar
frameCount: 60
unscaledTime: 2.0
screenshot: null
");
            return new Config { FilePath = path, Verbose = true, LogException = true };
        }

        [SetUp]
        public async Task SetUp()
        {
            await CaptureController.DisposeInstanceAsync();
            ReplayController.DisposeInstance();
        }

        [Test]
        public void Instance_ShouldReturnSingletonInstance()
        {
            var instance1 = ReplayController.Instance;
            var instance2 = ReplayController.Instance;
            Assert.That(instance1, Is.SameAs(instance2));
        }

        [Test]
        public void Constructor_StateIsStopped()
        {
            var controller = ReplayController.Instance;
            Assert.That(controller.State, Is.EqualTo(ReplayState.Stopped));
        }

        [Test]
        public void IsReplaying_InitiallyFalse()
        {
            var controller = ReplayController.Instance;
            Assert.That(controller.IsReplaying, Is.False);
        }

        [Test]
        // GameView resolution cannot be controlled in a player build, so the scaling uses the
        // actual player resolution and the expected value no longer holds. Editor only.
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        public async Task GetScaledScreenPosition_VGAtoWQVGA()
        {
            await UniTask.NextFrame();

            var sut = ReplayController.Instance;
            sut.InitialCondition = new InitializeAction
                { ScreenWidth = 600, ScreenHeight = 480 }; // longRatio=0.667 x shortRatio=0.5

            var actual = sut.GetScaledScreenPosition(new Vector2(200f, 100f));
            Assert.That(actual, Is.EqualTo(new Vector2(133.33f, 50.0f))
                .Using(new Vector2EqualityComparer(0.1f)));
        }

        [Test]
        // GameView resolution cannot be controlled in a player build, so the scaling uses the
        // actual player resolution and the expected value no longer holds. Editor only.
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        public async Task GetScaledScreenPosition_PortraitCaptureToLandscapeReplay()
        {
            await UniTask.NextFrame();

            var sut = ReplayController.Instance;
            sut.InitialCondition = new InitializeAction
                { ScreenWidth = 480, ScreenHeight = 600 }; // portrait capture: longSide=600, shortSide=480

            var actual = sut.GetScaledScreenPosition(new Vector2(200f, 100f));
            Assert.That(actual, Is.EqualTo(new Vector2(133.33f, 50.0f))
                .Using(new Vector2EqualityComparer(0.1f)));
        }

        [Test]
        // GameView resolution cannot be controlled in a player build, so the scaling uses the
        // actual player resolution and the expected value no longer holds. Editor only.
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        public async Task GetScaledScreenPosition_SquareCaptureToLandscapeReplay()
        {
            await UniTask.NextFrame();

            var sut = ReplayController.Instance;
            sut.InitialCondition = new InitializeAction
                { ScreenWidth = 400, ScreenHeight = 400 }; // square capture: longSide=shortSide=400

            var actual = sut.GetScaledScreenPosition(new Vector2(200f, 100f));
            Assert.That(actual, Is.EqualTo(new Vector2(200f, 60.0f))
                .Using(new Vector2EqualityComparer(0.1f)));
        }

        [Test]
        // GameView resolution cannot be controlled in a player build, so the scaling uses the
        // actual player resolution and the expected value no longer holds. Editor only.
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [GameViewResolution(400, 400)]
        public async Task GetScaledScreenPosition_LandscapeCaptureToSquareReplay()
        {
            await UniTask.NextFrame();

            var sut = ReplayController.Instance;
            sut.InitialCondition = new InitializeAction
                { ScreenWidth = 400, ScreenHeight = 240 }; // WQVGA capture: longSide=400, shortSide=240

            var actual = sut.GetScaledScreenPosition(new Vector2(200f, 100f));
            Assert.That(actual, Is.EqualTo(new Vector2(200f, 100f))
                .Using(new Vector2EqualityComparer(0.1f)));
        }

        private const string YamlWithoutInitializeAction = @"---
!NoteAction
notes: null
frameCount: 0
unscaledTime: 0
screenshot: null
";

        private static string CreateYamlWithInitializeAction(int screenWidth = 0, int screenHeight = 0,
            bool withTimeoutSecondsKey = false)
        {
            var timeoutSecondsKey = withTimeoutSecondsKey ? "timeoutSeconds: 10\n" : "";
            return $@"---
!InitializeAction
schemaVersion: 6
screenWidth: {screenWidth}
screenHeight: {screenHeight}
{timeoutSecondsKey}frameCount: 0
unscaledTime: 0
screenshot: null
";
        }

        private static async Task ReplayAsync(string yaml, Config? config = null)
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(path, yaml);
            config ??= new Config();
            config.FilePath = path;
            config.ShowActionSequenceWindow = false;
            await ReplayController.Instance.StartReplayAsync(config);
        }

        private static async Task ReplayInSequenceAsync(IEnumerable<string> yamls, float timeoutSeconds)
        {
            foreach (var yaml in yamls)
            {
                await ReplayAsync(yaml, new Config { TimeoutSeconds = timeoutSeconds });
            }
        }

        private static async Task<float> MeasureFinderTimeoutAsync()
        {
            var start = Time.realtimeSinceStartup;
            try
            {
                await ReplayController.Instance.Finder.FindByNameAsync("NotExistObject", reachable: false);
                Assert.Fail("Expected TimeoutException was not thrown.");
            }
            catch (TimeoutException)
            {
                // pass
            }

            return Time.realtimeSinceStartup - start;
        }

        [Test]
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        public async Task GetScaledScreenPosition_BeforeAnyReplay_ReturnsCapturedPositionUnchanged()
        {
            await UniTask.NextFrame();

            var sut = ReplayController.Instance;

            var actual = sut.GetScaledScreenPosition(new Vector2(200f, 100f));
            Assert.That(actual, Is.EqualTo(new Vector2(200f, 100f))
                .Using(new Vector2EqualityComparer(0.1f)));
        }

        // GameView resolution cannot be controlled in a player build, so the scaling uses the
        // actual player resolution and the expected value no longer holds. Editor only.
        [TestCase(600, 480, 183.33f, 75f)] // longRatio=0.667 x shortRatio=0.5
        [TestCase(480, 600, 183.33f, 75f)] // portrait capture: longRatio=0.667 x shortRatio=0.5
        [TestCase(400, 400, 260f, 90f)]    // square capture: longRatio=1.0 x shortRatio=0.6
        [Category("Acceptance")]
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        public async Task
            GetScaledScreenEndPositionWithFixedAspectRatio_RatiosSetByInitialCondition_ReturnsScaledEndPosition(
                int captureWidth, int captureHeight, float expectedX, float expectedY)
        {
            await UniTask.NextFrame();

            var sut = ReplayController.Instance;
            sut.InitialCondition = new InitializeAction { ScreenWidth = captureWidth, ScreenHeight = captureHeight };

            var actual = sut.GetScaledScreenEndPositionWithFixedAspectRatio(
                new Vector2(200f, 100f), new Vector2(300f, 150f));
            Assert.That(actual, Is.EqualTo(new Vector2(expectedX, expectedY))
                .Using(new Vector2EqualityComparer(0.1f)));
        }

        // Split from the parameterized test above because the GameView resolution is set per test method.
        [Test]
        [Category("Acceptance")]
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [GameViewResolution(400, 400)]
        public async Task
            GetScaledScreenEndPositionWithFixedAspectRatio_RatiosSetByInitialConditionToSquareReplay_ReturnsScaledEndPosition()
        {
            await UniTask.NextFrame();

            var sut = ReplayController.Instance;
            sut.InitialCondition = new InitializeAction
                { ScreenWidth = 400, ScreenHeight = 240 }; // WQVGA capture: longRatio=1.0, shortRatio=1.667

            var actual = sut.GetScaledScreenEndPositionWithFixedAspectRatio(
                new Vector2(200f, 100f), new Vector2(300f, 150f));
            Assert.That(actual, Is.EqualTo(new Vector2(366.67f, 183.33f))
                .Using(new Vector2EqualityComparer(0.1f)));
        }

        [Test]
        [Category("Acceptance")]
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        public async Task GetScaledScreenEndPositionWithFixedAspectRatio_BeforeAnyReplay_ReturnsCapturedEndPosition()
        {
            await UniTask.NextFrame();

            var sut = ReplayController.Instance;

            var actual = sut.GetScaledScreenEndPositionWithFixedAspectRatio(
                new Vector2(200f, 100f), new Vector2(300f, 150f));
            Assert.That(actual, Is.EqualTo(new Vector2(300f, 150f))
                .Using(new Vector2EqualityComparer(0.1f)));
        }

        [Test]
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        public async Task StartReplayAsync_UnscaledAndDataWithInitializeAction_ScaledByCaptureScreenSize()
        {
            await UniTask.NextFrame();
            var sut = ReplayController.Instance;

            await ReplayAsync(CreateYamlWithInitializeAction(screenWidth: 640, screenHeight: 480));

            var actual = sut.GetScaledScreenPosition(new Vector2(200f, 100f));
            Assert.That(actual, Is.EqualTo(new Vector2(125f, 50f))
                .Using(new Vector2EqualityComparer(0.1f)));
        }

        [Test]
        [Category("Acceptance")]
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        public async Task StartReplayAsync_UnscaledAndDataWithoutInitializeAction_StaysUnscaled()
        {
            await UniTask.NextFrame();
            var sut = ReplayController.Instance;

            await ReplayAsync(YamlWithoutInitializeAction);

            var actual = sut.GetScaledScreenPosition(new Vector2(200f, 100f));
            Assert.That(actual, Is.EqualTo(new Vector2(200f, 100f))
                .Using(new Vector2EqualityComparer(0.1f)));
        }

        [Test]
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        public async Task StartReplayAsync_ScaledAndDataWithInitializeAction_ScaledByNewCaptureScreenSize()
        {
            await UniTask.NextFrame();
            var sut = ReplayController.Instance;
            await ReplayAsync(CreateYamlWithInitializeAction(screenWidth: 640, screenHeight: 480));

            await ReplayAsync(CreateYamlWithInitializeAction(screenWidth: 800, screenHeight: 480));

            var actual = sut.GetScaledScreenPosition(new Vector2(200f, 100f));
            Assert.That(actual, Is.EqualTo(new Vector2(100f, 50f))
                .Using(new Vector2EqualityComparer(0.1f)));
        }

        [Test]
        [Category("Acceptance")]
        [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        public async Task StartReplayAsync_ScaledAndDataWithoutInitializeAction_Unscaled()
        {
            await UniTask.NextFrame();
            var sut = ReplayController.Instance;
            await ReplayAsync(CreateYamlWithInitializeAction(screenWidth: 640, screenHeight: 480));

            await ReplayAsync(YamlWithoutInitializeAction);

            var actual = sut.GetScaledScreenPosition(new Vector2(200f, 100f));
            Assert.That(actual, Is.EqualTo(new Vector2(200f, 100f))
                .Using(new Vector2EqualityComparer(0.1f)));
        }

        // Wide enough for frame hitches on slow CI runners rather than a tight bound tagged IgnoreCI,
        // and still far below the 10 seconds of the data's timeoutSeconds and the Config default.
        private const float FinderTimeoutTolerance = 3f;

        [TestCase(0.5f)]
        [Category("Acceptance")]
        public async Task StartReplayAsync_ConfigTimeoutSecondsIsPositive_FinderTimesOutAfterConfigTimeoutSeconds(
            float timeoutSeconds)
        {
            await ReplayAsync(YamlWithoutInitializeAction, new Config { TimeoutSeconds = timeoutSeconds });

            var actual = await MeasureFinderTimeoutAsync();
            Assert.That(actual, Is.InRange(timeoutSeconds, timeoutSeconds + FinderTimeoutTolerance));
        }

        public enum CurrentData
        {
            NoInitializeAction,
            InitializeActionWithoutTimeoutSecondsKey,
            InitializeActionWithTimeoutSecondsKey,
        }

        public enum PreviousReplay
        {
            None,
            DataWithTimeoutSecondsKey,
        }

        private static readonly Dictionary<CurrentData, string> s_currentDataYaml = new()
        {
            { CurrentData.NoInitializeAction, YamlWithoutInitializeAction },
            { CurrentData.InitializeActionWithoutTimeoutSecondsKey, CreateYamlWithInitializeAction() },
            {
                CurrentData.InitializeActionWithTimeoutSecondsKey,
                CreateYamlWithInitializeAction(withTimeoutSecondsKey: true)
            },
        };

        private static readonly Dictionary<PreviousReplay, string[]> s_previousReplayYamls = new()
        {
            { PreviousReplay.None, Array.Empty<string>() },
            {
                PreviousReplay.DataWithTimeoutSecondsKey,
                new[] { CreateYamlWithInitializeAction(withTimeoutSecondsKey: true) }
            },
        };

        [Test]
        public async Task
            StartReplayAsync_ConfigTimeoutSecondsIsPositive_InputsOtherThanConfigTimeoutSecondsDoNotAffectFinderTimeout(
                [Values] CurrentData currentData,
                [Values] PreviousReplay previousReplay)
        {
            const float TimeoutSeconds = 0.5f;
            var yamls = s_previousReplayYamls[previousReplay].Append(s_currentDataYaml[currentData]);

            await ReplayInSequenceAsync(yamls, TimeoutSeconds);

            var actual = await MeasureFinderTimeoutAsync();
            Assert.That(actual, Is.InRange(TimeoutSeconds, TimeoutSeconds + FinderTimeoutTolerance));
        }

        [Test]
        [Category("Integration")]
        [LoadScene(TestScene)]
        public async Task StartReplayAsync_DeserializeYamlAndReplay()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(path, @"---
!ClickAction
frameCount: 2
unscaledTime: 1.23
screenshot: null
clickTarget: !ReplayableObject
  name: Button
  path: /Canvas/Button
clickPosition: [2, 3]
");

            var replayConfig = new Config { FilePath = path, LogException = true };
            var controller = ReplayController.Instance;
            await controller.StartReplayAsync(replayConfig);

            var spyResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyButton)), reachable: false);
            var spy = spyResult.GameObject.GetComponent<SpyButton>();
            Assert.That(spy.WasClicked, Is.True);
        }

        [Test]
        [Category("Integration")]
        [LoadScene(TestScene)]
        public async Task StartReplayAsync_YamlDocuments_DeserializeYamlAndReplay()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(path, @"---
!ClickAction
frameCount: 2
unscaledTime: 1.23
screenshot: null
clickTarget: !ReplayableObject
  name: Button
  path: /Canvas/Button
clickPosition: [2, 3]
---
!ClickAction
frameCount: 5
unscaledTime: 2.34
screenshot: null
clickTarget: !ReplayableButton
  name: Button
  path: /Canvas/Button
  text: Button
clickPosition: [5, 7]
");

            var replayConfig = new Config { FilePath = path, LogException = true };
            var controller = ReplayController.Instance;
            await controller.StartReplayAsync(replayConfig);

            var spyResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyButton)), reachable: false);
            var spy = spyResult.GameObject.GetComponent<SpyButton>();
            Assert.That(spy.ClickCount, Is.EqualTo(2));
        }

        [Test]
        [Category("Integration")]
        [LoadScene(TestScene)]
        public async Task StartReplayAsync_BeyondTheAssembly_DeserializeYamlAndReplay()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(path, @"---
!FakeClickAction
frameCount: 2
unscaledTime: 1.23
screenshot: null
clickTarget: !ReplayableObject
  name: Button
  path: /Canvas/Button
clickPosition: [2, 3]
");

            var replayConfig = new Config { FilePath = path, LogException = true };
            replayConfig.ReplayableTypes.Add(typeof(FakeClickAction));
            var controller = ReplayController.Instance;
            await controller.StartReplayAsync(replayConfig);

            var spyResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyButton)), reachable: false);
            var spy = spyResult.GameObject.GetComponent<SpyButton>();
            Assert.That(spy.WasClicked, Is.True);
        }

        [Test]
        [Category("Integration")]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene(TestScene)]
        [TimeScale(2.0f)]
        public async Task StartReplayAsync_WithFastReplay_ChangeTimeScale()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster

            var spyResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyButton)), reachable: false);
            var spy = spyResult.GameObject.GetComponent<SpyButton>();
            var action = new ClickAction(spy.gameObject, new Vector2(2f, 3f));

            // Serialize
            await CaptureController.DisposeInstanceAsync();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { FilePath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await captureController.CaptureActionAsync(action, false); // index=3 (60%)
            await captureController.CaptureActionAsync(action, false); // index=4 (80%)
            await captureController.CaptureActionAsync(action, false); // index=5 (100%)
            await captureController.StopCaptureAsync();

            const int FastReplayActionCount = 4; // 80% of 5 actions = first 4 actions
            const int FastReplayTimeScale = 5;

            // Deserialize
            ReplayController.DisposeInstance();
            var replayConfig = new Config
            {
                FilePath = path, TimeoutSeconds = 0.1f, ShowActionSequenceWindow = false, FastReplay = true,
                FastReplayActionCount = FastReplayActionCount, // note: not required percent
                FastReplayTimeScale = FastReplayTimeScale,
            };
            var replayController = ReplayController.Instance;
            replayController.SetupTools(replayConfig);
            var task = replayController.StartReplayAsync(replayConfig);

            await UniTask.Yield();
            Assert.That(Time.timeScale, Is.EqualTo(FastReplayTimeScale));

            await UniTask.WaitUntil(() => spy.ClickCount >= 1).Timeout(TimeSpan.FromSeconds(5));
            Assert.That(Time.timeScale, Is.EqualTo(FastReplayTimeScale));

            await UniTask.WaitUntil(() => spy.ClickCount >= 2).Timeout(TimeSpan.FromSeconds(5));
            Assert.That(Time.timeScale, Is.EqualTo(2.0f)); // reverted

            await task; // tear down
        }

        [Test]
        [Category("Integration")]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene(TestScene)]
        [TimeScale(2.0f)]
        public async Task StartReplayAsync_WithFastReplay_Cancel_RevertTimeScale()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster

            var spyResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyButton)), reachable: false);
            var spy = spyResult.GameObject.GetComponent<SpyButton>();
            var action = new ClickAction(spy.gameObject, new Vector2(2f, 3f));

            // Serialize
            await CaptureController.DisposeInstanceAsync();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { FilePath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await captureController.CaptureActionAsync(action, false); // index=3 (60%)
            await captureController.CaptureActionAsync(action, false); // index=4 (80%)
            await captureController.CaptureActionAsync(action, false); // index=5 (100%)
            await captureController.StopCaptureAsync();

            const int FastReplayActionCount = 4; // 80% of 5 actions = first 4 actions
            const int FastReplayTimeScale = 5;

            // Deserialize
            ReplayController.DisposeInstance();
            var replayConfig = new Config
            {
                FilePath = path, TimeoutSeconds = 0.1f, ShowActionSequenceWindow = true, LogException = true,
                FastReplay = true,
                FastReplayActionCount = FastReplayActionCount, // note: not required percent
                FastReplayTimeScale = FastReplayTimeScale
            };
            var replayController = ReplayController.Instance;
            replayController.SetupTools(replayConfig);
            using var cts = new CancellationTokenSource();
            var task = replayController.StartReplayAsync(replayConfig, cts.Token);

            await UniTask.Yield();
            Assume.That(Time.timeScale, Is.EqualTo(FastReplayTimeScale));

            cts.Cancel();
            await task;

            Assert.That(Time.timeScale, Is.EqualTo(2.0f)); // reverted
        }

        private const string SecondNoteActionLog = "Note: second";

        private static Config CreateConfigWithTwoDelayedActionsOneSecondApart(SpyLogger? spyLogger = null)
        {
            var config = new Config
            {
                FilePath = TimeScaleReplayUtil.CreateYamlWithTwoDelayedActionsOneSecondApart(),
                ShowActionSequenceWindow = false,
                Logger = spyLogger,
                Verbose = spyLogger != null,
            };
            config.ReplayableTypes.Add(typeof(StubDelayedNoteAction));
            return config;
        }

        [Test]
        [TimeScale(1.0f)]
        [Timeout(10000)] // the replay does not complete when it waits in scaled time at time scale 0
        public async Task StartReplayAsync_UseTimeScaleIsTrueAndFastReplayIsFalse_DoesNotChangeTimeScale()
        {
            var config = CreateConfigWithTwoDelayedActionsOneSecondApart();
            config.UseTimeScale = true;
            config.FastReplay = false;

            var actual = await TimeScaleReplayUtil.ReplayAndObserveTimeScaleAsync(config);

            Assert.That(actual, Is.All.EqualTo(1.0f));
        }

        [Test]
        [TimeScale(1.0f)]
        [Timeout(10000)]
        public async Task StartReplayAsync_FastReplayPercentIsZero_DoesNotChangeTimeScale()
        {
            var config = CreateConfigWithTwoDelayedActionsOneSecondApart();
            config.FastReplay = true;
            config.FastReplayPercent = 0;
            config.FastReplayTimeScale = 2;

            var actual = await TimeScaleReplayUtil.ReplayAndObserveTimeScaleAsync(config);

            Assert.That(actual, Is.All.EqualTo(1.0f));
        }

        [Test]
        [TimeScale(1.0f)]
        [Timeout(10000)]
        public async Task StartReplayAsync_FastReplayPercentIs100_FastReplaysAllActions()
        {
            var config = CreateConfigWithTwoDelayedActionsOneSecondApart();
            config.FastReplay = true;
            config.FastReplayPercent = 100;
            config.FastReplayTimeScale = 2;

            var actual = await TimeScaleReplayUtil.ReplayAndObserveTimeScaleAsync(config);

            Assert.That(actual.SkipLast(1), Is.All.EqualTo(2.0f)); // the last sample is after the revert
        }

        [Test]
        [Category("Acceptance")]
        [TimeScale(1.0f)]
        [Timeout(10000)] // the replay does not complete when it waits in scaled time at time scale 0
        public async Task StartReplayAsync_UseTimeScaleIsFalse_DoesNotChangeTimeScale([Values] bool fastReplay)
        {
            var config = CreateConfigWithTwoDelayedActionsOneSecondApart();
            config.UseTimeScale = false;
            config.FastReplay = fastReplay;
            config.FastReplayTimeScale = 2;

            var actual = await TimeScaleReplayUtil.ReplayAndObserveTimeScaleAsync(config);

            Assert.That(actual, Is.All.EqualTo(1.0f));
        }

        [Test]
        [Category("Acceptance")]
        [Timeout(10000)] // the replay does not complete when it waits in scaled time at time scale 0
        [TimeScale(0f)]
        public async Task StartReplayAsync_UseTimeScaleIsFalseWithDelayByTimestampAndTimeScaleZero_StartsNextAction()
        {
            var spyLogger = new SpyLogger();
            var config = CreateConfigWithTwoDelayedActionsOneSecondApart(spyLogger);
            config.UseTimeScale = false;
            config.DelayMode = DelayMode.DelayByTimestamp;

            await ReplayController.Instance.StartReplayAsync(config);

            Assert.That(spyLogger.Logs,
                Has.Some.Matches<(LogType, string Message)>(x => x.Message == SecondNoteActionLog));
        }

        [Test]
        [Timeout(10000)] // the replay does not complete when it waits in scaled time at time scale 0
        [TimeScale(1f)]  // restores Time.timeScale after the test; the body sets the parameterized value
        public async Task StartReplayAsync_UseTimeScaleIsFalse_InputsOtherThanUseTimeScaleDoNotAffectTimeScale(
            [Values(0, 50)] int fastReplayPercent,
            [Values(0, 3)] int fastReplayTimeScale,
            [Values] DelayMode delayMode,
            [Values(0f, 1f)] float timeScale)
        {
            Time.timeScale = timeScale;
            var config = CreateConfigWithTwoDelayedActionsOneSecondApart();
            config.UseTimeScale = false;
            config.DelayMode = delayMode;
            config.FastReplay = true;
            config.FastReplayPercent = fastReplayPercent;
            config.FastReplayActionCount = 2 * fastReplayPercent / 100; // as ReplayDialog does for the 2 actions
            config.FastReplayTimeScale = fastReplayTimeScale;

            var actual = await TimeScaleReplayUtil.ReplayAndObserveTimeScaleAsync(config);

            Assert.That(actual, Is.All.EqualTo(timeScale));
        }

        [Test]
        [Timeout(10000)] // the replay does not complete when it waits in scaled time at time scale 0
        [TimeScale(0f)]
        public async Task
            StartReplayAsync_UseTimeScaleIsFalseWithDelayByTimestampAndTimeScaleZero_InputsOtherThanUseTimeScaleDelayModeAndTimeScaleDoNotAffectStartOfNextAction(
                [Values] bool fastReplay)
        {
            var spyLogger = new SpyLogger();
            var config = CreateConfigWithTwoDelayedActionsOneSecondApart(spyLogger);
            config.UseTimeScale = false;
            config.DelayMode = DelayMode.DelayByTimestamp;
            config.FastReplay = fastReplay;
            config.FastReplayTimeScale = 0;

            await ReplayController.Instance.StartReplayAsync(config);

            Assert.That(spyLogger.Logs,
                Has.Some.Matches<(LogType, string Message)>(x => x.Message == SecondNoteActionLog));
        }

        [Test]
        [Category("Integration")]
        [GameViewResolution(GameViewResolution.VGA)]
        [LoadScene("../Scenes/ParallelActionTest.unity")]
        [TimeScale(2.0f)]
        public async Task StartReplayAsync_ParallelAction_Replay()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster

            var spyDragResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyDrag)), reachable: false);
            var spyDrag = spyDragResult.GameObject.GetComponent<SpyDrag>();
            var spyButton1Result = await s_finder.FindByNameAsync("Button", reachable: false);
            var spyButton1 = spyButton1Result.GameObject.GetComponent<SpyButton>();
            var spyButton2Result = await s_finder.FindByNameAsync("Button2", reachable: false);
            var spyButton2 = spyButton2Result.GameObject.GetComponent<SpyButton>();

            ReplayController.DisposeInstance();
            var replayConfig = new Config
            {
                FilePath = Materialize(_parallelActionTest),
                TimeoutSeconds = 0.1f,
                LogException = true,
            };
            var replayController = ReplayController.Instance;
            replayController.SetupTools(replayConfig);
            using var cts = new CancellationTokenSource();

            await replayController.StartReplayAsync(replayConfig, cts.Token);

            Assert.That(spyButton1.LastClickTime, Is.GreaterThan(spyDrag.DragStartTime));
            Assert.That(spyDrag.DragEndTime, Is.GreaterThan(spyButton1.LastClickTime));
            Assert.That(spyButton2.LastClickTime, Is.GreaterThan(spyDrag.DragEndTime));
        }

        [Test]
        [Category("Integration")]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene("../Scenes/ParallelActionTest.unity")]
        [TimeScale(2.0f)]
        public async Task StartReplayAsync_ParallelActionCancel_ReplayWithoutCancelledAction()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster

            var spyDragResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyDrag)), reachable: false);
            var spyDrag = spyDragResult.GameObject.GetComponent<SpyDrag>();
            var spyButton1Result = await s_finder.FindByNameAsync("Button", reachable: false);
            var spyButton1 = spyButton1Result.GameObject.GetComponent<SpyButton>();
            var spyButton2Result = await s_finder.FindByNameAsync("Button2", reachable: false);
            var spyButton2 = spyButton2Result.GameObject.GetComponent<SpyButton>();

            ReplayController.DisposeInstance();
            var replayConfig = new Config
            {
                FilePath = Materialize(_parallelActionTestCancel),
                TimeoutSeconds = 0.1f,
                LogException = true,
            };
            var replayController = ReplayController.Instance;
            replayController.SetupTools(replayConfig);
            using var cts = new CancellationTokenSource();

            await replayController.StartReplayAsync(replayConfig, cts.Token);

            Assert.That(spyDrag.DragStartTime, Is.EqualTo(0f));
            Assert.That(spyButton1.LastClickTime, Is.GreaterThan(spyDrag.DragStartTime));
            Assert.That(spyButton2.LastClickTime, Is.GreaterThan(spyDrag.DragEndTime));
        }

        [Test]
        [Category("Integration")]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene("../Scenes/ParallelActionTest.unity")]
        [TimeScale(2.0f)]
        public async Task StartReplayAsync_ParallelAction_NoEndAction_ReplayWithWarning()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster

            var spyDragResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyDrag)), reachable: false);
            var spyDrag = spyDragResult.GameObject.GetComponent<SpyDrag>();
            var spyButton1Result = await s_finder.FindByNameAsync("Button", reachable: false);
            var spyButton1 = spyButton1Result.GameObject.GetComponent<SpyButton>();
            var spyButton2Result = await s_finder.FindByNameAsync("Button2", reachable: false);
            var spyButton2 = spyButton2Result.GameObject.GetComponent<SpyButton>();

            ReplayController.DisposeInstance();
            var replayConfig = new Config
            {
                FilePath = Materialize(_parallelActionTestInvalidNoEnd),
                TimeoutSeconds = 0.1f,
                LogException = true,
            };
            var replayController = ReplayController.Instance;
            replayController.SetupTools(replayConfig);
            using var cts = new CancellationTokenSource();

            await replayController.StartReplayAsync(replayConfig, cts.Token);

            Assert.That(spyDrag.DragStartTime, Is.EqualTo(0f));
            Assert.That(spyButton1.WasClicked, Is.True); // click is played
            Assert.That(spyButton2.WasClicked, Is.True); // click is played
            LogAssert.Expect(LogType.Warning, "Start action without matching End. name: DragAction id: 123");
        }

        [Test]
        [Category("Integration")]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene("../Scenes/ParallelActionTest.unity")]
        [TimeScale(2.0f)]
        public async Task StartReplayAsync_ParallelAction_NoStartAction_ReplayWithWarning()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster

            var spyDragResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyDrag)), reachable: false);
            var spyDrag = spyDragResult.GameObject.GetComponent<SpyDrag>();
            var spyButton1Result = await s_finder.FindByNameAsync("Button", reachable: false);
            var spyButton1 = spyButton1Result.GameObject.GetComponent<SpyButton>();
            var spyButton2Result = await s_finder.FindByNameAsync("Button2", reachable: false);
            var spyButton2 = spyButton2Result.GameObject.GetComponent<SpyButton>();

            ReplayController.DisposeInstance();
            var replayConfig = new Config
            {
                FilePath = Materialize(_parallelActionTestInvalidNoStart),
                TimeoutSeconds = 0.1f,
                LogException = true,
            };
            var replayController = ReplayController.Instance;
            replayController.SetupTools(replayConfig);
            using var cts = new CancellationTokenSource();

            await replayController.StartReplayAsync(replayConfig, cts.Token);

            Assert.That(spyDrag.DragStartTime, Is.EqualTo(0f));
            Assert.That(spyButton1.WasClicked, Is.True); // click is played
            Assert.That(spyButton2.WasClicked, Is.True); // click is played
            LogAssert.Expect(LogType.Warning, "End action without matching Start. name: DragAction id: 456");
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [GameViewResolution(GameViewResolution.VGA)]
        [LoadScene("../Scenes/ParallelActionTest.unity")]
        [Category("IgnoreCI")]
        [TimeScale(4.0f)]
        public async Task StartReplayAsync_DragStartPairedWithEnd_DragLastsEndEntryDuration()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster

            var spyDragResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyDrag)), reachable: false);
            var spyDrag = spyDragResult.GameObject.GetComponent<SpyDrag>();

            // The End duration is long enough to tell apart from the 1200 px/s fallback speed
            // that the drag operator uses when it reads the Start entry's own duration (0).
            const float EndDuration = 2.0f;
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            File.WriteAllText(path, @"---
!InitializeAction
schemaVersion: 5
captureDateTime: 2026-01-10T18:49:07.3969940+09:00
deviceUniqueIdentifier: DAE711DC-2998-5A3D-B203-5EF55B4634FA
deviceName: CA-20027163
deviceModel: Mac14,6
operatingSystem: Mac OS X 15.4.1
screenWidth: 640
screenHeight: 480
applicationVersion: 0.1.0
unityVersion: 6000.0.35f1
activeSceneName: ParallelActionTest
timeoutSeconds: 1
frameCount: 100
unscaledTime: 1.0
screenshot: null
---
!DragAction
dragTarget: !ReplayableObject
  name: DraggableImage
  path: /Canvas/DraggableImage
beginPosition: [70, 66]
endPosition: [0, 0]
notes: null
frameCount: 101
unscaledTime: 1.01
screenshot: null
actionId: 0
actionPhase: start
duration: 0
---
!DragAction
dragTarget: !ReplayableObject
  name: DraggableImage
  path: /Canvas/DraggableImage
beginPosition: [70, 66]
endPosition: [529, 400]
notes: null
frameCount: 101
unscaledTime: 1.01
screenshot: null
actionId: 0
actionPhase: end
duration: 2.0
");
            ReplayController.DisposeInstance();
            var replayConfig = new Config { FilePath = path, TimeoutSeconds = 0.1f, LogException = true };
            var replayController = ReplayController.Instance;
            replayController.SetupTools(replayConfig);

            await replayController.StartReplayAsync(replayConfig);

            var actual = spyDrag.DragEndTime - spyDrag.DragStartTime;
            Assert.That(actual, Is.EqualTo(EndDuration).Within(0.5f));
        }

        [Test]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene]
        public async Task StartReplayAsync_MoveStartPairedWithEnd_MovesToEndEntryPositionOverEndEntryDuration()
        {
            var player = new GameObject("Player");
            var spyMovementReplayer = new GameObject("MovementReplayer").AddComponent<SpyMovementReplayer>();

            var path = PathHelper.CreateTemporaryFilePath("yaml");
            File.WriteAllText(path, @"---
!MoveAction
movingObject: !ReplayableObject
  name: Player
  path: /Player
position: [0, 0, 0]
frameCount: 101
unscaledTime: 1.0
screenshot: null
actionId: 0
actionPhase: start
duration: 0
---
!MoveAction
movingObject: !ReplayableObject
  name: Player
  path: /Player
position: [1.5, 0, 2.5]
frameCount: 101
unscaledTime: 1.0
screenshot: null
actionId: 0
actionPhase: end
duration: 0.5
");
            ReplayController.DisposeInstance();
            var replayConfig = new Config { FilePath = path, LogException = true };
            var replayController = ReplayController.Instance;

            await replayController.StartReplayAsync(replayConfig);

            Assert.That(spyMovementReplayer.LastMovingObject, Is.SameAs(player), "movingObject");
            Assert.That(spyMovementReplayer.LastDestination, Is.EqualTo(new Vector3(1.5f, 0f, 2.5f)), "destination");
            Assert.That(spyMovementReplayer.LastDuration, Is.EqualTo(0.5f), "duration");
        }

        private static string MoveDocument(uint actionId, ParallelActionPhase phase, string position, float duration)
        {
            return FormattableString.Invariant($@"---
!MoveAction
movingObject: !ReplayableObject
  name: Player{actionId}
  path: /Player{actionId}
position: {position}
frameCount: 101
unscaledTime: 1.0
screenshot: null
actionId: {actionId}
actionPhase: {phase.ToString().ToLowerInvariant()}
duration: {duration}
");
        }

        [TestCase(1u, 0u, TestName = "{m}(Nested)")]
        [TestCase(0u, 1u, TestName = "{m}(Crossed)")]
        [Category("Integration")]
        [Category("Acceptance")]
        [CreateScene]
        public async Task StartReplayAsync_OverlappingMoveActions_EachMovesToEndEntryOfSameActionId(
            uint firstEndActionId, uint secondEndActionId)
        {
            var player0 = new GameObject("Player0");
            var player1 = new GameObject("Player1");
            var spyMovementReplayer = new GameObject("MovementReplayer").AddComponent<SpyMovementReplayer>();
            var endDocuments = new Dictionary<uint, string>
            {
                [0] = MoveDocument(0, ParallelActionPhase.End, "[1.5, 0, 2.5]", 0.5f),
                [1] = MoveDocument(1, ParallelActionPhase.End, "[3.5, 0, 4.5]", 0.25f),
            };

            var path = PathHelper.CreateTemporaryFilePath("yaml");
            File.WriteAllText(path, MoveDocument(0, ParallelActionPhase.Start, "[0, 0, 0]", 0f)
                                    + MoveDocument(1, ParallelActionPhase.Start, "[0, 0, 0]", 0f)
                                    + endDocuments[firstEndActionId]
                                    + endDocuments[secondEndActionId]);
            ReplayController.DisposeInstance();
            var replayConfig = new Config { FilePath = path, LogException = true };
            var replayController = ReplayController.Instance;

            await replayController.StartReplayAsync(replayConfig);

            Assert.That(spyMovementReplayer.Moves, Is.EquivalentTo(new[]
            {
                (player0, new Vector3(1.5f, 0f, 2.5f), 0.5f),
                (player1, new Vector3(3.5f, 0f, 4.5f), 0.25f),
            }));
        }

        [Test]
        public async Task StartReplayAsync_StateToReplaying()
        {
            var controller = ReplayController.Instance;
            var task = controller.StartReplayAsync(CreateConfig());

            Assert.That(controller.State, Is.EqualTo(ReplayState.Replaying));

            await task; // tear down
        }

        [Test]
        public async Task StartReplayAsync_Complete_StateToStopped()
        {
            var controller = ReplayController.Instance;
            await controller.StartReplayAsync(CreateConfig());

            Assert.That(controller.State, Is.EqualTo(ReplayState.Stopped));
        }

        [Test]
        public async Task Pause_StateToPaused()
        {
            using var cts = new CancellationTokenSource();
            var controller = ReplayController.Instance;
            var task = controller.StartReplayAsync(CreateConfig(), cts.Token);

            controller.Pause();
            await ReplayStateUtil.WaitFor(ReplayState.Paused);

            cts.Cancel();
            await task;

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public async Task Resume_StateToReplaying()
        {
            var controller = ReplayController.Instance;
            var task = controller.StartReplayAsync(CreateConfig());

            controller.Pause();
            await ReplayStateUtil.WaitFor(ReplayState.Paused);

            controller.Resume();
            await ReplayStateUtil.WaitFor(ReplayState.Replaying);

            await task;

            LogAssert.Expect(LogType.Log, "ReplayController: State transition: Stopped to Replaying");
            LogAssert.Expect(LogType.Log, new Regex(@"ReplayController: Next action:\n.+"));
            LogAssert.Expect(LogType.Log, "ReplayController: State transition: Replaying to Paused");
            LogAssert.Expect(LogType.Log, "ReplayController: State transition: Paused to Replaying");
            LogAssert.Expect(LogType.Log, "Note: foo");
            LogAssert.Expect(LogType.Log, new Regex(@"ReplayController: Next action:\n.+"));
            LogAssert.Expect(LogType.Log, "Note: bar");
            LogAssert.Expect(LogType.Log, "ReplayController: Replay completed.");
            LogAssert.Expect(LogType.Log, "ReplayController: State transition: Replaying to Stopped");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public async Task Step_StateToPausedAfterStepping()
        {
            using var cts = new CancellationTokenSource();
            var controller = ReplayController.Instance;
            var task = controller.StartReplayAsync(CreateConfig(), cts.Token);

            controller.Pause();
            await ReplayStateUtil.WaitFor(ReplayState.Paused);

            controller.Step();
            await ReplayStateUtil.WaitFor(ReplayState.Stepping);

            // Note: replay one action and return to Paused state
            await ReplayStateUtil.WaitFor(ReplayState.Paused);

            cts.Cancel();
            await task;

            LogAssert.Expect(LogType.Log, "Note: foo");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public async Task Stop_CancelReplaying()
        {
            var controller = ReplayController.Instance;
            var task = controller.StartReplayAsync(CreateConfig());

            controller.Pause();
            await ReplayStateUtil.WaitFor(ReplayState.Paused);

            controller.Stop();
            await ReplayStateUtil.WaitFor(ReplayState.Stopped);

            await task;

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        [Category("Integration")]
        [LoadScene(TestScene)]
        public async Task OnError_WithActionSequenceWindow_StateToPausedOnError()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(path, @"---
!VerifyActiveSceneAction
activeSceneName: 'UndefinedScene to error'
frameCount: 1
unscaledTime: 1.0
screenshot:
---
!ClickAction
frameCount: 2
unscaledTime: 1.23
screenshot: null
clickTarget: !ReplayableObject
  name: Button
  path: /Canvas/Button
clickPosition: [2, 3]
");
            var config = new Config { FilePath = path, LogException = false };
            var controller = ReplayController.Instance;

            using var cts = new CancellationTokenSource();
            var task = controller.StartReplayAsync(config, cts.Token);

            await ReplayStateUtil.WaitFor(ReplayState.PausedOnError);

            var spyResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyButton)), reachable: false,
                cancellationToken: cts.Token);
            var spy = spyResult.GameObject.GetComponent<SpyButton>();
            Assert.That(spy.WasClicked, Is.False); // not click

            cts.Cancel(); // tear down
            await task;
        }

        [Test]
        [Category("Integration")]
        [LoadScene(TestScene)]
        public async Task OnError_WithoutActionSequenceWindow_StateToStopped()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(path, @"---
!VerifyActiveSceneAction
activeSceneName: 'UndefinedScene to error'
frameCount: 1
unscaledTime: 1.0
screenshot:
---
!ClickAction
frameCount: 2
unscaledTime: 1.23
screenshot: null
clickTarget: !ReplayableObject
  name: Button
  path: /Canvas/Button
clickPosition: [2, 3]
");
            var config = new Config { FilePath = path, ShowActionSequenceWindow = false };
            var controller = ReplayController.Instance;

            try
            {
                await controller.StartReplayAsync(config);
                Assert.Fail("Expected ApplicationException was not thrown.");
            }
            catch (InvalidDataException)
            {
                // pass
            }

            Assert.That(controller.State, Is.EqualTo(ReplayState.Stopped));

            var spyResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyButton)), reachable: false);
            var spy = spyResult.GameObject.GetComponent<SpyButton>();
            Assert.That(spy.WasClicked, Is.False); // not click
        }

        [Test]
        [Category("Integration")]
        [LoadScene(TestScene)]
        public async Task Skip_SkipErroredActionAndContinueReplaying()
        {
            // Setup: PausedOnError state
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(path, @"---
!VerifyActiveSceneAction
activeSceneName: 'UndefinedScene to error'
frameCount: 1
unscaledTime: 1.0
screenshot:
---
!ClickAction
frameCount: 2
unscaledTime: 1.23
screenshot: null
clickTarget: !ReplayableObject
  name: Button
  path: /Canvas/Button
clickPosition: [2, 3]
");
            var config = new Config { FilePath = path, LogException = false };
            var controller = ReplayController.Instance;

            using var cts = new CancellationTokenSource();
            var task = controller.StartReplayAsync(config, cts.Token);
            await ReplayStateUtil.WaitFor(ReplayState.PausedOnError);

            // Exercise: Skip
            controller.Skip();
            await task;

            var spyResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyButton)), reachable: false,
                cancellationToken: cts.Token);
            var spy = spyResult.GameObject.GetComponent<SpyButton>();
            Assert.That(spy.WasClicked, Is.True); // skip and click
        }

        [Test]
        [Category("Integration")]
        [LoadScene(TestScene)]
        [Timeout(10000)]
        [SuppressMessage("ReSharper", "MethodSupportsCancellation")]
        public async Task Retry_RetryErroredActionAndContinueReplaying()
        {
            // Setup: PausedOnError state
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(path, @"---
!ClickAction
frameCount: 1
unscaledTime: 1.0
screenshot: null
clickTarget: !ReplayableObject
  name: Button
  path: /Canvas/Button
clickPosition: [2, 3]
---
!ClickAction
frameCount: 2
unscaledTime: 1.23
screenshot: null
clickTarget: !ReplayableObject
  name: Button
  path: /Canvas/Button
clickPosition: [2, 3]
");
            var config = new Config { FilePath = path, TimeoutSeconds = 0.1f, LogException = false };
            var controller = ReplayController.Instance;

            var buttonResult = await s_finder.FindByNameAsync("Button", reachable: false);
            var button = buttonResult.GameObject;
            button.SetActive(false); // make error
            await Awaitable.NextFrameAsync();

            using var cts = new CancellationTokenSource();
            var task = controller.StartReplayAsync(config, cts.Token);
            await ReplayStateUtil.WaitFor(ReplayState.PausedOnError);

            button.SetActive(true); // recover error
            await Awaitable.NextFrameAsync();

            // Exercise: Retry
            controller.Retry();
            await task;

            var spyResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyButton)), reachable: false,
                cancellationToken: cts.Token);
            var spy = spyResult.GameObject.GetComponent<SpyButton>();
            Assert.That(spy.ClickCount, Is.EqualTo(2)); // retry and click
        }

        [Test]
        [Category("Integration")]
        [LoadScene(TestScene)]
        public async Task StartReplayAsync_ThrowsExceptionInAction_WithActionSequenceWindow_StateToPausedOnError()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(path, @"---
!StubActionThatThrowsException
frameCount: 2
unscaledTime: 1.23
screenshot: null
");
            var config = new Config { FilePath = path, LogException = true };
            config.ReplayableTypes.Add(typeof(StubActionThatThrowsException));
            var controller = ReplayController.Instance;
            var task = controller.StartReplayAsync(config);

            await ReplayStateUtil.WaitFor(ReplayState.PausedOnError);

            LogAssert.Expect(LogType.Warning, new Regex(@"ReplayController: Not completed action: .+\n.+"));
            LogAssert.Expect(LogType.Exception, "ApplicationException: Throw exception in ReplayActionAsync");

            // tear down
            controller.Stop();
            await task;
        }

        [Test]
        [Category("Integration")]
        [LoadScene(TestScene)]
        public async Task StartReplayAsync_ThrowsExceptionInAction_WithoutActionSequenceWindow_ThrowsException()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(path, @"---
!StubActionThatThrowsException
frameCount: 2
unscaledTime: 1.23
screenshot: null
");
            var config = new Config { FilePath = path, ShowActionSequenceWindow = false };
            config.ReplayableTypes.Add(typeof(StubActionThatThrowsException));
            var controller = ReplayController.Instance;

            try
            {
                await controller.StartReplayAsync(config);
                Assert.Fail("Expected ApplicationException was not thrown.");
            }
            catch (ApplicationException)
            {
                // pass
            }

            LogAssert.Expect(LogType.Warning, new Regex(@"ReplayController: Not completed action: .+\n.+"));
            LogAssert.Expect(LogType.Warning, new Regex(@"ReplayController: Rethrowing the exception.+"));
        }

        [Test]
        [Category("Integration")]
        [LoadScene(TestScene)]
        public async Task StartReplayAsync_ErrorOnParallelAction_WithActionSequenceWindow_StateToPaused()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(path, @"---
!StubParallelActionThatCallsOnError
frameCount: 2
unscaledTime: 1.23
screenshot: null
actionId: 0
actionPhase: start
---
!StubParallelActionThatCallsOnError
frameCount: 4
unscaledTime: 5.67
screenshot: null
actionId: 0
actionPhase: end
---
!NoteAction
notes: 'foo'
frameCount: 30
unscaledTime: 1.0
screenshot:
");
            var config = new Config { FilePath = path, LogException = true };
            config.ReplayableTypes.Add(typeof(StubParallelActionThatCallsOnError));
            var controller = ReplayController.Instance;
            var task = controller.StartReplayAsync(config);

            LogAssert.Expect(LogType.Warning,
                new Regex(@"ReplayController: Not completed parallel action: .+\n[\s\S]*actionPhase: start[\s\S]*"));
            LogAssert.Expect(LogType.Exception, "ApplicationException: Throw exception in ReplayActionAsync");

            await ReplayStateUtil.WaitFor(ReplayState.Paused);

            // tear down
            controller.Stop();
            await task;
        }

        [Test]
        [Category("Integration")]
        [LoadScene(TestScene)]
        public async Task StartReplayAsync_ErrorOnParallelAction_WithoutActionSequenceWindow_StateToStopped()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(path, @"---
!StubParallelActionThatCallsOnError
frameCount: 2
unscaledTime: 1.23
screenshot: null
actionId: 0
actionPhase: start
---
!StubParallelActionThatCallsOnError
frameCount: 4
unscaledTime: 5.67
screenshot: null
actionId: 0
actionPhase: end
");
            var config = new Config { FilePath = path, ShowActionSequenceWindow = false };
            config.ReplayableTypes.Add(typeof(StubParallelActionThatCallsOnError));
            var controller = ReplayController.Instance;
            var task = controller.StartReplayAsync(config);

            LogAssert.Expect(LogType.Warning,
                new Regex(@"ReplayController: Not completed parallel action: .+\n[\s\S]*actionPhase: start[\s\S]*"));
            LogAssert.Expect(LogType.Warning, new Regex(@"ReplayController: Parallel action failed.+"));
            LogAssert.Expect(LogType.Exception, "ApplicationException: Throw exception in ReplayActionAsync");

            await ReplayStateUtil.WaitFor(ReplayState.Stopped);

            // tear down
            await task;
        }

        [Test]
        [Category("Integration")]
        [LoadScene(TestScene)]
        public async Task OnError_ParallelActionAfterReplayCompletedWithActionSequenceWindow_StateStaysStopped()
        {
            var config = CreateConfig();
            config.Verbose = false;
            config.LogException = false;
            config.ReplayableTypes.Add(typeof(StubParallelActionThatCallsOnError));
            var sut = ReplayController.Instance;
            await sut.StartReplayAsync(config);

            sut.OnError(new ApplicationException(), new StubParallelActionThatCallsOnError());

            Assert.That(sut.State, Is.EqualTo(ReplayState.Stopped));
            LogAssert.Expect(LogType.Warning, new Regex(@"ReplayController: Not completed parallel action: .+"));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        [Category("Integration")]
        [LoadScene(TestScene)]
        public async Task StartReplayAsync_DelayByFrameCountWithActionSequenceWindow_ActionsIntervalIsCapturedFrames()
        {
            const int CapturedInterval = 3; // shorter than the icon scroll of the action sequence window
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            File.WriteAllText(path, ClickButtonYaml + $@"---
!ClickAction
frameCount: {1 + CapturedInterval}
unscaledTime: 0
screenshot: null
clickTarget: !ReplayableObject
  name: Button
  path: /Canvas/Button
clickPosition: [0, 0]
");
            var config = new Config
            {
                FilePath = path, ShowActionSequenceWindow = true, DelayMode = DelayMode.DelayByFrameCount,
            };
            var spyButton = await GetSpyButtonAsync();
            var clickedFrames = new List<int>();
            spyButton.GetComponent<UnityEngine.UI.Button>().onClick
                .AddListener(() => clickedFrames.Add(Time.frameCount));

            await ReplayController.Instance.StartReplayAsync(config);

            Assert.That(clickedFrames[1] - clickedFrames[0], Is.EqualTo(CapturedInterval).Within(1));
        }

        private const string ActionSequenceWindowName = "ActionSequenceWindow(Clone)";

        private static void ErrorOnParallelAction(ReplayController controller)
        {
            controller.OnError(new ApplicationException(), new StubParallelActionThatCallsOnError());
        }

        private static async Task ArrangeStateAsync(ReplayController controller, ReplayState state,
            SpyLogger spyLogger, CancellationToken cancellationToken)
        {
            if (state is ReplayState.Paused or ReplayState.Stepping)
            {
                await UniTask.WaitUntil(() => spyLogger.Logs.Any(x => x.Message.Contains("!ClickAction")),
                    cancellationToken: cancellationToken).Timeout(TimeSpan.FromSeconds(5));
                await UniTask.NextFrame(cancellationToken); // the action is finding its target past the Delayer
                controller.Pause();
                if (state == ReplayState.Stepping) controller.Step();
            }
            else
            {
                await ReplayStateUtil.WaitFor(ReplayState.PausedOnError);
                if (state == ReplayState.Retrying) controller.Retry();
            }

            Assume.That(controller.State, Is.EqualTo(state));
        }

        [TestCase(ReplayState.Paused)]
        [TestCase(ReplayState.Stepping)]
        [TestCase(ReplayState.PausedOnError)]
        [TestCase(ReplayState.Retrying)]
        [Category("Integration")]
        [LoadScene(TestScene)]
        public async Task OnError_ParallelActionWhileReplayStateWithActionSequenceWindow_StateToPaused(
            ReplayState state)
        {
            var yaml = state is ReplayState.Paused or ReplayState.Stepping
                ? ClickNotExistObjectYaml
                : TimesOutOnRetryYaml;
            var spyLogger = new SpyLogger();
            var config = CreateAutoSkipConfig(yaml, spyLogger, showActionSequenceWindow: true);
            config.TimeoutSeconds = LongFinderTimeoutSeconds;
            var sut = ReplayController.Instance;
            using var cts = new CancellationTokenSource();
            var task = sut.StartReplayAsync(config, cts.Token);
            await ArrangeStateAsync(sut, state, spyLogger, cts.Token);

            ErrorOnParallelAction(sut);

            Assert.That(sut.State, Is.EqualTo(ReplayState.Paused));
            await s_finder.FindByNameAsync(ActionSequenceWindowName, reachable: false,
                cancellationToken: cts.Token); // the window is shown

            // tear down
            cts.Cancel();
            await AsyncAssert.CatchAsync<OperationCanceledException>(() => task);
        }

        [Test]
        [Category("Integration")]
        [LoadScene(TestScene)]
        public async Task OnError_ParallelActionAfterReplayCompletedWithoutActionSequenceWindow_StateStaysStopped()
        {
            var config = CreateAutoSkipConfig(NextNoteActionYaml, new SpyLogger(), showActionSequenceWindow: false);
            var sut = ReplayController.Instance;
            await sut.StartReplayAsync(config);

            ErrorOnParallelAction(sut);

            Assert.That(sut.State, Is.EqualTo(ReplayState.Stopped));
        }

        [Test]
        [Category("Integration")]
        [LoadScene(TestScene)]
        public async Task
            OnError_ParallelActionInSecondReplayAfterCompletedReplayWithActionSequenceWindow_StateToPaused()
        {
            var spyLogger = new SpyLogger();
            var completedConfig = CreateAutoSkipConfig(NextNoteActionYaml, spyLogger, showActionSequenceWindow: true);
            var sut = ReplayController.Instance;
            await sut.StartReplayAsync(completedConfig);

            var config = CreateAutoSkipConfig(ClickNotExistObjectYaml, spyLogger, showActionSequenceWindow: true);
            config.TimeoutSeconds = LongFinderTimeoutSeconds;
            using var cts = new CancellationTokenSource();
            var task = sut.StartReplayAsync(config, cts.Token);
            await ArrangeStateAsync(sut, ReplayState.Paused, spyLogger, cts.Token);
            sut.Resume();

            ErrorOnParallelAction(sut);

            Assert.That(sut.State, Is.EqualTo(ReplayState.Paused));
            await s_finder.FindByNameAsync(ActionSequenceWindowName, reachable: false,
                cancellationToken: cts.Token); // the window is shown

            // tear down
            cts.Cancel();
            await AsyncAssert.CatchAsync<OperationCanceledException>(() => task);
        }

        [Test]
        [Category("Integration")]
        [LoadScene(TestScene)]
        public async Task StartReplayAsync_CompletedWithActionSequenceWindow_ActionSequenceWindowIsDisposed()
        {
            var config = CreateConfig();
            config.Verbose = false;
            var sut = ReplayController.Instance;
            await sut.StartReplayAsync(config);
            await UniTask.NextFrame(); // Object.Destroy takes effect at the end of the frame

            Assert.That(GameObject.Find(ActionSequenceWindowName), Is.Null);
        }

        [Test]
        [Category("Integration")]
        [LoadScene(TestScene)]
        public async Task OnError_ParallelActionAfterReplayCompleted_LogsNotCompletedWarning()
        {
            var spyLogger = new SpyLogger();
            var config = CreateAutoSkipConfig(NextNoteActionYaml, spyLogger, showActionSequenceWindow: true);
            var sut = ReplayController.Instance;
            await sut.StartReplayAsync(config);

            ErrorOnParallelAction(sut);

            Assert.That(Warnings(spyLogger), Has.Some.StartsWith("Not completed parallel action: "));
        }

        [Test]
        [Category("Integration")]
        [LoadScene(TestScene)]
        public async Task OnError_ParallelActionAfterReplayStoppedWithActionSequenceWindow_StateStaysStopped()
        {
            var spyLogger = new SpyLogger();
            var config = CreateAutoSkipConfig(ClickNotExistObjectYaml, spyLogger, showActionSequenceWindow: true);
            config.TimeoutSeconds = LongFinderTimeoutSeconds;
            var sut = ReplayController.Instance;
            var task = sut.StartReplayAsync(config);
            await ArrangeStateAsync(sut, ReplayState.Paused, spyLogger, CancellationToken.None);
            sut.Stop();
            await AsyncAssert.CatchAsync<OperationCanceledException>(() => task);

            ErrorOnParallelAction(sut);

            Assert.That(sut.State, Is.EqualTo(ReplayState.Stopped));
        }

        [Test]
        [Category("Integration")]
        [LoadScene(TestScene)]
        public async Task StartReplayAsync_ThrowsExceptionInParallelAction_WithActionSequenceWindow_StateToPaused()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(path, @"---
!StubParallelActionThatThrowsException
frameCount: 2
unscaledTime: 1.23
screenshot: null
actionId: 0
actionPhase: start
---
!StubParallelActionThatThrowsException
frameCount: 4
unscaledTime: 5.67
screenshot: null
actionId: 0
actionPhase: end
---
!NoteAction
notes: 'foo'
frameCount: 30
unscaledTime: 1.0
screenshot:
");
            var config = new Config { FilePath = path, LogException = true };
            config.ReplayableTypes.Add(typeof(StubParallelActionThatThrowsException));
            var controller = ReplayController.Instance;
            var task = controller.StartReplayAsync(config);

            LogAssert.Expect(LogType.Warning,
                new Regex(@"ReplayController: Not completed parallel action: .+\n[\s\S]*actionPhase: end[\s\S]*"));
            LogAssert.Expect(LogType.Exception, "ApplicationException: Throw exception in ReplayActionAsync");

            await ReplayStateUtil.WaitFor(ReplayState.Paused);

            // tear down
            controller.Stop();
            await task;
        }

        [Test]
        [Category("Integration")]
        [LoadScene(TestScene)]
        public async Task StartReplayAsync_ThrowsExceptionInParallelAction_WithoutActionSequenceWindow_StateToStopped()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(path, @"---
!StubParallelActionThatThrowsException
frameCount: 2
unscaledTime: 1.23
screenshot: null
actionId: 0
actionPhase: start
---
!StubParallelActionThatThrowsException
frameCount: 4
unscaledTime: 5.67
screenshot: null
actionId: 0
actionPhase: end
");
            var config = new Config { FilePath = path, ShowActionSequenceWindow = false };
            config.ReplayableTypes.Add(typeof(StubParallelActionThatThrowsException));
            var controller = ReplayController.Instance;
            var task = controller.StartReplayAsync(config);

            LogAssert.Expect(LogType.Warning,
                new Regex(@"ReplayController: Not completed parallel action: .+\n[\s\S]*actionPhase: end[\s\S]*"));
            LogAssert.Expect(LogType.Warning, new Regex(@"ReplayController: Parallel action failed.+"));
            LogAssert.Expect(LogType.Exception, "ApplicationException: Throw exception in ReplayActionAsync");

            await ReplayStateUtil.WaitFor(ReplayState.Stopped);

            // tear down
            await task;
        }

        public enum FinderTimeoutReason
        {
            NotFound,
            NotReachable,
            NotInteractable,
        }

        public enum ParallelErrorPath
        {
            CallsOnError,
            ThrowsExceptionAwaitedByEnd,
        }

        private static readonly Dictionary<FinderTimeoutReason, Action<GameObject>> s_arrangeFinderTimeout = new()
        {
            { FinderTimeoutReason.NotFound, button => button.SetActive(false) },
            {
                FinderTimeoutReason.NotReachable,
                button => button.transform.position = new Vector3(-10000f, -10000f, 0f) // off-screen
            },
            {
                FinderTimeoutReason.NotInteractable,
                button => button.GetComponent<UnityEngine.UI.Button>().interactable = false
            },
        };

        private static readonly Dictionary<FinderTimeoutReason, string> s_finderTimeoutMessages = new()
        {
            { FinderTimeoutReason.NotFound, "is not found" },
            { FinderTimeoutReason.NotReachable, "but not reachable" },
            { FinderTimeoutReason.NotInteractable, "but not interactable" },
        };

        private static readonly Dictionary<ParallelErrorPath, string> s_parallelStubTags = new()
        {
            { ParallelErrorPath.CallsOnError, nameof(StubParallelActionThatCallsOnError) },
            { ParallelErrorPath.ThrowsExceptionAwaitedByEnd, nameof(StubParallelActionThatThrowsException) },
        };

        // The entry whose ReplayActionAsync (Start) or await (End) reports the error.
        private static readonly Dictionary<ParallelErrorPath, ParallelActionPhase> s_erroredPhases = new()
        {
            { ParallelErrorPath.CallsOnError, ParallelActionPhase.Start },
            { ParallelErrorPath.ThrowsExceptionAwaitedByEnd, ParallelActionPhase.End },
        };

        private const string AutoSkippableClickButtonYaml = @"---
!ClickAction
autoSkippable: true
frameCount: 0
unscaledTime: 0
screenshot: null
clickTarget: !ReplayableObject
  name: Button
  path: /Canvas/Button
clickPosition: [0, 0]
";

        // frameCount 1 makes the Delayer wait one frame with the cancellation token under DelayByFrameCount,
        // so a cancelled replay stops before this action.
        private const string ClickButtonYaml = @"---
!ClickAction
frameCount: 1
unscaledTime: 0
screenshot: null
clickTarget: !ReplayableObject
  name: Button
  path: /Canvas/Button
clickPosition: [0, 0]
";

        private const string NextNoteActionYaml = @"---
!NoteAction
notes: next
frameCount: 0
unscaledTime: 0
screenshot: null
";

        private const string NextNoteActionLog = "Note: next";

        private static string CreateThrowingActionYaml(bool autoSkippable, Type exceptionType)
        {
            return $@"---
!StubActionThatThrowsException
autoSkippable: {autoSkippable.ToString().ToLowerInvariant()}
exceptionType: {exceptionType.Name}
frameCount: 0
unscaledTime: 0
screenshot: null
";
        }

        private static string CreateParallelActionPairYaml(ParallelErrorPath errorPath, bool autoSkippable,
            Type exceptionType)
        {
            var tag = s_parallelStubTags[errorPath];
            var autoSkippableValue = autoSkippable.ToString().ToLowerInvariant();
            return $@"---
!{tag}
autoSkippable: {autoSkippableValue}
exceptionType: {exceptionType.Name}
frameCount: 0
unscaledTime: 0
screenshot: null
actionId: 0
actionPhase: start
---
!{tag}
autoSkippable: {autoSkippableValue}
exceptionType: {exceptionType.Name}
frameCount: 0
unscaledTime: 0
screenshot: null
actionId: 0
actionPhase: end
";
        }

        private static Config CreateAutoSkipConfig(string yaml, SpyLogger spyLogger, bool showActionSequenceWindow)
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            File.WriteAllText(path, yaml);
            var config = new Config
            {
                FilePath = path,
                ShowActionSequenceWindow = showActionSequenceWindow,
                DelayMode = DelayMode.DelayByFrameCount,
                TimeoutSeconds = 0.1f, // shortens the finder timeout; the outcome does not depend on it
                Logger = spyLogger,
                Verbose = true,
            };
            config.ReplayableTypes.Add(typeof(StubActionThatThrowsException));
            config.ReplayableTypes.Add(typeof(StubActionThatTimesOutOnRetry));
            config.ReplayableTypes.Add(typeof(StubParallelActionThatCallsOnError));
            config.ReplayableTypes.Add(typeof(StubParallelActionThatThrowsException));
            return config;
        }

        private static async Task ArrangeFinderTimeoutAsync(FinderTimeoutReason reason)
        {
            var result = await s_finder.FindByNameAsync("Button", reachable: false);
            s_arrangeFinderTimeout[reason](result.GameObject);
            await Awaitable.NextFrameAsync();
        }

        private static async Task<SpyButton> GetSpyButtonAsync()
        {
            var result = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyButton)),
                reachable: false, interactable: false);
            return result.GameObject.GetComponent<SpyButton>();
        }

        private static async Task<UI.ActionIcon[]> GetActionIconsAsync()
        {
            var result = await s_finder.FindByNameAsync(ActionSequenceWindowName, reachable: false);
            return result.GameObject.GetComponentsInChildren<UI.ActionIcon>()
                .Where(x => x.gameObject.name != ActionSequenceWindowName).ToArray();
        }

        private static IEnumerable<string> Warnings(SpyLogger spyLogger)
        {
            return spyLogger.Logs.Where(x => x.LogType == LogType.Warning).Select(x => x.Message);
        }

        [TestCase(FinderTimeoutReason.NotFound)]
        [TestCase(FinderTimeoutReason.NotReachable)]
        [TestCase(FinderTimeoutReason.NotInteractable)]
        [Category("Acceptance")]
        [LoadScene(TestScene)]
        public async Task StartReplayAsync_AutoSkippableActionTimesOut_WithActionSequenceWindow_ReplaysNextAction(
            FinderTimeoutReason reason)
        {
            await ArrangeFinderTimeoutAsync(reason);
            var spyLogger = new SpyLogger();
            var config = CreateAutoSkipConfig(AutoSkippableClickButtonYaml + NextNoteActionYaml, spyLogger,
                showActionSequenceWindow: true);
            var controller = ReplayController.Instance;

            var task = controller.StartReplayAsync(config);
            await ReplayStateUtil.WaitFor(ReplayState.Stopped);
            await task;

            Assume.That(Warnings(spyLogger), Has.Some.Contains(s_finderTimeoutMessages[reason]));
            Assert.That(controller.State, Is.EqualTo(ReplayState.Stopped), "state");
            Assert.That(spyLogger.Logs,
                Has.Some.Matches<(LogType, string Message)>(x => x.Message == NextNoteActionLog),
                "next action");
        }

        [TestCase(FinderTimeoutReason.NotFound)]
        [TestCase(FinderTimeoutReason.NotReachable)]
        [TestCase(FinderTimeoutReason.NotInteractable)]
        [Category("Acceptance")]
        [LoadScene(TestScene)]
        public async Task StartReplayAsync_AutoSkippableActionTimesOut_WithoutActionSequenceWindow_ReplaysNextAction(
            FinderTimeoutReason reason)
        {
            await ArrangeFinderTimeoutAsync(reason);
            var spyLogger = new SpyLogger();
            var config = CreateAutoSkipConfig(AutoSkippableClickButtonYaml + NextNoteActionYaml, spyLogger,
                showActionSequenceWindow: false);
            var controller = ReplayController.Instance;

            var actual = await AsyncAssert.CatchAsync<Exception>(() => controller.StartReplayAsync(config));

            Assume.That(Warnings(spyLogger), Has.Some.Contains(s_finderTimeoutMessages[reason]));
            Assert.That(actual, Is.Null, "exception");
            Assert.That(spyLogger.Logs,
                Has.Some.Matches<(LogType, string Message)>(x => x.Message == NextNoteActionLog),
                "next action");
        }

        [Test]
        [Category("Acceptance")]
        [LoadScene(TestScene)]
        public async Task StartReplayAsync_AutoSkippableActionTimesOut_LogsWarning()
        {
            await ArrangeFinderTimeoutAsync(FinderTimeoutReason.NotFound);
            var spyLogger = new SpyLogger();
            var config = CreateAutoSkipConfig(AutoSkippableClickButtonYaml, spyLogger,
                showActionSequenceWindow: false);
            var controller = ReplayController.Instance;

            await AsyncAssert.CatchAsync<Exception>(() => controller.StartReplayAsync(config));

            Assert.That(Warnings(spyLogger).ToArray(), Has.Length.EqualTo(1).And.All.StartsWith("Auto-skipped"));
        }

        [Test]
        [Category("Acceptance")]
        [LoadScene(TestScene)]
        public async Task
            StartReplayAsync_AutoSkippableActionTimesOut_WithActionSequenceWindow_ShowsSkippedOnActionIcon()
        {
            await ArrangeFinderTimeoutAsync(FinderTimeoutReason.NotFound);
            var spyLogger = new SpyLogger();
            var yaml = AutoSkippableClickButtonYaml + CreateThrowingActionYaml(false, typeof(ApplicationException));
            var config = CreateAutoSkipConfig(yaml, spyLogger, showActionSequenceWindow: true);
            var controller = ReplayController.Instance;
            var task = controller.StartReplayAsync(config);

            await ReplayStateUtil.WaitFor(ReplayState.PausedOnError); // the action after the auto-skipped one
            var actionIcons = await GetActionIconsAsync();

            Assert.That(actionIcons.Single(x => x.Action is ClickAction).OnAutoSkipped, Is.True, "auto-skipped action");
            Assert.That(actionIcons.Where(x => x.Action is not ClickAction),
                Has.None.Matches<UI.ActionIcon>(x => x.OnAutoSkipped), "other actions");

            // tear down
            controller.Stop();
            await task;
        }

        [TestCase(true, typeof(ApplicationException))]
        [TestCase(false, typeof(TimeoutException))]
        public async Task StartReplayAsync_AutoSkipConditionNotMet_WithActionSequenceWindow_StateToPausedOnError(
            bool autoSkippable, Type exceptionType)
        {
            var spyLogger = new SpyLogger();
            var config = CreateAutoSkipConfig(CreateThrowingActionYaml(autoSkippable, exceptionType), spyLogger,
                showActionSequenceWindow: true);
            var controller = ReplayController.Instance;
            var task = controller.StartReplayAsync(config);

            await ReplayStateUtil.WaitFor(ReplayState.PausedOnError);

            // tear down
            controller.Stop();
            await task;
        }

        [TestCase(true, typeof(ApplicationException))]
        [TestCase(false, typeof(TimeoutException))]
        public async Task StartReplayAsync_AutoSkipConditionNotMet_WithoutActionSequenceWindow_RethrowsActionException(
            bool autoSkippable, Type exceptionType)
        {
            var spyLogger = new SpyLogger();
            var config = CreateAutoSkipConfig(CreateThrowingActionYaml(autoSkippable, exceptionType), spyLogger,
                showActionSequenceWindow: false);
            var controller = ReplayController.Instance;

            var actual = await AsyncAssert.CatchAsync<Exception>(() => controller.StartReplayAsync(config));

            Assert.That(actual, Is.TypeOf(exceptionType));
        }

        [TestCase(ParallelErrorPath.CallsOnError)]
        [TestCase(ParallelErrorPath.ThrowsExceptionAwaitedByEnd)]
        [Category("Acceptance")]
        [LoadScene(TestScene)]
        public async Task
            StartReplayAsync_AutoSkippableParallelActionTimesOut_WithActionSequenceWindow_ReplaysNextAction(
                ParallelErrorPath errorPath)
        {
            var spyLogger = new SpyLogger();
            var yaml = CreateParallelActionPairYaml(errorPath, true, typeof(TimeoutException)) + ClickButtonYaml;
            var config = CreateAutoSkipConfig(yaml, spyLogger, showActionSequenceWindow: true);
            var controller = ReplayController.Instance;

            var task = controller.StartReplayAsync(config);
            await ReplayStateUtil.WaitFor(ReplayState.Stopped);
            await task;

            var spyButton = await GetSpyButtonAsync();
            Assert.That(controller.State, Is.EqualTo(ReplayState.Stopped), "state");
            Assert.That(spyButton.WasClicked, Is.True, "next action");
        }

        [TestCase(ParallelErrorPath.CallsOnError)]
        [TestCase(ParallelErrorPath.ThrowsExceptionAwaitedByEnd)]
        [Category("Acceptance")]
        [LoadScene(TestScene)]
        public async Task
            StartReplayAsync_AutoSkippableParallelActionTimesOut_WithoutActionSequenceWindow_ReplaysNextAction(
                ParallelErrorPath errorPath)
        {
            var spyLogger = new SpyLogger();
            var yaml = CreateParallelActionPairYaml(errorPath, true, typeof(TimeoutException)) + ClickButtonYaml;
            var config = CreateAutoSkipConfig(yaml, spyLogger, showActionSequenceWindow: false);
            var controller = ReplayController.Instance;

            var actual = await AsyncAssert.CatchAsync<Exception>(() => controller.StartReplayAsync(config));

            var spyButton = await GetSpyButtonAsync();
            Assert.That(actual, Is.Null, "exception");
            Assert.That(spyButton.WasClicked, Is.True, "next action");
        }

        [TestCase(ParallelErrorPath.CallsOnError)]
        [TestCase(ParallelErrorPath.ThrowsExceptionAwaitedByEnd)]
        [Category("Acceptance")]
        public async Task StartReplayAsync_AutoSkippableParallelActionTimesOut_LogsWarning(ParallelErrorPath errorPath)
        {
            var spyLogger = new SpyLogger();
            var config = CreateAutoSkipConfig(CreateParallelActionPairYaml(errorPath, true, typeof(TimeoutException)),
                spyLogger, showActionSequenceWindow: false);
            var controller = ReplayController.Instance;

            await AsyncAssert.CatchAsync<Exception>(() => controller.StartReplayAsync(config));

            Assert.That(Warnings(spyLogger).ToArray(), Has.Length.EqualTo(1).And.All.StartsWith("Auto-skipped"));
        }

        [TestCase(ParallelErrorPath.CallsOnError)]
        [TestCase(ParallelErrorPath.ThrowsExceptionAwaitedByEnd)]
        [Category("Acceptance")]
        public async Task
            StartReplayAsync_AutoSkippableParallelActionTimesOut_WithActionSequenceWindow_ShowsSkippedOnActionIcon(
                ParallelErrorPath errorPath)
        {
            var spyLogger = new SpyLogger();
            var yaml = CreateParallelActionPairYaml(errorPath, true, typeof(TimeoutException))
                       + CreateThrowingActionYaml(false, typeof(ApplicationException));
            var config = CreateAutoSkipConfig(yaml, spyLogger, showActionSequenceWindow: true);
            var controller = ReplayController.Instance;
            var task = controller.StartReplayAsync(config);

            await ReplayStateUtil.WaitFor(ReplayState.PausedOnError); // the action after the auto-skipped one
            var actionIcons = await GetActionIconsAsync();
            var erroredIcon = actionIcons.Single(x =>
                x.Action is ParallelReplayableAction action && action.ActionPhase == s_erroredPhases[errorPath]);

            Assert.That(erroredIcon.OnAutoSkipped, Is.True, "auto-skipped action");
            Assert.That(actionIcons.Where(x => x != erroredIcon),
                Has.None.Matches<UI.ActionIcon>(x => x.OnAutoSkipped), "other actions");

            // tear down
            controller.Stop();
            await task;
        }

        [TestCase(true, typeof(ApplicationException), ParallelErrorPath.CallsOnError)]
        [TestCase(true, typeof(ApplicationException), ParallelErrorPath.ThrowsExceptionAwaitedByEnd)]
        [TestCase(false, typeof(TimeoutException), ParallelErrorPath.CallsOnError)]
        [TestCase(false, typeof(TimeoutException), ParallelErrorPath.ThrowsExceptionAwaitedByEnd)]
        public async Task StartReplayAsync_ParallelAutoSkipConditionNotMet_WithActionSequenceWindow_StateToPaused(
            bool autoSkippable, Type exceptionType, ParallelErrorPath errorPath)
        {
            var spyLogger = new SpyLogger();
            // the following action keeps the replay from completing while it is Paused
            var yaml = CreateParallelActionPairYaml(errorPath, autoSkippable, exceptionType) + NextNoteActionYaml;
            var config = CreateAutoSkipConfig(yaml, spyLogger, showActionSequenceWindow: true);
            var controller = ReplayController.Instance;
            var task = controller.StartReplayAsync(config);

            await ReplayStateUtil.WaitFor(ReplayState.Paused);

            // tear down
            controller.Stop();
            await task;
        }

        [TestCase(true, typeof(ApplicationException), ParallelErrorPath.CallsOnError)]
        [TestCase(true, typeof(ApplicationException), ParallelErrorPath.ThrowsExceptionAwaitedByEnd)]
        [TestCase(false, typeof(TimeoutException), ParallelErrorPath.CallsOnError)]
        [TestCase(false, typeof(TimeoutException), ParallelErrorPath.ThrowsExceptionAwaitedByEnd)]
        [LoadScene(TestScene)]
        public async Task StartReplayAsync_ParallelAutoSkipConditionNotMet_WithoutActionSequenceWindow_CancelsReplay(
            bool autoSkippable, Type exceptionType, ParallelErrorPath errorPath)
        {
            var spyLogger = new SpyLogger();
            var yaml = CreateParallelActionPairYaml(errorPath, autoSkippable, exceptionType) + ClickButtonYaml;
            var config = CreateAutoSkipConfig(yaml, spyLogger, showActionSequenceWindow: false);
            var controller = ReplayController.Instance;

            var actual = await AsyncAssert.CatchAsync<OperationCanceledException>(() =>
                controller.StartReplayAsync(config));

            var spyButton = await GetSpyButtonAsync();
            Assert.That(actual, Is.Not.Null, "cancelled");
            Assert.That(spyButton.WasClicked, Is.False, "next action");
            Assert.That(controller.State, Is.EqualTo(ReplayState.Stopped), "state");
        }

        [TestCase(true, typeof(ApplicationException))]
        [TestCase(false, typeof(TimeoutException))]
        public async Task Step_AutoSkipConditionNotMet_StateToPausedOnError(bool autoSkippable, Type exceptionType)
        {
            var spyLogger = new SpyLogger();
            var config = CreateAutoSkipConfig(CreateThrowingActionYaml(autoSkippable, exceptionType), spyLogger,
                showActionSequenceWindow: true);
            var controller = ReplayController.Instance;
            var task = controller.StartReplayAsync(config);
            controller.Pause();
            await ReplayStateUtil.WaitFor(ReplayState.Paused);

            controller.Step();
            await ReplayStateUtil.WaitFor(ReplayState.PausedOnError);

            // tear down
            controller.Stop();
            await task;
        }

        [TestCase(true, typeof(ApplicationException))]
        [TestCase(false, typeof(TimeoutException))]
        public async Task Retry_AutoSkipConditionNotMet_StateToPausedOnError(bool autoSkippable, Type exceptionType)
        {
            var spyLogger = new SpyLogger();
            var config = CreateAutoSkipConfig(CreateThrowingActionYaml(autoSkippable, exceptionType), spyLogger,
                showActionSequenceWindow: true);
            var controller = ReplayController.Instance;
            var task = controller.StartReplayAsync(config);
            await ReplayStateUtil.WaitFor(ReplayState.PausedOnError);

            controller.Retry();
            await ReplayStateUtil.WaitFor(ReplayState.PausedOnError);

            // tear down
            controller.Stop();
            await task;
        }

        // A finder timeout long enough to pause the action while it runs, and short enough to wait for its error.
        private const float PausableFinderTimeoutSeconds = 1f;

        [Test]
        public async Task Pause_WhileActionRunsAndAutoSkipConditionNotMet_StateToPausedOnError()
        {
            var spyLogger = new SpyLogger();
            var config = CreateAutoSkipConfig(ClickNotExistObjectYaml, spyLogger, showActionSequenceWindow: true);
            config.TimeoutSeconds = PausableFinderTimeoutSeconds;
            var controller = ReplayController.Instance;
            var task = controller.StartReplayAsync(config);
            await UniTask.WaitUntil(() => spyLogger.Logs.Any(x => x.Message.Contains("!ClickAction")))
                .Timeout(TimeSpan.FromSeconds(5));
            await UniTask.NextFrame(); // the action is finding its target past the Delayer

            controller.Pause();
            await ReplayStateUtil.WaitFor(ReplayState.PausedOnError);

            // tear down
            controller.Stop();
            await task;
        }

        [Test]
        [Category("Acceptance")]
        [LoadScene(TestScene)]
        public async Task Step_AutoSkippableActionTimesOut_StateToPaused()
        {
            await ArrangeFinderTimeoutAsync(FinderTimeoutReason.NotFound);
            var spyLogger = new SpyLogger();
            var config = CreateAutoSkipConfig(AutoSkippableClickButtonYaml + NextNoteActionYaml, spyLogger,
                showActionSequenceWindow: true);
            var controller = ReplayController.Instance;
            using var cts = new CancellationTokenSource();
            var task = controller.StartReplayAsync(config, cts.Token);
            controller.Pause();
            await ReplayStateUtil.WaitFor(ReplayState.Paused);

            controller.Step();
            await UniTask.WaitUntil(() => spyLogger.Logs.Any(x => x.Message.StartsWith("Auto-skipped")),
                cancellationToken: cts.Token).Timeout(TimeSpan.FromSeconds(5));
            // gives a wrongly resumed replay the frames to reach the next action
            await UniTask.DelayFrame(10, cancellationToken: cts.Token);

            Assert.That(controller.State, Is.EqualTo(ReplayState.Paused), "state");
            Assert.That(spyLogger.Logs,
                Has.None.Matches<(LogType, string Message)>(x => x.Message == NextNoteActionLog),
                "next action");

            // tear down
            cts.Cancel();
            await task;
        }

        [Test]
        [Category("Acceptance")]
        public async Task Retry_AutoSkippableActionTimesOutWhileRetrying_StateToReplaying()
        {
            var spyLogger = new SpyLogger();
            var yaml = @"---
!StubActionThatTimesOutOnRetry
autoSkippable: true
frameCount: 0
unscaledTime: 0
screenshot: null
" + NextNoteActionYaml;
            var config = CreateAutoSkipConfig(yaml, spyLogger, showActionSequenceWindow: true);
            var controller = ReplayController.Instance;
            var task = controller.StartReplayAsync(config);
            await ReplayStateUtil.WaitFor(ReplayState.PausedOnError); // the first replay throws ApplicationException

            controller.Retry();
            await ReplayStateUtil.WaitFor(ReplayState.Replaying); // fails on timeout while it keeps Retrying
            await task;

            Assert.That(spyLogger.Logs,
                Has.Some.Matches<(LogType, string Message)>(x => x.Message == NextNoteActionLog));
        }

        // A finder timeout long enough for the action to still be running while the test acts on the State.
        private const float LongFinderTimeoutSeconds = 10f;

        private const string TimesOutOnRetryYaml = @"---
!StubActionThatTimesOutOnRetry
frameCount: 0
unscaledTime: 0
screenshot: null
";

        private const string ClickNotExistObjectYaml = @"---
!ClickAction
frameCount: 0
unscaledTime: 0
screenshot: null
clickTarget: !ReplayableObject
  name: NotExistObject
  path: /NotExistObject
clickPosition: [0, 0]
";

        private static void AutoSkipParallelAction(ReplayController controller)
        {
            controller.OnError(new TimeoutException(), new StubParallelActionThatCallsOnError { AutoSkippable = true });
        }

        [Test]
        public async Task OnError_AutoSkippableParallelActionTimesOutWhileStepping_StateStaysStepping()
        {
            var spyLogger = new SpyLogger();
            var config = CreateAutoSkipConfig(ClickNotExistObjectYaml, spyLogger, showActionSequenceWindow: true);
            config.TimeoutSeconds = LongFinderTimeoutSeconds;
            var controller = ReplayController.Instance;
            using var cts = new CancellationTokenSource();
            var task = controller.StartReplayAsync(config, cts.Token);
            await UniTask.WaitUntil(() => spyLogger.Logs.Any(x => x.Message.Contains("!ClickAction")),
                cancellationToken: cts.Token).Timeout(TimeSpan.FromSeconds(5));
            await UniTask.NextFrame(cts.Token); // the action is finding its target past the Delayer
            controller.Pause();
            controller.Step(); // Stepping while the action is still running, as when Step is pressed mid-action
            Assume.That(controller.State, Is.EqualTo(ReplayState.Stepping));

            AutoSkipParallelAction(controller);

            Assert.That(controller.State, Is.EqualTo(ReplayState.Stepping));

            // tear down
            cts.Cancel();
            await AsyncAssert.CatchAsync<OperationCanceledException>(() => task);
        }

        [Test]
        public async Task OnError_AutoSkippableParallelActionTimesOutWhileRetrying_StateStaysRetrying()
        {
            var config = CreateAutoSkipConfig(TimesOutOnRetryYaml, new SpyLogger(), showActionSequenceWindow: true);
            config.TimeoutSeconds = LongFinderTimeoutSeconds;
            var controller = ReplayController.Instance;
            using var cts = new CancellationTokenSource();
            var task = controller.StartReplayAsync(config, cts.Token);
            await ReplayStateUtil.WaitFor(ReplayState.PausedOnError); // the first replay throws ApplicationException
            controller.Retry(); // the retry keeps finding until the long finder timeout

            AutoSkipParallelAction(controller);

            Assert.That(controller.State, Is.EqualTo(ReplayState.Retrying));

            // tear down
            cts.Cancel();
            await AsyncAssert.CatchAsync<OperationCanceledException>(() => task);
        }
    }
}
