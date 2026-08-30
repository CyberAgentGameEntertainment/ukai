// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.UI;

namespace Ukai.UI
{
    /// <summary>
    /// Serialized references to the UI elements of the DeviceNameDialog prefab, wired in the prefab.
    /// </summary>
    internal sealed class DeviceNameDialogView : MonoBehaviour
    {
        [field: SerializeField]
        public InputField DeviceNameInputField { get; private set; } = null!;

        [field: SerializeField]
        public Button SaveButton { get; private set; } = null!;

        [field: SerializeField]
        public Button CancelButton { get; private set; } = null!;
    }
}
