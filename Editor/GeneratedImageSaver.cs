using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GrokImagine
{
    static class GeneratedImageSaver
    {
        public static string Save(string outputFolder, string assetName, byte[] imageBytes, bool transparent = false)
        {
            if (imageBytes == null || imageBytes.Length == 0)
            {
                throw new InvalidDataException("The generated image is empty.");
            }

            if (transparent && !IsPng(imageBytes))
            {
                throw new InvalidDataException("A transparent image must be PNG data.");
            }

            if (!GrokImaginePaths.IsProjectFolder(outputFolder))
            {
                throw new InvalidOperationException("Choose a save folder inside Assets.");
            }

            var safeName = ImageSaveNames.Sanitize(assetName);
            if (string.IsNullOrEmpty(safeName))
            {
                throw new InvalidOperationException("Enter an asset name before saving.");
            }

            var extension = transparent ? "png" : "jpeg";

            var folder = outputFolder.Replace('\\', '/').Trim();
            if (folder.Length > "Assets".Length)
            {
                folder = folder.TrimEnd('/');
            }

            GrokImagineProject.EnsureAssetFolder(folder);
            var absoluteFolder = GrokImagineProject.Absolute(folder);
            var existing = Directory.GetFiles(absoluteFolder);
            var index = ImageSaveNames.NextIndex(existing, safeName, extension);
            string fileName = null;
            string absoluteFile = null;
            while (index < 100000)
            {
                fileName = ImageSaveNames.FileName(safeName, index, extension);
                absoluteFile = Path.Combine(absoluteFolder, fileName);
                if (!File.Exists(absoluteFile))
                {
                    break;
                }

                index++;
            }

            File.WriteAllBytes(absoluteFile, transparent ? imageBytes : ToJpeg(imageBytes));
            var assetPath = folder + "/" + fileName;
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            if (transparent)
            {
                KeepTransparency(assetPath);
            }

            var asset = AssetDatabase.LoadMainAssetAtPath(assetPath);
            if (asset == null)
            {
                throw new InvalidOperationException("Unity did not import " + assetPath + ".");
            }

            var labels = new List<string>(AssetDatabase.GetLabels(asset));
            if (!labels.Contains(GrokImagineLabels.AiGenerated))
            {
                labels.Add(GrokImagineLabels.AiGenerated);
            }

            AssetDatabase.SetLabels(asset, labels.ToArray());
            EditorGUIUtility.PingObject(asset);
            return assetPath;
        }

        static void KeepTransparency(string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }

        static bool IsPng(byte[] bytes)
        {
            return bytes.Length >= 8
                && bytes[0] == 0x89
                && bytes[1] == 0x50
                && bytes[2] == 0x4E
                && bytes[3] == 0x47;
        }

        static byte[] ToJpeg(byte[] bytes)
        {
            if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            {
                return bytes;
            }

            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!texture.LoadImage(bytes))
                {
                    throw new InvalidDataException("The generated image could not be decoded.");
                }

                return texture.EncodeToJPG(95);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }
    }
}
