using System.IO;
using NUnit.Framework;

namespace GrokImagine.Tests
{
    public sealed class GrokImaginePathsTests
    {
        [Test]
        public void AcceptsAssetsFoldersAndRejectsPathsOutsideTheProject()
        {
            Assert.That(GrokImaginePaths.IsProjectFolder("Assets"), Is.True);
            Assert.That(GrokImaginePaths.IsProjectFolder("Assets/GrokImagine/Generated"), Is.True);
            Assert.That(GrokImaginePaths.IsProjectFolder("Assets/../Secrets"), Is.False);
            Assert.That(GrokImaginePaths.IsProjectFolder("Packages/com.stackjack.grok-imagine"), Is.False);
            Assert.That(GrokImaginePaths.IsEditorOnlyFolder("Assets/Editor/GrokImagine"), Is.True);
            Assert.That(GrokImaginePaths.IsEditorOnlyFolder("Assets/Editorial/Cards"), Is.False);
        }

        [Test]
        public void ConvertsAnAbsoluteFolderInsideAssets()
        {
            var root = Path.Combine(Path.GetTempPath(), "grok-imagine-paths");
            var assets = Path.Combine(root, "Assets");
            var selected = Path.Combine(assets, "Art", "Cards");

            var converted = GrokImaginePaths.TryFromAbsolute(assets, selected, out var assetPath);

            Assert.That(converted, Is.True);
            Assert.That(assetPath, Is.EqualTo("Assets/Art/Cards"));
        }

        [Test]
        public void RejectsASiblingFolderWhoseNameStartsWithAssets()
        {
            var root = Path.Combine(Path.GetTempPath(), "grok-imagine-paths");
            var assets = Path.Combine(root, "Assets");
            var selected = Path.Combine(root, "AssetsBackup", "secret");

            Assert.That(GrokImaginePaths.TryFromAbsolute(assets, selected, out _), Is.False);
        }
    }
}
