using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
#if IL2CPP
using System.Text.Json;
#endif

namespace ObjectsPreview
{
    // Local data only. A language pack never supplies code, paths or configuration keys.
    internal static class LanguagePack
    {
        private static readonly Dictionary<string, string> Entries = new(StringComparer.Ordinal);
        private static readonly HashSet<string> Checked = new(StringComparer.Ordinal);
        private static readonly Regex Locale = new(@"^[a-z]{2,8}(?:-[a-z0-9]{1,8})*$", RegexOptions.CultureInvariant);
        private static readonly Regex Slots = new(@"\{\d+(?::[0-9.#]+)?\}");
        private static readonly Regex Tags = new(@"</?[a-zA-Z][^<>]*>");
        internal static string Culture { get; private set; } = "";

        internal static void Reset()
        {
            Entries.Clear();
            Checked.Clear();
            Culture = "";
            UiText.Chinese = false;
        }

        internal static bool Select(string culture, string directory)
        {
            if (string.IsNullOrWhiteSpace(culture)) return false;
            string code = culture.Trim().Replace('_', '-').ToLowerInvariant();
            if (code.Length > 32 || !Locale.IsMatch(code)) code = "en";
            if (code == Culture) return false;
            Reset();
            Culture = code;
            string language = code.Split('-')[0];
            UiText.Chinese = language is "ch" or "zh" or "chinese";
#if IL2CPP
            // Load a base translation and optionally override it for the exact EFT locale.
            if (UiText.Chinese && language != "zh") Read(directory, "zh");
            Read(directory, language);
            if (code != language) Read(directory, code);
#endif
            return true;
        }

#if IL2CPP
        private static void Read(string directory, string code)
        {
            try
            {
                string path = Path.Combine(directory, code + ".json");
                var file = new FileInfo(path);
                if (!file.Exists) return;
                if (file.Length > 512 * 1024) throw new InvalidDataException("File exceeds 512 KiB");
                using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions
                {
                    AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip, MaxDepth = 4
                });
                foreach (var field in doc.RootElement.EnumerateObject())
                {
                    if (field.Value.ValueKind != JsonValueKind.String) continue;
                    string value = field.Value.GetString();
                    if (!string.IsNullOrWhiteSpace(value) && value.Length <= 2048)
                        Entries[field.Name] = value;
                }
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning($"Skipped language pack {code}: {ex.Message}");
            }
        }
#endif

        private static string Signature(Regex pattern, string value, bool reorder)
        {
            var tokens = new List<string>();
            foreach (Match token in pattern.Matches(value)) tokens.Add(token.Value);
            if (reorder) tokens.Sort(StringComparer.Ordinal);
            return string.Join("\n", tokens);
        }

        internal static string Text(string key, string fallback)
        {
            if (!Entries.TryGetValue(key, out var value)) return fallback;
            if (Checked.Add(key))
            {
                // A translator can reorder arguments, but cannot change formatting or inject markup.
                string rest = Slots.Replace(value, "");
                if (rest.Contains("{") || rest.Contains("}") ||
                    Signature(Slots, value, true) != Signature(Slots, fallback, true) ||
                    Signature(Tags, value, false) != Signature(Tags, fallback, false))
                {
                    Entries.Remove(key);
                    ObjectsPreviewPlugin.LogWarning($"Invalid language entry {Culture}/{key}. Using built-in text.");
                    return fallback;
                }
            }
            return value;
        }
    }
}
