using NUnit.Framework;

namespace GrokImagine.Tests
{
    public sealed class GrokImageRequestTests
    {
        [Test]
        public void BuildMatchesTheImagineRequestShape()
        {
            var json = GrokImageRequest.Build("A \"quoted\"\nprompt", 4, "16:9");

            Assert.That(json, Does.Contain("\"model\":\"grok-imagine-image-2.0\""));
            Assert.That(json, Does.Contain("\"prompt\":\"A \\\"quoted\\\"\\nprompt\""));
            Assert.That(json, Does.Contain("\"n\":4"));
            Assert.That(json, Does.Contain("\"aspect_ratio\":\"16:9\""));
            Assert.That(json, Does.Contain("\"response_format\":\"b64_json\""));
            Assert.That(json, Does.Not.Contain("grok_token"));
        }

        [Test]
        public void BuildClampsImageCountToTheApiRange()
        {
            Assert.That(GrokImageRequest.Build("x", 0, "auto"), Does.Contain("\"n\":1"));
            Assert.That(GrokImageRequest.Build("x", 40, "auto"), Does.Contain("\"n\":10"));
        }
    }
}
