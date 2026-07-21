// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Ukai.Backends.BigQuery
{
    /// <summary>
    /// Test seam between <see cref="BigQueryBackend"/> logic and the Google SDK.
    /// Production: <see cref="BigQueryClientQueryExecutor"/>. Tests: hand-written fake returning canned rows.
    /// </summary>
    internal interface IQueryExecutor
    {
        UniTask<IReadOnlyList<QueryResultRow>> ExecuteQueryAsync(QuerySpec query,
            CancellationToken cancellationToken);
    }
}
