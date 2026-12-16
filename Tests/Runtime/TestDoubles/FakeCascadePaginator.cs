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
    /// Paginator for a <see cref="FakePageable"/> of the cascade type: each child of the pageable component is a
    /// page, and only the current page is active.
    /// </summary>
    public class FakeCascadePaginator : IPaginator<FakePageable>
    {
        private Transform? _pages;
        private int _currentPage;

        [Preserve]
        public FakeCascadePaginator()
        {
        }

        public MonoBehaviour? TargetComponent
        {
            set
            {
                _pages = value != null ? value.transform : null;
                _currentPage = 0;
            }
        }

        public UniTask ResetAsync(CancellationToken cancellationToken = default)
        {
            ShowPage(0);
            return UniTask.CompletedTask;
        }

        public UniTask<bool> NextPageAsync(CancellationToken cancellationToken = default)
        {
            if (!HasNextPage())
            {
                return UniTask.FromResult(false);
            }

            ShowPage(_currentPage + 1);
            return UniTask.FromResult(true);
        }

        public bool HasNextPage() => _currentPage + 1 < _pages!.childCount;

        private void ShowPage(int page)
        {
            _currentPage = page;
            for (var i = 0; i < _pages!.childCount; i++)
            {
                _pages.GetChild(i).gameObject.SetActive(i == page);
            }
        }
    }
}
