using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Collections.Concurrent;

namespace FoodSave.Services;

/// <summary>
/// Layanan web MyMemory (https://mymemory.translated.net) untuk menerjemahkan teks (Modul 10).
/// Dipakai untuk menerjemahkan nama bahan Indonesia → Inggris sebelum mencari resep di TheMealDB,
/// dan menerjemahkan langkah resep Inggris → Indonesia. Hasil terjemahan disimpan di cache lokal
/// agar kuota gratis harian (±5.000 karakter tanpa email) tidak cepat habis.
/// </summary>
public sealed class TranslationService
{
    private const string Endpoint = "https://api.mymemory.translated.net/get";
    private const int MaxChunkBytes = 450; // batas MyMemory 500 byte per permintaan
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static readonly SemaphoreSlim CacheLock = new(1, 1);
    private static ConcurrentDictionary<string, string>? _cache;
    private readonly HttpClient _client;
    private readonly bool _useCache;

    public TranslationService() : this(Client, true) { }

    internal TranslationService(HttpClient client, bool useCache = false)
    {
        _client = client;
        _useCache = useCache;
    }

    private static string CachePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FoodSave", "translation_cache.json");

    /// <summary>Menerjemahkan nama bahan dari bahasa Indonesia ke Inggris. Jika gagal, nama asli dikembalikan.</summary>
    public async Task<string> ToEnglishAsync(string text)
    {
        var result = await TranslateAsync(text.Trim(), "id", "en");
        return result ?? text.Trim();
    }

    /// <summary>Menerjemahkan teks panjang (langkah resep) dari Inggris ke Indonesia, per potongan kalimat.</summary>
    public async Task<string?> ToIndonesianAsync(string text)
    {
        var parts = new List<string>();
        foreach (var chunk in SplitIntoChunks(text, MaxChunkBytes))
        {
            var translated = await TranslateAsync(chunk, "en", "id");
            if (translated == null) return null;
            parts.Add(translated);
        }
        return string.Join(" ", parts);
    }

    private async Task<string?> TranslateAsync(string text, string from, string to)
    {
        if (string.IsNullOrWhiteSpace(text)) return text;
        var key = $"{from}|{to}|{text.ToLowerInvariant()}";
        var cache = _useCache ? await LoadCacheAsync() : null;
        if (cache != null && cache.TryGetValue(key, out var cached)) return cached;

        var url = $"{Endpoint}?q={Uri.EscapeDataString(text)}&langpair={from}|{to}";
        if (AppSettings.MyMemoryEmail is { } email) url += "&de=" + Uri.EscapeDataString(email);
        try
        {
            var json = await _client.GetStringAsync(url);
            var translated = ParseTranslatedText(json);
            if (translated == null) return null;
            if (cache != null)
            {
                cache[key] = translated;
                await SaveCacheAsync(cache);
            }
            return translated;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return null;
        }
    }

    /// <summary>Mengambil translatedText dari respons JSON MyMemory; null jika kuota habis atau respons tidak valid.</summary>
    public static string? ParseTranslatedText(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return null;
        var status = root.TryGetProperty("responseStatus", out var s)
            ? (s.ValueKind == JsonValueKind.Number && s.TryGetInt32(out var number) ? number
                : s.ValueKind == JsonValueKind.String && int.TryParse(s.GetString(), out var n) ? n : 0) : 0;
        if (status != 200 || !root.TryGetProperty("responseData", out var data)
            || data.ValueKind != JsonValueKind.Object
            || !data.TryGetProperty("translatedText", out var t) || t.ValueKind != JsonValueKind.String) return null;
        var text = t.GetString()?.Trim().TrimEnd('.');
        if (string.IsNullOrWhiteSpace(text) || text.StartsWith("MYMEMORY WARNING", StringComparison.OrdinalIgnoreCase)) return null;
        return text;
    }

    /// <summary>Memecah teks per kalimat agar setiap potongan maksimal maxBytes (UTF-8).</summary>
    public static List<string> SplitIntoChunks(string text, int maxBytes)
    {
        if (maxBytes < 4) throw new ArgumentOutOfRangeException(nameof(maxBytes));
        var chunks = new List<string>();
        var current = new StringBuilder();
        var sentences = text.Replace("\r", " ").Replace("\n", " ")
            .Split(new[] { ". " }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var raw in sentences)
        {
            var sentence = raw.Trim();
            if (sentence.Length == 0) continue;
            if (!sentence.EndsWith('.')) sentence += ".";
            // kalimat yang terlalu panjang dipecah per kata
            foreach (var piece in SplitLong(sentence, maxBytes))
            {
                var candidate = current.Length == 0 ? piece : current + " " + piece;
                if (Encoding.UTF8.GetByteCount(candidate) > maxBytes && current.Length > 0)
                {
                    chunks.Add(current.ToString());
                    current.Clear().Append(piece);
                }
                else
                {
                    current.Clear().Append(candidate);
                }
            }
        }
        if (current.Length > 0) chunks.Add(current.ToString());
        return chunks;
    }

    private static IEnumerable<string> SplitLong(string sentence, int maxBytes)
    {
        if (Encoding.UTF8.GetByteCount(sentence) <= maxBytes) { yield return sentence; yield break; }
        var part = new StringBuilder();
        foreach (var word in sentence.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (Encoding.UTF8.GetByteCount(word) > maxBytes)
            {
                if (part.Length > 0) { yield return part.ToString(); part.Clear(); }
                foreach (var rune in word.EnumerateRunes())
                {
                    if (Encoding.UTF8.GetByteCount(part.ToString()) + rune.Utf8SequenceLength > maxBytes)
                    {
                        yield return part.ToString();
                        part.Clear();
                    }
                    part.Append(rune.ToString());
                }
                if (part.Length > 0) { yield return part.ToString(); part.Clear(); }
                continue;
            }
            if (part.Length > 0 && Encoding.UTF8.GetByteCount(part + " " + word) > maxBytes)
            {
                yield return part.ToString();
                part.Clear();
            }
            part.Append(part.Length == 0 ? word : " " + word);
        }
        if (part.Length > 0) yield return part.ToString();
    }

    private static async Task<ConcurrentDictionary<string, string>> LoadCacheAsync()
    {
        if (_cache != null) return _cache;
        await CacheLock.WaitAsync();
        try
        {
            if (_cache != null) return _cache;
            try
            {
                _cache = File.Exists(CachePath)
                    ? new(JsonSerializer.Deserialize<Dictionary<string, string>>(await File.ReadAllTextAsync(CachePath)) ?? new())
                    : new();
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { _cache = new(); }
            return _cache;
        }
        finally { CacheLock.Release(); }
    }

    private static async Task SaveCacheAsync(ConcurrentDictionary<string, string> cache)
    {
        await CacheLock.WaitAsync();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CachePath)!);
            await File.WriteAllTextAsync(CachePath, JsonSerializer.Serialize(cache));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* Cache bersifat opsional. */ }
        finally { CacheLock.Release(); }
    }
}
