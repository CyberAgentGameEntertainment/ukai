// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using Cysharp.Threading.Tasks;
using Ukai.Internals;
using Ukai.UI;
using UnityEngine;

namespace Ukai.Editor
{
    public static class Initializer
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void RuntimeInitializeOnLoad()
        {
            // A RuntimeInitializeOnLoadMethod cannot await, so the disposal is not awaited.
            CaptureController.DisposeInstanceAsync().Forget();
            ReplayController.DisposeInstance();
            UkaiCanvas.DisposeInstance();
            UiController.DisposeInstance();
            DeviceNameMapCache.DisposeInstance();
            TagCandidateCache.DisposeInstance();
        }
    }
}
