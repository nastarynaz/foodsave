using System.Windows;
using FoodSave.Models;

namespace FoodSave.Views;

public partial class ProfileDialog : Window
{
    public string ProfileName => NameInput.Text;
    public string Email => EmailInput.Text;
    public string CurrentPassword => CurrentPasswordInput.Password;
    public string? NewPassword => NewPasswordInput.Password is { Length: > 0 } password ? password : null;

    public ProfileDialog(User user, bool delete = false)
    {
        InitializeComponent();
        NameInput.Text = user.Nama;
        EmailInput.Text = user.Email;
        if (delete)
        {
            Title = Heading.Text = "Hapus Akun";
            ProfileFields.Visibility = Visibility.Collapsed;
            DeleteNotice.Visibility = Visibility.Visible;
            ConfirmButton.Content = "Hapus akun permanen";
            ConfirmButton.Style = (Style)FindResource("Button.Danger");
        }
        Loaded += (_, _) =>
        {
            if (delete) CurrentPasswordInput.Focus();
            else NameInput.Focus();
        };
    }

    private void Confirm_Click(object sender, RoutedEventArgs e)
    {
        if (CurrentPassword.Length == 0)
        {
            ErrorText.Text = "Masukkan kata sandi saat ini.";
            return;
        }
        DialogResult = true;
    }
}
