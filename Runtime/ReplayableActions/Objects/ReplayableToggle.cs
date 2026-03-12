// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using Ukai.Extensions;
using TestHelper.UI.Extensions;
using TMPro;
using UnityEngine.UI;
using YamlDotNet.Core;
using YamlDotNet.Serialization;

namespace Ukai.ReplayableActions.Objects
{
    /// <summary>
    /// Serializable object of the <see cref="UnityEngine.UI.Toggle"/> with any component.
    /// </summary>
    [YamlSerializable]
    public partial struct ReplayableToggle : IReplayableObject
    {
        /// <inheritdoc/>
        [YamlMember(ScalarStyle = ScalarStyle.SingleQuoted)]
        public string Name { get; set; }

        /// <inheritdoc/>
        [YamlMember(ScalarStyle = ScalarStyle.SingleQuoted)]
        public string Path { get; set; }

        /// <summary>
        /// <c>Text</c> of <see cref="UnityEngine.UI.Toggle"/>.
        /// </summary>
        [YamlMember(ScalarStyle = ScalarStyle.SingleQuoted)]
        public string Text { get; set; }

        /// <summary>
        /// Constructor to use when replaying an action.
        /// </summary>
        /// <param name="name"></param>
        /// <param name="path"></param>
        /// <param name="text"></param>
        public ReplayableToggle(string name, string path, string text)
        {
            Name = name;
            Path = path;
            Text = text;
        }

        /// <summary>
        /// Constructor to use when capturing an action.
        /// </summary>
        /// <param name="src"></param>
        public ReplayableToggle(Toggle src)
        {
            Name = src.gameObject.name;
            Path = src.gameObject.transform.GetPath();
            Text = null;

            // Find Text under this toggle
            if (src.TryGetComponentInChildren<Text>(out var text))
            {
                Text = text.text;
            }

            // Find TMP Text under this toggle
            if (src.TryGetComponentInChildren<TextMeshProUGUI>(out var tmpText))
            {
                Text = tmpText.text;
            }
        }
    }
}