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
        private const string ScenePath2 = "Packages/jp.co.cyberagent.ukai/Tests/Scenes/ToggleTest.unity";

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
sceneName: ButtonTest
scenePath: Packages/jp.co.cyberagent.ukai/Tests/Scenes/ButtonTest.unity
"));
        }

        [Test]
        [LoadScene(ScenePath)]
        [MaxTime(5000)] // if show error dialog, delay 7 seconds
        public async Task RoundTripTest_DoesNothing()
        {
            await SceneManagerHelper.LoadSceneAsync(ScenePath2, LoadSceneMode.Additive);
            var scene = SceneManager.GetSceneByPath(ScenePath2);

            // Serialize
            await CaptureController.DisposeInstanceAsync();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new Config { OutputPath = path };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            SceneManager.SetActiveScene(scene);
            await captureController.StopCaptureAsync();

            // re-load initial scene
            await SceneManagerHelper.LoadSceneAsync(ScenePath); // LoadSceneMode.Single

            // Deserialize
            ReplayController.DisposeInstance();
            var replayConfig = new Config { FilePath = path, LogException = true };
            var replayController = ReplayController.Instance;
            await replayController.StartReplayAsync(replayConfig);

            // No assertion because NoteAction does nothing during replays.
        }
    }
}
#endif
