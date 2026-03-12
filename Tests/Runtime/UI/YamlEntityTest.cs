using System.IO;
using NUnit.Framework;
using TestHelper.RuntimeInternals;

namespace Ukai.UI
{
    [TestFixture]
    public class YamlEntityTest
    {
        private string _metaFilePath;

        [SetUp]
        public void SetUp()
        {
            _metaFilePath = PathHelper.CreateTemporaryFilePath("yaml");
            File.WriteAllText(_metaFilePath, @"!Metadata
captureConditions: !InitializeAction
  schemaVersion: 5
  captureDateTime: 2025-11-20T19:31:43.0913240+09:00
  deviceUniqueIdentifier: DAE711DC-2998-5A3D-B203-5EF55B4634FA
  deviceName: CA-20027163
  deviceModel: Mac14,6
  operatingSystem: Mac OS X 15.4.1
  screenWidth: 800
  screenHeight: 480
  applicationVersion: 0.1.0
  unityVersion: 6000.0.35f1
  activeSceneName: Playground
  timeoutSeconds: 1
  frameCount: 1291
  unscaledTime: 5.691014
  screenshot: 
actionCount: 4126
lastActiveSceneName: Playground
duration: 7.105438
title: 'This is title'
description: 'This is description'
expected: 'This is expected'
runAsAutomatedTest: true
");
        }

        [Test]
        public void Constructor_ExistMeta_BuildDisplayName()
        {
            var sut = new YamlEntity("dummy.yaml", _metaFilePath, new ReplayConfig());
            Assert.That(sut.DisplayName, Is.EqualTo("This is title (4,126 actions)"));
        }

        [Test]
        public void Constructor_NotExistMeta_BuildDisplayName()
        {
            var sut = new YamlEntity("dummy.yaml", "dummy.meta", new ReplayConfig());
            Assert.That(sut.DisplayName, Is.EqualTo("dummy"));
        }
    }
}
