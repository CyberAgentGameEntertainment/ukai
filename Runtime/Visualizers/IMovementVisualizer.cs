// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using Ukai.Components;
using UnityEngine;
using UnityEngine.AI;

namespace Ukai.Visualizers
{
    /// <summary>
    /// Visualizer used for debugging <see cref="MovementReplayer"/>.
    /// </summary>
    public interface IMovementVisualizer
    {
        /// <summary>
        /// Visualize the destination point and path of <see cref="NavMeshAgent"/>.
        /// </summary>
        /// <param name="navMeshAgent"></param>
        void VisualizeDestinationAndPath(NavMeshAgent navMeshAgent);

        /// <summary>
        /// Clear visualized destination point and path.
        /// </summary>
        void ClearDestinationAndPath();

        /// <summary>
        /// Add visual model to the rabbit object.
        /// </summary>
        /// <param name="rabbitRoot"><see cref="Rabbit"/> object's <c>transform</c></param>
        void VisualizeRabbit(Transform rabbitRoot);
    }
}
