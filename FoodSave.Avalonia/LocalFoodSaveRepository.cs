using System.Net.Mail;
using System.Text.Json;
using FoodSave.Models;
using FoodSave.Services;

namespace FoodSave.AvaloniaApp;

/// <summary>Local persistence for the macOS desktop version.</summary>
public sealed class LocalFoodSaveRepository : IFoodSaveRepository
{
    private readonly string _path;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private LocalFoodSaveState _state = new();
    private bool _loaded;

    public LocalFoodSaveRepository(string? dataDirectory = null)
    {
        var directory = dataDirectory
            ?? Environment.GetEnvironmentVariable("FOODSAVE_DATA_DIR")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FoodSave");
        _path = Path.Combine(directory, "foodsave.json");
    }

    public async Task InitializeAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (_loaded) return;
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            if (File.Exists(_path))
            {
                _state = JsonSerializer.Deserialize<LocalFoodSaveState>(await File.ReadAllTextAsync(_path))
                    ?? throw new InvalidDataException("Berkas data FoodSave tidak valid.");
            }
            else
            {
                await SaveAsync();
            }
            _loaded = true;
        }
        finally { _gate.Release(); }
    }

    public async Task<User> RegisterAsync(string name, string email, string password)
    {
        name = name.Trim();
        email = email.Trim().ToLowerInvariant();
        if (name.Length is < 2 or > 120 || !MailAddress.TryCreate(email, out var address) ||
            address.Address != email || email.Length > 254 || password.Length < 8)
            throw new ArgumentException("Isi nama, email valid, dan kata sandi minimal 8 karakter.");
        await InitializeAsync();
        await _gate.WaitAsync();
        try
        {
            if (_state.Users.Any(user => user.Email == email))
                throw new ArgumentException("Email sudah terdaftar.");
            var user = new LocalUserRecord
            {
                UserID = _state.Users.Select(existing => existing.UserID).DefaultIfEmpty().Max() + 1,
                Nama = name,
                Email = email,
                PasswordHash = PasswordService.Hash(password)
            };
            _state.Users.Add(user);
            await SaveAsync();
            return new User { UserID = user.UserID, Nama = user.Nama, Email = user.Email };
        }
        finally { _gate.Release(); }
    }

    public async Task<User?> LoginAsync(string email, string password)
    {
        await InitializeAsync();
        await _gate.WaitAsync();
        try
        {
            var user = _state.Users.FirstOrDefault(stored => stored.Email == email.Trim().ToLowerInvariant());
            return user is not null && PasswordService.Verify(password, user.PasswordHash)
                ? new User { UserID = user.UserID, Nama = user.Nama, Email = user.Email }
                : null;
        }
        finally { _gate.Release(); }
    }

    public async Task<List<FoodItem>> GetFoodsAsync(int userId)
    {
        await InitializeAsync();
        await _gate.WaitAsync();
        try
        {
            return _state.Foods.Where(food => food.UserID == userId)
                .OrderBy(food => food.TanggalKedaluwarsa).ThenBy(food => food.NamaMakanan)
                .Select(CopyFood).ToList();
        }
        finally { _gate.Release(); }
    }

    public async Task SaveFoodAsync(int userId, FoodItem item)
    {
        item.NamaMakanan = item.NamaMakanan.Trim();
        item.Kategori = item.Kategori.Trim();
        InventoryRules.Validate(item);
        await InitializeAsync();
        await _gate.WaitAsync();
        try
        {
            if (_state.Users.All(user => user.UserID != userId))
                throw new InvalidOperationException("Pengguna tidak ditemukan.");
            if (item.FoodID == 0)
            {
                _state.Foods.Add(new FoodItem
                {
                    FoodID = _state.Foods.Select(food => food.FoodID).DefaultIfEmpty().Max() + 1,
                    UserID = userId,
                    NamaMakanan = item.NamaMakanan,
                    Kategori = item.Kategori,
                    Jumlah = item.Jumlah,
                    TanggalPembelian = item.TanggalPembelian,
                    TanggalKedaluwarsa = item.TanggalKedaluwarsa
                });
            }
            else
            {
                var index = _state.Foods.FindIndex(food => food.FoodID == item.FoodID && food.UserID == userId);
                if (index < 0) throw new InvalidOperationException("Bahan tidak ditemukan.");
                _state.Foods[index] = new FoodItem
                {
                    FoodID = item.FoodID,
                    UserID = userId,
                    NamaMakanan = item.NamaMakanan,
                    Kategori = item.Kategori,
                    Jumlah = item.Jumlah,
                    TanggalPembelian = item.TanggalPembelian,
                    TanggalKedaluwarsa = item.TanggalKedaluwarsa
                };
            }
            await SaveAsync();
        }
        finally { _gate.Release(); }
    }

    private static FoodItem CopyFood(FoodItem food) => new()
    {
        FoodID = food.FoodID,
        UserID = food.UserID,
        NamaMakanan = food.NamaMakanan,
        Kategori = food.Kategori,
        Jumlah = food.Jumlah,
        TanggalPembelian = food.TanggalPembelian,
        TanggalKedaluwarsa = food.TanggalKedaluwarsa
    };

    private async Task SaveAsync()
    {
        var temporary = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(_state, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temporary, _path, true);
    }
}

public sealed class LocalFoodSaveState
{
    public List<LocalUserRecord> Users { get; set; } = new();
    public List<FoodItem> Foods { get; set; } = new();
}

public sealed class LocalUserRecord
{
    public int UserID { get; set; }
    public string Nama { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
}
