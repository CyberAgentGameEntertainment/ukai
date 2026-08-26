// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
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

namespace Ukai.UI
{
    [TestFixture]
    [Category("Integration")]
    [FocusGameView]
    public class ErrorDialogTest
    {
        private static readonly GameObjectFinder s_finder = new(0.5D);
        private Config _config;
        private ErrorDialog? _sut;

        [SetUp]
        public void SetUp()
        {
            UkaiCanvas.DisposeInstance();
            _config = new Config();
            _sut?.Dispose();
            _sut = new ErrorDialog(_config);
        }

        [TearDown]
        public void TearDown()
        {
            _sut?.Dispose();
            UkaiCanvas.DisposeInstance();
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
        [Category("Acceptance")]
        [Timeout(10000)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowDialogAsync_ClickOk_Completes()
        {
            var resultTask = _sut!.ShowDialogAsync("Something went wrong.");
            await Awaitable.NextFrameAsync();

            await Click("OkButton");
            await resultTask;

            // A UniTask backed by UniTaskCompletionSource cannot have its Status re-read after being
            // awaited (the core invalidates its token on consumption), so completion is already proven
            // by the await above completing without throwing; assert the dialog closed instead.
            TimeoutException? caughtEx = null;
            try
            {
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Button), "OkButton"),
                    interactable: true);
            }
            catch (TimeoutException ex)
            {
                caughtEx = ex;
            }

            Assert.That(caughtEx, Is.Not.Null, "ErrorDialog should be closed after OK is clicked");
        }

        [Test]
        [Category("Acceptance")]
        [Timeout(10000)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowAsync_Shown_DisplaysOperationDescriptionAndExceptionMessage()
        {
            // ShowAsync constructs its own ErrorDialog; dispose the SetUp-created _sut first so its
            // idle "Message"/"OkButton" don't produce a duplicate match alongside ShowAsync's instance.
            _sut!.Dispose();

            var exception = new Exception("boom");
            var showTask = ErrorDialog.ShowAsync(_config, "Failed to upload capture data.", exception);
            await Awaitable.NextFrameAsync();

            var messageResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Text), "Message"), reachable: false);
            var actual = messageResult.GameObject.GetComponent<Text>().text;

            Assert.That(actual, Is.EqualTo("Failed to upload capture data.\nboom"));

            // teardown
            await Click("OkButton");
            await showTask;
        }

        [Test]
        [Category("Acceptance")]
        [Timeout(10000)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ShowAsync_InvokedFromThreadPoolThread_ShowsErrorDialog()
        {
            // ShowAsync constructs its own ErrorDialog; dispose the SetUp-created _sut first so its
            // idle "OkButton" doesn't produce a duplicate match alongside ShowAsync's instance.
            _sut!.Dispose();

            await UniTask.SwitchToThreadPool();
            var showTask = ErrorDialog.ShowAsync(_config, "Failed to upload capture data.", new Exception("boom"));
            await UniTask.SwitchToMainThread();
            await Awaitable.NextFrameAsync();

            var okResult = await s_finder.FindByMatcherAsync(
                new ComponentMatcher(typeof(Button), "OkButton"), interactable: true);
            Assert.That(okResult.GameObject, Is.Not.Null);

            // teardown
            await Click("OkButton");
            await showTask;
        }

        [Test]
        [Category("Acceptance")]
        [Timeout(10000)]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task ElementBehindDialog_CannotBeClickedThrough()
        {
            _sut!.ShowDialogAsync("Something went wrong.").Forget();
            await Awaitable.NextFrameAsync();

            // Place an interactable button at the bottom-left corner of the screen,
            // outside the centered dialog panel, inside UkaiCanvas so it shares the same render space.
            // Before the scrim is added the corner is uncovered and the button is reachable;
            // after the full-screen scrim Image is added the button becomes blocked.
            var ukaiCanvasResult = await s_finder.FindByNameAsync("UkaiCanvas", reachable: false);
            var canvas = ukaiCanvasResult.GameObject.GetComponent<Canvas>();
            var go = new GameObject("BackgroundButton");
            var rt = go.AddComponent<RectTransform>();
            go.transform.SetParent(canvas.transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(80, 30);
            rt.anchoredPosition = new Vector2(50, 30);
            go.AddComponent<Image>();
            go.AddComponent<Button>();
            go.transform.SetAsFirstSibling();

            await Awaitable.NextFrameAsync();

            var shortFinder = new GameObjectFinder();
            TimeoutException? caughtEx = null;
            try
            {
                await shortFinder.FindByNameAsync("BackgroundButton", reachable: true);
            }
            catch (TimeoutException ex)
            {
                caughtEx = ex;
            }

            Assert.That(caughtEx, Is.Not.Null, "BackgroundButton behind ErrorDialog should be unreachable");

            // teardown
            await Click("OkButton");
        }

        [Test]
        [Category("VisualVerification")]
        [Description(
            "After running this test, verify the screenshots from the following perspectives: message text and OK button are displayed within the dialog, no overlap between elements, full-screen scrim (modal background) is displayed, sufficient contrast between text and background")]
        [CreateScene(camera: true, unloadOthers: true)]
        public async Task Shown_RendersMessageAndOkButton()
        {
            _sut!.ShowDialogAsync("Failed to upload capture data.\nSomething went wrong.").Forget();
            await Awaitable.NextFrameAsync();

            Canvas.ForceUpdateCanvases();
            await ScreenshotHelper.TakeScreenshotAsync();

            // teardown
            await Click("OkButton");
        }
    }
}
