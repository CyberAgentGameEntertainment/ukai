// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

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
        private const string ScenePath2 = "../../Scenes/ToggleTest.unity";

        [Test]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [CreateScene]
        public async Task ConstructorAndSerialize_Additive_WriteSerializedYaml()
        {
            // Serialize
            CaptureController.DisposeInstance();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new CaptureConfig { OutputPath = path, ShowMetadataDialog = false };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await SceneManagerHelper.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            await captureController.StopCaptureAsync();

            // Verify YAML content
            var yaml = await YamlUtils.ReadActionFromYamlAsync(path, "SceneLoadedAction");
            Assert.That(yaml[0], Does.Match(@"\!SceneLoadedAction
sceneName: ButtonTest
scenePath: Packages/jp.co.cyberagent.ukai/Tests/Scenes/ButtonTest.unity
loadSceneMode: Additive
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
"));
        }

        [Test]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [CreateScene]
        public async Task ConstructorAndSerialize_Single_WriteSerializedYaml()
        {
            // Serialize
            CaptureController.DisposeInstance();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new CaptureConfig { OutputPath = path, ShowMetadataDialog = false };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await SceneManagerHelper.LoadSceneAsync(ScenePath); // LoadSceneMode.Single
            await captureController.StopCaptureAsync();

            // Verify YAML content
            var yaml = await YamlUtils.ReadActionFromYamlAsync(path, "SceneActivatedAction", "SceneLoadedAction");
            Assert.That(yaml, Has.Count.EqualTo(2));
            Assert.That(yaml[0], Does.Match(@"\!SceneActivatedAction
sceneName: ButtonTest
scenePath: Packages/jp.co.cyberagent.ukai/Tests/Scenes/ButtonTest.unity
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
"));
            Assert.That(yaml[1], Does.Match(@"\!SceneLoadedAction
sceneName: ButtonTest
scenePath: Packages/jp.co.cyberagent.ukai/Tests/Scenes/ButtonTest.unity
loadSceneMode: Single
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
"));
        }

        [Test]
        [LoadScene(ScenePath)]
        [MaxTime(5000)] // if show error dialog, delay 7 seconds
        [Category("IgnoreCI")]
        public async Task RoundTripTest_DoesNothing()
        {
            // Serialize
            CaptureController.DisposeInstance();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new CaptureConfig { OutputPath = path, ShowMetadataDialog = false };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            await SceneManagerHelper.LoadSceneAsync(ScenePath2);
            await captureController.StopCaptureAsync();

            // re-load initial scene
            await SceneManagerHelper.LoadSceneAsync(ScenePath);

            // Deserialize
            ReplayController.DisposeInstance();
            var replayConfig = new ReplayConfig { FilePath = path, LogException = true };
            var replayController = ReplayController.Instance;
            await replayController.StartReplayAsync(replayConfig);

            // No assertion because NoteAction does nothing during replays.
        }
    }
}
