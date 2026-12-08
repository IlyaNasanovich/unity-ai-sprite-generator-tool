using System.IO;
using NUnit.Framework;

namespace GrokImagine.Tests
{
    public sealed class ImageSaveNamesTests
    {
        [Test]
        public void EmptyFolderStartsAtOneEvenWhenThePreviewIsLater()
        {
            Assert.That(ImageSaveNames.NextIndex(new string[0], "Card"), Is.EqualTo(1));
            Assert.That(ImageSaveNames.FileName("Card", 1), Is.EqualTo("Card_1.jpeg"));
        }

        [Test]
        public void ContinuesPastSavedFilesAndIgnoresOtherNames()
        {
            var existing = new[]
            {
                "Card_1.jpeg",
                "Card_2.JPEG",
                Path.Combine("folder", "Card_3.jpg"),
                "Card_4.png",
                "Other_1.jpeg",
            };

            Assert.That(ImageSaveNames.NextIndex(existing, "Card"), Is.EqualTo(4));
        }

        [Test]
        public void PngIndexIgnoresJpegAndUsesTheLowestFreePng()
        {
            var existing = new[] { "Card_1.jpeg", "Card_1.png", "Card_3.png" };

            Assert.That(ImageSaveNames.NextIndex(existing, "Card", "png"), Is.EqualTo(2));
            Assert.That(ImageSaveNames.FileName("Card", 2, "png"), Is.EqualTo("Card_2.png"));
        }

        [Test]
        public void UsesTheLowestNumberTheFolderDoesNotContain()
        {
            var existing = new[] { "Hero_3.jpeg", "Hero_4.jpeg" };

            Assert.That(ImageSaveNames.NextIndex(existing, "Hero"), Is.EqualTo(1));
        }

        [Test]
        public void SanitizeReplacesInvalidCharactersAndRejectsBlankNames()
        {
            Assert.That(ImageSaveNames.Sanitize(" Hero/Card "), Is.EqualTo("Hero_Card"));
            Assert.That(ImageSaveNames.Sanitize("   "), Is.EqualTo(""));
            Assert.That(ImageSaveNames.Sanitize(".."), Is.EqualTo(""));
        }
    }
}
