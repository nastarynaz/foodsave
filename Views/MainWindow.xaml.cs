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
    private readonly ScheduledReminderService _scheduler = new();
    private readonly TheMealDBApiService _recipes;
    private List<ExpiryReminder> _priority = new();
    private Recipe? _selectedRecipe;
    private User _user;
    private List<FoodItem> _foods = new();
    private FoodItem[] _recipeStock = [];
    private int _recipeStockVersion;
    private bool _searchingRecipes;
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
        UpdateProfileDisplay();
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
            UpdateRecipeStock();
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

            // ── pengingat otomatis terjadwal (ntfy) — berjalan di latar belakang ──
            _ = SyncScheduledRemindersAsync();

            // ── stock / filter tab ──
            RebuildCategories();
            ApplyFilter();

            // ── usage stats ──
            var usage   = await _repository.GetUsageAsync(_user.UserID);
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
            FillHistory(usage, (int)used, (int)wasted, (int)remaining);

            // ── recipe history ──
            RecipeHistoryGrid.ItemsSource = await _repository.GetRecipeHistoryAsync(_user.UserID);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    // ══════════════════════════════════════════════
    //  RIWAYAT & STATISTIK
    // ══════════════════════════════════════════════
    private void FillHistory(List<UsageHistory> usage, int used, int wasted, int remaining)
    {
        var total = used + wasted;
        UsedKpiText.Text = used.ToString();
        WastedKpiText.Text = $"{wasted} unit";
        UsedPctText.Text = total > 0 ? $"{Math.Round(used * 100.0 / total)}% dari semua catatan" : "Belum ada catatan";
        WastedPctText.Text = total > 0 ? $"{Math.Round(wasted * 100.0 / total)}% dari semua catatan" : "Belum ada catatan";

        var topWaste = usage.Where(h => h.StatusPenggunaan == "Dibuang")
            .GroupBy(h => _foods.FirstOrDefault(f => f.FoodID == h.FoodID)?.Kategori ?? "Lainnya")
            .Select(g => new { Kategori = g.Key, Jumlah = g.Sum(h => h.JumlahTerpakai) })
            .OrderByDescending(g => g.Jumlah)
            .FirstOrDefault();
        WasteCategoryText.Text = topWaste?.Kategori ?? "-";
        WasteCategorySub.Text = topWaste != null && wasted > 0
            ? $"Penyumbang {Math.Round(topWaste.Jumlah * 100.0 / wasted)}% bahan terbuang"
            : "Belum ada bahan terbuang";

        UsageGrid.ItemsSource = usage;
        ActivityEmptyText.Visibility = usage.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        ProfileStockText.Text = remaining.ToString();
        ProfileUsedText.Text = used.ToString();
        ProfileWastedText.Text = wasted.ToString();

        DrawWeeklyChart(usage);
    }

    private void DrawWeeklyChart(List<UsageHistory> usage)
    {
        WeeklyChart.Children.Clear();
        WeeklyChart.ColumnDefinitions.Clear();
        var today = DateTime.Today;
        var weeks = Enumerable.Range(0, 4).Select(i =>
        {
            var start = today.AddDays(-27 + 7 * i);
            var end = start.AddDays(7);
            var inWeek = usage.Where(h => h.TanggalPenggunaan.Date >= start && h.TanggalPenggunaan.Date < end).ToList();
            return (Label: $"{start:dd MMM} – {end.AddDays(-1):dd MMM}",
                    Used: inWeek.Where(h => h.StatusPenggunaan == "Digunakan").Sum(h => h.JumlahTerpakai),
                    Wasted: inWeek.Where(h => h.StatusPenggunaan == "Dibuang").Sum(h => h.JumlahTerpakai));
        }).ToList();

        var max = Math.Max(1, weeks.Max(w => Math.Max(w.Used, w.Wasted)));
        var green = (Brush)FindResource("Brush.Primary");
        var red = (Brush)FindResource("Brush.ChartRed");
        var muted = (Brush)FindResource("Brush.Muted");

        for (var i = 0; i < weeks.Count; i++)
        {
            var w = weeks[i];
            WeeklyChart.ColumnDefinitions.Add(new ColumnDefinition());
            var column = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
            var bars = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom
            };
            bars.Children.Add(MakeBar(w.Used, max, green));
            bars.Children.Add(MakeBar(w.Wasted, max, red));
            column.Children.Add(bars);
            column.Children.Add(new TextBlock
            {
                Text = w.Label, FontSize = 11, Foreground = muted,
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0)
            });
            Grid.SetColumn(column, i);
            WeeklyChart.Children.Add(column);
        }
    }

    private static FrameworkElement MakeBar(int value, int max, Brush fill)
    {
        const double area = 130;
        var height = value == 0 ? 2 : Math.Max(4, value * area / max);
        var bar = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(4, 0, 4, 0) };
        bar.Children.Add(new TextBlock
        {
            Text = value.ToString(), FontSize = 11, Foreground = fill,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 2)
        });
        bar.Children.Add(new Border { Width = 36, Height = height, Background = fill, CornerRadius = new CornerRadius(6, 6, 0, 0) });
        return bar;
    }

    private void ShowUsageTab_Click(object sender, MouseButtonEventArgs e) => SetHistoryTab(false);
    private void ShowRecipeTab_Click(object sender, MouseButtonEventArgs e) => SetHistoryTab(true);

    private void SetHistoryTab(bool recipes)
    {
        UsagePanel.Visibility = recipes ? Visibility.Collapsed : Visibility.Visible;
        RecipeHistoryPanel.Visibility = recipes ? Visibility.Visible : Visibility.Collapsed;
        var primary = (Brush)FindResource("Brush.Primary");
        var muted = (Brush)FindResource("Brush.Muted");
        UsageTabBorder.BorderBrush = recipes ? Brushes.Transparent : primary;
        RecipeTabBorder.BorderBrush = recipes ? primary : Brushes.Transparent;
        UsageTabText.Foreground = recipes ? muted : primary;
        RecipeTabText.Foreground = recipes ? primary : muted;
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

    private async void ViewArchive_Click(object sender, RoutedEventArgs e)
    {
        await RunActionAsync(sender, async () =>
        {
            var foods = await _repository.GetArchivedFoodsAsync(_user.UserID);
            if (foods.Count == 0)
            {
                MessageBox.Show(this, "Belum ada bahan yang diarsipkan.", "Arsip Bahan");
                return;
            }
            var dialog = new ArchivedFoodsDialog(foods) { Owner = this };
            if (dialog.ShowDialog() == true && dialog.SelectedFood is { } food)
            {
                await _repository.RestoreFoodAsync(_user.UserID, food.FoodID);
                await RefreshAsync();
            }
        });
    }

    private async void EditUsage_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not UsageHistory usage) return;
        var dialog = new UsageDialog(usage) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        await RunActionAsync(sender, async () =>
        {
            await _repository.UpdateUsageAsync(_user.UserID, usage.HistoryID, dialog.Amount, dialog.Status);
            await RefreshAsync();
        });
    }

    private async void UndoUsage_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not UsageHistory usage ||
            !ConfirmChange($"Hapus catatan {usage.NamaMakanan}? Jumlah pada catatan akan dikembalikan ke stok.", "Batalkan Penggunaan"))
            return;
        await RunActionAsync(sender, async () =>
        {
            await _repository.DeleteUsageAsync(_user.UserID, usage.HistoryID);
            await RefreshAsync();
        });
    }

    private async void DeleteRecipeHistory_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not RecipeHistory recipe ||
            !ConfirmChange($"Hapus {recipe.NamaResep} dari riwayat?", "Hapus Riwayat Resep"))
            return;
        await RunActionAsync(sender, async () =>
        {
            await _repository.DeleteRecipeHistoryAsync(_user.UserID, recipe.RecipeID);
            RecipeHistoryGrid.ItemsSource = await _repository.GetRecipeHistoryAsync(_user.UserID);
        });
    }

    private bool ConfirmChange(string message, string title) =>
        MessageBox.Show(this, message, title, MessageBoxButton.YesNo, MessageBoxImage.Question,
            MessageBoxResult.No) == MessageBoxResult.Yes;

    private async Task RunActionAsync(object sender, Func<Task> action)
    {
        var control = (Control)sender;
        control.IsEnabled = false;
        try { await action(); }
        catch (Exception ex) { ShowError(ex); }
        finally { control.IsEnabled = true; }
    }

    // ══════════════════════════════════════════════════════════════
    //  RECIPES
    // ══════════════════════════════════════════════════════════════
    private void GoRecipes_Click(object sender, RoutedEventArgs e) => MainTabs.SelectedIndex = 2;

    // MouseLeftButtonUp handler for the green "Cari resep" card in the Stok summary row
    private void GoRecipes_Click_Border(object sender, MouseButtonEventArgs e) => MainTabs.SelectedIndex = 2;

    private void UpdateRecipeStock()
    {
        var stock = TheMealDBApiService.AvailableStock(_foods, DateTime.Today);
        if (!_recipeStock.Select(RecipeStockKey).SequenceEqual(stock.Select(RecipeStockKey)))
        {
            _recipeStockVersion++;
            RecipesList.ItemsSource = null;
            RecipeMessage.Text = "Cari resep menggunakan stok terkini.";
        }
        _recipeStock = stock;
        RecipeStockItems.ItemsSource = stock;
        RecipeStockSummary.Text = stock.Length == 0
            ? "Belum ada bahan yang bisa dipakai. Tambahkan bahan di tab Stok."
            : $"{stock.Length} bahan aktif untuk rekomendasi resep";
        RecipeSearchButton.IsEnabled = !_searchingRecipes && stock.Length > 0;
    }

    private static (int Id, string Name, int Amount, DateTime Expiry) RecipeStockKey(FoodItem food) =>
        (food.FoodID, food.NamaMakanan, food.Jumlah, food.TanggalKedaluwarsa.Date);

    private async void LoadRecipes_Click(object sender, RoutedEventArgs e)
    {
        if (_searchingRecipes || _recipeStock.Length == 0) return;
        _searchingRecipes = true;
        var version = _recipeStockVersion;
        RecipeSearchButton.IsEnabled = false;
        RecipeMessage.Text = "Mencari resep…";
        RecipesList.ItemsSource = null;
        try
        {
            var recipes = await _recipes.FetchRecipesAsync(_recipeStock);
            if (version != _recipeStockVersion) return;
            RecipesList.ItemsSource = recipes;
            RecipeMessage.Text = recipes.Count == 0
                ? "Belum ada resep yang cocok dengan stokmu. Tambahkan bahan lain lalu coba lagi."
                : $"{recipes.Count} resep ditemukan. Klik \"Lihat Resep\" untuk melihat bahan dan langkahnya.";
            if (_recipes.LastTranslations.Count > 0)
                RecipeMessage.Text += "\nDiterjemahkan otomatis (MyMemory): " +
                    string.Join(", ", _recipes.LastTranslations.Select(t => $"{t.Key} → {t.Value}"));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            if (version == _recipeStockVersion)
                RecipeMessage.Text = "Gagal mengambil resep. Periksa koneksi internet dan coba lagi.";
        }
        finally
        {
            _searchingRecipes = false;
            RecipeSearchButton.IsEnabled = _recipeStock.Length > 0;
        }
    }

    private async void OpenRecipe_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not Recipe recipe) return;
        _selectedRecipe = recipe;
        try
        {
            await _repository.RecordRecipeAccessAsync(_user.UserID, recipe);
            RecipeHistoryGrid.ItemsSource = await _repository.GetRecipeHistoryAsync(_user.UserID);
        }
        catch (Exception ex) { ShowError(ex); }
        new RecipeDetailWindow(recipe, _translator) { Owner = this }.ShowDialog();
    }

    // ══════════════════════════════════════════════════════════════
    //  REMINDERS
    // ══════════════════════════════════════════════════════════════
    /// <summary>
    /// Menyamakan jadwal pengingat di server ntfy dengan stok terbaru.
    /// Gagal (offline/ntfy error) tidak mengganggu UI; akan dicoba lagi saat data dimuat ulang.
    /// </summary>
    private async Task SyncScheduledRemindersAsync()
    {
        try
        {
            await _scheduler.SyncAsync(_user.UserID, _foods);
        }
        catch (Exception)
        {
            // Diabaikan dengan sengaja: pengingat otomatis bersifat "best effort".
        }
    }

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
        if (MainTabs.SelectedIndex is 0 or 2 or 3) await RefreshAsync();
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

    private async void EditProfile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ProfileDialog(_user) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        await RunActionAsync(sender, async () =>
        {
            _user = await _repository.UpdateProfileAsync(_user.UserID, dialog.ProfileName, dialog.Email,
                dialog.CurrentPassword, dialog.NewPassword);
            UpdateProfileDisplay();
            HookSidebar(_user);
        });
    }

    private async void DeleteAccount_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ProfileDialog(_user, delete: true) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        await RunActionAsync(sender, async () =>
        {
            await _repository.DeleteAccountAsync(_user.UserID, dialog.CurrentPassword);
            Logout_Click(sender, e);
        });
    }

    private void UpdateProfileDisplay()
    {
        ProfileName.Text = _user.Nama;
        ProfileEmail.Text = _user.Email;
        ProfileInitial.Text = string.IsNullOrWhiteSpace(_user.Nama) ? "?" : _user.Nama.Trim()[0].ToString().ToUpper();
    }

    // ══════════════════════════════════════════════════════════════
    //  HELPERS
    // ══════════════════════════════════════════════════════════════
    private void SelectFoodMessage() =>
        MessageBox.Show(this, "Pilih bahan pada tabel stok terlebih dahulu.");

    private void ShowError(Exception ex) =>
        MessageBox.Show(this, ex.Message, "FoodSave", MessageBoxButton.OK, MessageBoxImage.Warning);
}
