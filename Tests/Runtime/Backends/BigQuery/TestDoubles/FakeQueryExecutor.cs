// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Ukai.Backends.BigQuery.TestDoubles
{
    /// <summary>
    /// <see cref="IQueryExecutor"/> test double that records the last issued query and lets a test
    /// configure the rows to return, without any network access.
    /// </summary>
    internal sealed class FakeQueryExecutor : IQueryExecutor
    {
        public bool WasCalled { get; private set; }
        public QuerySpec CapturedQuery { get; private set; }
        public IReadOnlyList<QueryResultRow> Result { get; set; } = Array.Empty<QueryResultRow>();

        public UniTask<IReadOnlyList<QueryResultRow>> ExecuteQueryAsync(QuerySpec query,
            CancellationToken cancellationToken)
        {
            WasCalled = true;
            CapturedQuery = query;

            return UniTask.FromResult(Result);
        }
    }
}
