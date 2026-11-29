using System.Windows;

namespace FoodSave.Views;

public partial class ConfirmDeleteDialog : Window
{
    public ConfirmDeleteDialog(string foodName)
    {
        InitializeComponent();
        MessageText.Text =
            $"{foodName} akan dihapus dari daftar stok. Riwayat penggunaannya tetap tersimpan.";
    }

    private void Delete_Click(object sender, RoutedEventArgs e) => DialogResult = true;
    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
