// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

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
using UnityEngine;
using UnityEngine.UI;

namespace Ukai
{
    [TestFixture]
    [Category("Integration")]
    [FocusGameView]
    public class UiControllerTest
    {
        private static readonly GameObjectFinder s_finder = new(1.0D);

        [SetUp]
        public void SetUp()
        {
            CaptureController.DisposeInstance();
            ReplayController.DisposeInstance();
            UiController.DisposeInstance();
            UI.UkaiCanvas.DisposeInstance();
        }

        [TearDown]
        public void TearDown()
        {
            CaptureController.DisposeInstance();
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

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task OpenCaptureDialogAsync_ClickClose_EndsWithoutCapturing()
        {
            var config = new Config();
            UiController.Instance.OpenCaptureDialogAsync(config).Forget();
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
            UiController.Instance.OpenCaptureDialogAsync(config).Forget();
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
            UiController.Instance.OpenCaptureDialogAsync(config).Forget();
            await Awaitable.NextFrameAsync();

            await Click("StartButton");
            await Awaitable.NextFrameAsync();

            await Click("StopButton");
            await Awaitable.NextFrameAsync();

            // MetadataDialog should now be visible: verify by finding its CloseButton
            var closeButtonMatcher = new ComponentMatcher(typeof(Button), "CloseButton");
            var finderResult = await s_finder.FindByMatcherAsync(closeButtonMatcher);
            Assert.That(finderResult.GameObject, Is.Not.Null, "MetadataDialog CloseButton should be visible");
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task OpenCaptureDialogAsync_WhileRunning_ThrowsInvalidOperationException()
        {
            var config = new Config();
            UiController.Instance.OpenCaptureDialogAsync(config).Forget();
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
            var config = new Config { DirectoryPath = Path.GetDirectoryName(path) };
            UiController.Instance.OpenReplayDialogAsync(config).Forget();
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
            var config = new Config { DirectoryPath = Path.GetDirectoryName(path), FilePath = path };
            UiController.Instance.OpenManageDialogAsync(config).Forget();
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
            var config = new Config { DirectoryPath = Path.GetDirectoryName(path), FilePath = path };
            UiController.Instance.OpenManageDialogAsync(config).Forget();
            await Awaitable.NextFrameAsync();

            // Click Edit in ManageDialog → enters MetadataFromManage state
            await Click("EditButton");
            await Awaitable.NextFrameAsync();

            // MetadataDialog is now shown; close it → returns to ManageDialog
            await Click("CloseButton");
            await Awaitable.NextFrameAsync();

            // ManageDialog should be visible again with CloseButton and EditButton
            var closeMatcher = new ComponentMatcher(typeof(Button), "CloseButton");
            var closeResult = await s_finder.FindByMatcherAsync(closeMatcher, interactable: true);
            Assert.That(closeResult.GameObject, Is.Not.Null, "ManageDialog CloseButton should be visible after returning from MetadataDialog");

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
                DirectoryPath = Path.GetDirectoryName(path),
                ShowActionSequenceWindow = false,
            };
            var uiTask = UiController.Instance.OpenReplayDialogAsync(config);
            await Awaitable.NextFrameAsync();

            await Click("StartButton");
            await uiTask;

            Assert.That(ReplayController.Instance.IsReplaying, Is.False);
        }
    }
}
