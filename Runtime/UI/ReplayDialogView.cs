// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.UI;

namespace Ukai.UI
{
    /// <summary>
    /// Serialized references to the UI elements of the ReplayDialog prefab, wired in the prefab.
    /// </summary>
    internal sealed class ReplayDialogView : MonoBehaviour
    {
        [field: SerializeField]
        public Dropdown SourceDropdown { get; private set; } = null!;

        [field: SerializeField]
        public Dropdown YamlFileDropdown { get; private set; } = null!;

        [field: SerializeField]
        public Dropdown DelayModeDropdown { get; private set; } = null!;

        [field: SerializeField]
        public InputField FinderTimeoutInputField { get; private set; } = null!;

        [field: SerializeField]
        public InputField FastReplayPercentInputField { get; private set; } = null!;

        [field: SerializeField]
        public InputField FastReplayTimeScaleInputField { get; private set; } = null!;

        [field: SerializeField]
        public Toggle FastReplayEnabledToggle { get; private set; } = null!;

        [field: SerializeField]
        public Toggle LogExceptionToggle { get; private set; } = null!;

        [field: SerializeField]
        public Toggle VerboseLogToggle { get; private set; } = null!;

        [field: SerializeField]
        public Toggle VisualiserToggle { get; private set; } = null!;

        [field: SerializeField]
        public Button CloseButton { get; private set; } = null!;

        [field: SerializeField]
        public Button StartButton { get; private set; } = null!;

        [field: SerializeField]
        public Button EditMetadataButton { get; private set; } = null!;

        [field: SerializeField]
        public VerticalLayoutGroup ReplayTabLayout { get; private set; } = null!;

        [field: SerializeField]
        public HorizontalLayoutGroup FastReplayLayout { get; private set; } = null!;

        [field: SerializeField]
        public VerticalLayoutGroup CustomPropertiesLayout { get; private set; } = null!;

        [field: SerializeField]
        public VerticalLayoutGroup DialogBodyLayout { get; private set; } = null!;
    }
}
