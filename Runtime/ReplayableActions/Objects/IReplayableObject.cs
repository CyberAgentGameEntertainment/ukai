// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

namespace Ukai.ReplayableActions.Objects
{
    /// <summary>
    /// Serializable object of the <see cref="UnityEngine.GameObject"/> with any <c>Component</c>.
    /// Include it in the replayable actions.
    /// </summary>
    public interface IReplayableObject
    {
        /// <summary>
        /// <c>GameObject</c> name.
        /// </summary>
        string Name { get; }

        /// <summary>
        /// <c>GameObject</c> hierarchy path in the scene.
        /// </summary>
        string Path { get; }
    }
}
