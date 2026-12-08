using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace GrokImagine
{
    public static class ImageSaveNames
    {
        public static string Sanitize(string assetName)
        {
            if (string.IsNullOrWhiteSpace(assetName))
            {
                return "";
            }

            var invalid = Path.GetInvalidFileNameChars();
            var builder = new StringBuilder(assetName.Length);
            foreach (var character in assetName.Trim())
            {
                builder.Append(Array.IndexOf(invalid, character) >= 0 ? '_' : character);
            }

            return builder.ToString().Trim().TrimEnd('.');
        }

        public static string FileName(string assetName, int index)
        {
            return FileName(assetName, index, "jpeg");
        }

        public static string FileName(string assetName, int index, string extension)
        {
            return assetName + "_" + index.ToString(CultureInfo.InvariantCulture) + "." + NormalizeExtension(extension);
        }

        // The suffix is the lowest positive number not already used by <asset name>_N.<extension>
        // in the save folder. The preview slot is irrelevant: saving the third image first
        // still writes _1 when that number is free. Jpeg and png are numbered separately.
        public static int NextIndex(IEnumerable<string> existingFileNames, string assetName)
        {
            return NextIndex(existingFileNames, assetName, "jpeg");
        }

        public static int NextIndex(IEnumerable<string> existingFileNames, string assetName, string extension)
        {
            var used = new HashSet<int>();
            var pattern = new Regex(
                "^" + Regex.Escape(assetName ?? "") + @"_(\d+)\." + ExtensionPattern(extension) + "$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

            if (existingFileNames != null)
            {
                foreach (var name in existingFileNames)
                {
                    var fileName = Path.GetFileName(name ?? "");
                    var match = pattern.Match(fileName);
                    if (!match.Success)
                    {
                        continue;
                    }

                    if (int.TryParse(
                            match.Groups[1].Value,
                            NumberStyles.None,
                            CultureInfo.InvariantCulture,
                            out var index)
                        && index > 0)
                    {
                        used.Add(index);
                    }
                }
            }

            var next = 1;
            while (used.Contains(next))
            {
                next++;
            }

            return next;
        }

        static string NormalizeExtension(string extension)
        {
            var ext = (extension ?? "").Trim().TrimStart('.').ToLowerInvariant();
            if (ext.Length == 0 || ext == "jpg")
            {
                return "jpeg";
            }

            return ext;
        }

        static string ExtensionPattern(string extension)
        {
            var ext = NormalizeExtension(extension);
            if (ext == "jpeg")
            {
                return "jpe?g";
            }

            return Regex.Escape(ext);
        }
    }
}
