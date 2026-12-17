// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.UI;

namespace Ukai.UI
{
    /// <summary>
    /// Serialized references to the UI elements of the CaptureDialog prefab, wired in the prefab.
    /// </summary>
    internal sealed class CaptureDialogView : MonoBehaviour
    {
        [field: SerializeField]
        public InputField ScreenshotScaleInputField { get; private set; } = null!;

        [field: SerializeField]
        public Toggle HideCapturingWindowInScreenshotToggle { get; private set; } = null!;

        [field: SerializeField]
        public Button CloseButton { get; private set; } = null!;

        [field: SerializeField]
        public Button StartButton { get; private set; } = null!;
    }
}
