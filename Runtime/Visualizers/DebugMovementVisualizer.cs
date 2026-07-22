// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.AI;

// ReSharper disable Unity.UnknownResource
// Rider's Unity resource-path inspection does not recognize this package's Resources/ folder because it
// is embedded as a git submodule, so paths that resolve correctly at runtime are misreported as missing.
namespace Ukai.Visualizers
{
    /// <summary>
    /// Movement visualizer for debugging.
    /// </summary>
    public class DebugMovementVisualizer : IMovementVisualizer
    {
        private GameObject? _visualizeObjectsRoot;

        /// <inheritdoc/>
        public void VisualizeDestinationAndPath(NavMeshAgent navMeshAgent)
        {
            // destination marker
            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Cone");
            var cone = Object.Instantiate(prefab, GetVisualizeObjectsRoot(), false);
            cone.name = "Destination";
            cone.transform.position = navMeshAgent.destination;

            // path line
            var lineRenderer = new GameObject("Path").AddComponent<LineRenderer>();
            lineRenderer.transform.SetParent(cone.transform);
            lineRenderer.startColor = lineRenderer.endColor = new Color(1.0f, 0.5f, 0f); // たぶんmaterialがないと無効
            lineRenderer.startWidth = lineRenderer.endWidth = 0.1f;
            lineRenderer.SetPositions(navMeshAgent.path.corners);
        }

        private Transform GetVisualizeObjectsRoot()
        {
            if (_visualizeObjectsRoot == null)
            {
                _visualizeObjectsRoot = new GameObject("Movement destinations and paths");
            }

            return _visualizeObjectsRoot.transform;
        }

        public void ClearDestinationAndPath()
        {
            if (_visualizeObjectsRoot != null)
            {
                Object.Destroy(_visualizeObjectsRoot);
            }
        }

        /// <inheritdoc/>
        public void VisualizeRabbit(Transform rabbitRoot)
        {
            rabbitRoot.transform.SetParent(GetVisualizeObjectsRoot());
            // Note: Rabbit is not a visualizer object, but it is moved for management.

            var prefab = Resources.Load<GameObject>("jp.co.cyberagent.ukai/Rabbit");
            var rabbit = Object.Instantiate(prefab, rabbitRoot, false);
            rabbit.transform.localPosition = new Vector3(0f, SampleGroundHeight(rabbitRoot.transform.position), 0f);
        }

        private static float SampleGroundHeight(Vector3 position)
        {
            if (NavMesh.SamplePosition(position, out var hit, 10.0f, NavMesh.AllAreas))
            {
                return hit.position.y - position.y;
            }

            return 0f;
        }
    }
}
