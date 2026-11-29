using System.Windows;
using System.Windows.Controls;
using FoodSave.Models;

namespace FoodSave.Views;

public partial class UsageDialog : Window
{
    private readonly int? _stock;
    public int    Amount { get; private set; }
    public string Status { get; private set; } = "";

    public UsageDialog(FoodItem food)
    {
        InitializeComponent();
        _stock          = food.Jumlah;
        SubHeading.Text = $"{food.NamaMakanan} · stok {food.Jumlah} unit";
    }

    public UsageDialog(UsageHistory usage)
    {
        InitializeComponent();
        Title = "Koreksi penggunaan";
        Heading.Text = "Koreksi Penggunaan";
        SubHeading.Text = usage.NamaMakanan;
        AmountBox.Text = usage.JumlahTerpakai.ToString();
        StatusBox.SelectedIndex = usage.StatusPenggunaan == "Dibuang" ? 1 : 0;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(AmountBox.Text, out var amount) || amount <= 0)
        {
            ErrorText.Text = "Masukkan jumlah positif.";
            return;
        }
        if (_stock is int stock && amount > stock)
        {
            ErrorText.Text = $"Jumlah harus antara 1 dan {stock}.";
            return;
        }
        Amount = amount;
        Status = ((ComboBoxItem)StatusBox.SelectedItem).Content.ToString() ?? "Digunakan";
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
