// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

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
        private const long TicksPerMicrosecond = 10; // 1 tick = 100ns; 1 microsecond = 10 ticks.

        internal static DateTime ToUtcMicroseconds(DateTime value)
        {
            var utc = value.Kind switch
            {
                DateTimeKind.Utc => value,
                DateTimeKind.Local => value.ToUniversalTime(),
                _ => DateTime.SpecifyKind(value, DateTimeKind.Local).ToUniversalTime(),
            };

            var truncatedTicks = utc.Ticks - utc.Ticks % TicksPerMicrosecond;
            return new DateTime(truncatedTicks, DateTimeKind.Utc);
        }
    }
}
