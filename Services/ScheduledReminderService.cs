using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using FoodSave.Models;

namespace FoodSave.Services;

/// <summary>
/// Pengingat otomatis terjadwal (lanjutan Modul 10).
/// FoodSave mengirim pesan ke ntfy dengan header "At" (scheduled delivery), sehingga server ntfy
/// yang mengirimkan notifikasi ke HP pada waktunya, walaupun aplikasi FoodSave sudah ditutup.
/// Batas ntfy.sh: jadwal paling jauh 3 hari ke depan, karena itu jadwal disinkronkan setiap kali
/// data dimuat ulang (login, tambah, ubah, gunakan/buang, hapus).
/// </summary>
public sealed class ScheduledReminderService
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(15) };

    // ntfy.sh: delay minimal 10 detik, maksimal 3 hari. Diberi jarak aman.
    private static readonly TimeSpan MinDelay = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan MaxDelay = TimeSpan.FromDays(3) - TimeSpan.FromMinutes(5);

    private readonly SemaphoreSlim _lock = new(1, 1);

    /// <summary>Catatan lokal jadwal yang sudah dikirim (agar tidak mengirim ulang tanpa perubahan).</summary>
    private static string StateFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FoodSave", "scheduled-reminders.json");

    public bool IsConfigured => !string.IsNullOrWhiteSpace(AppSettings.NtfyTopic);

    /// <summary>Satu pengingat yang akan dijadwalkan di server ntfy.</summary>
    public sealed record PlannedReminder(string SequenceId, DateTimeOffset RemindAt, FoodItem Food)
    {
        /// <summary>Jika tanda ini berubah (waktu, stok, atau nama), jadwal di server dikirim ulang.</summary>
        public string Signature => $"{RemindAt.ToUnixTimeSeconds()}|{Food.Jumlah}|{Food.NamaMakanan}";
    }

    /// <summary>ID urutan ntfy yang unik per pengguna dan per bahan.</summary>
    public static string SequenceIdFor(int userId, int foodId) => $"foodsave-u{userId}-f{foodId}";

    /// <summary>Waktu kirim = (tanggal kedaluwarsa - daysBefore hari) pada jam <paramref name="hour"/> waktu lokal.</summary>
    public static DateTimeOffset RemindTimeFor(DateTime expiry, int daysBefore, int hour) =>
        new(DateTime.SpecifyKind(expiry.Date.AddDays(-daysBefore).AddHours(hour), DateTimeKind.Local));

    /// <summary>
    /// Logika murni (mudah diuji): bahan dengan stok yang waktu pengingatnya masuk jendela
    /// [sekarang + 30 detik, sekarang + 3 hari] dijadwalkan sekarang. Sisanya menunggu sinkronisasi berikutnya.
    /// </summary>
    public static List<PlannedReminder> Plan(IEnumerable<FoodItem> foods, int userId, DateTimeOffset now, int daysBefore, int hour) =>
        foods.Where(f => f.Jumlah > 0)
             .Select(f => new PlannedReminder(SequenceIdFor(userId, f.FoodID), RemindTimeFor(f.TanggalKedaluwarsa, daysBefore, hour), f))
             .Where(p => p.RemindAt - now >= MinDelay && p.RemindAt - now <= MaxDelay)
             .ToList();

    /// <summary>
    /// Menyamakan jadwal di server ntfy dengan stok saat ini:
    /// jadwal baru atau berubah dikirim (ID sama = menggantikan jadwal lama),
    /// jadwal yang tidak relevan lagi (bahan habis/dihapus/tanggal berubah) dibatalkan.
    /// </summary>
    public async Task SyncAsync(int userId, IEnumerable<FoodItem> foods)
    {
        if (!IsConfigured) return;
        await _lock.WaitAsync();
        try
        {
            var now = DateTimeOffset.Now;
            var state = LoadState();
            var prefix = $"foodsave-u{userId}-";
            var planned = Plan(foods, userId, now, AppSettings.NtfyRemindDaysBefore, AppSettings.NtfyRemindHour);

            foreach (var reminder in planned)
            {
                if (state.TryGetValue(reminder.SequenceId, out var saved) && saved == reminder.Signature) continue;
                await PublishAsync(reminder);
                state[reminder.SequenceId] = reminder.Signature;
                SaveState(state);
            }

            var wanted = planned.Select(p => p.SequenceId).ToHashSet();
            foreach (var (sequenceId, signature) in state.Where(s => s.Key.StartsWith(prefix) && !wanted.Contains(s.Key)).ToList())
            {
                // Hanya batalkan jadwal yang belum terkirim; notifikasi yang sudah sampai di HP dibiarkan.
                if (TryGetTime(signature, out var remindAt) && remindAt > now)
                    await CancelAsync(sequenceId);
                state.Remove(sequenceId);
            }
            SaveState(state);
        }
        finally
        {
            _lock.Release();
        }
    }

    private static string TopicUrl => $"{AppSettings.NtfyServer}/{Uri.EscapeDataString(AppSettings.NtfyTopic!)}";

    private static async Task PublishAsync(PlannedReminder reminder)
    {
        var food = reminder.Food;
        var body = $"{food.NamaMakanan} ({food.Jumlah} unit) akan kedaluwarsa {AppSettings.NtfyRemindDaysBefore} hari lagi, " +
                   $"pada {food.TanggalKedaluwarsa:dd MMM yyyy}. Segera gunakan sebelum terbuang.";
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{TopicUrl}/{reminder.SequenceId}")
        {
            Content = new StringContent(body, Encoding.UTF8, "text/plain")
        };
        // Header harus ASCII, jadi judul tidak memuat nama bahan.
        request.Headers.Add("Title", "FoodSave: bahan segera kedaluwarsa");
        request.Headers.Add("Tags", "hourglass,apple");
        request.Headers.Add("Priority", "high");
        request.Headers.Add("At", reminder.RemindAt.ToUnixTimeSeconds().ToString());
        using var response = await Client.SendAsync(request);
        response.EnsureSuccessStatusCode();
    }

    private static async Task CancelAsync(string sequenceId)
    {
        using var response = await Client.DeleteAsync($"{TopicUrl}/{sequenceId}");
        // 404 = jadwal sudah tidak ada di server (sudah terkirim/terhapus), tidak perlu dianggap error.
        if (response.StatusCode != HttpStatusCode.NotFound) response.EnsureSuccessStatusCode();
    }

    private static bool TryGetTime(string signature, out DateTimeOffset time)
    {
        time = default;
        if (!long.TryParse(signature.Split('|')[0], out var unix)) return false;
        time = DateTimeOffset.FromUnixTimeSeconds(unix);
        return true;
    }

    private static Dictionary<string, string> LoadState()
    {
        try
        {
            return File.Exists(StateFile)
                ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(StateFile)) ?? new()
                : new();
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return new();
        }
    }

    private static void SaveState(Dictionary<string, string> state)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StateFile)!);
        File.WriteAllText(StateFile, JsonSerializer.Serialize(state));
    }
}
