// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.UI;

namespace Ukai.UI.Common
{
    /// <summary>
    /// Serialized references to the UI elements of the AddTagDialog prefab, wired in the prefab.
    /// </summary>
    internal sealed class AddTagDialogView : MonoBehaviour
    {
        [field: SerializeField]
        public InputField TagNameInputField { get; private set; } = null!;

        [field: SerializeField]
        public Button CancelButton { get; private set; } = null!;

        [field: SerializeField]
        public Button AddButton { get; private set; } = null!;

        [field: SerializeField]
        public ScrollRect CandidateScroll { get; private set; } = null!;

        [field: SerializeField]
        public RectTransform CandidateContent { get; private set; } = null!;
    }
}
