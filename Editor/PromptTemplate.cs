using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace GrokImagine
{
    public static class PromptTemplate
    {
        static readonly Regex Token = new Regex(
            @"\{([A-Za-z_][A-Za-z0-9_]*)\}",
            RegexOptions.Compiled);

        public static List<string> ExtractKeys(string prompt)
        {
            var keys = new List<string>();
            if (string.IsNullOrEmpty(prompt))
            {
                return keys;
            }

            var seen = new HashSet<string>();
            foreach (Match match in Token.Matches(prompt))
            {
                var key = match.Groups[1].Value;
                if (seen.Add(key))
                {
                    keys.Add(key);
                }
            }

            return keys;
        }

        public static List<PromptField> Sync(string prompt, IReadOnlyList<PromptField> existing)
        {
            var values = new Dictionary<string, string>();
            if (existing != null)
            {
                foreach (var field in existing)
                {
                    if (field == null || string.IsNullOrEmpty(field.key) || values.ContainsKey(field.key))
                    {
                        continue;
                    }

                    values.Add(field.key, field.value ?? "");
                }
            }

            var synced = new List<PromptField>();
            foreach (var key in ExtractKeys(prompt))
            {
                values.TryGetValue(key, out var value);
                synced.Add(new PromptField
                {
                    key = key,
                    value = value ?? "",
                });
            }

            return synced;
        }

        public static bool SameKeys(IReadOnlyList<PromptField> left, IReadOnlyList<PromptField> right)
        {
            var leftCount = left == null ? 0 : left.Count;
            var rightCount = right == null ? 0 : right.Count;
            if (leftCount != rightCount)
            {
                return false;
            }

            for (var i = 0; i < leftCount; i++)
            {
                if (left[i] == null || right[i] == null || left[i].key != right[i].key)
                {
                    return false;
                }
            }

            return true;
        }

        public static string Render(string prompt, IReadOnlyList<PromptField> fields)
        {
            if (string.IsNullOrEmpty(prompt))
            {
                return "";
            }

            var values = new Dictionary<string, string>();
            if (fields != null)
            {
                foreach (var field in fields)
                {
                    if (field == null || string.IsNullOrEmpty(field.key))
                    {
                        continue;
                    }

                    values[field.key] = field.value ?? "";
                }
            }

            return Token.Replace(prompt, match =>
            {
                var key = match.Groups[1].Value;
                if (values.TryGetValue(key, out var value))
                {
                    return value;
                }

                return match.Value;
            });
        }
    }
}
