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
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void RuntimeInitializeOnLoad()
        {
            // The obsolete synchronous DisposeInstance rather than DisposeInstanceAsync: a
            // RuntimeInitializeOnLoadMethod cannot await. This project disables domain reload, so a
            // controller left by an earlier Play Mode session can still be here, and the synchronous path
            // leaves that instance alone rather than faulting a channel close that session left in flight.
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
