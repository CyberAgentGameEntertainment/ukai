// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ukai.ReplayableActions.Objects
{
    [TestFixture]
    public class ReplayableToggleTest
    {
        [Test]
        public void Constructor_SetNameAndPath()
        {
            var toggle = new GameObject("New Toggle").AddComponent<Toggle>();
            var parentObject = new GameObject("Parent");
            toggle.transform.SetParent(parentObject.transform);

            var sut = new ReplayableToggle(toggle);

            Assert.That(sut.Name, Is.EqualTo("New Toggle"));
            Assert.That(sut.Path, Is.EqualTo("/Parent/New Toggle"));
        }

        [Test]
        public void Constructor_WithText_SetText()
        {
            var toggle = new GameObject().AddComponent<Toggle>();
            var text = new GameObject().AddComponent<Text>();
            text.transform.SetParent(toggle.transform);
            text.text = "Toggle Text (legacy)";

            var sut = new ReplayableToggle(toggle);

            Assert.That(sut.Text, Is.EqualTo("Toggle Text (legacy)"));
        }

        [Test]
        public void Constructor_WithTmpText_SetText()
        {
            var toggle = new GameObject().AddComponent<Toggle>();
            var text = new GameObject().AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(toggle.transform);
            text.text = "Toggle Text (TMP)";

            var sut = new ReplayableToggle(toggle);

            Assert.That(sut.Text, Is.EqualTo("Toggle Text (TMP)"));
        }
    }
}
