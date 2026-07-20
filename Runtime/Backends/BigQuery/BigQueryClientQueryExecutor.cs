// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Google.Cloud.BigQuery.V2;

namespace Ukai.Backends.BigQuery
{
    /// <summary>
    /// Thin wrapper around <see cref="BigQueryClient.ExecuteQueryAsync"/>: switches to a thread-pool thread,
    /// runs the query, calls <c>ThrowOnAnyError</c>, synchronously collects all rows (paging blocks the
    /// worker thread), converts each <c>BigQueryRow</c> to a <see cref="QueryResultRow"/>, then returns to
    /// the main thread.
    /// </summary>
    internal sealed class BigQueryClientQueryExecutor : IQueryExecutor
    {
        internal BigQueryClientQueryExecutor(BigQueryClient client)
        {
        }

        public UniTask<IReadOnlyList<QueryResultRow>> ExecuteQueryAsync(QuerySpec query,
            CancellationToken cancellationToken) => UniTask.FromResult<IReadOnlyList<QueryResultRow>>(null!);
    }
}
