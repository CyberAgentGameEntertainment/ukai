// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.UI;

namespace Ukai.UI
{
    /// <summary>
    /// Serialized references to the UI elements of the DownloadDialog prefab, wired in the prefab.
    /// </summary>
    internal sealed class DownloadDialogView : MonoBehaviour
    {
        [field: SerializeField]
        public InputField QueryInputField { get; private set; } = null!;

        [field: SerializeField]
        public Button ConditionsButton { get; private set; } = null!;

        [field: SerializeField]
        public Button SearchButton { get; private set; } = null!;

        [field: SerializeField]
        public Button DownloadButton { get; private set; } = null!;

        [field: SerializeField]
        public Button CloseButton { get; private set; } = null!;

        [field: SerializeField]
        public Button SelectAllButton { get; private set; } = null!;

        [field: SerializeField]
        public Button DeselectAllButton { get; private set; } = null!;
    }
}
