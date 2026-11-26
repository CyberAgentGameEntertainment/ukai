// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Components;
using Ukai.Visualizers;
using UnityEngine;

namespace Ukai.TestDoubles
{
    [AddComponentMenu("/")] // Hide from "Add Component" picker
    public class SpyMovementReplayer : MovementReplayer
    {
        public GameObject? LastMovingObject { get; private set; }
        public Vector3? LastDestination { get; private set; }
        public float? LastDuration { get; private set; }

        public List<(GameObject? MovingObject, Vector3 Destination, float Duration)> Moves { get; } = new();

        public override UniTask MoveToAsync(GameObject? movingObject, Vector3 destination, float duration,
            ILogger? verboseLogger = null, IMovementVisualizer? visualizer = null,
            CancellationToken cancellationToken = default)
        {
            Moves.Add((movingObject, destination, duration));
            LastMovingObject = movingObject;
            LastDestination = destination;
            LastDuration = duration;
            return UniTask.CompletedTask;
        }
    }
}
