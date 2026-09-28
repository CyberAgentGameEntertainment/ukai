// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.UI;

namespace Ukai.TestDoubles
{
    /// <summary>
    /// ScrollRect subclass that no default paginator is registered for.
    /// </summary>
    [AddComponentMenu("/")] // Hide from "Add Component" picker
    public class DerivedScrollRect : ScrollRect
    {
    }
}
