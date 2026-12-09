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
    // ILogHandler test double that records the log type, context, and message of every log
    // instead of writing it to the console.
    // Swap it into Debug.unityLogger.logHandler to observe logs written through Debug.
    public sealed class SpyLogHandler : ILogHandler
    {
        public List<(LogType LogType, Object? Context, string Message)> Logs { get; } = new();

        public void LogFormat(LogType logType, Object? context, string format, params object[] args) =>
            Logs.Add((logType, context, string.Format(format, args)));

        public void LogException(Exception exception, Object? context) =>
            Logs.Add((LogType.Exception, context, exception.Message));
    }
}
