// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Threading;
using Cysharp.Threading.Tasks;
using TestHelper.UI.Paginators;
using UnityEngine;

namespace Ukai.TestDoubles
{
    /// <summary>
    /// Paginator for <see cref="FakePageable"/> that has only one page.
    /// </summary>
    public class StubPageablePaginator : IPaginator<FakePageable>
    {
        public MonoBehaviour? TargetComponent { private get; set; }

        public UniTask ResetAsync(CancellationToken cancellationToken = default) => UniTask.CompletedTask;

        public UniTask<bool> NextPageAsync(CancellationToken cancellationToken = default) => UniTask.FromResult(false);

        public bool HasNextPage() => false;
    }
}
