// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;

namespace Ukai.TestDoubles
{
    // An input module of another type than DummyInputModule.
    [AddComponentMenu("/")] // Hide from "Add Component" picker
    public class AnotherDummyInputModule : DummyInputModule
    {
    }
}
