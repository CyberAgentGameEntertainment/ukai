// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading;
using Cysharp.Threading.Tasks;
using TestHelper.UI.Paginators;
using UnityEngine;
using UnityEngine.Scripting;

namespace Ukai.TestDoubles
{
    /// <summary>
    /// Paginator for <see cref="FakePageable"/> that has only one page.
    /// </summary>
    public class StubPageablePaginator : IPaginator<FakePageable>
    {
        [Preserve]
        public StubPageablePaginator()
        {
        }

        public MonoBehaviour? TargetComponent { set { } }

        public UniTask ResetAsync(CancellationToken cancellationToken = default) => UniTask.CompletedTask;

        public UniTask<bool> NextPageAsync(CancellationToken cancellationToken = default) => UniTask.FromResult(false);

        public bool HasNextPage() => false;
    }
}
