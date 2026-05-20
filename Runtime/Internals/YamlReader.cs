// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using Ukai.ReplayableActions;
using UnityEngine;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Serialization;

namespace Ukai.Internals
{
    internal sealed class YamlReader : IDisposable
    {
        private readonly IDeserializer _deserializer;
        private readonly int _queueSize;

        private readonly FileStream _stream;
        private readonly TextReader _reader;
        private readonly Parser _parser;

        private uint _sequence;

        /// <summary>
        /// Read forward queue.
        /// </summary>
        public Queue<IReplayableAction> ReadForwardQueue { get; } = new();

        /// <inheritdoc/>
        public void Dispose()
        {
            _reader?.Dispose();
            _stream?.Dispose();
        }

        /// <summary>
        /// Constructor.
        /// </summary>
        /// <param name="config"></param>
        public YamlReader(ReplayConfig config)
        {
            _deserializer = config.GetOrCreateDeserializer();
            _queueSize = config.ReadForwardQueueSize;
            _stream = new FileStream(config.FilePath, FileMode.OpenOrCreate, FileAccess.Read, FileShare.None);
            _reader = new StreamReader(_stream);
            _parser = new Parser(_reader);
            _parser.Consume<StreamStart>(); // Consume the stream start event "manually"
        }

        /// <summary>
        /// Test-only constructor. Provides a file-free construction seam for unit tests.
        /// </summary>
        /// <param name="bytes">YAML content as bytes, with documents separated by "\n---\n" or starting with "---\n".</param>
        /// <param name="options">Serializer options to use for deserialization.</param>
        /// <param name="queueSize">Number of documents to read per ReadForward call.</param>
        internal YamlReader(byte[] bytes, VYaml.Serialization.YamlSerializerOptions options, int queueSize)
        {
            throw new NotImplementedException();
        }

        /// <summary>
        /// Try to fill the read forward queue up to <see cref="ReadForwardQueue"/>.
        /// While parallel action depth is greater than 0, continue reading beyond the <see cref="_queueSize"/>.
        /// </summary>
        public void ReadForward()
        {
            var depth = 0;

            while (ReadForwardQueue.Count < _queueSize || depth > 0)
            {
                if (!_parser.Accept<DocumentStart>(out _))
                {
                    if (depth > 0)
                    {
                        HandleUnmatchedStartActionsAtEof();
                    }

                    return;
                }

                var action = _deserializer.Deserialize<IReplayableAction>(_parser);
                action.ReplaySequence = _sequence++;

                if (action is IParallelReplayableAction parallelAction)
                {
                    switch (parallelAction.ActionPhase)
                    {
                        case ParallelActionPhase.Start:
                            parallelAction.Invalid = true; // temporary mark as invalid
                            depth++;
                            break;
                        case ParallelActionPhase.End:
                            if (PairEndActionWithStart(parallelAction))
                            {
                                depth--;
                            }

                            break;
                        case ParallelActionPhase.Cancel:
                            if (PairEndActionWithStart(parallelAction, isCancel: true))
                            {
                                depth--;
                            }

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
                    {
                        startAction.CancelAction();
                    }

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
    }
}
