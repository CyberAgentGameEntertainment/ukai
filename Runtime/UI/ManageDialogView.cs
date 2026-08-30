// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.UI;

namespace Ukai.UI
{
    /// <summary>
    /// Serialized references to the UI elements of the ManageDialog prefab, wired in the prefab.
    /// </summary>
    internal sealed class ManageDialogView : MonoBehaviour
    {
        [field: SerializeField]
        public Dropdown SourceDropdown { get; private set; } = null!;

        [field: SerializeField]
        public Button SelectAllButton { get; private set; } = null!;

        [field: SerializeField]
        public Button DeselectAllButton { get; private set; } = null!;

        [field: SerializeField]
        public Button EditButton { get; private set; } = null!;

        [field: SerializeField]
        public Button DeleteButton { get; private set; } = null!;

        [field: SerializeField]
        public Button CloseButton { get; private set; } = null!;
    }
}
