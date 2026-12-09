// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;

namespace Ukai.TestDoubles
{
    /// <summary>
    /// An input module of another type than <see cref="DummyInputModule"/>.
    /// </summary>
    [AddComponentMenu("/")] // Hide from "Add Component" picker
    public class AnotherDummyInputModule : DummyInputModule
    {
    }
}
