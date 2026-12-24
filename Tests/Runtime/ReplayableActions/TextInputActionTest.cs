// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.ReplayableActions.Objects;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using TestHelper.UI.Extensions;
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Operators;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ukai.ReplayableActions
{
    [TestFixture]
    public class TextInputActionTest
    {
        private static readonly GameObjectFinder s_finder = new();
        private const string EnterText = "Hello, Hurry?";

        [Test]
        [SuppressMessage("ReSharper", "ConvertToConstant.Local")]
        public void Constructor_GameObjectWithInputField_SetsProperties()
        {
            var frameCount = Time.frameCount;
            var unscaledTime = Time.unscaledTime;

            var parentName = "Parent";
            var parent = new GameObject(parentName);

            var inputFieldName = "Constructor test input-field";
            var inputFieldPath = $"/{parentName}/{inputFieldName}";
            var inputField = new GameObject(inputFieldName).AddComponent<InputField>();
            inputField.transform.SetParent(parent.transform);

            var inputText = $"{inputFieldName} text";
            var text = new GameObject().AddComponent<Text>();
            text.transform.SetParent(inputField.transform);
            text.text = inputText;
            inputField.textComponent = text;
            inputField.text = EnterText;

            var actual = new TextInputAction(inputField.gameObject);
            Assert.That(actual.FrameCount, Is.EqualTo(frameCount));
            Assert.That(actual.UnscaledTime, Is.EqualTo(unscaledTime));
            Assert.That(actual.Screenshot, Is.Null);
            Assert.That(actual.InputTarget, Is.TypeOf<ReplayableObject>());
            Assert.That(actual.InputTarget.Name, Is.EqualTo(inputFieldName));
            Assert.That(actual.InputTarget.Path, Is.EqualTo(inputFieldPath));
            Assert.That(actual.Text, Is.EqualTo(EnterText));
        }

        [Test]
        public void Constructor_GameObjectWithTmpInputField_SetsText()
        {
            var inputField = new GameObject().AddComponent<TMP_InputField>();
            inputField.text = EnterText;

            var actual = new TextInputAction(inputField.gameObject);

            Assert.That(actual.Text, Is.EqualTo(EnterText));
        }

        [Test]
        public void Constructor_GameObjectWithoutInputField_ThrowsArgumentException()
        {
            var gameObject = new GameObject();

            Assert.That(() => new TextInputAction(gameObject), Throws.ArgumentException);
        }

        [Test]
        [Category("Integration")]
        [LoadScene("../../Scenes/InputFieldTest.unity")]
        public async Task ReplayActionAsync_WithReplayableObject_InputText()
        {
            var inputFieldResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(InputField)), reachable: false);
            var inputField = inputFieldResult.GameObject.GetComponent<InputField>();
            Assume.That(inputField.text, Is.EqualTo(string.Empty));

            var sut = new TextInputAction
            {
                InputTarget = new ReplayableObject(
                    name: inputField.gameObject.name,
                    path: inputField.gameObject.transform.GetPath()),
                Text = EnterText
            };
            var controller = ReplayController.Instance;
            controller.SetupTools(new Config { TimeoutSeconds = 0.1f });
            await sut.ReplayActionAsync(controller);

            Assert.That(inputField.text, Is.EqualTo(EnterText));
        }

        [Test]
        [Category("Integration")]
        [LoadScene("../../Scenes/InputFieldOnScrollView.unity")]
        public async Task ReplayActionAsync_WithPaginator_InputText()
        {
            var inputFieldResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(InputField)), reachable: false);
            var inputField = inputFieldResult.GameObject.GetComponent<InputField>();
            Assume.That(inputField.text, Is.EqualTo(string.Empty));

            var scrollerResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(ScrollRect)), reachable: false);
            var scroller = scrollerResult.GameObject.GetComponent<ScrollRect>();

            var sut = new TextInputAction
            {
                InputTarget = new ReplayableToggle(
                    name: inputField.gameObject.name,
                    path: inputField.gameObject.transform.GetPath(),
                    text: null),
                Text = EnterText,
                Paginator = new ReplayableObject(
                    name: null!,
                    path: scroller.gameObject.transform.GetPath())
            };
            var controller = ReplayController.Instance;
            controller.SetupTools(new Config { TimeoutSeconds = 0.1f });
            await sut.ReplayActionAsync(controller);

            Assert.That(inputField.text, Is.EqualTo(EnterText));
        }

        [Test]
        [Category("Integration")]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene("../../Scenes/InputFieldTest.unity")]
        public async Task RoundTripTest_LegacyInputField_ReproduceOperation()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster

            var inputFieldResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(InputField)), reachable: false);
            var inputField = inputFieldResult.GameObject.GetComponent<InputField>();
            await new UguiTextInputOperator().OperateAsync(inputFieldResult.GameObject, EnterText);
            var action = new TextInputAction(inputField.gameObject);

            // Serialize
            await CaptureController.DisposeInstanceAsync();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { FilePath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await captureController.CaptureActionAsync(action, false);
            await captureController.StopCaptureAsync();

            // Reset
            inputField.text = string.Empty;
            await Awaitable.NextFrameAsync();

            // Deserialize
            ReplayController.DisposeInstance();
            var replayConfig = new Config { FilePath = path };
            var replayController = ReplayController.Instance;
            await replayController.StartReplayAsync(replayConfig);

            Assert.That(inputField.text, Is.EqualTo(EnterText));
        }

        [Test]
        [Category("Integration")]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [LoadScene("../../Scenes/InputFieldTest.unity")]
        public async Task RoundTripTest_TmpInputField_ReproduceOperation()
        {
            await Awaitable.NextFrameAsync(); // Ready for Raycaster

            var inputFieldResult =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(TMP_InputField)), reachable: false);
            var inputField = inputFieldResult.GameObject.GetComponent<TMP_InputField>();
            await new UguiTextInputOperator().OperateAsync(inputFieldResult.GameObject, EnterText);
            var action = new TextInputAction(inputField.gameObject);

            // Serialize
            await CaptureController.DisposeInstanceAsync();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { FilePath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await captureController.CaptureActionAsync(action, false);
            await captureController.StopCaptureAsync();

            // Reset
            inputField.text = string.Empty;
            await Awaitable.NextFrameAsync();

            // Deserialize
            ReplayController.DisposeInstance();
            var replayConfig = new Config { FilePath = path, LogException = true };
            var replayController = ReplayController.Instance;
            await replayController.StartReplayAsync(replayConfig);

            Assert.That(inputField.text, Is.EqualTo(EnterText));
        }

        [Test]
        [LoadScene("../../Scenes/InputFieldOnScrollView.unity")]
        public async Task Constructor_InputFieldInsideScrollRect_PaginatorIsScrollViewObject()
        {
            var result =
                await s_finder.FindByMatcherAsync(new ComponentMatcher(typeof(InputField)), reachable: false);
            var inputField = result.GameObject.GetComponent<InputField>();

            var actual = new TextInputAction(inputField.gameObject);

            Assert.That(actual.Paginator, Is.Not.Null);
            Assert.That(actual.Paginator!.Name, Is.EqualTo("Scroll View"));
        }
    }
}
