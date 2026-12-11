// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using System.Threading;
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

        // async without await: Awaitable has no completed instance to return, and an
        // AwaitableCompletionSource would allocate per call.
#pragma warning disable CS1998
        public override async Awaitable MoveToAsync(GameObject? movingObject, Vector3 destination, float duration,
            ILogger? verboseLogger = null, IMovementVisualizer? visualizer = null,
            CancellationToken cancellationToken = default)
        {
            Moves.Add((movingObject, destination, duration));
            LastMovingObject = movingObject;
            LastDestination = destination;
            LastDuration = duration;
        }
#pragma warning restore CS1998
    }
}
