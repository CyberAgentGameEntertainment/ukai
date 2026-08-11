// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using NUnit.Framework;
using TestHelper.Attributes;
using UnityEngine;

namespace Ukai.UI
{
    [TestFixture]
    public class UkaiCanvasTest
    {
        [SetUp]
        public void SetUp()
        {
            UkaiCanvas.DisposeInstance();
        }

        [TearDown]
        public void TearDown()
        {
            UkaiCanvas.DisposeInstance();
        }

        [Test]
        [CreateScene(camera: true, unloadOthers: true)]
        [GameViewResolution(GameViewResolution.WQVGA)]
        [Category("IgnoreCI")]
        public void GetInstance_FreshInstance_CanvasScaleFactorIsDerivedFromScreenHeight()
        {
            var canvas = UkaiCanvas.GetInstance(0).CanvasRoot!.GetComponent<Canvas>();

            Assert.That(canvas.scaleFactor, Is.EqualTo(Screen.height / 480f));
        }
    }
}
