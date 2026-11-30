using FoodSave.Models;
using FoodSave.Services;
using Npgsql;

if (args.Contains("--check-connection"))
{
    var connectionString = AppSettings.ConnectionString;
    try
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        Console.WriteLine("OK: koneksi PostgreSQL berhasil.");
        await using var command = new NpgsqlCommand("SELECT table_name FROM information_schema.tables WHERE table_schema='public' AND table_name IN ('users','food_items','usage_history','recipe_history') ORDER BY table_name", connection);
        await using var reader = await command.ExecuteReaderAsync();
        var count = 0;
        while (await reader.ReadAsync())
        {
            Console.WriteLine("Tabel: " + reader.GetString(0));
            count++;
        }
        Console.WriteLine($"Tabel FoodSave tersedia: {count}/4. Pemeriksaan hanya membaca database.");
        if (count != 4) Environment.ExitCode = 1;
    }
    catch (Exception ex)
    {
        Console.WriteLine("Gagal memeriksa koneksi: " + ex.GetType().Name);
        if (ex is PostgresException pg) Console.WriteLine("SQLSTATE: " + pg.SqlState);
        Environment.ExitCode = 1;
    }
    return;
}

static void Check(bool condition, string name)
{
    if (!condition) throw new Exception("Gagal: " + name);
    Console.WriteLine("OK: " + name);
}

static bool Throws(Action action)
{
    try { action(); return false; }
    catch (ArgumentException) { return true; }
}

var today = new DateTime(2026, 10, 17);
Check(ExpiryStatus.For(today.AddDays(-1), today) == "Kedaluwarsa", "kedaluwarsa");
Check(ExpiryStatus.For(today, today) == "Hari ini", "hari ini");
Check(ExpiryStatus.For(today.AddDays(3), today) == "Segera kedaluwarsa", "batas 3 hari");
Check(ExpiryStatus.For(today.AddDays(4), today) == "Aman", "lebih dari 3 hari");

// Modul 9: inheritance + polymorphism pada pengingat kedaluwarsa
FoodItem Bahan(string name, int stock, int days) => new()
{
    NamaMakanan = name, Kategori = "Uji", Jumlah = stock,
    TanggalPembelian = today.AddDays(-10), TanggalKedaluwarsa = today.AddDays(days)
};
Check(ExpiryReminder.Create(Bahan("Susu", 1, -2), today) is ExpiredReminder, "M9: lewat tanggal -> ExpiredReminder");
Check(ExpiryReminder.Create(Bahan("Tahu", 1, 0), today) is TodayReminder, "M9: hari ini -> TodayReminder");
Check(ExpiryReminder.Create(Bahan("Roti", 1, 3), today) is SoonReminder, "M9: 3 hari -> SoonReminder");
Check(ExpiryReminder.Create(Bahan("Beras", 1, 4), today) is SafeReminder, "M9: 4 hari -> SafeReminder");
var m9Consistent = true;
for (var d = -5; d <= 10; d++)
    m9Consistent &= ExpiryReminder.Create(Bahan("X", 1, d), today).Status == ExpiryStatus.For(today.AddDays(d), today);
Check(m9Consistent, "M9: status turunan konsisten dengan ExpiryStatus");
ExpiryReminder expired = ExpiryReminder.Create(Bahan("Susu", 2, -2), today);
Check(expired.Message.Contains("sudah lewat 2 hari") && expired.Message.Contains("2 unit"), "M9: override Message ExpiredReminder");
ExpiryReminder safe = ExpiryReminder.Create(Bahan("Beras", 5, 30), today);
Check(!safe.NeedsAttention && safe.Message.Contains("masih aman"), "M9: SafeReminder memakai Message dasar");
var reminders = ExpiryReminderService.BuildReminders(new[]
{
    Bahan("Roti", 1, 2), Bahan("Beras", 3, 30), Bahan("Tahu", 2, 0),
    Bahan("Susu", 1, -1), Bahan("Keju", 0, -3)
}, today);
Check(reminders.Select(r => r.NamaMakanan).SequenceEqual(new[] { "Susu", "Tahu", "Roti" }),
    "M9: urutan prioritas, tanpa bahan aman dan stok 0");

var food = new FoodItem { NamaMakanan = "Telur", Kategori = "Protein", Jumlah = 2,
    TanggalPembelian = today, TanggalKedaluwarsa = today.AddDays(7) };
InventoryRules.Validate(food);
Check(Throws(() => InventoryRules.Validate(new FoodItem { NamaMakanan = "Telur", Kategori = "Protein", Jumlah = 0,
    TanggalPembelian = today, TanggalKedaluwarsa = today.AddDays(1) })), "stok harus positif");
Check(Throws(() => InventoryRules.Validate(new FoodItem { NamaMakanan = "Telur", Kategori = "Protein", Jumlah = 1,
    TanggalPembelian = today, TanggalKedaluwarsa = today.AddDays(-1) })), "tanggal valid");
Check(Throws(() => InventoryRules.ValidateUsage(-1, "Digunakan")), "jumlah penggunaan valid");
Check(Throws(() => InventoryRules.ValidateUsage(0, "Digunakan")), "jumlah penggunaan nol ditolak");
Check(Throws(() => InventoryRules.ValidateUsage(1, "Lainnya")), "status penggunaan valid");

var hash = PasswordService.Hash("password-rahasia");
Check(!hash.Contains("password-rahasia") && PasswordService.Verify("password-rahasia", hash), "hash kata sandi");
Check(!PasswordService.Verify("salah", hash), "tolak kata sandi salah");

// Modul 10: layanan web MyMemory (terjemahan) dan ntfy (notifikasi)
Check(TranslationService.ParseTranslatedText("{\"responseData\":{\"translatedText\":\"Egg.\"},\"responseStatus\":200}") == "Egg",
    "M10: MyMemory - ambil translatedText");
Check(TranslationService.ParseTranslatedText("{\"responseData\":{\"translatedText\":\"MYMEMORY WARNING: YOU USED ALL AVAILABLE FREE TRANSLATIONS FOR TODAY\"},\"responseStatus\":429}") == null,
    "M10: MyMemory - kuota habis dikenali");
var longText = string.Join(" ", Enumerable.Repeat("Heat the oil in a large pan and fry the onion until soft.", 30));
var chunks = TranslationService.SplitIntoChunks(longText, 450);
Check(chunks.Count > 1 && chunks.All(c => System.Text.Encoding.UTF8.GetByteCount(c) <= 450),
    "M10: MyMemory - teks panjang dipecah maksimal 450 byte");
var m10Reminders = ExpiryReminderService.BuildReminders(new[] { Bahan("Susu", 1, -1), Bahan("Roti", 2, 2) }, today);
var ntfyBody = NotificationService.BuildMessage(m10Reminders);
Check(ntfyBody.Split('\n').Length == 2 && ntfyBody.Contains("[Kedaluwarsa]") && ntfyBody.Contains("Roti"),
    "M10: ntfy - isi notifikasi satu baris per bahan");
Check(NotificationService.BuildTitle(m10Reminders).All(c => c < 128), "M10: ntfy - judul notifikasi ASCII");
Check(TheMealDBApiService.Singular("Shallots") == "shallot" && TheMealDBApiService.Singular("Eggs") == "egg"
    && TheMealDBApiService.Singular("Tomatoes") == "tomato" && TheMealDBApiService.Singular("Rice") == "rice",
    "M10: pencocokan bahan tunggal/jamak");
using (var meal = System.Text.Json.JsonDocument.Parse("""
    {
      "idMeal":"1","strMeal":"Contoh","strInstructions":"Masak.",
      "strIngredient1":" Eggs ","strMeasure1":"4",
      "strIngredient2":" ", "strMeasure2":"tidak digunakan",
      "strIngredient3":"Olive Oil","strMeasure3":" 2 tbsp ",
      "strIngredient4":"Spinach","strMeasure4":null
    }
    """))
{
    var parsed = TheMealDBApiService.ParseRecipe(meal.RootElement, ["Telur", "Bayam"]);
    Check(parsed.IngredientDetails.SequenceEqual(new[]
    {
        new RecipeIngredient("Eggs", "4", true),
        new RecipeIngredient("Olive Oil", "2 tbsp", false),
        new RecipeIngredient("Spinach", "", true)
    }), "TheMealDB: takaran tetap berpasangan dengan bahan dan stok");
}
var envFile = Path.GetTempFileName();
try
{
    File.WriteAllText(envFile, "# konfigurasi uji\nOTHER_KEY=abaikan\nFOODSAVE_CONNECTION_STRING=\"Host=localhost;Password=a=b#c\"\n");
    Check(EnvironmentFile.ReadValue(envFile, "FOODSAVE_CONNECTION_STRING") == "Host=localhost;Password=a=b#c", ".env mempertahankan tanda sama dengan dan hash dalam nilai");
    Check(EnvironmentFile.ReadValue(envFile, "MISSING_KEY") == null, ".env tanpa key menghasilkan null");
    File.WriteAllText(envFile, "FOODSAVE_CONNECTION_STRING=\"\"\n");
    Check(EnvironmentFile.ReadValue(envFile, "FOODSAVE_CONNECTION_STRING") == null, ".env kosong belum dianggap konfigurasi siap");
}
finally { File.Delete(envFile); }

// Lanjutan Modul 10: pengingat otomatis terjadwal (ntfy scheduled delivery)
var nowAuto = new DateTimeOffset(new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Local));
FoodItem BahanAuto(int id, int stock, DateTime expiry) => new()
{
    FoodID = id, NamaMakanan = "Uji" + id, Kategori = "Uji", Jumlah = stock,
    TanggalPembelian = expiry.AddDays(-5), TanggalKedaluwarsa = expiry
};
var rencana = ScheduledReminderService.Plan(new[]
{
    BahanAuto(1, 2, new DateTime(2026, 12, 3)),  // H-2 = 1 Des 08.00 -> masuk jendela 3 hari -> dijadwalkan
    BahanAuto(2, 2, new DateTime(2026, 12, 20)), // H-2 = 18 Des -> lebih dari 3 hari -> menunggu
    BahanAuto(3, 0, new DateTime(2026, 12, 3)),  // stok habis -> tidak dijadwalkan
    BahanAuto(4, 1, new DateTime(2026, 12, 1)),  // H-2 = 29 Nov -> sudah lewat -> tidak dijadwalkan
}, userId: 7, now: nowAuto, daysBefore: 2, hour: 8);
Check(rencana.Count == 1 && rencana[0].Food.FoodID == 1, "Auto: hanya bahan dalam jendela 3 hari yang dijadwalkan");
Check(rencana[0].SequenceId == "foodsave-u7-f1", "Auto: ID urutan unik per pengguna dan bahan");
Check(rencana[0].RemindAt.LocalDateTime == new DateTime(2026, 12, 1, 8, 0, 0), "Auto: waktu kirim = H-2 pukul 08.00");

var testConnection = Environment.GetEnvironmentVariable("FOODSAVE_TEST_CONNECTION_STRING");
if (!string.IsNullOrWhiteSpace(testConnection))
{
    Environment.SetEnvironmentVariable("FOODSAVE_CONNECTION_STRING", testConnection);
    var repository = new FoodSaveRepository();
    await repository.InitializeAsync();
    await using (var connection = new NpgsqlConnection(testConnection))
    {
        await connection.OpenAsync();
        await using var query = new NpgsqlCommand("SELECT user_id,nama,email,password_hash FROM users LIMIT 0; SELECT food_id,user_id,nama_makanan,kategori,jumlah,tanggal_pembelian,tanggal_kedaluwarsa,is_archived FROM food_items LIMIT 0; SELECT history_id,food_id,tanggal_penggunaan,jumlah_terpakai,status_penggunaan FROM usage_history LIMIT 0; SELECT recipe_id,user_id,meal_api_id,nama_resep,tanggal_akses FROM recipe_history LIMIT 0", connection);
        await query.ExecuteNonQueryAsync();
        Check(true, "D: koneksi PostgreSQL dan query seluruh tabel berhasil");
    }
    var suffix = Guid.NewGuid().ToString("N");
    var emailA = "test-a-" + suffix + "@example.test";
    var emailB = "test-b-" + suffix + "@example.test";
    var updatedEmailB = "test-b-updated-" + suffix + "@example.test";
    try
    {
        var a = await repository.RegisterAsync("Pengguna A", emailA, "rahasia-123");
        var b = await repository.RegisterAsync("Pengguna B", emailB, "rahasia-123");
        await repository.SaveFoodAsync(a.UserID, food);
        var aFood = (await repository.GetFoodsAsync(a.UserID)).Single();
        Check((await repository.GetFoodsAsync(b.UserID)).Count == 0, "isolasi daftar stok");
        Check(await ThrowsAsync(() => repository.ArchiveFoodAsync(b.UserID, aFood.FoodID)), "tolak hapus lintas akun");
        Check(await ThrowsAsync(() => repository.RecordUsageAsync(b.UserID, aFood.FoodID, 1, "Digunakan")), "tolak penggunaan lintas akun");
        Check(await ThrowsAsync(() => repository.RecordUsageAsync(a.UserID, aFood.FoodID, 3, "Digunakan")), "tolak penggunaan melebihi stok");
        await repository.RecordUsageAsync(a.UserID, aFood.FoodID, 1, "Digunakan");
        Check((await repository.GetFoodsAsync(a.UserID)).Single().Jumlah == 1, "stok berkurang atomik");
        Check((await repository.GetUsageAsync(a.UserID)).Count == 1 && (await repository.GetUsageAsync(b.UserID)).Count == 0, "isolasi riwayat");

        var successFood = await AddFoodAsync(repository, a.UserID, "Skenario A", 10);
        await repository.RecordUsageAsync(a.UserID, successFood.FoodID, 2, "Digunakan");
        await CheckStateAsync(repository, a.UserID, successFood.FoodID, 8, 1, "A: 10 - 2 = 8, satu riwayat");
        var entry = (await repository.GetUsageAsync(a.UserID)).Single(h => h.FoodID == successFood.FoodID);
        Check(entry.JumlahTerpakai == 2 && entry.StatusPenggunaan == "Digunakan", "A: isi riwayat sesuai permintaan");

        var insufficientFood = await AddFoodAsync(repository, a.UserID, "Skenario B", 2);
        Check(await ThrowsAsync(() => repository.RecordUsageAsync(a.UserID, insufficientFood.FoodID, 5, "Digunakan")), "B: stok tidak cukup ditolak");
        await CheckStateAsync(repository, a.UserID, insufficientFood.FoodID, 2, 0, "B: stok 2 dan tanpa riwayat setelah penolakan");

        foreach (var invalidAmount in new[] { 0, -1 })
        {
            var rejected = false;
            try { await repository.RecordUsageAsync(a.UserID, insufficientFood.FoodID, invalidAmount, "Digunakan"); }
            catch (ArgumentException) { rejected = true; }
            Check(rejected, $"C: jumlah {invalidAmount} ditolak");
            await CheckStateAsync(repository, a.UserID, insufficientFood.FoodID, 2, 0, "C: tidak ada perubahan database");
        }
        Check(await ThrowsAsync(() => repository.RecordUsageAsync(b.UserID, insufficientFood.FoodID, 1, "Digunakan")), "kepemilikan: penggunaan lintas akun ditolak");
        await CheckStateAsync(repository, a.UserID, insufficientFood.FoodID, 2, 0, "kepemilikan: stok dan riwayat tetap");
        Check(await ThrowsAsync(() => repository.RecordUsageAsync(a.UserID, 0, 1, "Digunakan")), "bahan tidak ditemukan ditolak");

        await repository.RecordUsageAsync(a.UserID, insufficientFood.FoodID, 1, "Dibuang");
        await CheckStateAsync(repository, a.UserID, insufficientFood.FoodID, 1, 1, "pembuangan mengurangi stok dan mencatat riwayat");
        Check((await repository.GetUsageAsync(a.UserID)).Single(h => h.FoodID == insufficientFood.FoodID).StatusPenggunaan == "Dibuang", "status pembuangan tersimpan");
        await repository.ArchiveFoodAsync(a.UserID, insufficientFood.FoodID);
        Check(await ThrowsAsync(() => repository.RecordUsageAsync(a.UserID, insufficientFood.FoodID, 1, "Digunakan")), "bahan arsip ditolak");
        Check((await repository.GetUsageAsync(a.UserID)).Any(h => h.FoodID == insufficientFood.FoodID), "pengarsipan mempertahankan riwayat");
        Check((await repository.GetArchivedFoodsAsync(a.UserID)).Single().FoodID == insufficientFood.FoodID &&
            (await repository.GetArchivedFoodsAsync(b.UserID)).Count == 0, "arsip hanya terlihat oleh pemilik");
        Check(await ThrowsAsync(() => repository.RestoreFoodAsync(b.UserID, insufficientFood.FoodID)), "pulihkan lintas akun ditolak");
        await repository.RestoreFoodAsync(a.UserID, insufficientFood.FoodID);
        await CheckStateAsync(repository, a.UserID, insufficientFood.FoodID, 1, 1, "pulihkan bahan dengan stok dan riwayatnya");
        Check((await repository.GetArchivedFoodsAsync(a.UserID)).Count == 0, "bahan yang dipulihkan keluar dari arsip");

        Check(await ThrowsAsync(() => repository.UpdateUsageAsync(b.UserID, entry.HistoryID, 1, "Dibuang")), "koreksi riwayat lintas akun ditolak");
        Check(await ThrowsAsync(() => repository.DeleteUsageAsync(b.UserID, entry.HistoryID)), "hapus riwayat penggunaan lintas akun ditolak");
        Check(await ThrowsAsync(() => repository.UpdateUsageAsync(a.UserID, entry.HistoryID, 11, "Dibuang")), "koreksi yang melebihi stok ditolak");
        await CheckStateAsync(repository, a.UserID, successFood.FoodID, 8, 1, "koreksi yang ditolak tidak mengubah stok atau riwayat");
        await repository.UpdateUsageAsync(a.UserID, entry.HistoryID, 4, "Dibuang");
        await CheckStateAsync(repository, a.UserID, successFood.FoodID, 6, 1, "koreksi stok mengurangi selisih dua unit");
        var edited = (await repository.GetUsageAsync(a.UserID)).Single(h => h.HistoryID == entry.HistoryID);
        Check(edited.JumlahTerpakai == 4 && edited.StatusPenggunaan == "Dibuang" &&
            edited.TanggalPenggunaan == entry.TanggalPenggunaan, "koreksi mempertahankan waktu catatan");
        await repository.UpdateUsageAsync(a.UserID, entry.HistoryID, 1, "Digunakan");
        await CheckStateAsync(repository, a.UserID, successFood.FoodID, 9, 1, "koreksi yang mengurangi pemakaian mengembalikan selisih stok");
        var undo = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ =>
            ThrowsAsync(() => repository.DeleteUsageAsync(a.UserID, entry.HistoryID))));
        Check(undo.Count(rejected => rejected) == 1, "pembatalan bersamaan hanya berhasil sekali");
        await CheckStateAsync(repository, a.UserID, successFood.FoodID, 10, 0, "batalkan penggunaan mengembalikan stok dan menghapus catatan");

        var recipe = new Recipe { ApiID = "52772", NamaResep = "Resep uji" };
        await repository.RecordRecipeAccessAsync(a.UserID, recipe);
        var recipeHistory = (await repository.GetRecipeHistoryAsync(a.UserID)).Single();
        Check(await ThrowsAsync(() => repository.DeleteRecipeHistoryAsync(b.UserID, recipeHistory.RecipeID)), "hapus riwayat resep lintas akun ditolak");
        await repository.DeleteRecipeHistoryAsync(a.UserID, recipeHistory.RecipeID);
        Check((await repository.GetRecipeHistoryAsync(a.UserID)).Count == 0, "pemilik dapat menghapus riwayat resep");

        var concurrentFood = await AddFoodAsync(repository, a.UserID, "Permintaan bersamaan", 2);
        var attempts = await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
        {
            try { await repository.RecordUsageAsync(a.UserID, concurrentFood.FoodID, 2, "Digunakan"); return true; }
            catch (InvalidOperationException) { return false; }
        }));
        Check(attempts.Count(success => success) == 1, "dua permintaan bersamaan: hanya satu berhasil");
        await CheckStateAsync(repository, a.UserID, concurrentFood.FoodID, 0, 1, "permintaan bersamaan: stok tidak negatif, satu riwayat");

        Check(await ThrowsAsync(() => repository.UpdateProfileAsync(b.UserID, "Akun Uji", updatedEmailB, "salah", null)), "ubah profil menolak kata sandi lama yang salah");
        var ignoredPassword = await repository.UpdateProfileAsync(b.UserID, "Nama Uji", emailB, "rahasia-123", null);
        Check(ignoredPassword.Nama == "Nama Uji" && await repository.LoginAsync(emailB, "rahasia-123") is not null,
            "ubah nama tanpa kata sandi baru mempertahankan login");
        try
        {
            await repository.UpdateProfileAsync(b.UserID, "Nama Uji", emailA, "rahasia-123", null);
            Check(false, "email duplikat ditolak");
        }
        catch (ArgumentException) { Check(true, "email duplikat ditolak"); }
        var updated = await repository.UpdateProfileAsync(b.UserID, "Akun Uji", updatedEmailB, "rahasia-123", "rahasia-baru");
        Check(updated.Email == updatedEmailB && (await repository.LoginAsync(updatedEmailB, "rahasia-baru"))?.UserID == b.UserID &&
            await repository.LoginAsync(updatedEmailB, "rahasia-123") is null &&
            await repository.LoginAsync(emailB, "rahasia-baru") is null, "ubah email dan kata sandi memperbarui login");
        var deletedFood = await AddFoodAsync(repository, b.UserID, "Stok akun yang diuji", 2);
        await repository.RecordUsageAsync(b.UserID, deletedFood.FoodID, 1, "Digunakan");
        await repository.ArchiveFoodAsync(b.UserID, deletedFood.FoodID);
        await repository.RecordRecipeAccessAsync(b.UserID, recipe);
        Check(await ThrowsAsync(() => repository.DeleteAccountAsync(b.UserID, "salah")), "hapus akun menolak kata sandi salah");
        Check((await repository.GetUsageAsync(b.UserID)).Count == 1, "hapus akun yang ditolak mempertahankan data");
        await repository.DeleteAccountAsync(b.UserID, "rahasia-baru");
        Check(await repository.LoginAsync(updatedEmailB, "rahasia-baru") is null &&
            (await repository.GetArchivedFoodsAsync(b.UserID)).Count == 0 &&
            (await repository.GetUsageAsync(b.UserID)).Count == 0 &&
            (await repository.GetRecipeHistoryAsync(b.UserID)).Count == 0 &&
            await repository.LoginAsync(emailA, "rahasia-123") is not null, "hapus akun menghapus data sendiri dan melindungi akun lain");
    }
    finally
    {
        await using var connection = new NpgsqlConnection(testConnection);
        await connection.OpenAsync();
        await using var cleanup = new NpgsqlCommand("DELETE FROM usage_history WHERE food_id IN (SELECT food_id FROM food_items WHERE user_id IN (SELECT user_id FROM users WHERE email IN (@a,@b,@updated))); DELETE FROM users WHERE email IN (@a,@b,@updated)", connection);
        cleanup.Parameters.AddWithValue("a", emailA);
        cleanup.Parameters.AddWithValue("b", emailB);
        cleanup.Parameters.AddWithValue("updated", updatedEmailB);
        await cleanup.ExecuteNonQueryAsync();
    }
}
else
{
    Console.WriteLine("SKIP: tes A-D PostgreSQL belum dijalankan; atur FOODSAVE_TEST_CONNECTION_STRING ke database khusus pengujian.");
    if (args.Contains("--require-database")) Environment.ExitCode = 1;
}

static async Task<FoodItem> AddFoodAsync(FoodSaveRepository repository, int userId, string name, int quantity)
{
    await repository.SaveFoodAsync(userId, new FoodItem
    {
        NamaMakanan = name, Kategori = "Pengujian", Jumlah = quantity,
        TanggalPembelian = DateTime.Today, TanggalKedaluwarsa = DateTime.Today.AddDays(7)
    });
    return (await repository.GetFoodsAsync(userId)).Single(f => f.NamaMakanan == name);
}

static async Task CheckStateAsync(FoodSaveRepository repository, int userId, int foodId, int stock, int historyCount, string name)
{
    var item = (await repository.GetFoodsAsync(userId)).Single(f => f.FoodID == foodId);
    var history = (await repository.GetUsageAsync(userId)).Where(h => h.FoodID == foodId).ToList();
    Check(item.Jumlah == stock && history.Count == historyCount, name);
}

static async Task<bool> ThrowsAsync(Func<Task> action)
{
    try { await action(); return false; }
    catch (InvalidOperationException) { return true; }
}
