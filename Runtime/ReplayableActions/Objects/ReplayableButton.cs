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
    /// Serializable object of the <see cref="UnityEngine.UI.Button"/>.
    /// </summary>
    [YamlObject]
    public partial struct ReplayableButton : IReplayableObject
    {
        /// <inheritdoc/>
        public string Name { get; set; }

        /// <inheritdoc/>
        public string Path { get; set; }

        /// <summary>
        /// Text of the <see cref="UnityEngine.UI.Text"/> or <see cref="TMPro.TextMeshProUGUI"/> in the children of the <see cref="UnityEngine.UI.Button"/>.
        /// </summary>
        public string? Text { get; set; }

        /// <summary>
        /// Sprite name of the <see cref="UnityEngine.UI.Image"/> on the <see cref="UnityEngine.UI.Button"/>.
        /// </summary>
        public string? Texture { get; set; }

        /// <summary>
        /// Constructor used when deserializing from YAML.
        /// </summary>
        /// <param name="name"><c>GameObject</c> name</param>
        /// <param name="path"><c>GameObject</c> hierarchy path in the scene</param>
        /// <param name="text">Text of the <c>Text</c> or <c>TextMeshProUGUI</c> in the children</param>
        /// <param name="texture">Sprite name of the <c>Image</c></param>
        [YamlConstructor]
        public ReplayableButton(string name, string path, string? text, string? texture)
        {
            Name = name;
            Path = path;
            Text = text;
            Texture = texture;
        }

        /// <summary>
        /// Constructor to use when capturing an action.
        /// </summary>
        /// <param name="src">Target <see cref="UnityEngine.UI.Button"/></param>
        public ReplayableButton(Button src)
        {
            Name = src.gameObject.name;
            Path = src.gameObject.transform.GetPath();
            Text = null;
            Texture = null;

            // Find Text under this button
            if (src.TryGetComponentInChildren<Text>(out var text))
            {
                Text = text.text;
            }

            // Find TMP Text under this button
            if (src.TryGetComponentInChildren<TextMeshProUGUI>(out var tmpText))
            {
                Text = tmpText.text;
            }

            // Find Image
            if (src.TryGetComponent<Image>(out var image))
            {
                if (image.sprite != null)
                {
                    Texture = image.sprite.name;
                }
            }
        }
    }
}
