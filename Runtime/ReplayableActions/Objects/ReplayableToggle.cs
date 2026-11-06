// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using Ukai.Extensions;
using TestHelper.UI.Extensions;
using TMPro;
using UnityEngine.UI;
using VYaml.Annotations;

namespace Ukai.ReplayableActions.Objects
{
    /// <summary>
    /// Serializable object of the <see cref="UnityEngine.UI.Toggle"/>.
    /// </summary>
    [YamlObject]
    public partial struct ReplayableToggle : IReplayableObject
    {
        /// <inheritdoc/>
        public string Name { get; set; }

        /// <inheritdoc/>
        public string Path { get; set; }

        /// <summary>
        /// Text of the <see cref="UnityEngine.UI.Text"/> or <see cref="TMPro.TextMeshProUGUI"/> in the children of the <see cref="UnityEngine.UI.Toggle"/>.
        /// </summary>
        public string? Text { get; set; }

        /// <summary>
        /// Constructor used when deserializing from YAML.
        /// </summary>
        /// <param name="name"><c>GameObject</c> name</param>
        /// <param name="path"><c>GameObject</c> hierarchy path in the scene</param>
        /// <param name="text">Text of the <c>Text</c> or <c>TextMeshProUGUI</c> in the children</param>
        [YamlConstructor]
        public ReplayableToggle(string name, string path, string? text)
        {
            Name = name;
            Path = path;
            Text = text;
        }

        /// <summary>
        /// Constructor to use when capturing an action.
        /// </summary>
        /// <param name="src">Target <see cref="UnityEngine.UI.Toggle"/></param>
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
