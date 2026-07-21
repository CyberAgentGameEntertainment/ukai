// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.ReplayableActions.Objects;
using TestHelper.UI;
using TestHelper.UI.GameObjectMatchers;
using TestHelper.UI.Paginators;
using UnityEngine;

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

            foreach (var paginatorType in AppDomain.CurrentDomain.GetAssemblies()
                         .SelectMany(assembly =>
                         {
                             try
                             {
                                 return assembly.GetTypes();
                             }
                             catch (ReflectionTypeLoadException ex)
                             {
                                 return ex.Types.Where(t => t != null);
                             }
                             catch
                             {
                                 return Enumerable.Empty<Type>();
                             }
                         })
                         .Where(t => t != null && typeof(IPaginator).IsAssignableFrom(t) && t.IsClass && !t.IsAbstract))
            {
                var ctor = paginatorType.GetConstructors()
                    .OrderBy(x => x.GetParameters().Length)
                    .FirstOrDefault(x => x.GetParameters().Length > 0);
                if (ctor == null)
                {
                    Debug.LogWarning($"Unable to find a suitable constructor in {paginatorType.FullName}");
                    break;
                }

                var parameterType = ctor.GetParameters()[0].ParameterType;
                PageablePaginatorDictionary.Add(parameterType, paginatorType);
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
                var pageable = target.transform.GetComponentsInParent(pageableType)
                    .FirstOrDefault(x => ((Behaviour)x).enabled);
                if (pageable != null)
                {
                    return new ReplayableObject(pageable.gameObject);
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
        public static async UniTask<IPaginator?> FindPaginator(IReplayableObject? pageableObject, GameObjectFinder finder,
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
    }
}
