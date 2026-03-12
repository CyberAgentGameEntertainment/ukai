// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.ReplayableActions.Objects;
using Ukai.ReplayableActions.Utils;
using Ukai.TestDoubles;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using UnityEngine;
using UnityEngine.UI;

namespace Ukai.ReplayableActions
{
    public class ClickAndHoldActionTest
    {
        [Test]
        [SuppressMessage("ReSharper", "ConvertToConstant.Local")]
        public void ConstructorWithButton_SetsProperties()
        {
            ParallelActionHelper.ResetActionId();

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

            var actual = new ClickAndHoldAction(button, clickPosition);
            Assert.That(actual.FrameCount, Is.EqualTo(frameCount));
            Assert.That(actual.UnscaledTime, Is.EqualTo(unscaledTime));
            Assert.That(actual.Screenshot, Is.Null);
            Assert.That(actual.ClickTarget, Is.TypeOf<ReplayableButton>());
            Assert.That(actual.ClickPosition, Is.EqualTo(clickPosition));
            Assert.That(actual.ActionId, Is.EqualTo(0));
            Assert.That(actual.ActionPhase, Is.EqualTo(ParallelActionPhase.Start));
            Assert.That(actual.Duration, Is.EqualTo(0f));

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
            ParallelActionHelper.ResetActionId();

            var frameCount = Time.frameCount;
            var unscaledTime = Time.unscaledTime;

            var parentName = "Parent";
            var parent = new GameObject(parentName);

            var gameObjectName = "Constructor test object";
            var gameObjectPath = $"/{parentName}/{gameObjectName}";
            var gameObject = new GameObject(gameObjectName);
            gameObject.transform.SetParent(parent.transform);

            var clickPosition = new Vector2(100, 60);

            var actual = new ClickAndHoldAction(gameObject, clickPosition);
            Assert.That(actual.FrameCount, Is.EqualTo(frameCount));
            Assert.That(actual.UnscaledTime, Is.EqualTo(unscaledTime));
            Assert.That(actual.Screenshot, Is.Null);
            Assert.That(actual.ClickTarget, Is.TypeOf<ReplayableObject>());
            Assert.That(actual.ClickTarget.Name, Is.EqualTo(gameObjectName));
            Assert.That(actual.ClickTarget.Path, Is.EqualTo(gameObjectPath));
            Assert.That(actual.ClickPosition, Is.EqualTo(clickPosition));
            Assert.That(actual.ActionId, Is.EqualTo(0));
            Assert.That(actual.ActionPhase, Is.EqualTo(ParallelActionPhase.Start));
            Assert.That(actual.Duration, Is.EqualTo(0f));
        }

        [Test]
        [CreateScene]
        public async Task EndAction_WithNote_ModProperties()
        {
            var expectedNotes = "notes in the end action";
            var expectedDuration = 0.2f;

            var gameObject = new GameObject();
            var clickPosition = new Vector2(100, 60);
            var sut = new ClickAndHoldAction(gameObject, clickPosition, "notes");

            await Awaitable.WaitForSecondsAsync(expectedDuration);
            sut.EndAction(expectedNotes);

            Assert.That(sut.Notes, Is.EqualTo(expectedNotes));
            Assert.That(sut.ActionPhase, Is.EqualTo(ParallelActionPhase.End));
            Assert.That(sut.Duration, Is.EqualTo(expectedDuration).Within(0.05f));
        }

        [Test]
        [CreateScene]
        public async Task EndAction_WithoutNote_ModProperties()
        {
            var expectedNotes = "notes in the start action";
            var expectedDuration = 0.2f;

            var gameObject = new GameObject();
            var clickPosition = new Vector2(100, 60);
            var sut = new ClickAndHoldAction(gameObject, clickPosition, expectedNotes);

            await Awaitable.WaitForSecondsAsync(expectedDuration);
            sut.EndAction(); // without note

            Assert.That(sut.Notes, Is.EqualTo(expectedNotes));
            Assert.That(sut.ActionPhase, Is.EqualTo(ParallelActionPhase.End));
            Assert.That(sut.Duration, Is.EqualTo(expectedDuration).Within(0.05f));
        }

        [Test]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene("../../Scenes/ButtonTest.unity")]
        public async Task RoundTripTest_ClickCapturedObject()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster

            var spy = Object.FindAnyObjectByType<SpyButton>();
            var action = new ClickAndHoldAction(spy.gameObject, new Vector2(2f, 3f));
            var duration = 0.2f;

            // Serialize
            CaptureController.DisposeInstance();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new CaptureConfig { OutputPath = path, ShowMetadataDialog = false };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await captureController.CaptureActionAsync(action, false);

            // Serialize end
            await Awaitable.WaitForSecondsAsync(duration);
            action.EndAction();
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
