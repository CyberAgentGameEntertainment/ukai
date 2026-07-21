// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using Google.Cloud.BigQuery.V2;

namespace Ukai.Backends.BigQuery
{
    /// <summary>
    /// Carries a parameterized SQL statement and its bound <see cref="BigQueryParameter"/>s.
    /// </summary>
    internal readonly struct QuerySpec
    {
        internal QuerySpec(string sql, IReadOnlyList<BigQueryParameter> parameters)
        {
            Sql = sql;
            Parameters = parameters;
        }

        internal string Sql { get; }
        internal IReadOnlyList<BigQueryParameter> Parameters { get; }
    }
}
