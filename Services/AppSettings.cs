using System.IO;
using System.Text.Json;

namespace FoodSave.Services;

/// <summary>
/// Konfigurasi aplikasi (Modul 10). Dibaca dari appsettings.json di folder aplikasi;
/// environment variable tetap didahulukan agar cara lama (FOODSAVE_CONNECTION_STRING) masih berlaku.
/// </summary>
public static class AppSettings
{
    public const string FileName = "appsettings.json";
    private static JsonElement? _root;
    private static bool _loaded;

    public static string FilePath => Path.Combine(AppContext.BaseDirectory, FileName);

    /// <summary>Connection string PostgreSQL.</summary>
    public static string? ConnectionString =>
        Env("FOODSAVE_CONNECTION_STRING") ?? Read("ConnectionStrings", "FoodSave");

    /// <summary>Key TheMealDB; "1" adalah test key publik.</summary>
    public static string MealDbKey => Env("FOODSAVE_MEALDB_KEY") ?? Read("TheMealDB", "ApiKey") ?? "1";

    /// <summary>Email opsional untuk MyMemory (menaikkan kuota harian). Boleh kosong.</summary>
    public static string? MyMemoryEmail => Env("FOODSAVE_MYMEMORY_EMAIL") ?? Read("MyMemory", "Email");

    /// <summary>Server ntfy, default server publik ntfy.sh.</summary>
    public static string NtfyServer => (Env("FOODSAVE_NTFY_SERVER") ?? Read("Ntfy", "Server") ?? "https://ntfy.sh").TrimEnd('/');

    /// <summary>Nama topik ntfy tujuan notifikasi. Kosong berarti fitur notifikasi nonaktif.</summary>
    public static string? NtfyTopic => Env("FOODSAVE_NTFY_TOPIC") ?? Read("Ntfy", "Topic");

    /// <summary>Berapa hari sebelum kedaluwarsa pengingat otomatis dikirim (default 2 = H-2).</summary>
    public static int NtfyRemindDaysBefore => ReadInt("FOODSAVE_NTFY_REMIND_DAYS", "RemindDaysBefore", 2, 0, 30);

    /// <summary>Jam pengiriman pengingat otomatis, waktu lokal 0-23 (default 8 = pukul 08.00).</summary>
    public static int NtfyRemindHour => ReadInt("FOODSAVE_NTFY_REMIND_HOUR", "RemindHour", 8, 0, 23);

    private static int ReadInt(string envName, string key, int fallback, int min, int max) =>
        int.TryParse(Env(envName) ?? Read("Ntfy", key), out var value) && value >= min && value <= max ? value : fallback;

    private static string? Env(string name)
    {
        var value = Environment.GetEnvironmentVariable(name)
            ?? EnvironmentFile.ReadValue(Path.Combine(Environment.CurrentDirectory, ".env"), name)
            ?? EnvironmentFile.ReadValue(Path.Combine(AppContext.BaseDirectory, ".env"), name);
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string? Read(string section, string key)
    {
        if (!_loaded)
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    using var document = JsonDocument.Parse(File.ReadAllText(FilePath),
                        new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                    _root = document.RootElement.Clone();
                }
                _loaded = true;
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException($"Format {FileName} tidak valid. Periksa tanda kutip, koma, dan struktur JSON.", ex);
            }
        }
        if (_root is not { ValueKind: JsonValueKind.Object } root || !root.TryGetProperty(section, out var node)
            || node.ValueKind != JsonValueKind.Object
            || !node.TryGetProperty(key, out var value) || value.ValueKind != JsonValueKind.String) return null;
        var text = value.GetString();
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }
}
