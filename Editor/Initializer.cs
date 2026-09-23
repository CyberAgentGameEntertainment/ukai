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
            // The obsolete synchronous DisposeInstance rather than DisposeInstanceAsync: a
            // RuntimeInitializeOnLoadMethod cannot await, and on a fresh domain there is no capture write
            // in flight for the asynchronous variant to wait for.
#pragma warning disable CS0618
            CaptureController.DisposeInstance();
#pragma warning restore CS0618
            ReplayController.DisposeInstance();
            UkaiCanvas.DisposeInstance();
            UiController.DisposeInstance();
            DeviceNameMapCache.DisposeInstance();
            TagCandidateCache.DisposeInstance();
        }
    }
}
