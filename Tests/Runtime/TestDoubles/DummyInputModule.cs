// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.EventSystems;

namespace Ukai.TestDoubles
{
    // An input module other than InputSystemUIInputModule that processes nothing.
    [AddComponentMenu("/")] // Hide from "Add Component" picker
    public class DummyInputModule : BaseInputModule
    {
        public override void Process()
        {
        }
    }
}
