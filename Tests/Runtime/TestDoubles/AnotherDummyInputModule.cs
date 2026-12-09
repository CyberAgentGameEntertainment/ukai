// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using UnityEngine.EventSystems;

namespace Ukai.TestDoubles
{
    /// <summary>
    /// An input module other than <c>InputSystemUIInputModule</c> that processes nothing.
    /// </summary>
    [AddComponentMenu("/")] // Hide from "Add Component" picker
    public class AnotherDummyInputModule : BaseInputModule
    {
        public override void Process()
        {
        }
    }
}
