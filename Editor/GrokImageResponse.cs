using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GrokImagine
{
    public static class GrokImageResponse
    {
        public static List<string> ReadBase64Images(string json)
        {
            return ReadPropertyStrings(json, "b64_json", null);
        }

        public static List<string> ReadImageUrls(string json)
        {
            return ReadPropertyStrings(json, "url", value =>
                value.StartsWith("https://", StringComparison.Ordinal)
                || value.StartsWith("http://", StringComparison.Ordinal));
        }

        public static string ReadErrorMessage(string json)
        {
            var message = ReadFirstString(json, "message");
            if (!string.IsNullOrEmpty(message))
            {
                return message;
            }

            var error = ReadFirstString(json, "error");
            return error ?? "";
        }

        static List<string> ReadPropertyStrings(string json, string property, Func<string, bool> accept)
        {
            var values = new List<string>();
            if (string.IsNullOrEmpty(json))
            {
                return values;
            }

            var token = "\"" + property + "\"";
            var index = 0;
            while (index < json.Length)
            {
                var found = json.IndexOf(token, index, StringComparison.Ordinal);
                if (found < 0)
                {
                    break;
                }

                var value = ReadFollowingString(json, found + token.Length);
                if (value != null && (accept == null || accept(value)))
                {
                    values.Add(value);
                }

                index = found + token.Length;
            }

            return values;
        }

        static string ReadFirstString(string json, string property)
        {
            var values = ReadPropertyStrings(json, property, null);
            if (values.Count == 0)
            {
                return null;
            }

            return values[0];
        }

        static string ReadFollowingString(string json, int start)
        {
            var colon = json.IndexOf(':', start);
            if (colon < 0 || colon - start > 16)
            {
                return null;
            }

            var quote = colon + 1;
            while (quote < json.Length && char.IsWhiteSpace(json[quote]))
            {
                quote++;
            }

            if (quote >= json.Length || json[quote] != '"')
            {
                return null;
            }

            return ReadString(json, quote + 1);
        }

        static string ReadString(string json, int start)
        {
            var builder = new StringBuilder();
            for (var i = start; i < json.Length; i++)
            {
                var character = json[i];
                if (character == '"')
                {
                    return builder.ToString();
                }

                if (character != '\\')
                {
                    builder.Append(character);
                    continue;
                }

                if (i + 1 >= json.Length)
                {
                    return null;
                }

                var escaped = json[++i];
                switch (escaped)
                {
                    case '"':
                    case '\\':
                    case '/':
                        builder.Append(escaped);
                        break;
                    case 'b':
                        builder.Append('\b');
                        break;
                    case 'f':
                        builder.Append('\f');
                        break;
                    case 'n':
                        builder.Append('\n');
                        break;
                    case 'r':
                        builder.Append('\r');
                        break;
                    case 't':
                        builder.Append('\t');
                        break;
                    case 'u':
                        if (i + 4 >= json.Length)
                        {
                            return null;
                        }

                        var hex = json.Substring(i + 1, 4);
                        if (!int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code))
                        {
                            return null;
                        }

                        builder.Append((char)code);
                        i += 4;
                        break;
                    default:
                        builder.Append(escaped);
                        break;
                }
            }

            return null;
        }
    }
}
