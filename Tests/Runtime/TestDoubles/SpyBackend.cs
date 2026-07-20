// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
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
        public bool WasUploadAsyncCalled { get; private set; }
        public Metadata? UploadedMetadata { get; private set; }
        public string? UploadedYamlFilePath { get; private set; }
        public Exception? UploadAsyncException { get; set; }
        public UniTaskCompletionSource? UploadGate { get; set; }

        public bool WasSearchAsyncCalled { get; private set; }
        public string? SearchedQuery { get; private set; }
        public string? SearchedDeviceUniqueIdentifier { get; private set; }
        public IReadOnlyList<Metadata> SearchResult { get; set; } = Array.Empty<Metadata>();
        public UniTaskCompletionSource? SearchGate { get; set; }

        public bool WasDownloadAsyncCalled { get; private set; }
        public Metadata? DownloadedMetadata { get; private set; }
        public string? DownloadDestinationDirectory { get; private set; }
        public UniTaskCompletionSource? DownloadGate { get; set; }

        public bool WasDeleteAsyncCalled { get; private set; }
        public Metadata? DeletedMetadata { get; private set; }
        public Exception? DeleteAsyncException { get; set; }

        public bool WasFetchDeviceNameMapAsyncCalled { get; private set; }
        public IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)> DeviceNameMapResult { get; set; } =
            Array.Empty<(string, string)>();
        public Exception? FetchDeviceNameMapAsyncException { get; set; }

        public bool WasRegisterDeviceNameAsyncCalled { get; private set; }
        public string? RegisteredDeviceName { get; private set; }
        public Exception? RegisterDeviceNameAsyncException { get; set; }
        public UniTaskCompletionSource? RegisterDeviceNameGate { get; set; }

        public async UniTask UploadAsync(Metadata metadata, string? yamlFilePath = null,
            CancellationToken cancellationToken = default)
        {
            WasUploadAsyncCalled = true;
            UploadedMetadata = metadata;
            UploadedYamlFilePath = yamlFilePath;

            if (UploadGate != null)
            {
                await UploadGate.Task;
            }

            if (UploadAsyncException != null)
            {
                throw UploadAsyncException;
            }
        }

        public async UniTask<IReadOnlyList<Metadata>> SearchAsync(string query, string? deviceUniqueIdentifier = null,
            CancellationToken cancellationToken = default)
        {
            WasSearchAsyncCalled = true;
            SearchedQuery = query;
            SearchedDeviceUniqueIdentifier = deviceUniqueIdentifier;

            if (SearchGate != null)
            {
                await SearchGate.Task;
            }

            return SearchResult;
        }

        public async UniTask DownloadAsync(Metadata metadata, string destinationDirectory,
            CancellationToken cancellationToken = default)
        {
            WasDownloadAsyncCalled = true;
            DownloadedMetadata = metadata;
            DownloadDestinationDirectory = destinationDirectory;

            if (DownloadGate != null)
            {
                await DownloadGate.Task;
            }
        }

        public UniTask DeleteAsync(Metadata metadata, CancellationToken cancellationToken = default)
        {
            WasDeleteAsyncCalled = true;
            DeletedMetadata = metadata;

            if (DeleteAsyncException != null)
            {
                throw DeleteAsyncException;
            }

            return UniTask.CompletedTask;
        }

        public UniTask<IReadOnlyList<(string DeviceUniqueIdentifier, string DeviceName)>> FetchDeviceNameMapAsync(
            CancellationToken cancellationToken = default)
        {
            WasFetchDeviceNameMapAsyncCalled = true;

            if (FetchDeviceNameMapAsyncException != null)
            {
                throw FetchDeviceNameMapAsyncException;
            }

            return UniTask.FromResult(DeviceNameMapResult);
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
