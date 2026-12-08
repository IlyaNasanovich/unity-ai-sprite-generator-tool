using System;
using System.IO;

namespace GrokImagine
{
    public static class GrokImaginePaths
    {
        public static bool IsProjectFolder(string assetPath)
        {
            if (string.IsNullOrWhiteSpace(assetPath))
            {
                return false;
            }

            var path = assetPath.Replace('\\', '/').Trim();
            if (path.Length > "Assets".Length)
            {
                path = path.TrimEnd('/');
            }

            if (path.Contains(".."))
            {
                return false;
            }

            return path == "Assets" || path.StartsWith("Assets/", StringComparison.Ordinal);
        }

        public static bool IsEditorOnlyFolder(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                return false;
            }

            var parts = assetPath.Replace('\\', '/').Split('/');
            foreach (var part in parts)
            {
                if (part == "Editor")
                {
                    return true;
                }
            }

            return false;
        }

        public static string ToAbsolute(string projectRoot, string assetPath)
        {
            var relative = (assetPath ?? "").Replace('\\', '/').TrimStart('/');
            return Path.GetFullPath(Path.Combine(projectRoot ?? "", relative));
        }

        public static bool TryFromAbsolute(string assetsPath, string candidate, out string assetPath)
        {
            assetPath = "";
            if (string.IsNullOrWhiteSpace(assetsPath) || string.IsNullOrWhiteSpace(candidate))
            {
                return false;
            }

            var assetsFull = Normalize(assetsPath);
            var candidateFull = Normalize(candidate);
            string relative;
            if (string.Equals(candidateFull, assetsFull, StringComparison.OrdinalIgnoreCase))
            {
                relative = "";
            }
            else
            {
                var prefix = assetsFull + Path.DirectorySeparatorChar;
                if (!candidateFull.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                relative = candidateFull.Substring(prefix.Length);
            }

            var pieces = relative.Split(
                new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                StringSplitOptions.None);
            foreach (var piece in pieces)
            {
                if (piece == "..")
                {
                    return false;
                }
            }

            var portable = relative.Replace('\\', '/');
            assetPath = portable.Length == 0 ? "Assets" : "Assets/" + portable;
            return true;
        }

        static string Normalize(string path)
        {
            return Path.GetFullPath(path)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
    }
}
