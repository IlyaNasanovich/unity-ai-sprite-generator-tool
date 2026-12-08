using NUnit.Framework;
using UnityEngine;

namespace GrokImagine.Tests
{
    public sealed class BackgroundMaskTests
    {
        [Test]
        public void NormalizedInputUsesImageNetStatistics()
        {
            var pixels = new[] { new Color32(255, 0, 0, 255) };

            var data = BackgroundMask.BuildNormalizedInput(pixels, 1, 1, 1);

            Assert.That(data[0], Is.EqualTo((1f - 0.485f) / 0.229f).Within(0.0001f));
            Assert.That(data[1], Is.EqualTo((0f - 0.456f) / 0.224f).Within(0.0001f));
            Assert.That(data[2], Is.EqualTo((0f - 0.406f) / 0.225f).Within(0.0001f));
        }

        [Test]
        public void SameSizeResizeKeepsTheSourcePixel()
        {
            var pixels = new[]
            {
                new Color32(10, 20, 30, 255),
                new Color32(40, 50, 60, 255),
                new Color32(70, 80, 90, 255),
                new Color32(100, 110, 120, 255),
            };

            var data = BackgroundMask.BuildNormalizedInput(pixels, 2, 2, 2);

            Assert.That(data[0], Is.EqualTo((10f / 255f - 0.485f) / 0.229f).Within(0.0001f));
            Assert.That(data[3], Is.EqualTo((100f / 255f - 0.485f) / 0.229f).Within(0.0001f));
        }

        [Test]
        public void ProbabilitiesStayUnchangedAndLogitsPassThroughSigmoid()
        {
            var probabilities = BackgroundMask.PrepareMask(new[] { 0f, 0.25f, 1f });
            var logits = BackgroundMask.PrepareMask(new[] { -4f, 0f, 4f });

            Assert.That(probabilities, Is.EqualTo(new[] { 0f, 0.25f, 1f }));
            Assert.That(logits[1], Is.EqualTo(0.5f).Within(0.0001f));
            Assert.That(logits[0], Is.LessThan(0.5f));
            Assert.That(logits[2], Is.GreaterThan(0.5f));
        }

        [Test]
        public void MaskResizesWithBilinearAndBecomesTheAlphaChannel()
        {
            var bottomUp = new[]
            {
                new Color32(1, 2, 3, 255),
                new Color32(4, 5, 6, 255),
            };
            var mask = new[] { 1f, 0f };

            var result = BackgroundMask.ApplyAlpha(bottomUp, 1, 2, mask, 1, 2);

            Assert.That(result[0].r, Is.EqualTo(1));
            Assert.That(result[0].a, Is.EqualTo(0));
            Assert.That(result[1].r, Is.EqualTo(4));
            Assert.That(result[1].a, Is.EqualTo(255));
        }

        [Test]
        public void UniformMaskScalesToTheOriginalSize()
        {
            var bottomUp = new[]
            {
                new Color32(9, 9, 9, 255),
                new Color32(8, 8, 8, 255),
                new Color32(7, 7, 7, 255),
                new Color32(6, 6, 6, 255),
            };

            var result = BackgroundMask.ApplyAlpha(bottomUp, 2, 2, new[] { 0.5f }, 1, 1);

            Assert.That(result[0].a, Is.EqualTo(128));
            Assert.That(result[3].a, Is.EqualTo(128));
            Assert.That(result[3].r, Is.EqualTo(6));
        }
    }
}
