// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.UI;

namespace Ukai.UI
{
    /// <summary>
    /// Serialized references to the UI elements of the MetadataDialog prefab, wired in the prefab.
    /// </summary>
    internal sealed class MetadataDialogView : MonoBehaviour
    {
        [field: SerializeField]
        public Text DialogTitleText { get; private set; } = null!;

        [field: SerializeField]
        public InputField TitleInputField { get; private set; } = null!;

        [field: SerializeField]
        public InputField DescriptionInputField { get; private set; } = null!;

        [field: SerializeField]
        public Toggle UploadToggle { get; private set; } = null!;

        [field: SerializeField]
        public Button SaveButton { get; private set; } = null!;

        [field: SerializeField]
        public Button SaveAndReplayButton { get; private set; } = null!;

        [field: SerializeField]
        public Button CancelButton { get; private set; } = null!;
    }
}
