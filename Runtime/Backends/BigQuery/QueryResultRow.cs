// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;

namespace Ukai.Backends.BigQuery
{
    /// <summary>
    /// SDK-independent row carrier; trivially constructible by test doubles.
    /// </summary>
    internal readonly struct QueryResultRow
    {
        private readonly IReadOnlyDictionary<string, object?> _values;

        internal QueryResultRow(IReadOnlyDictionary<string, object?> values)
        {
            _values = values;
        }

        internal string? GetString(string fieldName) =>
            _values.TryGetValue(fieldName, out var value) ? value as string : null;
    }
}
