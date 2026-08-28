// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using UnityEngine;

namespace Ukai.Internals
{
    /// <summary>
    /// Non-allocating replacement for <c>GameObject.GetComponentsInChildren&lt;T&gt;()</c> (banned by
    /// <c>RS0030</c>), backed by a buffer shared across all callers for a given <typeparamref name="T"/>.
    /// </summary>
    internal static class ComponentSearchBuffer<T> where T : Component
    {
        // One buffer shared per T, not per call site: callers only read the result immediately (e.g. a
        // foreach right after the call) and never hold onto it, so reuse across sites is safe. It would
        // NOT be safe to call this again for the same T while a previous result for that T is still being
        // iterated (the second call overwrites the buffer out from under the first).
        private static readonly List<T> s_buffer = new();

        internal static List<T> GetComponentsInChildren(GameObject root, bool includeInactive = false)
        {
            s_buffer.Clear();
            root.GetComponentsInChildren(includeInactive, s_buffer);
            return s_buffer;
        }
    }
}
