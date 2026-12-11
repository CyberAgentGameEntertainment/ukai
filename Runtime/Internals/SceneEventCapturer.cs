// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions;
using UnityEngine.SceneManagement;

namespace Ukai.Internals
{
    internal sealed class SceneEventCapturer : IDisposable
    {
        /// <summary>
        /// Capture scene events such as <see cref="SceneManager.activeSceneChanged"/> and <see cref="SceneManager.sceneLoaded"/>.
        /// Automatically starts capturing when instantiated.
        /// </summary>
        public SceneEventCapturer()
        {
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        public void Dispose()
        {
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private static void OnActiveSceneChanged(Scene _, Scene newActiveScene)
        {
            var captureController = CaptureController.Instance;
            if (!captureController.IsCapturing)
            {
                return;
            }

            var action = new SceneActivatedAction(newActiveScene);
            captureController.CaptureActionAsync(action, false).AsUniTask().Forget();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            var captureController = CaptureController.Instance;
            if (!captureController.IsCapturing)
            {
                return;
            }

            var action = new SceneLoadedAction(scene, mode);
            captureController.CaptureActionAsync(action, false).AsUniTask().Forget();
        }
    }
}
