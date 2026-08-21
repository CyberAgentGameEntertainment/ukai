// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using Ukai.Backends;
using Ukai.Datastore;

namespace Ukai.Internals
{
    /// <summary>
    /// Pure judgment rules shared by the backend-integration UI (device-ownership check, deletion policy).
    /// </summary>
    internal static class BackendRules
    {
        /// <summary>
        /// True if <paramref name="metadata"/> was captured on a device other than <paramref name="ownDeviceUniqueIdentifier"/>.
        /// Missing/empty identifiers (legacy schema) are treated as other-device (fail safe).
        /// </summary>
        internal static bool IsCapturedByOtherDevice(Metadata metadata, string ownDeviceUniqueIdentifier)
        {
            var deviceUniqueIdentifier = metadata.CaptureConditions.DeviceUniqueIdentifier;
            return string.IsNullOrEmpty(deviceUniqueIdentifier) || deviceUniqueIdentifier != ownDeviceUniqueIdentifier;
        }

        /// <summary>
        /// True if <paramref name="metadata"/> should also be deleted from <paramref name="backend"/> when deleted locally.
        /// </summary>
        internal static bool ShouldDeleteFromBackend(IBackend? backend, Metadata metadata,
            string ownDeviceUniqueIdentifier) =>
            backend != null && metadata.Uploaded && !IsCapturedByOtherDevice(metadata, ownDeviceUniqueIdentifier);
    }
}
