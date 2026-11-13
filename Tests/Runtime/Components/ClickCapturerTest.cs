// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using TestHelper.UI;
using TestHelper.UI.Operators;
using Ukai.ReplayableActions;
using Ukai.TestUtils;
using UnityEngine;
using File = System.IO.File;

namespace Ukai.Components
{
    [TestFixture]
    [Category("Integration")]
    public class ClickCapturerTest
    {
        private static readonly GameObjectFinder s_finder = new();
        private const string TestScene = "../../Scenes/ClickCapturerTest.unity";

        [SetUp]
        public async Task SetUp()
        {
            await CaptureController.DisposeInstanceAsync();
            ReplayController.DisposeInstance();
            // Note: Startでインスタンスを保持しているので、テストシーンのロード直後に破棄
        }

        [Test]
        [LoadScene(TestScene)]
        public async Task OnPointerClick_Button_Captured()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);

            var buttonResult = await s_finder.FindByNameAsync("Button");
            await new UguiClickAndHoldOperator(holdMillis: 200).OperateAsync(buttonResult.GameObject);

            await captureController.StopCaptureAsync();

            var actual = await File.ReadAllTextAsync(path);
            Assert.That(actual, Does.Contain("clickTarget: !ReplayableButton"));
        }

        [Test]
        [LoadScene(TestScene)]
        public async Task OnPointerClick_Image_Captured()
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);

            var imageResult = await s_finder.FindByNameAsync("Image");
            await new UguiClickAndHoldOperator(holdMillis: 200).OperateAsync(imageResult.GameObject);

            await captureController.StopCaptureAsync();

            var actual = await File.ReadAllTextAsync(path);
            Assert.That(actual, Does.Contain("clickTarget: !ReplayableObject"));
        }
    

        [Test]
        [Category("Acceptance")]
        [LoadScene(TestScene)]
        public async Task OnPointerClick_AutoSkippableIsTrue_CapturedClickActionIsAutoSkippable()
        {
            var actual = await CaptureClickActionAsync("Button", true);

            Assert.That(actual, Does.Match(@"(^|\n)autoSkippable: true\n"));
        }

        [Test]
        [Category("Acceptance")]
        [LoadScene(TestScene)]
        public async Task OnPointerClick_AutoSkippableIsFalse_CapturedClickActionIsNotAutoSkippable()
        {
            var actual = await CaptureClickActionAsync("Button", false);

            Assert.That(actual, Does.Match(@"(^|\n)autoSkippable: false\n"));
        }

        [Test]
        [LoadScene(TestScene)]
        public async Task OnPointerClick_AutoSkippableIsTrue_InputsOtherThanAutoSkippableDoNotAffectAutoSkippable(
            [Values("Button", "Image")] string clickTarget)
        {
            var actual = await CaptureClickActionAsync(clickTarget, true);

            Assert.That(actual, Does.Match(@"(^|\n)autoSkippable: true\n"));
        }

        [Test]
        [LoadScene(TestScene)]
        public async Task OnPointerClick_AutoSkippableIsFalse_InputsOtherThanAutoSkippableDoNotAffectAutoSkippable(
            [Values("Button", "Image")] string clickTarget)
        {
            var actual = await CaptureClickActionAsync(clickTarget, false);

            Assert.That(actual, Does.Match(@"(^|\n)autoSkippable: false\n"));
        }

        private static async Task<string> CaptureClickActionAsync(string clickTarget, bool autoSkippable)
        {
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(new Config { OutputPath = path });

            var result = await s_finder.FindByNameAsync(clickTarget);
            // The serialized field is private by the specification, so set it the way the Inspector does.
            JsonUtility.FromJsonOverwrite($"{{\"autoSkippable\":{autoSkippable.ToString().ToLowerInvariant()}}}",
                result.GameObject.GetComponent<ClickCapturer>());
            await new UguiClickAndHoldOperator(holdMillis: 200).OperateAsync(result.GameObject);

            await captureController.StopCaptureAsync();

            var actions = await YamlUtils.ReadActionFromYamlAsync(path, nameof(ClickAction));
            return actions[0];
        }
    }
}
