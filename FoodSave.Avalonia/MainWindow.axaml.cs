using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using FoodSave.Models;
using FoodSave.Services;

namespace FoodSave.AvaloniaApp;

public partial class MainWindow : Window
{
    private readonly IFoodSaveRepository _repository;
    private readonly User _user;
    private readonly TextBlock _stockCount;
    private readonly TextBlock _expiringCount;
    private readonly TextBlock _expiredCount;
    private readonly TextBlock _priorityEmpty;
    private readonly TextBlock _stockMessage;
    private readonly TextBox _search;
    private readonly ListBox _priority;
    private readonly ListBox _foodsList;
    private readonly TabControl _tabs;
    private readonly RecipePanel _recipePanel;
    private List<FoodItem> _foods = new();

    public MainWindow(IFoodSaveRepository repository, User user)
    {
        AvaloniaXamlLoader.Load(this);
        _repository = repository;
        _user = user;
        _stockCount = this.FindControl<TextBlock>("StockCountText")!;
        _expiringCount = this.FindControl<TextBlock>("ExpiringCountText")!;
        _expiredCount = this.FindControl<TextBlock>("ExpiredCountText")!;
        _priorityEmpty = this.FindControl<TextBlock>("PriorityEmptyText")!;
        _stockMessage = this.FindControl<TextBlock>("StockMessageText")!;
        _search = this.FindControl<TextBox>("SearchBox")!;
        _priority = this.FindControl<ListBox>("PriorityList")!;
        _foodsList = this.FindControl<ListBox>("FoodsList")!;
        _tabs = this.FindControl<TabControl>("MainTabs")!;
        _recipePanel = this.FindControl<RecipePanel>("RecipeWorkspace")!;
        this.FindControl<TextBlock>("GreetingText")!.Text = "Halo, " + user.Nama;
        this.FindControl<TextBlock>("ProfileName")!.Text = user.Nama;
        this.FindControl<TextBlock>("ProfileEmail")!.Text = user.Email;
        Opened += async (_, _) => await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        try
        {
            _foods = await _repository.GetFoodsAsync(_user.UserID);
            _recipePanel.SetStock(_foods);
            var active = _foods.Where(food => food.Jumlah > 0).ToList();
            _stockCount.Text = active.Count.ToString();
            _expiringCount.Text = active.Count(food => food.Status is "Hari ini" or "Segera kedaluwarsa").ToString();
            _expiredCount.Text = active.Count(food => food.Status == "Kedaluwarsa").ToString();
            var priority = active.Where(food => food.Status != "Aman").OrderBy(food => food.TanggalKedaluwarsa).ToList();
            _priority.ItemsSource = priority;
            _priorityEmpty.IsVisible = priority.Count == 0;
            ApplyFilter();
        }
        catch (Exception ex)
        {
            _stockMessage.Text = ex.Message;
        }
    }

    private void ApplyFilter()
    {
        var query = _search.Text?.Trim() ?? "";
        var items = _foods.Where(food => food.NamaMakanan.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        _foodsList.ItemsSource = items;
        _stockMessage.Text = items.Count == 0 ? "Belum ada bahan yang cocok dengan pencarian." : "Pilih bahan untuk mengubahnya.";
    }

    private void Filter_Changed(object? sender, TextChangedEventArgs e)
    {
        if (_foodsList is not null) ApplyFilter();
    }

    private async void AddFood_Click(object? sender, RoutedEventArgs e)
    {
        var item = await new FoodEditorWindow().ShowDialog<FoodItem?>(this);
        if (item is null) return;
        try
        {
            await _repository.SaveFoodAsync(_user.UserID, item);
            await RefreshAsync();
            _tabs.SelectedIndex = 1;
        }
        catch (Exception ex) { _stockMessage.Text = ex.Message; }
    }

    private async void EditFood_Click(object? sender, RoutedEventArgs e)
    {
        if (_foodsList.SelectedItem is not FoodItem selected)
        {
            _stockMessage.Text = "Pilih bahan pada daftar terlebih dahulu.";
            return;
        }
        var item = await new FoodEditorWindow(selected).ShowDialog<FoodItem?>(this);
        if (item is null) return;
        try
        {
            await _repository.SaveFoodAsync(_user.UserID, item);
            await RefreshAsync();
        }
        catch (Exception ex) { _stockMessage.Text = ex.Message; }
    }

    private void GoStock_Click(object? sender, RoutedEventArgs e) => _tabs.SelectedIndex = 1;

    private void GoRecipes_Click(object? sender, RoutedEventArgs e) => _tabs.SelectedIndex = 2;

    private void Logout_Click(object? sender, RoutedEventArgs e)
    {
        var login = new LoginWindow();
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = login;
        login.Show();
        Close();
    }
}
