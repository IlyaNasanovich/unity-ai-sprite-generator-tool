using NUnit.Framework;

namespace GrokImagine.Tests
{
    public sealed class GrokImageResponseTests
    {
        [Test]
        public void ReadsEachBase64Image()
        {
            const string json = "{\"data\":[{\"b64_json\":\"aGVsbG8=\",\"revised_prompt\":\"x\"},{\"b64_json\":\"d29ybGQ=\"}]}";

            var images = GrokImageResponse.ReadBase64Images(json);

            Assert.That(images, Is.EqualTo(new[] { "aGVsbG8=", "d29ybGQ=" }));
        }

        [Test]
        public void ReadsAnObjectErrorMessageWithEscapes()
        {
            const string json = "{\"error\":{\"message\":\"Say \\\"hi\\\"\",\"code\":\"invalid\"}}";

            Assert.That(GrokImageResponse.ReadErrorMessage(json), Is.EqualTo("Say \"hi\""));
        }

        [Test]
        public void ReadsAStringErrorWhenThereIsNoMessage()
        {
            const string json = "{\"error\":\"Incorrect API key\"}";

            Assert.That(GrokImageResponse.ReadErrorMessage(json), Is.EqualTo("Incorrect API key"));
        }

        [Test]
        public void ReadsHttpImageUrlsOnly()
        {
            const string json = "{\"data\":[{\"url\":\"https://cdn.example/a.jpeg\"},{\"url\":\"file:///tmp/a.jpeg\"}]}";

            var urls = GrokImageResponse.ReadImageUrls(json);

            Assert.That(urls, Is.EqualTo(new[] { "https://cdn.example/a.jpeg" }));
        }
    }
}
