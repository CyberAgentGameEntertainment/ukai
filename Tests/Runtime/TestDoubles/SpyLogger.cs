// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Ukai.TestDoubles
{
    /// <summary>
    /// <see cref="ILogger"/> test double that records whether any log method was invoked, regardless
    /// of which overload the production code happens to call.
    /// </summary>
    public sealed class SpyLogger : ILogger
    {
        public bool WasLogCalled { get; private set; }

        public ILogHandler logHandler { get; set; } = Debug.unityLogger.logHandler;
        public bool logEnabled { get; set; } = true;
        public LogType filterLogType { get; set; } = LogType.Log;

        public bool IsLogTypeAllowed(LogType logType) => true;

        public void Log(LogType logType, object message) => WasLogCalled = true;
        public void Log(LogType logType, object message, Object context) => WasLogCalled = true;
        public void Log(LogType logType, string tag, object message) => WasLogCalled = true;
        public void Log(LogType logType, string tag, object message, Object context) => WasLogCalled = true;
        public void Log(object message) => WasLogCalled = true;
        public void Log(string tag, object message) => WasLogCalled = true;
        public void Log(string tag, object message, Object context) => WasLogCalled = true;
        public void LogWarning(string tag, object message) => WasLogCalled = true;
        public void LogWarning(string tag, object message, Object context) => WasLogCalled = true;
        public void LogError(string tag, object message) => WasLogCalled = true;
        public void LogError(string tag, object message, Object context) => WasLogCalled = true;

        public void LogFormat(LogType logType, string format, params object[] args) => WasLogCalled = true;

        public void LogFormat(LogType logType, Object context, string format, params object[] args) =>
            WasLogCalled = true;

        public void LogException(Exception exception) => WasLogCalled = true;
        public void LogException(Exception exception, Object context) => WasLogCalled = true;
    }
}
