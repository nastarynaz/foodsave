using System.IO;
using FoodSave.Models;
using Npgsql;
using NpgsqlTypes;

namespace FoodSave.Services;

public sealed class FoodSaveRepository
{
    private readonly string _connectionString;

    public FoodSaveRepository()
    {
        _connectionString = AppSettings.ConnectionString
            ?? throw new InvalidOperationException("Koneksi database belum diatur. Isi FOODSAVE_CONNECTION_STRING di .env atau ConnectionStrings:FoodSave di appsettings.json.");
    }

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var connection = new NpgsqlConnection(_connectionString);
        try
        {
            await connection.OpenAsync();
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    public async Task InitializeAsync()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Database", "schema.sql");
        var sql = await File.ReadAllTextAsync(path);
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<User> RegisterAsync(string name, string email, string password)
    {
        (name, email) = ValidateProfile(name, email);
        ValidatePassword(password);
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand("INSERT INTO users(nama,email,password_hash) VALUES(@name,@email,@hash) RETURNING user_id", connection);
        command.Parameters.AddWithValue("name", name);
        command.Parameters.AddWithValue("email", email);
        command.Parameters.AddWithValue("hash", PasswordService.Hash(password));
        try
        {
            var id = (int)(await command.ExecuteScalarAsync() ?? throw new InvalidOperationException("Registrasi gagal."));
            return new User { UserID = id, Nama = name, Email = email };
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new ArgumentException("Email sudah terdaftar.");
        }
    }

    public async Task<User?> LoginAsync(string email, string password)
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand("SELECT user_id,nama,email,password_hash FROM users WHERE email=@email", connection);
        command.Parameters.AddWithValue("email", email.Trim().ToLowerInvariant());
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync() || !PasswordService.Verify(password, reader.GetString(3))) return null;
        return new User { UserID = reader.GetInt32(0), Nama = reader.GetString(1), Email = reader.GetString(2) };
    }

    public async Task<User> UpdateProfileAsync(int userId, string name, string email, string currentPassword, string? newPassword)
    {
        (name, email) = ValidateProfile(name, email);
        if (newPassword is not null) ValidatePassword(newPassword);
        await using var connection = await OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        var hash = await VerifyAccountAsync(connection, transaction, userId, currentPassword);
        await using var update = new NpgsqlCommand("""
            UPDATE users SET nama=@name,email=@email,password_hash=@hash WHERE user_id=@user
            """, connection, transaction);
        update.Parameters.AddWithValue("user", userId);
        update.Parameters.AddWithValue("name", name);
        update.Parameters.AddWithValue("email", email);
        update.Parameters.AddWithValue("hash", newPassword is null ? hash : PasswordService.Hash(newPassword));
        try
        {
            await update.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new ArgumentException("Email sudah terdaftar.");
        }
        return new User { UserID = userId, Nama = name, Email = email };
    }

    public async Task DeleteAccountAsync(int userId, string currentPassword)
    {
        await using var connection = await OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await VerifyAccountAsync(connection, transaction, userId, currentPassword);

        // Stock operations also lock food rows before changing their history.
        await using var remove = new NpgsqlCommand("""
            SELECT food_id FROM food_items WHERE user_id=@user ORDER BY food_id FOR UPDATE;
            DELETE FROM usage_history h USING food_items f WHERE h.food_id=f.food_id AND f.user_id=@user;
            DELETE FROM users WHERE user_id=@user;
            """, connection, transaction);
        remove.Parameters.AddWithValue("user", userId);
        await remove.ExecuteNonQueryAsync();
        await transaction.CommitAsync();
    }

    private static async Task<string> VerifyAccountAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        int userId, string password)
    {
        await using var read = new NpgsqlCommand("SELECT password_hash FROM users WHERE user_id=@user FOR UPDATE", connection, transaction);
        read.Parameters.AddWithValue("user", userId);
        if (await read.ExecuteScalarAsync() is not string hash || !PasswordService.Verify(password, hash))
            throw new InvalidOperationException("Kata sandi saat ini tidak cocok atau akun tidak tersedia.");
        return hash;
    }

    private static (string Name, string Email) ValidateProfile(string name, string email)
    {
        name = name.Trim();
        email = email.Trim().ToLowerInvariant();
        if (name.Length is < 2 or > 120 || email.Length > 254 ||
            !System.Net.Mail.MailAddress.TryCreate(email, out var address) || address.Address != email)
            throw new ArgumentException("Isi nama 2–120 karakter dan email yang valid.");
        return (name, email);
    }

    private static void ValidatePassword(string password)
    {
        if (password.Length < 8)
            throw new ArgumentException("Kata sandi harus minimal 8 karakter.");
    }

    public Task<List<FoodItem>> GetFoodsAsync(int userId) => GetFoodsByArchiveStateAsync(userId, archived: false);

    public Task<List<FoodItem>> GetArchivedFoodsAsync(int userId) => GetFoodsByArchiveStateAsync(userId, archived: true);

    private async Task<List<FoodItem>> GetFoodsByArchiveStateAsync(int userId, bool archived)
    {
        var result = new List<FoodItem>();
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand("SELECT food_id,user_id,nama_makanan,kategori,jumlah,tanggal_pembelian,tanggal_kedaluwarsa FROM food_items WHERE user_id=@user AND is_archived=@archived ORDER BY tanggal_kedaluwarsa,nama_makanan", connection);
        command.Parameters.AddWithValue("user", userId);
        command.Parameters.AddWithValue("archived", archived);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) result.Add(new FoodItem
        {
            FoodID = reader.GetInt32(0), UserID = reader.GetInt32(1), NamaMakanan = reader.GetString(2),
            Kategori = reader.GetString(3), Jumlah = reader.GetInt32(4),
            TanggalPembelian = reader.GetDateTime(5), TanggalKedaluwarsa = reader.GetDateTime(6)
        });
        return result;
    }

    public async Task SaveFoodAsync(int userId, FoodItem item)
    {
        item.NamaMakanan = item.NamaMakanan.Trim(); item.Kategori = item.Kategori.Trim();
        InventoryRules.Validate(item);
        await using var connection = await OpenAsync();
        var sql = item.FoodID == 0
            ? "INSERT INTO food_items(user_id,nama_makanan,kategori,jumlah,tanggal_pembelian,tanggal_kedaluwarsa) VALUES(@user,@name,@category,@quantity,@purchase,@expiry)"
            : "UPDATE food_items SET nama_makanan=@name,kategori=@category,jumlah=@quantity,tanggal_pembelian=@purchase,tanggal_kedaluwarsa=@expiry WHERE food_id=@food AND user_id=@user AND NOT is_archived";
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("user", userId);
        command.Parameters.AddWithValue("name", item.NamaMakanan);
        command.Parameters.AddWithValue("category", item.Kategori);
        command.Parameters.AddWithValue("quantity", item.Jumlah);
        command.Parameters.AddWithValue("purchase", NpgsqlDbType.Date, item.TanggalPembelian.Date);
        command.Parameters.AddWithValue("expiry", NpgsqlDbType.Date, item.TanggalKedaluwarsa.Date);
        if (item.FoodID != 0) command.Parameters.AddWithValue("food", item.FoodID);
        if (await command.ExecuteNonQueryAsync() == 0) throw new InvalidOperationException("Bahan tidak ditemukan atau tidak dapat diubah.");
    }

    public Task ArchiveFoodAsync(int userId, int foodId) => SetFoodArchiveStateAsync(userId, foodId, archived: true);

    public Task RestoreFoodAsync(int userId, int foodId) => SetFoodArchiveStateAsync(userId, foodId, archived: false);

    private async Task SetFoodArchiveStateAsync(int userId, int foodId, bool archived)
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand("UPDATE food_items SET is_archived=@archived WHERE food_id=@food AND user_id=@user AND is_archived<>@archived", connection);
        command.Parameters.AddWithValue("food", foodId);
        command.Parameters.AddWithValue("user", userId);
        command.Parameters.AddWithValue("archived", archived);
        if (await command.ExecuteNonQueryAsync() == 0) throw new InvalidOperationException("Bahan tidak ditemukan.");
    }

    public async Task RecordUsageAsync(int userId, int foodId, int amount, string status)
    {
        InventoryRules.ValidateUsage(amount, status);
        await using var connection = await OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var read = new NpgsqlCommand("SELECT jumlah FROM food_items WHERE food_id=@food AND user_id=@user AND NOT is_archived FOR UPDATE", connection, transaction))
        {
            read.Parameters.AddWithValue("food", foodId);
            read.Parameters.AddWithValue("user", userId);
            var stock = await read.ExecuteScalarAsync();
            if (stock is not int available)
                throw new InvalidOperationException("Bahan tidak ditemukan atau tidak dapat diakses.");
            if (available < amount)
                throw new InvalidOperationException("Stok tidak cukup.");
        }
        await using var update = new NpgsqlCommand("UPDATE food_items SET jumlah=jumlah-@amount WHERE food_id=@food AND user_id=@user AND NOT is_archived AND jumlah>=@amount", connection, transaction);
        update.Parameters.AddWithValue("amount", amount);
        update.Parameters.AddWithValue("food", foodId);
        update.Parameters.AddWithValue("user", userId);
        if (await update.ExecuteNonQueryAsync() == 0) throw new InvalidOperationException("Stok tidak cukup atau bahan tidak ditemukan.");
        await using var insert = new NpgsqlCommand("INSERT INTO usage_history(food_id,jumlah_terpakai,status_penggunaan) VALUES(@food,@amount,@status)", connection, transaction);
        insert.Parameters.AddWithValue("food", foodId);
        insert.Parameters.AddWithValue("amount", amount);
        insert.Parameters.AddWithValue("status", status);
        await insert.ExecuteNonQueryAsync();
        await transaction.CommitAsync();
    }

    public async Task<List<UsageHistory>> GetUsageAsync(int userId)
    {
        var result = new List<UsageHistory>();
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand("SELECT h.history_id,h.food_id,f.nama_makanan,h.tanggal_penggunaan,h.jumlah_terpakai,h.status_penggunaan FROM usage_history h JOIN food_items f ON f.food_id=h.food_id WHERE f.user_id=@user ORDER BY h.tanggal_penggunaan DESC", connection);
        command.Parameters.AddWithValue("user", userId);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) result.Add(new UsageHistory
        {
            HistoryID = reader.GetInt32(0), FoodID = reader.GetInt32(1), NamaMakanan = reader.GetString(2),
            TanggalPenggunaan = reader.GetDateTime(3).ToLocalTime(), JumlahTerpakai = reader.GetInt32(4), StatusPenggunaan = reader.GetString(5)
        });
        return result;
    }

    public Task UpdateUsageAsync(int userId, int historyId, int amount, string status)
    {
        InventoryRules.ValidateUsage(amount, status);
        return ChangeUsageAsync(userId, historyId, (amount, status));
    }

    public Task DeleteUsageAsync(int userId, int historyId) => ChangeUsageAsync(userId, historyId, replacement: null);

    private async Task ChangeUsageAsync(int userId, int historyId, (int Amount, string Status)? replacement)
    {
        await using var connection = await OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        int foodId;
        int stock;
        await using (var lockFood = new NpgsqlCommand("""
            SELECT f.food_id,f.jumlah FROM food_items f JOIN usage_history h ON h.food_id=f.food_id
            WHERE h.history_id=@history AND f.user_id=@user FOR UPDATE OF f
            """, connection, transaction))
        {
            lockFood.Parameters.AddWithValue("history", historyId);
            lockFood.Parameters.AddWithValue("user", userId);
            await using var reader = await lockFood.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) throw new InvalidOperationException("Catatan penggunaan tidak ditemukan.");
            foodId = reader.GetInt32(0);
            stock = reader.GetInt32(1);
        }
        await using var read = new NpgsqlCommand("""
            SELECT jumlah_terpakai FROM usage_history WHERE history_id=@history AND food_id=@food FOR UPDATE
            """, connection, transaction);
        read.Parameters.AddWithValue("history", historyId);
        read.Parameters.AddWithValue("food", foodId);
        if (await read.ExecuteScalarAsync() is not int oldAmount)
            throw new InvalidOperationException("Catatan penggunaan tidak ditemukan.");

        var remaining = (long)stock + oldAmount - (replacement?.Amount ?? 0);
        if (remaining < 0) throw new InvalidOperationException("Stok tidak cukup untuk jumlah baru.");
        if (remaining > int.MaxValue) throw new InvalidOperationException("Stok setelah perubahan melebihi batas.");

        await using var updateStock = new NpgsqlCommand("UPDATE food_items SET jumlah=@stock WHERE food_id=@food", connection, transaction);
        updateStock.Parameters.AddWithValue("stock", (int)remaining);
        updateStock.Parameters.AddWithValue("food", foodId);
        await updateStock.ExecuteNonQueryAsync();

        var sql = replacement.HasValue
            ? "UPDATE usage_history SET jumlah_terpakai=@amount,status_penggunaan=@status WHERE history_id=@history"
            : "DELETE FROM usage_history WHERE history_id=@history";
        await using var change = new NpgsqlCommand(sql, connection, transaction);
        change.Parameters.AddWithValue("history", historyId);
        if (replacement is { } usage)
        {
            change.Parameters.AddWithValue("amount", usage.Amount);
            change.Parameters.AddWithValue("status", usage.Status);
        }
        await change.ExecuteNonQueryAsync();
        await transaction.CommitAsync();
    }

    public async Task RecordRecipeAccessAsync(int userId, Recipe recipe)
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand("INSERT INTO recipe_history(user_id,meal_api_id,nama_resep) VALUES(@user,@id,@name)", connection);
        command.Parameters.AddWithValue("user", userId);
        command.Parameters.AddWithValue("id", recipe.ApiID);
        command.Parameters.AddWithValue("name", recipe.NamaResep);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<List<RecipeHistory>> GetRecipeHistoryAsync(int userId)
    {
        var result = new List<RecipeHistory>();
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand("SELECT recipe_id,user_id,meal_api_id,nama_resep,tanggal_akses FROM recipe_history WHERE user_id=@user ORDER BY tanggal_akses DESC,recipe_id DESC", connection);
        command.Parameters.AddWithValue("user", userId);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) result.Add(new RecipeHistory
        {
            RecipeID = reader.GetInt32(0), UserID = reader.GetInt32(1), MealApiID = reader.GetString(2),
            NamaResep = reader.GetString(3), TanggalAkses = reader.GetDateTime(4).ToLocalTime()
        });
        return result;
    }

    public async Task DeleteRecipeHistoryAsync(int userId, int recipeId)
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand("DELETE FROM recipe_history WHERE recipe_id=@id AND user_id=@user", connection);
        command.Parameters.AddWithValue("id", recipeId);
        command.Parameters.AddWithValue("user", userId);
        if (await command.ExecuteNonQueryAsync() == 0) throw new InvalidOperationException("Riwayat resep tidak ditemukan.");
    }
}
