using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace GrokImagine
{
    static class AssetTypeStore
    {
        public const string Folder = "Assets/Editor/GrokImagine/AssetTypes";

        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        public static AssetTypeDefinition[] LoadAll()
        {
            var absolute = GrokImagineProject.Absolute(Folder);
            if (!Directory.Exists(absolute))
            {
                return Array.Empty<AssetTypeDefinition>();
            }

            var files = Directory.GetFiles(absolute, "*.json");
            var results = new AssetTypeDefinition[files.Length];
            var count = 0;
            foreach (var file in files)
            {
                AssetTypeDefinition definition;
                try
                {
                    definition = JsonUtility.FromJson<AssetTypeDefinition>(File.ReadAllText(file));
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("Could not read asset type " + file + ": " + exception.Message);
                    continue;
                }

                if (definition == null)
                {
                    continue;
                }

                if (string.IsNullOrEmpty(definition.id))
                {
                    definition.id = Path.GetFileNameWithoutExtension(file);
                }

                definition.Normalize();
                results[count] = definition;
                count++;
            }

            if (count != results.Length)
            {
                Array.Resize(ref results, count);
            }

            Array.Sort(results, (left, right) => string.Compare(
                left.name,
                right.name,
                StringComparison.OrdinalIgnoreCase));
            return results;
        }

        public static void Save(AssetTypeDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            definition.Normalize();
            GrokImagineProject.EnsureAssetFolder(Folder);
            var assetPath = Folder + "/" + definition.id + ".json";
            File.WriteAllText(
                GrokImagineProject.Absolute(assetPath),
                JsonUtility.ToJson(definition, true),
                Utf8);
            AssetDatabase.ImportAsset(assetPath);
        }

        public static void Delete(AssetTypeDefinition definition)
        {
            if (definition == null || string.IsNullOrEmpty(definition.id))
            {
                return;
            }

            var assetPath = Folder + "/" + definition.id + ".json";
            if (!AssetDatabase.DeleteAsset(assetPath))
            {
                var absolute = GrokImagineProject.Absolute(assetPath);
                if (File.Exists(absolute))
                {
                    File.Delete(absolute);
                }

                var meta = absolute + ".meta";
                if (File.Exists(meta))
                {
                    File.Delete(meta);
                }
            }
        }
    }
}
