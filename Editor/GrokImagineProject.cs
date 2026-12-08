using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace GrokImagine
{
    static class GrokImagineProject
    {
        public static string Root
        {
            get { return Directory.GetParent(Application.dataPath).FullName; }
        }

        public static string Absolute(string assetPath)
        {
            return GrokImaginePaths.ToAbsolute(Root, assetPath);
        }

        public static void EnsureAssetFolder(string assetFolder)
        {
            var normalized = (assetFolder ?? "").Replace('\\', '/').Trim('/');
            var parts = normalized.Split('/');
            if (parts.Length == 0 || parts[0] != "Assets")
            {
                throw new InvalidOperationException("Folder must be inside Assets.");
            }

            var current = "Assets";
            for (var index = 1; index < parts.Length; index++)
            {
                if (string.IsNullOrEmpty(parts[index]))
                {
                    continue;
                }

                var next = current + "/" + parts[index];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    var created = AssetDatabase.CreateFolder(current, parts[index]);
                    if (string.IsNullOrEmpty(created) && !AssetDatabase.IsValidFolder(next))
                    {
                        throw new InvalidOperationException("Could not create " + next + ".");
                    }
                }

                current = next;
            }
        }
    }

    static class GrokImagineKeys
    {
        public const string FileName = "internal_keys.json";

        [Serializable]
        class FileModel
        {
            public string grok_token = "";
        }

        public static string AbsolutePath
        {
            get { return Path.Combine(GrokImagineProject.Root, FileName); }
        }

        public static void EnsureFile()
        {
            var path = AbsolutePath;
            if (File.Exists(path))
            {
                return;
            }

            File.WriteAllText(
                path,
                "{\n  \"grok_token\": \"\"\n}\n",
                new UTF8Encoding(false));
        }

        public static string ReadToken()
        {
            var path = AbsolutePath;
            if (!File.Exists(path))
            {
                return "";
            }

            var model = JsonUtility.FromJson<FileModel>(File.ReadAllText(path));
            if (model == null || model.grok_token == null)
            {
                return "";
            }

            return model.grok_token.Trim();
        }
    }
}
