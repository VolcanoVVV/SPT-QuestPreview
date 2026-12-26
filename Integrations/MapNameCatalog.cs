using System;

namespace ObjectsPreview.Integrations
{
    internal static class MapNameCatalog
    {
        internal static string Canonicalize(string mapName)
        {
            if (string.IsNullOrWhiteSpace(mapName))
                return string.Empty;

            string value = mapName.Trim();
            string key = value.ToLowerInvariant()
                .Replace(" ", string.Empty)
                .Replace("_", string.Empty)
                .Replace("-", string.Empty)
                .Replace("(", string.Empty)
                .Replace(")", string.Empty);
            if (key == "653e6760052c01c1c805532f" ||
                key == "sandbox" || key.StartsWith("sandbox", StringComparison.Ordinal) ||
                key == "groundzero" || key.StartsWith("groundzerotarkovdev", StringComparison.Ordinal) ||
                key == "tarkovdevgroundzero")
            {
                return "Sandbox";
            }

            return value;
        }

        internal static bool Equivalent(string left, string right)
        {
            return string.Equals(Canonicalize(left), Canonicalize(right), StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsCenterArea(string mapName)
        {
            return string.Equals(Canonicalize(mapName), "Sandbox", StringComparison.OrdinalIgnoreCase);
        }
    }
}
