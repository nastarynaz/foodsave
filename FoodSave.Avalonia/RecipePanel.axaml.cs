using System.Net.Http;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using FoodSave.Models;
using FoodSave.Services;

namespace FoodSave.AvaloniaApp;

public partial class RecipePanel : UserControl
{
    private static readonly HttpClient ImageClient = new() { Timeout = TimeSpan.FromSeconds(8) };
    private readonly TheMealDBApiService _recipes = new(new TranslationService());
    private FoodItem[] _foods = [];
    private int _stockVersion;
    private bool _searching;
    private Bitmap? _thumbnail;

    public Func<Recipe, Task>? SaveAccessAsync { get; set; }

    public RecipePanel()
    {
        InitializeComponent();
        SetStock([]);
    }

    public void SetStock(IEnumerable<FoodItem> foods)
    {
        var active = TheMealDBApiService.AvailableStock(foods, DateTime.Today);
        if (!_foods.Select(StockKey).SequenceEqual(active.Select(StockKey)))
        {
            _stockVersion++;
            RecipeResults.ItemsSource = null;
            RecipeMessage.Text = "Cari resep menggunakan stok terkini.";
            ClearDetail();
        }
        _foods = active;
        StockItems.ItemsSource = active;
        StockSummary.Text = active.Length == 0
            ? "Belum ada bahan yang bisa dipakai. Tambahkan bahan di tab Stok."
            : $"{active.Length} bahan aktif untuk rekomendasi resep";
        SearchRecipesButton.IsEnabled = !_searching && active.Length > 0;
    }

    private static (int Id, string Name, int Amount, DateTime Expiry) StockKey(FoodItem food) =>
        (food.FoodID, food.NamaMakanan, food.Jumlah, food.TanggalKedaluwarsa.Date);

    private async void FindRecipes_Click(object? sender, RoutedEventArgs e)
    {
        if (_searching || _foods.Length == 0) return;
        _searching = true;
        var version = _stockVersion;
        SearchRecipesButton.IsEnabled = false;
        RecipeResults.ItemsSource = null;
        ClearDetail();
        RecipeMessage.Text = "Mencari resep di TheMealDB…";
        try
        {
            var recipes = await _recipes.FetchRecipesAsync(_foods);
            if (version != _stockVersion) return;
            RecipeResults.ItemsSource = recipes;
            RecipeMessage.Text = recipes.Count == 0
                ? "Belum ada resep yang cocok dengan stok ini."
                : $"{recipes.Count} resep, diurutkan berdasarkan kecocokan bahan.";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            if (version == _stockVersion) RecipeMessage.Text = "TheMealDB tidak dapat diakses. Coba lagi.";
        }
        finally
        {
            _searching = false;
            SearchRecipesButton.IsEnabled = _foods.Length > 0;
        }
    }

    private void OpenRecipe_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: Recipe recipe }) RecipeResults.SelectedItem = recipe;
    }

    private async void Recipe_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (RecipeResults.SelectedItem is not Recipe recipe)
        {
            ClearDetail();
            return;
        }
        ClearDetail();
        RecipeDetail.IsVisible = true;
        DetailHint.IsVisible = false;
        RecipeName.Text = recipe.NamaResep;
        MatchedIngredients.ItemsSource = FormatIngredients(recipe, inStock: true);
        MissingIngredients.ItemsSource = FormatIngredients(recipe, inStock: false);
        var paragraphs = recipe.Instructions.ReplaceLineEndings("\n").Split('\n',
            StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        RecipeInstructions.Text = paragraphs.Length == 0
            ? "TheMealDB belum menyediakan langkah memasak."
            : string.Join("\n\n", paragraphs);

        var photo = ShowPhotoAsync(recipe);
        if (SaveAccessAsync is { } save)
        {
            try
            {
                await save(recipe);
                if (ReferenceEquals(RecipeResults.SelectedItem, recipe)) ShowHistoryMessage("Resep tersimpan di riwayat.");
            }
            catch
            {
                if (ReferenceEquals(RecipeResults.SelectedItem, recipe)) ShowHistoryMessage("Riwayat belum berhasil disimpan.");
            }
        }
        await photo;
    }

    private static string[] FormatIngredients(Recipe recipe, bool inStock)
    {
        var labels = recipe.IngredientDetails.Where(i => i.InStock == inStock)
            .Select(i => i.Description).ToArray();
        return labels.Length > 0 ? labels : ["Tidak ada"];
    }

    private async Task ShowPhotoAsync(Recipe recipe)
    {
        if (!Uri.TryCreate(recipe.ImageURL, UriKind.Absolute, out var url) ||
            url.Scheme != Uri.UriSchemeHttps || url.Host != "www.themealdb.com") return;
        try
        {
            var bytes = await ImageClient.GetByteArrayAsync(new Uri(url.AbsoluteUri.TrimEnd('/') + "/small"));
            if (!ReferenceEquals(RecipeResults.SelectedItem, recipe)) return;
            using var stream = new MemoryStream(bytes);
            _thumbnail = new Bitmap(stream);
            RecipePhoto.Source = _thumbnail;
            PhotoFrame.IsVisible = true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or ArgumentException or InvalidOperationException or IOException)
        {
            // The image is optional. The recipe text remains available.
        }
    }

    private void ShowHistoryMessage(string message)
    {
        HistoryMessage.Text = message;
        HistoryMessage.IsVisible = true;
    }

    private void ClearDetail()
    {
        RecipeDetail.IsVisible = false;
        DetailHint.IsVisible = true;
        HistoryMessage.IsVisible = false;
        PhotoFrame.IsVisible = false;
        RecipePhoto.Source = null;
        _thumbnail?.Dispose();
        _thumbnail = null;
    }
}
