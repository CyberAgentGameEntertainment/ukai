// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using TestHelper.UI.Extensions;
using UnityEngine;
using VYaml.Annotations;

namespace Ukai.ReplayableActions.Objects
{
    /// <summary>
    /// Serializable object of the <see cref="UnityEngine.GameObject"/>.
    /// </summary>
    [YamlObject]
    public partial struct ReplayableObject : IReplayableObject
    {
        /// <inheritdoc/>
        public string Name { get; set; }

        /// <inheritdoc/>
        public string Path { get; set; }

        /// <summary>
        /// Constructor used when deserializing from YAML.
        /// </summary>
        /// <param name="name"><c>GameObject</c> name</param>
        /// <param name="path"><c>GameObject</c> hierarchy path in the scene</param>
        [YamlConstructor]
        public ReplayableObject(string name, string path)
        {
            Name = name;
            Path = path;
        }

        /// <summary>
        /// Constructor to use when capturing an action.
        /// </summary>
        /// <param name="src">Target <see cref="UnityEngine.GameObject"/></param>
        public ReplayableObject(GameObject src)
        {
            Name = src.name;
            Path = src.transform.GetPath();
        }
    }
}
