// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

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
        private readonly BigQueryClient _client;

        internal BigQueryClientQueryExecutor(BigQueryClient client)
        {
            _client = client;
        }

        public async UniTask<IReadOnlyList<QueryResultRow>> ExecuteQueryAsync(QuerySpec query,
            CancellationToken cancellationToken)
        {
            await UniTask.SwitchToThreadPool();

            IReadOnlyList<QueryResultRow> rows;
            try
            {
                var results = (await _client.ExecuteQueryAsync(query.Sql, query.Parameters, null, null,
                    cancellationToken)).ThrowOnAnyError();

                var fieldNames = new List<string>(results.Schema.Fields.Count);
                foreach (var field in results.Schema.Fields)
                {
                    fieldNames.Add(field.Name);
                }

                var converted = new List<QueryResultRow>();
                foreach (var row in results)
                {
                    var values = new Dictionary<string, object?>(fieldNames.Count);
                    foreach (var fieldName in fieldNames)
                    {
                        values[fieldName] = row[fieldName];
                    }

                    converted.Add(new QueryResultRow(values));
                }

                rows = converted;
            }
            finally
            {
                await UniTask.SwitchToMainThread();
            }

            return rows;
        }
    }
}
