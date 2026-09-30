// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;

namespace Ukai.TestDoubles
{
    /// <summary>
    /// Custom pageable component that only <see cref="StubPageablePaginator"/> can page.
    /// </summary>
    [AddComponentMenu("/")] // Hide from "Add Component" picker
    public class FakePageable : MonoBehaviour
    {
    }
}
