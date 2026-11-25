// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.TestUtils;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ukai.ReplayableActions
{
    [TestFixture]
    [Category("Integration")]
    public class SceneLoadedActionTest
    {
        private const string ScenePath = "../../Scenes/ButtonTest.unity";

        [Test]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [CreateScene]
        public async Task ConstructorAndSerialize_Additive_WriteSerializedYaml()
        {
            // Serialize
            await CaptureController.DisposeInstanceAsync();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await SceneManagerHelper.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            await captureController.StopCaptureAsync();

            // Verify YAML content
            var yaml = await YamlUtils.ReadActionFromYamlAsync(path, "SceneLoadedAction");
            Assert.That(yaml[0], Does.Match(@"\!SceneLoadedAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
autoSkippable: false
sceneName: ButtonTest
scenePath: Packages/jp.co.cyberagent.ukai/Tests/Scenes/ButtonTest.unity
loadSceneMode: Additive
"));
        }

        [Test]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [CreateScene]
        public async Task ConstructorAndSerialize_Single_WriteSerializedYaml()
        {
            // Serialize
            await CaptureController.DisposeInstanceAsync();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await SceneManagerHelper.LoadSceneAsync(ScenePath); // LoadSceneMode.Single
            await captureController.StopCaptureAsync();

            // Verify YAML content
            var yaml = await YamlUtils.ReadActionFromYamlAsync(path, "SceneActivatedAction", "SceneLoadedAction");
            Assert.That(yaml, Has.Count.EqualTo(2));
            Assert.That(yaml[0], Does.Match(@"\!SceneActivatedAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
autoSkippable: false
sceneName: ButtonTest
scenePath: Packages/jp.co.cyberagent.ukai/Tests/Scenes/ButtonTest.unity
"));
            Assert.That(yaml[1], Does.Match(@"\!SceneLoadedAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
autoSkippable: false
sceneName: ButtonTest
scenePath: Packages/jp.co.cyberagent.ukai/Tests/Scenes/ButtonTest.unity
loadSceneMode: Single
"));
        }
    }
}
