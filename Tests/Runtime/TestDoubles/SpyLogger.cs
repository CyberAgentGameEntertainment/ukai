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
    /// <see cref="ILogger"/> test double that records the log type and message of every call, regardless
    /// of which overload the production code happens to call.
    /// </summary>
    public sealed class SpyLogger : ILogger
    {
        public List<(LogType LogType, string Message)> Logs { get; } = new();

        public bool WasLogCalled => Logs.Count > 0;

        public ILogHandler logHandler { get; set; } = Debug.unityLogger.logHandler;
        public bool logEnabled { get; set; } = true;
        public LogType filterLogType { get; set; } = LogType.Log;

        public bool IsLogTypeAllowed(LogType logType) => true;

        private void Record(LogType logType, object? message) => Logs.Add((logType, message?.ToString() ?? ""));

        public void Log(LogType logType, object message) => Record(logType, message);
        public void Log(LogType logType, object message, Object context) => Record(logType, message);
        public void Log(LogType logType, string tag, object message) => Record(logType, message);
        public void Log(LogType logType, string tag, object message, Object context) => Record(logType, message);
        public void Log(object message) => Record(LogType.Log, message);
        public void Log(string tag, object message) => Record(LogType.Log, message);
        public void Log(string tag, object message, Object context) => Record(LogType.Log, message);
        public void LogWarning(string tag, object message) => Record(LogType.Warning, message);
        public void LogWarning(string tag, object message, Object context) => Record(LogType.Warning, message);
        public void LogError(string tag, object message) => Record(LogType.Error, message);
        public void LogError(string tag, object message, Object context) => Record(LogType.Error, message);

        public void LogFormat(LogType logType, string format, params object[] args) =>
            Record(logType, string.Format(format, args));

        public void LogFormat(LogType logType, Object context, string format, params object[] args) =>
            Record(logType, string.Format(format, args));

        public void LogException(Exception exception) => Record(LogType.Exception, exception.Message);
        public void LogException(Exception exception, Object context) => Record(LogType.Exception, exception.Message);
    }
}
