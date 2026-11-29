using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using FoodSave.Models;
using FoodSave.Services;

namespace FoodSave.AvaloniaApp;

public partial class LoginWindow : Window
{
    private readonly TextBox _name;
    private readonly TextBox _email;
    private readonly TextBox _password;
    private readonly TextBlock _modeTitle;
    private readonly TextBlock _error;
    private readonly StackPanel _namePanel;
    private readonly Button _submit;
    private readonly Button _switch;
    private IFoodSaveRepository? _repository;
    private bool _register;

    public LoginWindow()
    {
        AvaloniaXamlLoader.Load(this);
        _name = this.FindControl<TextBox>("NameBox")!;
        _email = this.FindControl<TextBox>("EmailBox")!;
        _password = this.FindControl<TextBox>("PasswordBox")!;
        _modeTitle = this.FindControl<TextBlock>("ModeTitle")!;
        _error = this.FindControl<TextBlock>("ErrorText")!;
        _namePanel = this.FindControl<StackPanel>("NamePanel")!;
        _submit = this.FindControl<Button>("SubmitButton")!;
        _switch = this.FindControl<Button>("SwitchButton")!;
        _submit.IsEnabled = false;
        Opened += InitializeRepository;
    }

    private async void InitializeRepository(object? sender, EventArgs e)
    {
        try
        {
            _repository = new LocalFoodSaveRepository();
            await _repository.InitializeAsync();
            _submit.IsEnabled = true;
        }
        catch (Exception ex)
        {
            _error.Text = "Penyimpanan lokal belum siap: " + ex.Message;
            _submit.IsEnabled = false;
        }
    }

    private void Switch_Click(object? sender, RoutedEventArgs e)
    {
        _register = !_register;
        _namePanel.IsVisible = _register;
        _modeTitle.Text = _register ? "Buat akun" : "Masuk ke akun";
        _submit.Content = _register ? "Daftar" : "Masuk";
        _switch.Content = _register ? "Sudah punya akun? Masuk" : "Belum punya akun? Daftar";
        _error.Text = "";
    }

    private void Close_Click(object? sender, RoutedEventArgs e) => Close();

    private async void Submit_Click(object? sender, RoutedEventArgs e)
    {
        if (_repository is null) return;
        _submit.IsEnabled = false;
        _error.Text = "";
        try
        {
            User? user;
            if (_register)
            {
                user = await _repository.RegisterAsync(_name.Text ?? "", _email.Text ?? "", _password.Text ?? "");
            }
            else
            {
                var login = new LoginRequest(_email.Text ?? "", _password.Text ?? "");
                if (!await login.LoginAsync(_repository))
                {
                    _error.Text = "Email atau kata sandi salah.";
                    return;
                }
                user = login.AuthenticatedUser;
            }
            if (user is null) return;
            var main = new MainWindow(_repository, user);
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                desktop.MainWindow = main;
            main.Show();
            Close();
        }
        catch (Exception ex)
        {
            _error.Text = ex.Message;
        }
        finally
        {
            _submit.IsEnabled = true;
        }
    }
}
