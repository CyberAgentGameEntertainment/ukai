// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Operators;
using TestHelper.UI.Paginators;
using Ukai.Internals;
using Ukai.TestDoubles;
using UnityEngine;
using UnityEngine.UI;

namespace Ukai
{
    [TestFixture]
    [Category("Integration")]
    public class UiControllerTest
    {
        private static readonly GameObjectFinder s_finder = new();

        [SetUp]
        public async Task SetUp()
        {
            await CaptureController.DisposeInstanceAsync();
            ReplayController.DisposeInstance();
            UiController.DisposeInstance();
            UI.UkaiCanvas.DisposeInstance();
        }

        [TearDown]
        public async Task TearDown()
        {
            await CaptureController.DisposeInstanceAsync();
            ReplayController.DisposeInstance();
            UiController.DisposeInstance();
            UI.UkaiCanvas.DisposeInstance();
        }

        private static string CreateTempYamlFile()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            File.WriteAllText(path, @"---
!NoteAction
notes: uicontroller-test
frameCount: 30
unscaledTime: 1.0
screenshot: null
");
            return path;
        }

        private static async UniTask Click(string name)
        {
            var matcher = new ComponentMatcher(componentType: typeof(Button), name: name);
            var finderResult = await s_finder.FindByMatcherAsync(matcher, interactable: true);
            Assume.That(finderResult.GameObject, Is.Not.Null, $"Button '{name}' not found");

            var clickOperator = new UguiClickOperator();
            await clickOperator.OperateAsync(finderResult.GameObject, finderResult.RaycastResult,
                CancellationToken.None);
        }

        private static async UniTask ToggleYamlFileRowAsync(string yamlPath)
        {
            // Paginator: the shared temporaryCachePath directory can hold other tests' leftover
            // files, so the target row can start below the ManageDialog list's scroll fold.
            var scrollResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(ScrollRect), "YamlFileScroll"), reachable: false);
            var paginator = new UguiScrollRectPaginator(scrollResult.GameObject.GetComponent<ScrollRect>());

            var rowName = $"YamlFile:{Path.GetFileNameWithoutExtension(yamlPath)}";
            var matcher = new ComponentMatcher(componentType: typeof(Toggle), name: rowName);
            var finderResult = await s_finder.FindByMatcherAsync(matcher, interactable: true, paginator: paginator);

            var toggleOperator = new UguiToggleOperator();
            await toggleOperator.OperateAsync(finderResult.GameObject, finderResult.RaycastResult,
                CancellationToken.None);
        }

        private static async UniTask TextInput(string name, string value)
        {
            var matcher = new ComponentMatcher(componentType: typeof(InputField), name: name);
            var finderResult = await s_finder.FindByMatcherAsync(matcher);
            Assume.That(finderResult.GameObject, Is.Not.Null, $"InputField '{name}' not found");

            var inputOperator = new UguiTextInputOperator();
            await inputOperator.OperateAsync(finderResult.GameObject, value, CancellationToken.None);
        }

        private static async UniTask AssertTimesOutAsync(Func<UniTask> find, string message)
        {
            TimeoutException? caughtEx = null;
            try
            {
                await find();
            }
            catch (TimeoutException ex)
            {
                caughtEx = ex;
            }

            Assert.That(caughtEx, Is.Not.Null, message);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task OpenCaptureDialogAsync_ClickClose_EndsWithoutCapturing()
        {
            var config = new Config();
            UiController.Instance.OpenCaptureDialogAsync(config).AsUniTask().Forget();
            await Awaitable.NextFrameAsync();

            await Click("CloseButton");
            await Awaitable.NextFrameAsync();

            Assert.That(CaptureController.Instance.IsCapturing, Is.False);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task OpenCaptureDialogAsync_ClickStart_ShowsCapturingWindow()
        {
            var config = new Config();
            UiController.Instance.OpenCaptureDialogAsync(config).AsUniTask().Forget();
            await Awaitable.NextFrameAsync();

            await Click("StartButton");
            await Awaitable.NextFrameAsync();

            var stopButtonMatcher = new ComponentMatcher(typeof(Button), "StopButton");
            var finderResult = await s_finder.FindByMatcherAsync(stopButtonMatcher);
            Assert.That(finderResult.GameObject, Is.Not.Null, "CapturingWindow StopButton should be visible");

            // teardown: stop capture
            await CaptureController.Instance.StopCaptureAsync();
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task OpenCaptureDialogAsync_ClickStop_ShowsMetadataDialog()
        {
            var config = new Config();
            UiController.Instance.OpenCaptureDialogAsync(config).AsUniTask().Forget();
            await Awaitable.NextFrameAsync();

            await Click("StartButton");
            await Awaitable.NextFrameAsync();

            await Click("StopButton");
            await Awaitable.NextFrameAsync();

            // MetadataDialog should now be visible: verify by finding its SaveButton
            var saveButtonMatcher = new ComponentMatcher(typeof(Button), "SaveButton");
            var finderResult = await s_finder.FindByMatcherAsync(saveButtonMatcher);
            Assert.That(finderResult.GameObject, Is.Not.Null, "MetadataDialog SaveButton should be visible");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task OpenCaptureDialogAsync_WhileRunning_ThrowsInvalidOperationException()
        {
            var config = new Config();
            UiController.Instance.OpenCaptureDialogAsync(config).AsUniTask().Forget();
            await Awaitable.NextFrameAsync();

            try
            {
                await UiController.Instance.OpenCaptureDialogAsync(config);
                Assert.Fail("Expected InvalidOperationException to be thrown");
            }
            catch (InvalidOperationException)
            {
                // expected
            }
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task OpenReplayDialogAsync_ClickClose_Ends()
        {
            var path = CreateTempYamlFile();
            var config = new Config { CaptureDataDirectory = Path.GetDirectoryName(path) ?? string.Empty };
            UiController.Instance.OpenReplayDialogAsync(config).AsUniTask().Forget();
            await Awaitable.NextFrameAsync();

            await Click("CloseButton");
            await Awaitable.NextFrameAsync();

            Assert.That(ReplayController.Instance.IsReplaying, Is.False);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task OpenManageDialogAsync_ClickClose_Ends()
        {
            var path = CreateTempYamlFile();
            var config = new Config
                { CaptureDataDirectory = Path.GetDirectoryName(path) ?? string.Empty, FilePath = path };
            UiController.Instance.OpenManageDialogAsync(config).AsUniTask().Forget();
            await Awaitable.NextFrameAsync();

            await Click("CloseButton");
            await Awaitable.NextFrameAsync();

            Assert.That(UiController.Instance.IsRunning, Is.False);

            // Cleanup
            if (File.Exists(path)) File.Delete(path);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task OpenManageDialogAsync_EditThenCloseMetadata_ReturnsToManageDialogWithSelection()
        {
            var path = CreateTempYamlFile();
            var config = new Config
                { CaptureDataDirectory = Path.GetDirectoryName(path) ?? string.Empty, FilePath = path };
            UiController.Instance.OpenManageDialogAsync(config).AsUniTask().Forget();
            await Awaitable.NextFrameAsync();

            // Toggle the captured file's row on (Edit is disabled until exactly one row is checked),
            // then click Edit in ManageDialog → enters MetadataFromManage state
            await ToggleYamlFileRowAsync(path);
            await Click("EditButton");
            await Awaitable.NextFrameAsync();

            // MetadataDialog is now shown; cancel it → returns to ManageDialog
            await Click("CancelButton");
            await Awaitable.NextFrameAsync();

            // ManageDialog should be visible again with CloseButton and EditButton
            var closeMatcher = new ComponentMatcher(typeof(Button), "CloseButton");
            var closeResult = await s_finder.FindByMatcherAsync(closeMatcher, interactable: true);
            Assert.That(closeResult.GameObject, Is.Not.Null,
                "ManageDialog CloseButton should be visible after returning from MetadataDialog");

            // Close ManageDialog to end the flow
            await Click("CloseButton");

            // Cleanup
            if (File.Exists(path)) File.Delete(path);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task OpenReplayDialogAsync_ClickStart_RunsReplay()
        {
            var path = CreateTempYamlFile();
            var config = new Config
            {
                CaptureDataDirectory = Path.GetDirectoryName(path) ?? string.Empty,
                // Pin the replay target: the shared temporaryCachePath directory can hold other tests'
                // leftover YAML files, which the dropdown otherwise defaults to.
                FilePath = path,
                ShowActionSequenceWindow = false,
            };
            var uiTask = UiController.Instance.OpenReplayDialogAsync(config);
            await Awaitable.NextFrameAsync();

            await Click("StartButton");

            // After replay completes ReplayDialog reopens — close it to end the flow
            await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Button), "CloseButton"), interactable: true);
            await Click("CloseButton");
            await uiTask;

            Assert.That(ReplayController.Instance.IsReplaying, Is.False);

            if (File.Exists(path)) File.Delete(path);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ReplayFlow_ReplayCompleted_ReturnsToReplayDialog()
        {
            var path = CreateTempYamlFile();
            var config = new Config
            {
                CaptureDataDirectory = Path.GetDirectoryName(path) ?? string.Empty,
                // Pin the replay target: the shared temporaryCachePath directory can hold other tests'
                // leftover YAML files, which the dropdown otherwise defaults to.
                FilePath = path,
                ShowActionSequenceWindow = false,
            };
            var uiTask = UiController.Instance.OpenReplayDialogAsync(config);
            await Awaitable.NextFrameAsync();

            await Click("StartButton");

            // ReplayDialog should reopen after replay completes
            var closeResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "CloseButton"), interactable: true);
            Assert.That(closeResult.GameObject, Is.Not.Null, "ReplayDialog should reopen after replay completes");

            await Click("CloseButton");
            await uiTask;

            if (File.Exists(path)) File.Delete(path);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ReplayFlow_ReturnToDialog_PreservesYamlSelectionAndSettings()
        {
            var tempDir = Path.Combine(Path.GetTempPath(), $"UkaiReplayPreserve{Guid.NewGuid():N}");
            Directory.CreateDirectory(tempDir);
            const string YamlContent =
                "---\n!NoteAction\nnotes: uicontroller-test\nframeCount: 30\nunscaledTime: 1.0\nscreenshot: null\n";
            var path = Path.Combine(tempDir, "test.yaml");
            await File.WriteAllTextAsync(path, YamlContent);
            var config = new Config
                { CaptureDataDirectory = tempDir, FilePath = path, ShowActionSequenceWindow = false };

            PlayerPrefs.DeleteKey("ukai.ui.replaydialog.timeout");
            PlayerPrefs.Save();

            var uiTask = UiController.Instance.OpenReplayDialogAsync(config);
            await Awaitable.NextFrameAsync();

            await TextInput("FinderTimeout", "42");
            await Click("StartButton");

            // Wait for ReplayDialog to reappear
            await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Button), "CloseButton"), interactable: true);

            Assert.That(PlayerPrefs.GetInt("ukai.ui.replaydialog.timeout", -1), Is.EqualTo(42),
                "Timeout setting should be preserved in PlayerPrefs after replay");
            Assert.That(config.FilePath, Is.EqualTo(path), "config.FilePath should be set to the played yaml");

            await Click("CloseButton");
            await uiTask;

            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ReplayFlow_EditMetadataThenSave_ReturnsToReplayDialog()
        {
            var path = CreateTempYamlFile();
            var config = new Config
                { CaptureDataDirectory = Path.GetDirectoryName(path) ?? string.Empty, FilePath = path };
            var uiTask = UiController.Instance.OpenReplayDialogAsync(config);
            await Awaitable.NextFrameAsync();

            await Click("EditMetadataButton");
            await Awaitable.NextFrameAsync();

            // MetadataDialog should appear — click Save
            await Click("SaveButton");
            await Awaitable.NextFrameAsync();

            // ReplayDialog should be visible again
            var closeResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "CloseButton"), interactable: true);
            Assert.That(closeResult.GameObject, Is.Not.Null,
                "ReplayDialog should reopen after MetadataDialog is saved");

            await Click("CloseButton");
            await uiTask;

            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(config.MetadataPath)) File.Delete(config.MetadataPath);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task OpenReplayDialogAsync_OuterCancellation_ExitsLoop()
        {
            var path = CreateTempYamlFile();
            var config = new Config { CaptureDataDirectory = Path.GetDirectoryName(path) ?? string.Empty };
            using var cts = new CancellationTokenSource();
            var uiTask = UiController.Instance.OpenReplayDialogAsync(config, cts.Token);
            await Awaitable.NextFrameAsync(cts.Token);

            cts.Cancel();

            try
            {
                await uiTask;
                Assert.Fail("Expected OperationCanceledException");
            }
            catch (OperationCanceledException)
            {
                // expected
            }

            Assert.That(UiController.Instance.IsRunning, Is.False);

            if (File.Exists(path)) File.Delete(path);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ReplayFlow_ReplayAborted_ReturnsToReplayDialog()
        {
            // ClickAction (DelayType.DelayBeforeAction) with large frameCount causes
            // DelayByFrameCount loop to run for many frames, ensuring Pause+Stop can be
            // called reliably before the action executes
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            await File.WriteAllTextAsync(path,
                "---\n!ClickAction\nclickTarget: !ReplayableObject\n  name: DummyButton\n  path: /DummyPath/DummyButton\nclickPosition: [0, 0]\nnotes: null\npaginator: null\nframeCount: 10000\nunscaledTime: 1000.0\nscreenshot: null\n");
            PlayerPrefs.DeleteKey("ukai.ui.replaydialog.delay-mode");
            PlayerPrefs.Save();
            var config = new Config
            {
                CaptureDataDirectory = Path.GetDirectoryName(path) ?? string.Empty,
                // Pin the replay target: the shared temporaryCachePath directory can hold other tests'
                // leftover YAML files, which the dropdown otherwise defaults to.
                FilePath = path,
                DelayMode = DelayMode.DelayByFrameCount,
                ShowActionSequenceWindow = false,
            };
            var uiTask = UiController.Instance.OpenReplayDialogAsync(config);
            await Awaitable.NextFrameAsync();

            await Click("StartButton");

            await UniTask.WaitUntil(() => ReplayController.Instance.State == ReplayState.Replaying)
                .Timeout(TimeSpan.FromSeconds(5));
            ReplayController.Instance.Pause();
            ReplayController.Instance.Stop();

            var closeResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "CloseButton"), interactable: true);
            Assert.That(closeResult.GameObject, Is.Not.Null,
                "ReplayDialog should reopen after replay is aborted via Stop");

            await Click("CloseButton");
            await uiTask;

            PlayerPrefs.DeleteKey("ukai.ui.replaydialog.delay-mode");
            PlayerPrefs.Save();
            if (File.Exists(path)) File.Delete(path);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CaptureFlow_Save_KeepsDataAndEnds()
        {
            var config = new Config();
            var capturedPath = config.FilePath;
            var uiTask = UiController.Instance.OpenCaptureDialogAsync(config);
            await Awaitable.NextFrameAsync();

            await Click("StartButton");
            await Awaitable.NextFrameAsync();
            await Click("StopButton");
            await Awaitable.NextFrameAsync();

            await Click("SaveButton");
            await uiTask;

            Assert.That(File.Exists(capturedPath), Is.True, "Captured YAML should be preserved after Save");
            Assert.That(UiController.Instance.IsRunning, Is.False);

            // Cleanup
            if (File.Exists(capturedPath)) File.Delete(capturedPath);
            if (File.Exists(config.MetadataPath)) File.Delete(config.MetadataPath);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CaptureFlow_CancelConfirmed_DiscardsCapturedData()
        {
            var config = new Config();
            var capturedPath = config.FilePath;
            var uiTask = UiController.Instance.OpenCaptureDialogAsync(config);
            await Awaitable.NextFrameAsync();

            await Click("StartButton");
            await Awaitable.NextFrameAsync();
            await Click("StopButton");
            await Awaitable.NextFrameAsync();

            await Click("CancelButton");
            await Awaitable.NextFrameAsync();
            await Click("ConfirmButton");
            await uiTask;

            Assert.That(File.Exists(capturedPath), Is.False, "Captured YAML should be deleted after confirmed cancel");
            Assert.That(UiController.Instance.IsRunning, Is.False);
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task CaptureFlow_SaveAndReplay_OpensReplayDialogWithCapturedFileSelected()
        {
            var tempDir = Path.Combine(Path.GetTempPath(), $"UkaiTestCapture{DateTime.Now.Ticks}");
            Directory.CreateDirectory(tempDir);
            var config = new Config();
            config.FilePath = Path.Combine(tempDir, "capture.yaml");

            var uiTask = UiController.Instance.OpenCaptureDialogAsync(config);
            await Awaitable.NextFrameAsync();

            await Click("StartButton");
            await Awaitable.NextFrameAsync();
            await Click("StopButton");
            await Awaitable.NextFrameAsync();

            await Click("SaveAndReplayButton");
            await Awaitable.NextFrameAsync();

            // ReplayDialog should be open
            var startMatcher = new ComponentMatcher(typeof(Button), "StartButton");
            var startResult = await s_finder.FindByMatcherAsync(startMatcher, interactable: true);
            Assert.That(startResult.GameObject, Is.Not.Null,
                "ReplayDialog StartButton should be visible after SaveAndReplay");

            // Captured YAML should be selected in the YamlFile dropdown
            var dropdownMatcher = new ComponentMatcher(typeof(Dropdown), "YamlFile");
            var dropdownResult = await s_finder.FindByMatcherAsync(dropdownMatcher);
            var dropdown = dropdownResult.GameObject.GetComponent<Dropdown>();
            Assert.That(dropdown.options, Has.Count.GreaterThan(0), "YamlFile dropdown should have the captured file");
            Assert.That(dropdown.options[dropdown.value].text,
                Does.Contain(Path.GetFileNameWithoutExtension(config.FilePath)),
                "Captured YAML filename should be selected in the dropdown");

            // teardown: close ReplayDialog
            await Click("CloseButton");
            await uiTask;

            // Cleanup
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }

        // --- DeviceNameDialog: standalone flow ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DeviceNameDialogOpened_DeviceNameInputIsShown()
        {
            var config = new Config
                { DeviceNames = new DeviceNameMapCache() }; // isolate from the process-wide Shared instance
            UiController.Instance.OpenDeviceNameDialogAsync(config).AsUniTask().Forget();
            await Awaitable.NextFrameAsync();

            var inputResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(InputField), "DeviceName"));
            Assert.That(inputResult.GameObject, Is.Not.Null, "DeviceName input field should be visible");

            // teardown
            await Click("CancelButton");
        }

        [TestCase("SaveButton")]
        [TestCase("CancelButton")]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DeviceNameDialogDismissed_FlowEndsWithoutShowingManageDialog(string buttonName)
        {
            var config = new Config
            {
                Backend = new SpyBackend(),
                DeviceNames = new DeviceNameMapCache(), // isolate from the process-wide Shared instance
            };
            var uiTask = UiController.Instance.OpenDeviceNameDialogAsync(config);
            await Awaitable.NextFrameAsync();

            await TextInput("DeviceName", "New Device Name");
            await Click(buttonName);
            await uiTask;

            Assert.That(UiController.Instance.IsRunning, Is.False);

            var shortFinder = new GameObjectFinder(0.5D);

            await AssertTimesOutAsync(
                () => shortFinder.FindByMatcherAsync(new ComponentMatcher(typeof(InputField), "DeviceName")),
                "DeviceNameDialog should disappear after it is dismissed");
            await AssertTimesOutAsync(
                () => shortFinder.FindByMatcherAsync(new ComponentMatcher(typeof(Button), "EditButton"),
                    interactable: true),
                "ManageDialog should not be shown after DeviceNameDialog is dismissed");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DeviceNameDialogRequestedWhileRunning_ThrowsInvalidOperationException()
        {
            var config = new Config { Backend = new SpyBackend() };
            UiController.Instance.OpenDeviceNameDialogAsync(config).AsUniTask().Forget();
            await Awaitable.NextFrameAsync();

            try
            {
                await UiController.Instance.OpenDeviceNameDialogAsync(config);
                Assert.Fail("Expected InvalidOperationException to be thrown");
            }
            catch (InvalidOperationException)
            {
                // expected
            }
        }

        // --- DownloadDialog: standalone flow ---

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DownloadDialogOpenedWithoutBackend_SearchQueryInputIsShown()
        {
            var config = new Config();
            UiController.Instance.OpenDownloadDialogAsync(config).AsUniTask().Forget();
            await Awaitable.NextFrameAsync();

            var inputResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(InputField), "Query"));
            Assert.That(inputResult.GameObject, Is.Not.Null, "search query input field should be visible");

            // teardown
            await Click("CloseButton");
        }

        [Test]
        [Category("Acceptance")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DownloadDialogDismissed_FlowEndsWithoutShowingManageDialog()
        {
            var config = new Config { Backend = new SpyBackend() };
            var uiTask = UiController.Instance.OpenDownloadDialogAsync(config);
            await Awaitable.NextFrameAsync();

            await Click("CloseButton");
            await uiTask;

            Assert.That(UiController.Instance.IsRunning, Is.False);

            var shortFinder = new GameObjectFinder(0.5D);

            await AssertTimesOutAsync(
                () => shortFinder.FindByMatcherAsync(new ComponentMatcher(typeof(InputField), "Query")),
                "DownloadDialog should disappear after it is dismissed");
            await AssertTimesOutAsync(
                () => shortFinder.FindByMatcherAsync(new ComponentMatcher(typeof(Button), "EditButton"),
                    interactable: true),
                "ManageDialog should not be shown after DownloadDialog is dismissed");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task DownloadDialogRequestedWhileRunning_ThrowsInvalidOperationException()
        {
            var config = new Config { Backend = new SpyBackend() };
            UiController.Instance.OpenDownloadDialogAsync(config).AsUniTask().Forget();
            await Awaitable.NextFrameAsync();

            try
            {
                await UiController.Instance.OpenDownloadDialogAsync(config);
                Assert.Fail("Expected InvalidOperationException to be thrown");
            }
            catch (InvalidOperationException)
            {
                // expected
            }
        }
    }
}
