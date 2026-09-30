// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.ReplayableActions.Objects;
using Ukai.TestDoubles;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using TestHelper.UI.GameObjectMatchers;
using UnityEngine;
using UnityEngine.UI;

namespace Ukai.ReplayableActions
{
    [TestFixture]
    public class ClickAndHoldActionTest
    {
        private static readonly GameObjectFinder s_finder = new();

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
            var duration = 0.5f;
            var durationFrames = 30;

            var actual = new ClickAndHoldAction(button, duration, durationFrames, clickPosition);
            Assert.That(actual.FrameCount, Is.EqualTo(frameCount));
            Assert.That(actual.UnscaledTime, Is.EqualTo(unscaledTime));
            Assert.That(actual.Screenshot, Is.Null);
            Assert.That(actual.ClickTarget, Is.TypeOf<ReplayableButton>());
            Assert.That(actual.ClickPosition, Is.EqualTo(clickPosition));
            Assert.That(actual.Duration, Is.EqualTo(duration));
            Assert.That(actual.DurationFrames, Is.EqualTo(durationFrames));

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
            var duration = 0.5f;
            var durationFrames = 30;

            var actual = new ClickAndHoldAction(gameObject, duration, durationFrames, clickPosition);
            Assert.That(actual.FrameCount, Is.EqualTo(frameCount));
            Assert.That(actual.UnscaledTime, Is.EqualTo(unscaledTime));
            Assert.That(actual.Screenshot, Is.Null);
            Assert.That(actual.ClickTarget, Is.TypeOf<ReplayableObject>());
            Assert.That(actual.ClickTarget.Name, Is.EqualTo(gameObjectName));
            Assert.That(actual.ClickTarget.Path, Is.EqualTo(gameObjectPath));
            Assert.That(actual.ClickPosition, Is.EqualTo(clickPosition));
            Assert.That(actual.Duration, Is.EqualTo(duration));
            Assert.That(actual.DurationFrames, Is.EqualTo(durationFrames));
        }

        [Test]
        public void Constructor_WithNotes_SetsNotes()
        {
            var expectedNotes = "notes in the constructor";

            var gameObject = new GameObject();
            var sut = new ClickAndHoldAction(gameObject, 0.5f, 30, new Vector2(100, 60), expectedNotes);

            Assert.That(sut.Notes, Is.EqualTo(expectedNotes));
        }

        [Test]
        public void Constructor_WithoutNotes_NotesIsNull()
        {
            var gameObject = new GameObject();
            var sut = new ClickAndHoldAction(gameObject, 0.5f, 30, new Vector2(100, 60));

            Assert.That(sut.Notes, Is.Null);
        }

        [Test]
        [Category("Integration")]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene("../../Scenes/ButtonTest.unity")]
        public async Task RoundTripTest_ClickCapturedObject()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster

            var spyResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(SpyButton)), reachable: false);
            var spy = spyResult.GameObject.GetComponent<SpyButton>();
            var duration = 0.2f;
            var action = new ClickAndHoldAction(spy.gameObject, duration, 12, new Vector2(2f, 3f));

            // Serialize
            await CaptureController.DisposeInstanceAsync();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await captureController.CaptureActionAsync(action, false);
            await captureController.StopCaptureAsync();

            // Deserialize
            ReplayController.DisposeInstance();
            var replayConfig = new Config { FilePath = path, LogException = true };
            var replayController = ReplayController.Instance;
            replayController.SetupTools(new Config { TimeoutSeconds = 0.1f });
            await replayController.StartReplayAsync(replayConfig);

            Assert.That(spy.WasClicked, Is.True);
        }

        [Test]
        [LoadScene("../../Scenes/ButtonOnScrollView.unity")]
        public async Task ConstructorWithButton_ButtonInsideScrollRect_PaginatorIsScrollViewObject()
        {
            var result =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(Button)), reachable: false);
            var button = result.GameObject.GetComponent<Button>();

            var actual = new ClickAndHoldAction(button, 0.5f, 30, new Vector2(100, 60));

            Assert.That(actual.Paginator, Is.Not.Null);
            Assert.That(actual.Paginator!.Name, Is.EqualTo("Scroll View"));
        }
    }
}
