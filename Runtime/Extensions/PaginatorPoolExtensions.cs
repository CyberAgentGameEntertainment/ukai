// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Diagnostics.CodeAnalysis;
using System.Threading;
using Cysharp.Threading.Tasks;
using TestHelper.UI;
using TestHelper.UI.Paginators;
using Ukai.ReplayableActions.Objects;
using UnityEngine;

namespace Ukai.Extensions
{
    internal static class PaginatorPoolExtensions
    {
        /// <summary>
        /// Find the nearest pageable or scrollable UI component (e.g., ScrollRect, Carousel, Paged dialog) in the parent hierarchy of the capture target object.
        /// Used during capture.
        /// </summary>
        /// <param name="pool">Pool that the pageable component types are registered.</param>
        /// <param name="target">Capture target object.</param>
        /// <returns>GameObject with the pageable component, or null if not found.</returns>
        public static IReplayableObject? FindPageableObjectInParent(this PaginatorPool pool, GameObject target)
        {
            return null;
        }

        /// <summary>
        /// Find the pageable object using <see cref="GameObjectFinder"/> and rent a paginator for it.
        /// Used during replay. The caller must return a non-null result to <paramref name="pool"/>.
        /// </summary>
        /// <param name="pool">Pool to rent a paginator from.</param>
        /// <param name="pageableObject">Pageable object captured.</param>
        /// <param name="finder">Finder to find the pageable object.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Paginator, or null if <paramref name="pageableObject"/> is null or no paginator can be rented.</returns>
        public static async UniTask<IPaginator?> RentPaginatorAsync(this PaginatorPool pool,
            IReplayableObject? pageableObject, GameObjectFinder finder,
            CancellationToken cancellationToken = default)
        {
            await UniTask.CompletedTask;
            return null;
        }

        /// <summary>
        /// Get the enabled component on <paramref name="gameObject"/> that <paramref name="pool"/> can rent a paginator for.
        /// </summary>
        /// <param name="pool">Pool that the pageable component types are registered.</param>
        /// <param name="gameObject">GameObject to search.</param>
        /// <param name="component">Found pageable component.</param>
        /// <returns>True if found.</returns>
        public static bool TryGetPageableComponent(this PaginatorPool pool, GameObject gameObject,
            [NotNullWhen(true)] out MonoBehaviour? component)
        {
            component = null;
            return false;
        }
    }
}
