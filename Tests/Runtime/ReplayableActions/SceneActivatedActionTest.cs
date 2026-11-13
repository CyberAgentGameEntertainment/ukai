// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

#if UNITY_EDITOR
using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.TestUtils;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using UnityEngine; // for AsyncOperationAwaitableExtensions
using UnityEngine.SceneManagement;

namespace Ukai.ReplayableActions
{
    [TestFixture]
    [Category("Integration")]
    public class SceneActivatedActionTest
    {
        private const string ScenePath = "Packages/jp.co.cyberagent.ukai/Tests/Scenes/ButtonTest.unity";

        [Test]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [CreateScene(unloadOthers: true)]
        public async Task ConstructorAndSerialize_WriteSerializedYaml()
        {
            await SceneManagerHelper.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            var scene = SceneManager.GetSceneByPath(ScenePath);

            // Serialize
            await CaptureController.DisposeInstanceAsync();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            SceneManager.SetActiveScene(scene);
            await captureController.StopCaptureAsync();

            // Verify YAML content
            var yaml = await YamlUtils.ReadActionFromYamlAsync(path, "SceneActivatedAction");
            Assert.That(yaml[0], Does.Match(@"\!SceneActivatedAction
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
autoSkippable: false
sceneName: ButtonTest
scenePath: Packages/jp.co.cyberagent.ukai/Tests/Scenes/ButtonTest.unity
"));
        }
    }
}
#endif
