using System.Globalization;

namespace GrokImagine
{
    public static class GrokImageRequest
    {
        public const string Endpoint = "https://api.x.ai/v1/images/generations";
        public const string Model = "grok-imagine-image-2.0";
        public const string ResponseFormat = "b64_json";
        public const int MinCount = 1;
        public const int MaxCount = 10;
        public const int DefaultCount = 4;

        public static int ClampCount(int count)
        {
            if (count < MinCount)
            {
                return MinCount;
            }

            if (count > MaxCount)
            {
                return MaxCount;
            }

            return count;
        }

        public static string Build(string prompt, int count, string aspectRatio)
        {
            var images = ClampCount(count);
            var ratio = string.IsNullOrWhiteSpace(aspectRatio) ? GrokImageAspectRatios.Auto : aspectRatio.Trim();
            return "{"
                + "\"model\":" + JsonText.String(Model)
                + ",\"prompt\":" + JsonText.String(prompt ?? "")
                + ",\"n\":" + images.ToString(CultureInfo.InvariantCulture)
                + ",\"aspect_ratio\":" + JsonText.String(ratio)
                + ",\"response_format\":" + JsonText.String(ResponseFormat)
                + "}";
        }
    }
}
