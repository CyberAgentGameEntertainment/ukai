// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using NUnit.Framework;
using UnityEngine;

namespace Ukai.ReplayableActions.Objects
{
    [TestFixture]
    public class ReplayableObjectTest
    {
        [Test]
        public void Constructor_SetNameAndPath()
        {
            var gameObject = new GameObject("New GameObject");
            var parentObject = new GameObject("Parent");
            gameObject.transform.SetParent(parentObject.transform);

            var sut = new ReplayableObject(gameObject);

            Assert.That(sut.Name, Is.EqualTo("New GameObject"));
            Assert.That(sut.Path, Is.EqualTo("/Parent/New GameObject"));
        }
    }
}
