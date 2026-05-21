// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using TestHelper.UI.Extensions;
using UnityEngine;
using VYaml.Annotations;

namespace Ukai.ReplayableActions.Objects
{
    /// <summary>
    /// Serializable object of the <see cref="UnityEngine.GameObject"/>.
    /// </summary>
    [YamlObject(NamingConvention.LowerCamelCase)]
    public partial struct ReplayableObject : IReplayableObject
    {
        /// <inheritdoc/>
        public string Name { get; set; }

        /// <inheritdoc/>
        public string Path { get; set; }

        /// <summary>
        /// Constructor to use when replaying an action.
        /// </summary>
        /// <param name="name"></param>
        /// <param name="path"></param>
        [YamlConstructor]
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