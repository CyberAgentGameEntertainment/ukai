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
    /// Serializable object of the <see cref="UnityEngine.UI.Button"/> with any component.
    /// </summary>
    [YamlSerializable]
    public struct ReplayableButton : IReplayableObject
    {
        /// <inheritdoc/>
        [YamlMember(ScalarStyle = ScalarStyle.SingleQuoted)]
        public string Name { get; set; }

        /// <inheritdoc/>
        [YamlMember(ScalarStyle = ScalarStyle.SingleQuoted)]
        public string Path { get; set; }

        /// <summary>
        /// <c>Text</c> of <see cref="UnityEngine.UI.Button"/>.
        /// </summary>
        [YamlMember(ScalarStyle = ScalarStyle.SingleQuoted)]
        public string Text { get; set; }

        /// <summary>
        /// <c>Texture</c> file name of <see cref="UnityEngine.UI.Button"/>.
        /// </summary>
        [YamlMember(ScalarStyle = ScalarStyle.SingleQuoted)]
        public string Texture { get; set; }

        /// <summary>
        /// Constructor to use when replaying an action.
        /// </summary>
        /// <param name="name"></param>
        /// <param name="path"></param>
        /// <param name="text"></param>
        /// <param name="texture"></param>
        public ReplayableButton(string name, string path, string text, string texture)
        {
            Name = name;
            Path = path;
            Text = text;
            Texture = texture;
        }

        /// <summary>
        /// Constructor to use when capturing an action.
        /// </summary>
        /// <param name="src"></param>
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