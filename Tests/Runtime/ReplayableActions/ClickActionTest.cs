// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.ReplayableActions.Objects;
using Ukai.TestDoubles;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using TestHelper.UI.Extensions;
using TestHelper.UI.GameObjectMatchers;
using UnityEngine;
using UnityEngine.UI;

namespace Ukai.ReplayableActions
{
    [TestFixture]
    public class ClickActionTest
    {
        private static readonly GameObjectFinder s_finder = new(1.0d);

        [Test]
        [SuppressMessage("ReSharper", "ConvertToConstant.Local")]
        public void ConstructorWithButton_SetsProperties()
        {
            var frameCount = Time.frameCount;
            var unscaledTime = Time.unscaledTime;

            var parentName = "Parent";
            var parent = new GameObject(parentName);

            var buttonName = "Constructor test button";
            var buttonPath = $"/{parentName}/{buttonName}";
            var button = new GameObject(buttonName).AddComponent<Button>();
            button.transform.SetParent(parent.transform);

            var buttonText = $"{buttonName} text";
            var text = new GameObject().AddComponent<Text>();
            text.transform.SetParent(button.transform);
            text.text = buttonText;

            var buttonTexture = "btn.png";
            var image = button.gameObject.AddComponent<Image>();
            image.sprite = Sprite.Create(new Texture2D(4, 4), new Rect(Vector2.zero, new Vector2(4, 4)), Vector2.zero);
            image.sprite.name = buttonTexture;

            var clickPosition = new Vector2(100, 60);

            var actual = new ClickAction(button, clickPosition);
            Assert.That(actual.FrameCount, Is.EqualTo(frameCount));
            Assert.That(actual.UnscaledTime, Is.EqualTo(unscaledTime));
            Assert.That(actual.Screenshot, Is.Null);
            Assert.That(actual.ClickTarget, Is.TypeOf<ReplayableButton>());
            Assert.That(actual.ClickPosition, Is.EqualTo(clickPosition));

            var actualButton = (ReplayableButton)actual.ClickTarget;
            Assert.That(actualButton.Name, Is.EqualTo(buttonName));
            Assert.That(actualButton.Path, Is.EqualTo(buttonPath));
            Assert.That(actualButton.Text, Is.EqualTo(buttonText));
            Assert.That(actualButton.Texture, Is.EqualTo(buttonTexture));
        }

        [Test]
        [SuppressMessage("ReSharper", "ConvertToConstant.Local")]
        public void ConstructorWithGameObject_SetsProperties()
        {
            var frameCount = Time.frameCount;
            var unscaledTime = Time.unscaledTime;

            var parentName = "Parent";
            var parent = new GameObject(parentName);

            var gameObjectName = "Constructor test object";
            var gameObjectPath = $"/{parentName}/{gameObjectName}";
            var gameObject = new GameObject(gameObjectName);
            gameObject.transform.SetParent(parent.transform);

            var clickPosition = new Vector2(100, 60);

            var actual = new ClickAction(gameObject, clickPosition);
            Assert.That(actual.FrameCount, Is.EqualTo(frameCount));
            Assert.That(actual.UnscaledTime, Is.EqualTo(unscaledTime));
            Assert.That(actual.Screenshot, Is.Null);
            Assert.That(actual.ClickTarget, Is.TypeOf<ReplayableObject>());
            Assert.That(actual.ClickTarget.Name, Is.EqualTo(gameObjectName));
            Assert.That(actual.ClickTarget.Path, Is.EqualTo(gameObjectPath));
            Assert.That(actual.ClickPosition, Is.EqualTo(clickPosition));
        }

        [Test]
        [Category("Integration")]
        [LoadScene("../../Scenes/ButtonTest.unity")]
        public async Task ReplayActionAsync_WithReplayableButton_ClickCapturedButton()
        {
            var buttonResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyButton)), reachable: false);
            var button = buttonResult.GameObject.GetComponent<SpyButton>();
            Assume.That(button.WasClicked, Is.False);

            var sut = new ClickAction(
                clickTarget: new ReplayableButton(
                    name: button.gameObject.name,
                    path: button.gameObject.transform.GetPath(),
                    text: null,
                    texture: null),
                clickPosition: Vector2.zero, // raycast position is used
                notes: null,
                paginator: null,
                frameCount: 0,
                unscaledTime: 0f,
                screenshot: null);
            var controller = ReplayController.Instance;
            controller.SetupTools(new ReplayConfig { TimeoutSeconds = 0.1f });
            await sut.ReplayActionAsync(controller);

            Assert.That(button.WasClicked, Is.True);
        }

        [Test]
        [Category("Integration")]
        [LoadScene("../../Scenes/ButtonTest.unity")]
        public async Task ReplayActionAsync_WithReplayableObject_ClickCapturedButton()
        {
            var buttonResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyButton)), reachable: false);
            var button = buttonResult.GameObject.GetComponent<SpyButton>();
            Assume.That(button.WasClicked, Is.False);

            var sut = new ClickAction(
                clickTarget: new ReplayableObject(
                    name: button.gameObject.name,
                    path: button.gameObject.transform.GetPath()),
                clickPosition: Vector2.zero, // raycast position is used
                notes: null,
                paginator: null,
                frameCount: 0,
                unscaledTime: 0f,
                screenshot: null);
            var controller = ReplayController.Instance;
            controller.SetupTools(new ReplayConfig { TimeoutSeconds = 0.1f });
            await sut.ReplayActionAsync(controller);

            Assert.That(button.WasClicked, Is.True);
        }

        [Test]
        [Category("Integration")]
        [LoadScene("../../Scenes/ButtonOnScrollView.unity")]
        public async Task ReplayActionAsync_WithPaginator_ClickCapturedButton()
        {
            var buttonResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyButton)), reachable: false);
            var button = buttonResult.GameObject.GetComponent<SpyButton>();
            Assume.That(button.WasClicked, Is.False);

            var scrollerResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(ScrollRect)), reachable: false);
            var scroller = scrollerResult.GameObject.GetComponent<ScrollRect>();

            var sut = new ClickAction(
                clickTarget: new ReplayableButton(
                    name: button.gameObject.name,
                    path: button.gameObject.transform.GetPath(),
                    text: null,
                    texture: null),
                clickPosition: new Vector2(2f, 3f), // paginator is used, so raycast position is used
                notes: null,
                paginator: new ReplayableObject(
                    name: null,
                    path: scroller.gameObject.transform.GetPath()),
                frameCount: 0,
                unscaledTime: 0f,
                screenshot: null);
            var controller = ReplayController.Instance;
            controller.SetupTools(new ReplayConfig { TimeoutSeconds = 0.1f });
            await sut.ReplayActionAsync(controller);

            Assert.That(button.WasClicked, Is.True);
        }

        [Test]
        [Category("Integration")]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene("../../Scenes/ButtonTest.unity")]
        public async Task RoundTripTest_ClickCapturedObject()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster

            var spyResult = await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyButton)), reachable: false);
            var spy = spyResult.GameObject.GetComponent<SpyButton>();
            var action = new ClickAction(spy.gameObject, new Vector2(2f, 3f));

            // Serialize
            CaptureController.DisposeInstance();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new CaptureConfig { OutputPath = path, ShowMetadataDialog = false };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await captureController.CaptureActionAsync(action, false);
            await captureController.StopCaptureAsync();

            // Deserialize
            ReplayController.DisposeInstance();
            var replayConfig = new ReplayConfig { FilePath = path, LogException = true };
            var replayController = ReplayController.Instance;
            replayController.SetupTools(new ReplayConfig { TimeoutSeconds = 0.1f });
            await replayController.StartReplayAsync(replayConfig);

            Assert.That(spy.WasClicked, Is.True);
        }
    }
}
