// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.UI;

namespace Ukai.UI
{
    /// <summary>
    /// Serialized references to the UI elements of the ConditionsDialog prefab, wired in the prefab.
    /// </summary>
    internal sealed class ConditionsDialogView : MonoBehaviour
    {
        [field: SerializeField]
        public Dropdown DeviceDropdown { get; private set; } = null!;

        [field: SerializeField]
        public InputField FromDateInputField { get; private set; } = null!;

        [field: SerializeField]
        public InputField ToDateInputField { get; private set; } = null!;

        [field: SerializeField]
        public Button OkButton { get; private set; } = null!;

        [field: SerializeField]
        public Button CancelButton { get; private set; } = null!;
    }
}
