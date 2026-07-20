// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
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

        internal string? GetString(string fieldName) => null;

        internal bool? GetBool(string fieldName) => null;

        internal long? GetInt64(string fieldName) => null;

        internal double? GetFloat64(string fieldName) => null;

        internal DateTime? GetTimestamp(string fieldName) => null;
    }
}
