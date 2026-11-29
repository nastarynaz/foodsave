using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using FoodSave.Models;
using FoodSave.Services;

namespace FoodSave.Views;

public partial class MainWindow : Window
{
    private readonly FoodSaveRepository _repository;
    private readonly TranslationService _translator = new();
    private readonly NotificationService _notifier = new();
    private readonly TheMealDBApiService _recipes;
    private List<ExpiryReminder> _priority = new();
    private Recipe? _selectedRecipe;
    private readonly User _user;
    private List<FoodItem> _foods = new();
    private bool _ready;

    // Sidebar elements live inside the TabControl ControlTemplate (separate XAML namescope).
    private TextBlock GreetingText = null!;
    private TextBlock SidebarEmail = null!;

    public MainWindow(FoodSaveRepository repository, User user)
    {
        InitializeComponent();
        _recipes    = new TheMealDBApiService(_translator);
        _repository = repository;
        _user       = user;
        ProfileName.Text  = user.Nama;
        ProfileEmail.Text = user.Email;
        Loaded += async (_, _) =>
        {
            _ready = true;
            HookSidebar(user);
            await RefreshAsync();
        };
    }

    private void HookSidebar(User user)
    {
        GreetingText = (TextBlock)MainTabs.Template.FindName("GreetingText", MainTabs);
        SidebarEmail = (TextBlock)MainTabs.Template.FindName("SidebarEmail", MainTabs);
        GreetingText.Text = user.Nama;
        SidebarEmail.Text = user.Email;
    }

    // ══════════════════════════════════════════════════════════════
    //  REFRESH
    // ══════════════════════════════════════════════════════════════
    private async Task RefreshAsync()
    {
        try
        {
            _foods = await _repository.GetFoodsAsync(_user.UserID);
            var active = _foods.Where(f => f.Jumlah > 0).ToList();

            // ── stock counts (dashboard stat cards) ──
            StockCountText.Text    = active.Count.ToString();
            ExpiringCountText.Text = active.Count(f => f.Status is "Hari ini" or "Segera kedaluwarsa").ToString();
            ExpiredCountText.Text  = $"Sudah kedaluwarsa: {active.Count(f => f.Status == "Kedaluwarsa")}";

            // ── stok tab summary cards ──
            SafeCountText.Text        = active.Count(f => f.Status == "Aman").ToString();
            SoonCountText.Text        = active.Count(f => f.Status is "Hari ini" or "Segera kedaluwarsa").ToString();
            ExpiredSummaryText.Text   = active.Count(f => f.Status == "Kedaluwarsa").ToString();

            // ── priority list ──
            var priority = ExpiryReminderService.BuildReminders(active, DateTime.Today);
            _priority = priority;
            PriorityGrid.ItemsSource     = priority;
            PriorityEmptyText.Visibility = priority.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            // ── stock / filter tab ──
            RebuildCategories();
            ApplyFilter();

            // ── usage stats ──
            var usage   = await _repository.GetUsageAsync(_user.UserID);
            UsageGrid.ItemsSource = usage;

            var used     = usage.Where(h => h.StatusPenggunaan == "Digunakan").Sum(h => h.JumlahTerpakai);
            var wasted   = usage.Where(h => h.StatusPenggunaan == "Dibuang").Sum(h => h.JumlahTerpakai);
            var total    = used + wasted;
            var remaining = active.Sum(f => f.Jumlah);

            StatisticsText.Text    = $"Digunakan: {used} unit     •     Dibuang: {wasted} unit";
            TotalUsedText.Text     = $"{used} unit";
            TotalWastedText.Text   = $"{wasted} unit";
            SavedPercentText.Text  = total > 0
                ? $"{(int)Math.Round(used * 100.0 / total)}%"
                : "–";

            // ── donut + legend ──
            DrawDonut(used, wasted, remaining);

            // ── recipe history ──
            RecipeHistoryGrid.ItemsSource = await _repository.GetRecipeHistoryAsync(_user.UserID);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    // ══════════════════════════════════════════════════════════════
    //  DONUT CHART + LEGEND
    // ══════════════════════════════════════════════════════════════
    private void DrawDonut(double used, double wasted, double remaining)
    {
        DonutCanvas.Children.Clear();

        double total = used + wasted + remaining;

        if (total <= 0)
        {
            DonutCanvas.Children.Add(MakeArc(90, 90, 74, 32, 0, 359.99,
                (SolidColorBrush)FindResource("Brush.BorderSlate")));
            LegendUsedText.Text      = "Terpakai –";
            LegendWastedText.Text    = "Terbuang –";
            LegendRemainingText.Text = "Masih Ada –";
            return;
        }

        var brushUsed      = (SolidColorBrush)FindResource("Brush.Primary");
        var brushWasted    = (SolidColorBrush)FindResource("Brush.ChartRed");
        var brushRemaining = (SolidColorBrush)FindResource("Brush.ChartAmber");

        double start = -90;

        void Slice(double value, SolidColorBrush brush)
        {
            if (value <= 0) return;
            double sweep = Math.Min(value / total * 360.0, 359.99);
            DonutCanvas.Children.Add(MakeArc(90, 90, 74, 32, start, sweep, brush));
            start += sweep;
        }

        Slice(used,      brushUsed);
        Slice(wasted,    brushWasted);
        Slice(remaining, brushRemaining);

        int pUsed      = (int)Math.Round(used      / total * 100);
        int pWasted    = (int)Math.Round(wasted    / total * 100);
        int pRemaining = (int)Math.Round(remaining / total * 100);

        LegendUsedText.Text      = $"Terpakai {pUsed}%";
        LegendWastedText.Text    = $"Terbuang {pWasted}%";
        LegendRemainingText.Text = $"Masih Ada {pRemaining}%";
    }

    private static Path MakeArc(double cx, double cy, double r, double thickness,
                                 double startDeg, double sweepDeg, SolidColorBrush brush)
    {
        double s = startDeg  * Math.PI / 180.0;
        double e = (startDeg + sweepDeg) * Math.PI / 180.0;

        var seg = new ArcSegment
        {
            Point          = new Point(cx + r * Math.Cos(e), cy + r * Math.Sin(e)),
            Size           = new Size(r, r),
            SweepDirection = SweepDirection.Clockwise,
            IsLargeArc     = sweepDeg > 180,
        };

        var fig = new PathFigure { StartPoint = new Point(cx + r * Math.Cos(s), cy + r * Math.Sin(s)), IsClosed = false };
        fig.Segments.Add(seg);

        var geo = new PathGeometry();
        geo.Figures.Add(fig);

        return new Path
        {
            Data               = geo,
            Stroke             = brush,
            StrokeThickness    = thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap   = PenLineCap.Round
        };
    }

    // ══════════════════════════════════════════════════════════════
    //  FILTER / CATEGORIES
    // ══════════════════════════════════════════════════════════════
    private void RebuildCategories()
    {
        var selected = (CategoryFilter.SelectedItem as ComboBoxItem)?.Content?.ToString();
        CategoryFilter.Items.Clear();
        CategoryFilter.Items.Add(new ComboBoxItem { Content = "Semua kategori" });
        foreach (var cat in _foods.Select(f => f.Kategori)
                                  .Distinct(StringComparer.OrdinalIgnoreCase)
                                  .OrderBy(c => c))
            CategoryFilter.Items.Add(new ComboBoxItem { Content = cat });
        CategoryFilter.SelectedItem =
            CategoryFilter.Items.Cast<ComboBoxItem>()
                          .FirstOrDefault(i => i.Content?.ToString() == selected)
            ?? CategoryFilter.Items[0];
    }

    private void ApplyFilter()
    {
        if (!_ready) return;
        var search   = SearchBox.Text.Trim();
        var category = (CategoryFilter.SelectedItem as ComboBoxItem)?.Content?.ToString();
        var status   = (StatusFilter.SelectedItem  as ComboBoxItem)?.Content?.ToString();
        var filtered = _foods.Where(f =>
            f.NamaMakanan.Contains(search, StringComparison.CurrentCultureIgnoreCase)
            && (category is null or "Semua kategori" || f.Kategori == category)
            && (status   is null or "Semua status"   || f.Status   == status))
            .ToList();
        FoodsGrid.ItemsSource     = filtered;
        StockEmptyText.Visibility = filtered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        StockFooterText.Text      = $"Menampilkan {filtered.Count} bahan";
    }

    private void Filter_Changed(object sender, EventArgs e) => ApplyFilter();

    // ══════════════════════════════════════════════════════════════
    //  FOOD CRUD  (row-action buttons pass FoodItem via Tag/DataContext)
    // ══════════════════════════════════════════════════════════════

    // Helper: get FoodItem from row-action button's Tag, fall back to FoodsGrid.SelectedItem
    private static FoodItem? FoodFromSender(object sender) =>
        sender is FrameworkElement fe && fe.Tag is FoodItem f ? f
        : null;

    private async void AddFood_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new FoodDialog { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Result == null) return;
        try
        {
            await _repository.SaveFoodAsync(_user.UserID, dialog.Result);
            await RefreshAsync();
            MainTabs.SelectedIndex = 1;
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void EditFood_Click(object sender, RoutedEventArgs e)
    {
        var food = FoodFromSender(sender) ?? FoodsGrid.SelectedItem as FoodItem;
        if (food == null) { SelectFoodMessage(); return; }
        var dialog = new FoodDialog(food) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Result == null) return;
        try { await _repository.SaveFoodAsync(_user.UserID, dialog.Result); await RefreshAsync(); }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void UseFood_Click(object sender, RoutedEventArgs e)
    {
        var food = FoodFromSender(sender) ?? FoodsGrid.SelectedItem as FoodItem;
        if (food == null) { SelectFoodMessage(); return; }
        if (food.Jumlah == 0) { MessageBox.Show(this, "Stok bahan ini sudah habis."); return; }
        var dialog = new UsageDialog(food) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        try
        {
            await _repository.RecordUsageAsync(_user.UserID, food.FoodID, dialog.Amount, dialog.Status);
            await RefreshAsync();
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void DeleteFood_Click(object sender, RoutedEventArgs e)
    {
        var food = FoodFromSender(sender) ?? FoodsGrid.SelectedItem as FoodItem;
        if (food == null) { SelectFoodMessage(); return; }
        var confirm = new ConfirmDeleteDialog(food.NamaMakanan) { Owner = this };
        if (confirm.ShowDialog() != true) return;
        try { await _repository.ArchiveFoodAsync(_user.UserID, food.FoodID); await RefreshAsync(); }
        catch (Exception ex) { ShowError(ex); }
    }

    // ══════════════════════════════════════════════════════════════
    //  RECIPES
    // ══════════════════════════════════════════════════════════════
    private void GoRecipes_Click(object sender, RoutedEventArgs e) => MainTabs.SelectedIndex = 2;

    // MouseLeftButtonUp handler for the green "Cari resep" card in the Stok summary row
    private void GoRecipes_Click_Border(object sender, MouseButtonEventArgs e) => MainTabs.SelectedIndex = 2;

    private async void LoadRecipes_Click(object sender, RoutedEventArgs e)
    {
        RecipeMessage.Text      = "Mencari resep…";
        RecipesGrid.ItemsSource = null;
        try
        {
            var recipes = await _recipes.FetchRecipesAsync(_foods);
            RecipesGrid.ItemsSource = recipes;
            RecipeMessage.Text = recipes.Count == 0
                ? "Belum ada resep yang cocok. Coba tambah bahan lain."
                : $"{recipes.Count} resep ditemukan. Pilih resep untuk melihat bahan dan langkahnya.";
            if (_recipes.LastTranslations.Count > 0)
                RecipeMessage.Text += "\nDiterjemahkan otomatis (MyMemory): " +
                    string.Join(", ", _recipes.LastTranslations.Select(t => $"{t.Key} → {t.Value}"));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
                                       or System.Text.Json.JsonException)
        {
            RecipeMessage.Text = "Gagal mengambil resep. Periksa koneksi internet dan coba lagi.";
        }
    }

    private async void RecipesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RecipesGrid.SelectedItem is not Recipe recipe) return;
        _selectedRecipe = recipe;
        TranslateButton.IsEnabled = true;
        TranslateButton.Content   = "Terjemahkan langkah ke Bahasa Indonesia";
        RecipeTitle.Text  = recipe.NamaResep;
        MatchedText.Text  = "Ada di stok: " + (recipe.MatchedIngredients.Count == 0
            ? "belum ada yang terdeteksi"
            : string.Join(", ", recipe.MatchedIngredients));
        MissingText.Text  = "Bahan tambahan: " + (recipe.MissingIngredients.Count == 0
            ? "tidak ada yang terdeteksi"
            : string.Join(", ", recipe.MissingIngredients));
        InstructionsText.Text = recipe.Instructions;
        RecipeImage.Source    = Uri.TryCreate(recipe.ImageURL, UriKind.Absolute, out var uri)
            ? new BitmapImage(uri) : null;
        try
        {
            await _repository.RecordRecipeAccessAsync(_user.UserID, recipe);
            RecipeHistoryGrid.ItemsSource = await _repository.GetRecipeHistoryAsync(_user.UserID);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void TranslateInstructions_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedRecipe is not { } recipe) return;
        TranslateButton.IsEnabled = false;
        TranslateButton.Content   = "Menerjemahkan…";
        var translated = await _translator.ToIndonesianAsync(recipe.Instructions);
        if (_selectedRecipe != recipe) return;
        if (translated == null)
        {
            TranslateButton.IsEnabled = true;
            TranslateButton.Content   = "Terjemahkan langkah ke Bahasa Indonesia";
            MessageBox.Show(this,
                "Gagal menerjemahkan. Periksa koneksi internet atau kuota harian MyMemory, lalu coba lagi.",
                "FoodSave", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        InstructionsText.Text   = translated;
        TranslateButton.Content = "Sudah diterjemahkan (MyMemory)";
    }

    // ══════════════════════════════════════════════════════════════
    //  REMINDERS
    // ══════════════════════════════════════════════════════════════
    private async void SendReminders_Click(object sender, RoutedEventArgs e)
    {
        if (!_notifier.IsConfigured)
        {
            MessageBox.Show(this,
                "Topik ntfy belum diatur. Isi bagian \"Ntfy\" → \"Topic\" di appsettings.json, lalu buka ulang FoodSave.",
                "FoodSave", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (_priority.Count == 0)
        {
            MessageBox.Show(this, "Tidak ada bahan yang perlu diingatkan saat ini.",
                "FoodSave", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        SendReminderButton.IsEnabled = false;
        try
        {
            var sent = await _notifier.SendRemindersAsync(_priority);
            MessageBox.Show(this,
                $"Pengingat {sent} bahan terkirim ke topik ntfy \"{_notifier.Topic}\".",
                "FoodSave", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            MessageBox.Show(this, "Gagal mengirim notifikasi. Periksa koneksi internet dan coba lagi.",
                "FoodSave", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { SendReminderButton.IsEnabled = true; }
    }

    // ══════════════════════════════════════════════════════════════
    //  TAB CHANGE
    // ══════════════════════════════════════════════════════════════
    private async void MainTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || e.Source != MainTabs) return;
        if (MainTabs.SelectedIndex is 0 or 3) await RefreshAsync();
    }

    // ══════════════════════════════════════════════════════════════
    //  AUTH
    // ══════════════════════════════════════════════════════════════
    private void Logout_Click(object sender, RoutedEventArgs e)
    {
        var login = new LoginWindow();
        Application.Current.MainWindow = login;
        login.Show();
        Close();
    }

    // ══════════════════════════════════════════════════════════════
    //  HELPERS
    // ══════════════════════════════════════════════════════════════
    private void SelectFoodMessage() =>
        MessageBox.Show(this, "Pilih bahan pada tabel stok terlebih dahulu.");

    private void ShowError(Exception ex) =>
        MessageBox.Show(this, ex.Message, "FoodSave", MessageBoxButton.OK, MessageBoxImage.Warning);
}
