// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using NUnit.Framework;
using Ukai.Datastore;
using Ukai.ReplayableActions;
using Ukai.TestDoubles;

namespace Ukai.Internals
{
    [TestFixture]
    public class BackendRulesTest
    {
        private const string OwnDeviceUniqueIdentifier = "own-device-id";

        private static Metadata CreateMetadata(string? deviceUniqueIdentifier, bool uploaded = false)
        {
            return new Metadata
            {
                Uploaded = uploaded,
                CaptureConditions = new InitializeAction { DeviceUniqueIdentifier = deviceUniqueIdentifier! },
            };
        }

        // --- IsCapturedByOtherDevice ---

        [Test]
        public void IsCapturedByOtherDevice_OwnDevice_ReturnsFalse()
        {
            var metadata = CreateMetadata(OwnDeviceUniqueIdentifier);

            Assert.That(BackendRules.IsCapturedByOtherDevice(metadata, OwnDeviceUniqueIdentifier), Is.False);
        }

        [Test]
        public void IsCapturedByOtherDevice_OtherDevice_ReturnsTrue()
        {
            var metadata = CreateMetadata("other-device-id");

            Assert.That(BackendRules.IsCapturedByOtherDevice(metadata, OwnDeviceUniqueIdentifier), Is.True);
        }

        [TestCase(null)]
        [TestCase("")]
        public void IsCapturedByOtherDevice_MissingDeviceIdentifier_ReturnsTrue(string? deviceUniqueIdentifier)
        {
            var metadata = CreateMetadata(deviceUniqueIdentifier);

            Assert.That(BackendRules.IsCapturedByOtherDevice(metadata, OwnDeviceUniqueIdentifier), Is.True);
        }

        // --- ShouldDeleteFromBackend ---

        [Test]
        public void ShouldDeleteFromBackend_BackendSetUploadedOwnDevice_ReturnsTrue()
        {
            var backend = new SpyBackend();
            var metadata = CreateMetadata(OwnDeviceUniqueIdentifier, uploaded: true);

            Assert.That(BackendRules.ShouldDeleteFromBackend(backend, metadata, OwnDeviceUniqueIdentifier), Is.True);
        }

        [Test]
        public void ShouldDeleteFromBackend_BackendNull_ReturnsFalse()
        {
            var metadata = CreateMetadata(OwnDeviceUniqueIdentifier, uploaded: true);

            Assert.That(BackendRules.ShouldDeleteFromBackend(null, metadata, OwnDeviceUniqueIdentifier), Is.False);
        }

        [Test]
        public void ShouldDeleteFromBackend_NotUploaded_ReturnsFalse()
        {
            var backend = new SpyBackend();
            var metadata = CreateMetadata(OwnDeviceUniqueIdentifier, uploaded: false);

            Assert.That(BackendRules.ShouldDeleteFromBackend(backend, metadata, OwnDeviceUniqueIdentifier), Is.False);
        }

        [Test]
        public void ShouldDeleteFromBackend_OtherDevice_ReturnsFalse()
        {
            var backend = new SpyBackend();
            var metadata = CreateMetadata("other-device-id", uploaded: true);

            Assert.That(BackendRules.ShouldDeleteFromBackend(backend, metadata, OwnDeviceUniqueIdentifier), Is.False);
        }
    }
}
