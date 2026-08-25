// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions;
using Ukai.Visualizers;
using UnityEngine;

namespace Ukai.Components
{
    /// <summary>
    /// Abstract component that replays player-character movement through a 2D/3D field.
    /// During replay, the <see cref="MoveToAsync"/> method is called from <see cref="MoveAction"/>.
    /// </summary>
    [AddComponentMenu("/")] // Hide from "Add Component" picker
    public abstract class MovementReplayer : MonoBehaviour
    {
        /// <summary>
        /// Movement instruction calling from <see cref="MoveAction"/>.
        /// </summary>
        /// <param name="movingObject">Moving target GameObject</param>
        /// <param name="destination">Destination position</param>
        /// <param name="duration">Travel time in seconds</param>
        /// <param name="verboseLogger"></param>
        /// <param name="visualizer"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        public abstract UniTask MoveToAsync(GameObject? movingObject, Vector3 destination, float duration,
            ILogger? verboseLogger = null, IMovementVisualizer? visualizer = null,
            CancellationToken cancellationToken = default);
    }
}
