// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using UnityEngine;
using UnityEngine.AI;

namespace Ukai.Components
{
    /// <summary>
    /// Rabbit is a helper class that uses <see cref="NavMeshAgent"/> to move to a specified position.
    /// </summary>
    [AddComponentMenu("/")] // Hide from "Add Component" picker
    // THP3002 (use base class name as suffix) does not fit: "Rabbit" is the established pacing-rabbit
    // domain name in this public API; deriving NavMeshMovementReplayer is an implementation detail to
    // reuse MoveToAsync, and a suffix rename would be a breaking change that hides the metaphor.
#pragma warning disable THP3002
    public class Rabbit : NavMeshMovementReplayer
#pragma warning restore THP3002
    {
        private NavMeshAgent? _navMeshAgent;

        /// <summary>
        /// Distance between the Rabbit and its destination on the current path. (Read Only)
        /// </summary>
        public float RemainingDistance => _navMeshAgent!.remainingDistance;

        /// <summary>
        /// Initialize the Rabbit with the reference <see cref="NavMeshAgent"/> settings.
        /// </summary>
        /// <param name="src">Source <see cref="NavMeshAgent"/>.</param>
        public void InitializeWithNavMeshAgent(NavMeshAgent src)
        {
            if (_navMeshAgent == null)
            {
                if (!gameObject.TryGetComponent<NavMeshAgent>(out _navMeshAgent))
                {
                    _navMeshAgent = gameObject.AddComponent<NavMeshAgent>();
                }
            }

            _navMeshAgent.agentTypeID = src.agentTypeID;
            _navMeshAgent.baseOffset = src.baseOffset;
            _navMeshAgent.speed = src.speed;
            _navMeshAgent.angularSpeed = src.angularSpeed;
            _navMeshAgent.acceleration = src.acceleration;
            _navMeshAgent.stoppingDistance = src.stoppingDistance;
            _navMeshAgent.autoBraking = src.autoBraking;
            _navMeshAgent.radius = src.radius;
            _navMeshAgent.height = src.height;
            _navMeshAgent.obstacleAvoidanceType = src.obstacleAvoidanceType;
            _navMeshAgent.avoidancePriority = src.avoidancePriority;
            _navMeshAgent.autoTraverseOffMeshLink = src.autoTraverseOffMeshLink;
            _navMeshAgent.autoRepath = src.autoRepath;
            _navMeshAgent.areaMask = src.areaMask;
        }

        /// <summary>
        /// Resets the position and recalculates the path.
        /// Used when using as a Rabbit.
        /// </summary>
        public void ResetPosition(GameObject movingObject, Vector3 destination)
        {
            var spawnDirection = CalcSpawnDirection(movingObject, destination);
            var spawnDistance = CalcSpawnDistance(movingObject);
            transform.position = new Vector3(
                movingObject.transform.position.x + spawnDirection.x * spawnDistance,
                movingObject.transform.position.y,
                movingObject.transform.position.z + spawnDirection.y * spawnDistance);
        }

        private static Vector2 CalcSpawnDirection(GameObject movingObject, Vector3 destination)
        {
            var toDestination = new Vector3(destination.x - movingObject.transform.position.x, 0f,
                destination.z - movingObject.transform.position.z);
            return new Vector2(toDestination.x, toDestination.z).normalized;
        }

        private float CalcSpawnDistance(GameObject movingObject)
        {
            var rabbitWidth = 0f;
            if (gameObject.TryGetComponent<Collider>(out var rabbitCollider) && rabbitCollider.enabled)
            {
                rabbitWidth = Math.Max(rabbitCollider.bounds.extents.x, rabbitCollider.bounds.extents.z);
            }

            var movingObjectWidth = 0f;
            if (movingObject.TryGetComponent<Collider>(out var moverCollider) && moverCollider.enabled)
            {
                movingObjectWidth = Math.Max(moverCollider.bounds.extents.x, moverCollider.bounds.extents.z);
            }

            return rabbitWidth + movingObjectWidth;
        }
    }
}
