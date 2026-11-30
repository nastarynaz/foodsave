using System.Net.Http;
using System.Text;
using FoodSave.Models;

namespace FoodSave.Services;

/// <summary>
/// Layanan web ntfy (https://ntfy.sh) untuk mengirim pengingat kedaluwarsa ke HP (Modul 10).
/// Aplikasi cukup mengirim HTTP POST ke https://ntfy.sh/&lt;topik&gt;; HP yang berlangganan
/// topik tersebut di aplikasi ntfy akan menerima notifikasi. Tidak perlu API key.
/// </summary>
public sealed class NotificationService
{
    private const int MaxItems = 10;
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(15) };
    private readonly HttpClient _client;

    public NotificationService() : this(Client) { }
    internal NotificationService(HttpClient client) => _client = client;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(AppSettings.NtfyTopic);
    public string? Topic => AppSettings.NtfyTopic;

    /// <summary>Mengirim daftar pengingat ke topik ntfy. Mengembalikan jumlah bahan yang dikirim.</summary>
    public async Task<int> SendRemindersAsync(IReadOnlyList<ExpiryReminder> reminders)
    {
        if (!IsConfigured) throw new InvalidOperationException("Topik ntfy belum diatur. Isi \"Ntfy\": { \"Topic\": \"...\" } di appsettings.json.");
        if (reminders.Count == 0) return 0;

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{AppSettings.NtfyServer}/{Uri.EscapeDataString(AppSettings.NtfyTopic!)}")
        {
            Content = new StringContent(BuildMessage(reminders), Encoding.UTF8, "text/plain")
        };
        // Header harus ASCII, jadi judul ditulis tanpa karakter khusus.
        request.Headers.Add("Title", BuildTitle(reminders));
        request.Headers.Add("Tags", reminders.Any(r => r.DaysLeft < 0) ? "warning,apple" : "hourglass,apple");
        request.Headers.Add("Priority", reminders.Any(r => r.DaysLeft <= 0) ? "high" : "default");

        using var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return Math.Min(reminders.Count, MaxItems);
    }

    public static string BuildTitle(IReadOnlyList<ExpiryReminder> reminders) =>
        $"FoodSave: {reminders.Count} bahan perlu segera digunakan";

    /// <summary>Isi notifikasi: satu baris per bahan, memakai pesan polymorphic dari Modul 9.</summary>
    public static string BuildMessage(IReadOnlyList<ExpiryReminder> reminders)
    {
        var lines = reminders.Take(MaxItems).Select(r => $"- [{r.Status}] {r.Message}").ToList();
        if (reminders.Count > MaxItems) lines.Add($"...dan {reminders.Count - MaxItems} bahan lainnya. Buka FoodSave untuk detailnya.");
        return string.Join("\n", lines);
    }
}
