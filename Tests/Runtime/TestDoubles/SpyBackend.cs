// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Ukai.Backends;
using Ukai.Datastore;

namespace Ukai.TestDoubles
{
    /// <summary>
    /// <see cref="IBackend"/> test double that records every call and lets a test
    /// configure return values, exceptions, and an optional gate to hold a call open
    /// (used to verify "communication in progress" UI state).
    /// </summary>
    public sealed class SpyBackend : IBackend
    {
        public bool WasUploadCaptureDataAsyncCalled { get; private set; }
        public string? UploadedMetadataRawYaml { get; private set; }
        public string? UploadedCaptureRawYaml { get; private set; }
        public UniTaskCompletionSource? UploadGate { get; set; }
        public Exception? UploadCaptureDataAsyncException { get; set; }

        // Every call is recorded (not just the last one) because DownloadDialog downloads all
        // checked rows in one click; multi-download tests assert the full call sequence. The
        // destination directory is not recorded here (the backend transport no longer sees it) --
        // tests assert it via the files CaptureDataTransfer writes to disk instead.
        public List<Metadata> DownloadCalls { get; } = new();
        public string FetchCaptureRawYamlResult { get; set; } = string.Empty;
        public string FetchMetadataRawYamlResult { get; set; } = string.Empty;
        public UniTaskCompletionSource? DownloadGate { get; set; }
        public Exception? FetchCaptureDataAsyncException { get; set; }

        public bool WasSearchAsyncCalled { get; private set; }
        public SearchQuery? CapturedSearchQuery { get; private set; }
        public IReadOnlyList<Metadata> SearchResult { get; set; } = Array.Empty<Metadata>();
        public UniTaskCompletionSource? SearchGate { get; set; }
        public Exception? SearchAsyncException { get; set; }

        public bool WasFetchTagCandidatesAsyncCalled { get; private set; }

        // A plain call count, not just WasFetchTagCandidatesAsyncCalled, is needed by
        // TagCandidateCacheTest's "fetches only once across multiple GetAsync calls" cases.
        public int FetchTagCandidatesAsyncCallCount { get; private set; }
        public IReadOnlyList<string> TagCandidatesResult { get; set; } = Array.Empty<string>();
        public Exception? FetchTagCandidatesAsyncException { get; set; }
        public UniTaskCompletionSource? FetchTagCandidatesGate { get; set; }

        public bool WasRegisterTagCandidatesAsyncCalled { get; private set; }
        public IReadOnlyList<string>? RegisteredTagCandidates { get; private set; }
        public Exception? RegisterTagCandidatesAsyncException { get; set; }

        public bool WasDeleteAsyncCalled { get; private set; }
        public Exception? DeleteAsyncException { get; set; }

        public bool WasFetchDeviceNameMapAsyncCalled { get; private set; }

        // A plain call count, not just WasFetchDeviceNameMapAsyncCalled, is needed by
        // DeviceNameMapCacheTest's "fetches only once across multiple GetAsync calls" cases.
        public int FetchDeviceNameMapAsyncCallCount { get; private set; }

        public IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)> DeviceNameMapResult { get; set; } =
            Array.Empty<(string, string)>();

        public Exception? FetchDeviceNameMapAsyncException { get; set; }
        public UniTaskCompletionSource? FetchDeviceNameMapGate { get; set; }

        public bool WasRegisterDeviceNameAsyncCalled { get; private set; }
        public string? RegisteredDeviceName { get; private set; }
        public UniTaskCompletionSource? RegisterDeviceNameGate { get; set; }
        public Exception? RegisterDeviceNameAsyncException { get; set; }

        public async UniTask UploadCaptureDataAsync(Metadata metadata, string metadataRawYaml,
            string? captureRawYaml, CancellationToken cancellationToken = default)
        {
            WasUploadCaptureDataAsyncCalled = true;
            UploadedMetadataRawYaml = metadataRawYaml;
            UploadedCaptureRawYaml = captureRawYaml;

            if (UploadGate != null)
            {
                await UploadGate.Task;
            }

            if (UploadCaptureDataAsyncException != null)
            {
                throw UploadCaptureDataAsyncException;
            }
        }

        public async UniTask<(string CaptureRawYaml, string MetadataRawYaml)> FetchCaptureDataAsync(
            Metadata metadata, CancellationToken cancellationToken = default)
        {
            // Recorded before the gate: an in-progress (gated) download must still be observable as
            // "started", so tests can distinguish it from items never dispatched at all.
            DownloadCalls.Add(metadata);

            if (DownloadGate != null)
            {
                await DownloadGate.Task;
            }

            if (FetchCaptureDataAsyncException != null)
            {
                throw FetchCaptureDataAsyncException;
            }

            return (FetchCaptureRawYamlResult, FetchMetadataRawYamlResult);
        }

        public async UniTask<IReadOnlyList<Metadata>> SearchAsync(SearchQuery query,
            CancellationToken cancellationToken = default)
        {
            WasSearchAsyncCalled = true;
            CapturedSearchQuery = query;

            if (SearchGate != null)
            {
                await SearchGate.Task;
            }

            if (SearchAsyncException != null)
            {
                throw SearchAsyncException;
            }

            return SearchResult;
        }

        public async UniTask<IReadOnlyList<string>> FetchTagCandidatesAsync(
            CancellationToken cancellationToken = default)
        {
            WasFetchTagCandidatesAsyncCalled = true;
            FetchTagCandidatesAsyncCallCount++;

            if (FetchTagCandidatesGate != null)
            {
                await FetchTagCandidatesGate.Task;
            }

            if (FetchTagCandidatesAsyncException != null)
            {
                throw FetchTagCandidatesAsyncException;
            }

            return TagCandidatesResult;
        }

        public UniTask RegisterTagCandidatesAsync(IReadOnlyList<string> tags,
            CancellationToken cancellationToken = default)
        {
            WasRegisterTagCandidatesAsyncCalled = true;
            RegisteredTagCandidates = tags;

            if (RegisterTagCandidatesAsyncException != null)
            {
                throw RegisterTagCandidatesAsyncException;
            }

            return UniTask.CompletedTask;
        }

        public UniTask DeleteAsync(Metadata metadata, CancellationToken cancellationToken = default)
        {
            WasDeleteAsyncCalled = true;

            if (DeleteAsyncException != null)
            {
                throw DeleteAsyncException;
            }

            return UniTask.CompletedTask;
        }

        public async UniTask<IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)>>
            FetchDeviceNameMapAsync(CancellationToken cancellationToken = default)
        {
            WasFetchDeviceNameMapAsyncCalled = true;
            FetchDeviceNameMapAsyncCallCount++;

            if (FetchDeviceNameMapGate != null)
            {
                await FetchDeviceNameMapGate.Task;
            }

            if (FetchDeviceNameMapAsyncException != null)
            {
                throw FetchDeviceNameMapAsyncException;
            }

            return DeviceNameMapResult;
        }

        public async UniTask RegisterDeviceNameAsync(string deviceName, CancellationToken cancellationToken = default)
        {
            WasRegisterDeviceNameAsyncCalled = true;
            RegisteredDeviceName = deviceName;

            if (RegisterDeviceNameGate != null)
            {
                await RegisterDeviceNameGate.Task;
            }

            if (RegisterDeviceNameAsyncException != null)
            {
                throw RegisterDeviceNameAsyncException;
            }
        }
    }
}
