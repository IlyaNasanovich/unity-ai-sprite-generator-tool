using System;
using System.Collections.Generic;

namespace GrokImagine
{
    [Serializable]
    public sealed class PromptField
    {
        public string key = "";
        public string value = "";
    }

    [Serializable]
    public sealed class AssetTypeDefinition
    {
        public const string DefaultOutputFolder = "Assets/GrokImagine/Generated";

        public string id = "";
        public string name = "New asset type";
        public int imageCount = GrokImageRequest.DefaultCount;
        public string aspectRatio = GrokImageAspectRatios.Auto;
        public string outputFolder = DefaultOutputFolder;
        public string systemPrompt = "";
        public List<PromptField> fields = new List<PromptField>();

        public static AssetTypeDefinition CreateNew()
        {
            return new AssetTypeDefinition
            {
                id = Guid.NewGuid().ToString("N"),
            };
        }

        public void Normalize()
        {
            if (string.IsNullOrEmpty(id))
            {
                id = Guid.NewGuid().ToString("N");
            }

            name = (name ?? "").Trim();
            if (imageCount < GrokImageRequest.MinCount)
            {
                imageCount = GrokImageRequest.DefaultCount;
            }

            imageCount = GrokImageRequest.ClampCount(imageCount);
            aspectRatio = (aspectRatio ?? "").Trim();
            if (aspectRatio.Length == 0)
            {
                aspectRatio = GrokImageAspectRatios.Auto;
            }

            outputFolder = (outputFolder ?? "").Replace('\\', '/').Trim();
            if (outputFolder.Length > "Assets".Length)
            {
                outputFolder = outputFolder.TrimEnd('/');
            }

            if (outputFolder.Length == 0)
            {
                outputFolder = DefaultOutputFolder;
            }

            systemPrompt = systemPrompt ?? "";
            fields = PromptTemplate.Sync(systemPrompt, fields);
        }
    }
}
