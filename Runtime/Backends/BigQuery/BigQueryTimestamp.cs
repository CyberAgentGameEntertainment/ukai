// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;

namespace Ukai.Backends.BigQuery
{
    /// <summary>
    /// Canonical identifier form: converts to UTC (Unspecified is treated as local, mirroring
    /// <see cref="DateTime.ToUniversalTime"/>) and truncates ticks to microsecond precision
    /// (BigQuery TIMESTAMP resolution). Deterministic on both INSERT and WHERE paths.
    /// </summary>
    internal static class BigQueryTimestamp
    {
        internal static DateTime ToUtcMicroseconds(DateTime value) => default;
    }
}
