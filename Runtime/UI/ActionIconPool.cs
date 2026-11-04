// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using Ukai.Extensions;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// ReSharper disable Unity.UnknownResource
// Rider's Unity resource-path inspection does not recognize this package's Resources/ folder because it
// is embedded as a git submodule, so paths that resolve correctly at runtime are misreported as missing.
namespace Ukai.UI
{
    /// <summary>
    /// Pool of action icons.
    /// </summary>
    internal sealed class ActionIconPool
    {
        private static readonly GameObject s_iconBasePrefab =
            Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/ActionIconBase");

        private static readonly GameObject s_defaultIconPrefab =
            Resources.Load<GameObject>("jp.co.cyberagent.ukai/Prefabs/ActionIconDefault");

        private readonly Dictionary<(string, string?), Stack<ActionIcon>> _customIconPool = new();
        private readonly Stack<ActionIcon> _defaultIconPool = new();
        private readonly HashSet<(string, string?)> _keysWithoutCustomIcon = new();

        private readonly Func<string, string?, GameObject?> _getCustomIcon;

        /// <summary>
        /// Constructor.
        /// </summary>
        public ActionIconPool(Config config)
        {
            _getCustomIcon = config.GetCustomIcon;
        }

        /// <summary>
        /// Rent an action icon instance.
        /// </summary>
        /// <param name="key1">Primary key that name of action class or structure.</param>
        /// <param name="key2">Secondary key, e.g., name of operation target <c>GameObject</c>, can be null. Empty is treated as null.</param>
        /// <returns>Action icon instance</returns>
        public ActionIcon Rent(string key1, string? key2 = null)
        {
            if (string.IsNullOrEmpty(key1))
            {
                throw new ArgumentNullException(nameof(key1), "Primary key cannot be null or empty.");
            }

            // Joined strings are not used as pool keys because different key pairs can join into the same string.
            key2 = string.IsNullOrEmpty(key2) ? null : key2;
            var iconKey = (key1, key2);

            if (_customIconPool.TryGetValue(iconKey, out var customIconStack))
            {
                if (customIconStack.Count > 0)
                {
                    var customActionIcon = customIconStack.Pop();
                    return customActionIcon;
                }
            }

            if (!_keysWithoutCustomIcon.Contains(iconKey))
            {
                var customIcon = _getCustomIcon.Invoke(key1, key2);
                if (customIcon != null)
                {
                    var customActionIcon = CreateActionIconBase();
                    customActionIcon.Icon = customIcon;
                    customActionIcon.CustomIconKey = iconKey;
                    customActionIcon.name = CreateIconName(key1, key2);
                    return customActionIcon;
                }

                _keysWithoutCustomIcon.Add(iconKey);
            }

            if (_defaultIconPool.Count > 0)
            {
                var defaultActionIcon = _defaultIconPool.Pop();
                PaintDefaultIcon(defaultActionIcon.Icon!, key1, key2);
                defaultActionIcon.name = CreateIconName(key1, key2);
                return defaultActionIcon;
            }

            var newDefaultActionIcon = CreateActionIconBase();
            newDefaultActionIcon.Icon = Object.Instantiate(s_defaultIconPrefab);
            PaintDefaultIcon(newDefaultActionIcon.Icon!, key1, key2);
            newDefaultActionIcon.CustomIconKey = null;
            newDefaultActionIcon.name = CreateIconName(key1, key2);
            return newDefaultActionIcon;
        }

        /// <summary>
        /// Return an action icon instance to the pool.
        /// </summary>
        /// <param name="actionIcon">Return action icon instance</param>
        public void Return(ActionIcon actionIcon)
        {
            if (actionIcon == null)
            {
                return;
            }

            actionIcon.gameObject.SetActive(false);

            if (actionIcon.CustomIconKey is not { } customIconKey)
            {
                _defaultIconPool.Push(actionIcon);
            }
            else
            {
                if (!_customIconPool.TryGetValue(customIconKey, out var stack))
                {
                    stack = new Stack<ActionIcon>();
                    _customIconPool.Add(customIconKey, stack);
                }

                stack.Push(actionIcon);
            }
        }

        private static string CreateIconName(string key1, string? key2)
        {
            return key2 == null
                ? $"ActionIcon__{key1}"
                : $"ActionIcon__{key1}__{key2}";
        }

        private static ActionIcon CreateActionIconBase()
        {
            var go = Object.Instantiate(s_iconBasePrefab);
            return go.GetComponent<ActionIcon>();
        }

        private static void PaintDefaultIcon(GameObject icon, string key1, string? key2)
        {
            var h = CalcHashToUnit(key1) * 0.9f + 0.05f; // 0.05-0.95 (exclude red)
            var s = CalcHashToUnit(key2) * 0.8f + 0.2f;  // 0.2-1.0
            var color = Color.HSVToRGB(h, s, 1f);

            var label = string.IsNullOrEmpty(key2) // Prioritize secondary key if exists
                ? key1.Length > 1
                    ? key1[..2]
                    : key1
                : key2.Length > 1
                    ? key2[..2]
                    : key2;

            if (icon.TryGetComponentInChildren<Image>(out var image, includeInactive: true))
            {
                image.color = color;
            }

            if (icon.TryGetComponentInChildren<Text>(out var text, includeInactive: true))
            {
                text.text = label;
            }
        }

        private static float CalcHashToUnit(string? s)
        {
            var hash = s?.GetHashCode() ?? 0;
            var u = unchecked((uint)hash);
            return u / (float)uint.MaxValue;
        }
    }
}
