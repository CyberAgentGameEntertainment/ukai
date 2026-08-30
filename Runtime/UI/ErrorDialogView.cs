// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.UI;

namespace Ukai.UI
{
    /// <summary>
    /// Serialized references to the UI elements of the ErrorDialog prefab, wired in the prefab.
    /// </summary>
    internal sealed class ErrorDialogView : MonoBehaviour
    {
        [field: SerializeField]
        public Text MessageText { get; private set; } = null!;

        [field: SerializeField]
        public Button OkButton { get; private set; } = null!;
    }
}
