// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using TestHelper.UI.Extensions;
using UnityEngine;
using YamlDotNet.Core;
using YamlDotNet.Serialization;

namespace Ukai.ReplayableActions.Objects
{
    /// <summary>
    /// Serializable object of the <see cref="UnityEngine.GameObject"/>.
    /// </summary>
    [YamlSerializable]
    public struct ReplayableObject : IReplayableObject
    {
        /// <inheritdoc/>
        [YamlMember(ScalarStyle = ScalarStyle.SingleQuoted)]
        public string Name { get; set; }

        /// <inheritdoc/>
        [YamlMember(ScalarStyle = ScalarStyle.SingleQuoted)]
        public string Path { get; set; }

        /// <summary>
        /// Constructor to use when replaying an action.
        /// </summary>
        /// <param name="name"></param>
        /// <param name="path"></param>
        public ReplayableObject(string name, string path)
        {
            Name = name;
            Path = path;
        }

        /// <summary>
        /// Constructor to use when capturing an action.
        /// </summary>
        /// <param name="src"></param>
        public ReplayableObject(GameObject src)
        {
            Name = src.name;
            Path = src.transform.GetPath();
        }
    }
}