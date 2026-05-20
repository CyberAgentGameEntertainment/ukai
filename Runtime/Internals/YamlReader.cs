// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using Ukai.ReplayableActions;
using UnityEngine;
using VYaml.Serialization;

namespace Ukai.Internals
{
    internal sealed class YamlReader : IDisposable
    {
        private static readonly byte[] DocumentSeparator = { (byte)'-', (byte)'-', (byte)'-', (byte)'\n' };

        private readonly YamlSerializerOptions _options;
        private readonly int _queueSize;
        private readonly byte[] _bytes;
        private readonly IReadOnlyList<(int Offset, int Length)> _documents;
        private int _documentIndex;

        private uint _sequence;

        /// <summary>
        /// Read forward queue.
        /// </summary>
        public Queue<IReplayableAction> ReadForwardQueue { get; } = new();

        /// <inheritdoc/>
        public void Dispose() { }

        /// <summary>
        /// Constructor.
        /// </summary>
        public YamlReader(ReplayConfig config)
        {
            _options = config.GetOrCreateSerializerOptions();
            _queueSize = config.ReadForwardQueueSize;
            _bytes = File.ReadAllBytes(config.FilePath);
            _documents = ScanDocuments(_bytes);
        }

        /// <summary>
        /// Test-only constructor. Provides a file-free construction seam for unit tests.
        /// </summary>
        /// <param name="bytes">YAML content as bytes, with documents separated by "---\n".</param>
        /// <param name="options">Serializer options to use for deserialization.</param>
        /// <param name="queueSize">Number of documents to read per ReadForward call.</param>
        internal YamlReader(byte[] bytes, YamlSerializerOptions options, int queueSize)
        {
            _options = options;
            _queueSize = queueSize;
            _bytes = bytes;
            _documents = ScanDocuments(bytes);
        }

        /// <summary>
        /// Try to fill the read forward queue up to <see cref="_queueSize"/>.
        /// While parallel action depth is greater than 0, continue reading beyond the queue size.
        /// </summary>
        public void ReadForward()
        {
            var depth = 0;

            while (ReadForwardQueue.Count < _queueSize || depth > 0)
            {
                if (_documentIndex >= _documents.Count)
                {
                    if (depth > 0)
                        HandleUnmatchedStartActionsAtEof();
                    return;
                }

                var (offset, length) = _documents[_documentIndex++];
                var docMemory = _bytes.AsMemory(offset, length);
                var action = YamlSerializer.Deserialize<IReplayableAction>(docMemory, _options);
                action.ReplaySequence = _sequence++;

                if (action is IParallelReplayableAction parallelAction)
                {
                    switch (parallelAction.ActionPhase)
                    {
                        case ParallelActionPhase.Start:
                            parallelAction.Invalid = true;
                            depth++;
                            break;
                        case ParallelActionPhase.End:
                            if (PairEndActionWithStart(parallelAction))
                                depth--;
                            break;
                        case ParallelActionPhase.Cancel:
                            if (PairEndActionWithStart(parallelAction, isCancel: true))
                                depth--;
                            break;
                        case ParallelActionPhase.NotInitialized:
                        default:
                            throw new ArgumentOutOfRangeException(nameof(IParallelReplayableAction.ActionPhase),
                                parallelAction.ActionPhase, "Invalid value in ParallelActionPhase enum.");
                    }
                }

                ReadForwardQueue.Enqueue(action);
            }
        }

        private bool PairEndActionWithStart(IParallelReplayableAction endAction, bool isCancel = false)
        {
            foreach (var action in ReadForwardQueue)
            {
                if (action is IParallelReplayableAction startAction &&
                    startAction.ActionId == endAction.ActionId &&
                    startAction.ActionPhase == ParallelActionPhase.Start)
                {
                    if (isCancel)
                        startAction.CancelAction();

                    startAction.CopyFrom(endAction);
                    startAction.Invalid = false;
                    return true;
                }
            }

            Debug.LogWarning(
                $"End action without matching Start. name: {endAction.GetType().Name} id: {endAction.ActionId}");
            endAction.Invalid = true;
            return false;
        }

        private void HandleUnmatchedStartActionsAtEof()
        {
            foreach (var action in ReadForwardQueue)
            {
                if (action is IParallelReplayableAction parallelAction &&
                    parallelAction.ActionPhase == ParallelActionPhase.Start &&
                    parallelAction.Invalid)
                {
                    Debug.LogWarning(
                        $"Start action without matching End. name: {parallelAction.GetType().Name} id: {parallelAction.ActionId}");
                }
            }
        }

        private static IReadOnlyList<(int Offset, int Length)> ScanDocuments(byte[] bytes)
        {
            var starts = new List<int>();
            for (int i = 0; i <= bytes.Length - 4; i++)
            {
                bool lineStart = i == 0 || bytes[i - 1] == (byte)'\n';
                if (lineStart &&
                    bytes[i] == DocumentSeparator[0] &&
                    bytes[i + 1] == DocumentSeparator[1] &&
                    bytes[i + 2] == DocumentSeparator[2] &&
                    bytes[i + 3] == DocumentSeparator[3])
                {
                    starts.Add(i);
                }
            }

            var docs = new List<(int, int)>(starts.Count);
            for (int k = 0; k < starts.Count; k++)
            {
                int offset = starts[k];
                int end = k + 1 < starts.Count ? starts[k + 1] : bytes.Length;
                docs.Add((offset, end - offset));
            }
            return docs;
        }
    }
}
