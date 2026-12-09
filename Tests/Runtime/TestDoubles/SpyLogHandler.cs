// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Ukai.TestDoubles
{
    /// <summary>
    /// <see cref="ILogHandler"/> test double that records the log type, context, and message of every log
    /// instead of writing it to the console.
    /// Swap it into <c>Debug.unityLogger.logHandler</c> to observe logs written through <see cref="Debug"/>.
    /// </summary>
    public sealed class SpyLogHandler : ILogHandler
    {
        public List<(LogType LogType, Object? Context, string Message)> Logs { get; } = new();

        public void LogFormat(LogType logType, Object? context, string format, params object[] args) =>
            Logs.Add((logType, context, string.Format(format, args)));

        public void LogException(Exception exception, Object? context) =>
            Logs.Add((LogType.Exception, context, exception.Message));
    }
}
