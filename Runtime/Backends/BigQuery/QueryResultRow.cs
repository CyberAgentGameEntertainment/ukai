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

        internal string? GetString(string fieldName) =>
            _values.TryGetValue(fieldName, out var value) ? value as string : null;

        internal bool? GetBool(string fieldName) =>
            _values.TryGetValue(fieldName, out var value) ? value as bool? : null;

        internal long? GetInt64(string fieldName) =>
            _values.TryGetValue(fieldName, out var value) ? value as long? : null;

        internal double? GetFloat64(string fieldName) =>
            _values.TryGetValue(fieldName, out var value) ? value as double? : null;

        internal DateTime? GetTimestamp(string fieldName) =>
            _values.TryGetValue(fieldName, out var value) ? value as DateTime? : null;
    }
}
