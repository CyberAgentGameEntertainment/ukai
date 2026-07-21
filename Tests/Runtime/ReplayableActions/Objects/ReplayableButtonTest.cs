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
    public class ReplayableButtonTest
    {
        [Test]
        public void Constructor_SetNameAndPath()
        {
            var button = new GameObject("New Button").AddComponent<Button>();
            var parentObject = new GameObject("Parent");
            button.transform.SetParent(parentObject.transform);

            var sut = new ReplayableButton(button);

            Assert.That(sut.Name, Is.EqualTo("New Button"));
            Assert.That(sut.Path, Is.EqualTo("/Parent/New Button"));
        }

        [Test]
        public void Constructor_WithText_SetText()
        {
            var button = new GameObject().AddComponent<Button>();
            var text = new GameObject().AddComponent<Text>();
            text.transform.SetParent(button.transform);
            text.text = "Button Text (legacy)";

            var sut = new ReplayableButton(button);

            Assert.That(sut.Text, Is.EqualTo("Button Text (legacy)"));
            Assert.That(sut.Texture, Is.Null);
        }

        [Test]
        public void Constructor_WithTmpText_SetText()
        {
            var button = new GameObject().AddComponent<Button>();
            var text = new GameObject().AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(button.transform);
            text.text = "Button Text (TMP)";

            var sut = new ReplayableButton(button);

            Assert.That(sut.Text, Is.EqualTo("Button Text (TMP)"));
            Assert.That(sut.Texture, Is.Null);
        }

        [Test]
        public void Constructor_WithTexture_SetTextureName()
        {
            var button = new GameObject().AddComponent<Button>();
            var image = button.gameObject.AddComponent<Image>();
            image.sprite = Sprite.Create(new Texture2D(4, 4), new Rect(Vector2.zero, new Vector2(4, 4)), Vector2.zero);
            image.sprite.name = "ButtonTexture";

            var sut = new ReplayableButton(button);

            Assert.That(sut.Texture, Is.EqualTo("ButtonTexture"));
            Assert.That(sut.Text, Is.Null);
        }

        [Test]
        public void Constructor_WithTextureNotSetSprite_TextureIsNull()
        {
            var button = new GameObject().AddComponent<Button>();
            var image = button.gameObject.AddComponent<Image>();
            image.sprite = null;

            var sut = new ReplayableButton(button);

            Assert.That(sut.Texture, Is.Null);
            Assert.That(sut.Text, Is.Null);
        }
    }
}
