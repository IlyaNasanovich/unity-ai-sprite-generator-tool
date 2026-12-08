using NUnit.Framework;

namespace GrokImagine.Tests
{
    public sealed class AssetTypeDefinitionTests
    {
        [Test]
        public void NormalizeFillsDefaultsAndParsesPromptFields()
        {
            var definition = new AssetTypeDefinition
            {
                id = "card",
                name = " Card ",
                imageCount = 0,
                aspectRatio = "",
                outputFolder = "Assets/Art/Cards/",
                systemPrompt = "A {style} card",
                fields = new System.Collections.Generic.List<PromptField>
                {
                    new PromptField { key = "style", value = "ink" },
                },
            };

            definition.Normalize();

            Assert.That(definition.name, Is.EqualTo("Card"));
            Assert.That(definition.imageCount, Is.EqualTo(4));
            Assert.That(definition.aspectRatio, Is.EqualTo("auto"));
            Assert.That(definition.outputFolder, Is.EqualTo("Assets/Art/Cards"));
            Assert.That(definition.fields.Count, Is.EqualTo(1));
            Assert.That(definition.fields[0].key, Is.EqualTo("style"));
            Assert.That(definition.fields[0].value, Is.EqualTo("ink"));
        }

        [Test]
        public void NormalizeClampsImageCountToTen()
        {
            var definition = new AssetTypeDefinition { imageCount = 99 };

            definition.Normalize();

            Assert.That(definition.imageCount, Is.EqualTo(10));
        }

        [Test]
        public void SavedImagesUseTheAiGeneratedLabel()
        {
            Assert.That(GrokImagineLabels.AiGenerated, Is.EqualTo("AI-generated"));
        }
    }
}
