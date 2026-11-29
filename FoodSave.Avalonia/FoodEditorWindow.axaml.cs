using System.Globalization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using FoodSave.Models;

namespace FoodSave.AvaloniaApp;

public partial class FoodEditorWindow : Window
{
    private readonly int _foodId;
    private readonly TextBox _name;
    private readonly TextBox _category;
    private readonly TextBox _quantity;
    private readonly TextBox _purchase;
    private readonly TextBox _expiry;
    private readonly TextBlock _error;

    public FoodEditorWindow(FoodItem? source = null)
    {
        AvaloniaXamlLoader.Load(this);
        _foodId = source?.FoodID ?? 0;
        _name = this.FindControl<TextBox>("NameBox")!;
        _category = this.FindControl<TextBox>("CategoryBox")!;
        _quantity = this.FindControl<TextBox>("QuantityBox")!;
        _purchase = this.FindControl<TextBox>("PurchaseBox")!;
        _expiry = this.FindControl<TextBox>("ExpiryBox")!;
        _error = this.FindControl<TextBlock>("ErrorText")!;
        this.FindControl<TextBlock>("Heading")!.Text = source is null ? "Tambah bahan" : "Ubah bahan";
        _name.Text = source?.NamaMakanan ?? "";
        _category.Text = source?.Kategori ?? "";
        _quantity.Text = source?.Jumlah.ToString() ?? "1";
        _purchase.Text = (source?.TanggalPembelian ?? DateTime.Today).ToString("yyyy-MM-dd");
        _expiry.Text = (source?.TanggalKedaluwarsa ?? DateTime.Today.AddDays(7)).ToString("yyyy-MM-dd");
    }

    private void Save_Click(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_name.Text) || string.IsNullOrWhiteSpace(_category.Text) ||
            !int.TryParse(_quantity.Text, out var quantity) || quantity <= 0 ||
            !DateTime.TryParseExact(_purchase.Text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var purchase) ||
            !DateTime.TryParseExact(_expiry.Text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var expiry) ||
            expiry < purchase)
        {
            _error.Text = "Isi nama, kategori, jumlah positif, dan tanggal yang benar.";
            return;
        }
        Close(new FoodItem
        {
            FoodID = _foodId,
            NamaMakanan = _name.Text.Trim(),
            Kategori = _category.Text.Trim(),
            Jumlah = quantity,
            TanggalPembelian = purchase,
            TanggalKedaluwarsa = expiry
        });
    }

    private void Cancel_Click(object? sender, RoutedEventArgs e) => Close(null);
}
