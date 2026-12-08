namespace GrokImagine
{
    public static class GrokImageAspectRatios
    {
        public const string Auto = "auto";

        public static readonly string[] All =
        {
            Auto,
            "1:1",
            "3:4",
            "4:3",
            "9:16",
            "16:9",
            "2:3",
            "3:2",
            "9:19.5",
            "19.5:9",
            "9:20",
            "20:9",
            "1:2",
            "2:1",
            "21:9",
            "5:2",
        };

        public static bool IsKnown(string ratio)
        {
            if (string.IsNullOrEmpty(ratio))
            {
                return false;
            }

            foreach (var candidate in All)
            {
                if (candidate == ratio)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
