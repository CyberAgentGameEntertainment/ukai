// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using Ukai.Internals;
using Ukai.UI;
using UnityEngine;

namespace Ukai.Editor
{
    public static class Initializer
    {
        [RuntimeInitializeOnLoadMethod]
        public static void RuntimeInitializeOnLoad()
        {
            CaptureController.DisposeInstance();
            ReplayController.DisposeInstance();
            UkaiCanvas.DisposeInstance();
            UiController.DisposeInstance();
            DeviceNameMapCache.DisposeInstance();
            TagCandidateCache.DisposeInstance();
        }
    }
}
