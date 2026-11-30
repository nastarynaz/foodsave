using System.Windows;
using System.Windows.Media.Imaging;
using FoodSave.Models;
using FoodSave.Services;

namespace FoodSave.Views;

/// <summary>Jendela detail resep: bahan cocok, bahan tambahan, langkah, dan terjemahan (MyMemory).</summary>
public partial class RecipeDetailWindow : Window
{
    private readonly Recipe _recipe;
    private readonly TranslationService _translator;

    public RecipeDetailWindow(Recipe recipe, TranslationService translator)
    {
        InitializeComponent();
        _recipe = recipe;
        _translator = translator;

        TitleText.Text = recipe.NamaResep;
        MatchedTitle.Text = $"{recipe.MatchedIngredients.Count} bahan cocok dengan stokmu";
        MatchedText.Text = FormatIngredients(recipe, inStock: true);
        MissingTitle.Text = $"{recipe.MissingIngredients.Count} bahan tambahan";
        MissingText.Text = FormatIngredients(recipe, inStock: false);
        InstructionsText.Text = recipe.Instructions;
        if (Uri.TryCreate(recipe.ImageURL, UriKind.Absolute, out var uri))
            RecipeImage.Source = new BitmapImage(uri);
    }

    private static string FormatIngredients(Recipe recipe, bool inStock)
    {
        var labels = recipe.IngredientDetails.Where(i => i.InStock == inStock).Select(i => i.Description).ToArray();
        if (labels.Length == 0)
            labels = (inStock ? recipe.MatchedIngredients : recipe.MissingIngredients).ToArray();
        return labels.Length == 0 ? "Tidak ada" : string.Join(Environment.NewLine, labels);
    }

    private async void Translate_Click(object sender, RoutedEventArgs e)
    {
        TranslateButton.IsEnabled = false;
        TranslateLabel.Text = "Menerjemahkan...";
        TranslateStatus.Text = "";
        var translated = await _translator.ToIndonesianAsync(_recipe.Instructions);
        if (translated == null)
        {
            TranslateButton.IsEnabled = true;
            TranslateLabel.Text = "Terjemahkan langkah ke Bahasa Indonesia";
            TranslateStatus.Text = "Gagal menerjemahkan. Periksa koneksi lalu coba lagi.";
            return;
        }
        InstructionsText.Text = translated;
        TranslateLabel.Text = "Sudah diterjemahkan (MyMemory)";
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
