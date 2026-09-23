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
    }
}
