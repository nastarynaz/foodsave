using System.IO;

namespace FoodSave.Services;

internal static class EnvironmentFile
{
    internal static string? ReadValue(string path, string key)
    {
        if (!File.Exists(path)) return null;

        foreach (var line in File.ReadLines(path))
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#')) continue;
            var separator = trimmed.IndexOf('=');
            if (separator < 0 || trimmed[..separator].Trim() != key) continue;

            var value = trimmed[(separator + 1)..].Trim();
            if (value.Length >= 2 &&
                ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\'')))
                value = value[1..^1];
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }

        return null;
    }
}
