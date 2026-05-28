// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#if UNITY_EDITOR
using System.Threading.Tasks;
using NUnit.Framework;
using Ukai.TestUtils;
using TestHelper.Attributes;
using TestHelper.RuntimeInternals;
using UnityEditor.SceneManagement;
using UnityEngine;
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
            var scene = EditorSceneManager.LoadSceneInPlayMode(ScenePath,
                new LoadSceneParameters(LoadSceneMode.Additive));
            while (!scene.isLoaded)
            {
                await Awaitable.NextFrameAsync();
            }

            // Serialize
            CaptureController.DisposeInstance();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new CaptureConfig { OutputPath = path, ShowMetadataDialog = false };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            SceneManager.SetActiveScene(scene);
            await captureController.StopCaptureAsync();

            // Verify YAML content
            var yaml = await YamlUtils.ReadActionFromYamlAsync(path, "SceneActivatedAction");
            Assert.That(yaml[0], Does.Match(@"\!SceneActivatedAction
sceneName: ButtonTest
scenePath: Packages/jp.co.cyberagent.ukai/Tests/Scenes/ButtonTest.unity
frameCount: \d+
unscaledTime: \d+\.\d+
screenshot: null
"));
        }

        [Test]
        [LoadScene(ScenePath)]
        [MaxTime(5000)] // if show error dialog, delay 7 seconds
        public async Task RoundTripTest_DoesNothing()
        {
            var scene = EditorSceneManager.LoadSceneInPlayMode(ScenePath2,
                new LoadSceneParameters(LoadSceneMode.Additive));
            while (!scene.isLoaded)
            {
                await Awaitable.NextFrameAsync();
            }

            // Serialize
            CaptureController.DisposeInstance();
            var path = PathHelper.CreateTemporaryFilePath("yaml");
            var captureConfig = new CaptureConfig { OutputPath = path, ShowMetadataDialog = false };
            var captureController = CaptureController.Instance;
            await captureController.StartCaptureAsync(captureConfig);
            SceneManager.SetActiveScene(scene);
            await captureController.StopCaptureAsync();

            // re-load initial scene
            EditorSceneManager.LoadSceneInPlayMode(ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            while (!scene.isLoaded)
            {
                await Awaitable.NextFrameAsync();
            }

            // Deserialize
            ReplayController.DisposeInstance();
            var replayConfig = new ReplayConfig { FilePath = path, LogException = true };
            var replayController = ReplayController.Instance;
            await replayController.StartReplayAsync(replayConfig);

            // No assertion because NoteAction does nothing during replays.
        }
    }
}
#endif
