// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions.Objects;
using TestHelper.UI;
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Paginators;
using UnityEngine;

#if UNITY_6000_5_OR_NEWER
using UnityEngine.Assemblies;
#endif

namespace Ukai.ReplayableActions.Utils
{
    /// <summary>
    /// Paginator helper class.
    /// </summary>
    public static class PaginatorHelper
    {
        internal static readonly Dictionary<Type, Type> PageablePaginatorDictionary = new Dictionary<Type, Type>();

        [RuntimeInitializeOnLoadMethod]
        [SuppressMessage("ReSharper", "CognitiveComplexity")]
        private static void Initialize()
        {
            PageablePaginatorDictionary.Clear();

#if UNITY_6000_5_OR_NEWER
            foreach (var assembly in CurrentAssemblies.GetLoadedAssemblies())
#else
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
#endif
            {
                Type?[] types;
                try
                {
                    types = assembly.GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    types = ex.Types;
                }
                catch
                {
                    continue;
                }

                foreach (var paginatorType in types)
                {
                    if (paginatorType == null || !typeof(IPaginator).IsAssignableFrom(paginatorType) ||
                        !paginatorType.IsClass || paginatorType.IsAbstract)
                    {
                        continue;
                    }

                    // The constructor with the fewest (but at least one) parameters.
                    ConstructorInfo? ctor = null;
                    foreach (var candidate in paginatorType.GetConstructors())
                    {
                        var parameterCount = candidate.GetParameters().Length;
                        if (parameterCount == 0)
                        {
                            continue;
                        }

                        if (ctor == null || parameterCount < ctor.GetParameters().Length)
                        {
                            ctor = candidate;
                        }
                    }

                    if (ctor == null)
                    {
                        Debug.LogError($"Unable to find a suitable constructor in {paginatorType.FullName}");
                        continue;
                    }

                    var parameterType = ctor.GetParameters()[0].ParameterType;
                    PageablePaginatorDictionary.Add(parameterType, paginatorType);
                }
            }
        }

        /// <summary>
        /// Find a pageable or scrollable UI component (e.g., ScrollRect, Carousel, Paged dialog) in the parent hierarchy of the capture target object.
        /// Used during capture.
        /// </summary>
        /// <param name="target">Capture target object.</param>
        /// <returns>Pageable or scrollable UI component, or null if not found.</returns>
        public static IReplayableObject? FindPageableObjectInParent(GameObject target)
        {
            foreach (var pageableType in PageablePaginatorDictionary.Keys)
            {
                // Manual walk up the hierarchy instead of GetComponentsInParent(Type): the Type-based
                // overload allocates an array per call, and there is no generic overload for a runtime
                // Type. The activeInHierarchy guard preserves GetComponentsInParent's default
                // includeInactive=false behavior.
                var current = target.transform;
                while (current != null)
                {
                    if (current.gameObject.activeInHierarchy &&
                        current.TryGetComponent(pageableType, out var pageable) &&
                        ((Behaviour)pageable).enabled)
                    {
                        return new ReplayableObject(pageable.gameObject);
                    }

                    current = current.parent;
                }
            }

            return null;
        }

        /// <summary>
        /// Find a paginator using <see cref="GameObjectFinder"/>.
        /// Used during replay.
        /// </summary>
        /// <param name="pageableObject"></param>
        /// <param name="finder"></param>
        /// <param name="cancellationToken"></param>
        /// <returns>Paginator or null if not found</returns>
        public static async UniTask<IPaginator?> FindPaginatorAsync(IReplayableObject? pageableObject,
            GameObjectFinder finder,
            CancellationToken cancellationToken = default)
        {
            if (pageableObject == null)
            {
                return null;
            }

            var matcher = new ComponentMatcher(name: pageableObject.Name, path: pageableObject.Path);
            var result = await finder.FindByMatcherAsync(matcher, reachable: false,
                cancellationToken: cancellationToken);

            foreach (var pageableType in PageablePaginatorDictionary.Keys)
            {
                if (result.GameObject.TryGetComponent(pageableType, out var pageableComponent))
                {
                    var paginatorType = PageablePaginatorDictionary[pageableType];
                    return (IPaginator)Activator.CreateInstance(paginatorType, new object[] { pageableComponent });
                }
            }

            return null;
        }

        /// <inheritdoc cref="FindPaginatorAsync"/>
        [Obsolete("Use FindPaginatorAsync instead.")]
        // VSTHRD200 (use "Async" suffix) is what this rename fixed; the old name must survive one
        // deprecation cycle for callers outside this package.
#pragma warning disable VSTHRD200
        public static UniTask<IPaginator?> FindPaginator(IReplayableObject? pageableObject, GameObjectFinder finder,
            CancellationToken cancellationToken = default) =>
            FindPaginatorAsync(pageableObject, finder, cancellationToken);
#pragma warning restore VSTHRD200
    }
}
