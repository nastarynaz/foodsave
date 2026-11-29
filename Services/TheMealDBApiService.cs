using System.Net.Http;
using System.Text.Json;
using FoodSave.Models;

namespace FoodSave.Services;

public sealed class TheMealDBApiService
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static string BaseUrl => "https://www.themealdb.com/api/json/v1/" + AppSettings.MealDbKey + "/";
    private readonly TranslationService? _translator;

    /// <summary>Nama bahan yang diterjemahkan otomatis oleh MyMemory pada pencarian terakhir (asli → Inggris).</summary>
    public Dictionary<string, string> LastTranslations { get; } = new(StringComparer.OrdinalIgnoreCase);

    public TheMealDBApiService(TranslationService? translator = null) => _translator = translator;
    private static readonly Dictionary<string, string> IngredientNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ayam"] = "chicken", ["dada ayam"] = "chicken breast", ["telur"] = "egg",
        ["kentang"] = "potato", ["tomat"] = "tomato", ["bawang putih"] = "garlic",
        ["bawang bombai"] = "onion", ["wortel"] = "carrot", ["susu"] = "milk",
        ["keju"] = "cheese", ["daging sapi"] = "beef", ["ikan"] = "fish",
        ["udang"] = "prawns", ["beras"] = "rice", ["nasi"] = "rice",
        ["jamur"] = "mushrooms", ["bayam"] = "spinach", ["brokoli"] = "broccoli"
    };

    public async Task<List<Recipe>> FetchRecipesAsync(IEnumerable<FoodItem> foods)
    {
        LastTranslations.Clear();
        var names = AvailableStock(foods, DateTime.Today)
            .Select(f => f.NamaMakanan.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var available = new List<string>();
        foreach (var name in names) available.Add(await ToIngredientAsync(name));
        available = available.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (available.Count == 0) return new List<Recipe>();
        var ids = new HashSet<string>();
        foreach (var ingredient in available.Take(5))
        {
            var found = await FindMealIdsAsync(ingredient);
            // TheMealDB memakai nama bahan bentuk jamak (mis. "Shallots"), jadi coba juga bentuk jamaknya.
            if (found.Count == 0 && !ingredient.EndsWith('s')) found = await FindMealIdsAsync(ingredient + "s");
            foreach (var value in found.Take(8)) ids.Add(value);
        }
        var recipes = new List<Recipe>();
        foreach (var id in ids.Take(24))
        {
            var recipe = await FetchRecipeAsync(id, available);
            if (recipe != null) recipes.Add(recipe);
        }
        return recipes.OrderByDescending(r => r.MatchedIngredients.Count)
            .ThenBy(r => r.MissingIngredients.Count).ThenBy(r => r.NamaResep).ToList();
    }

    internal static FoodItem[] AvailableStock(IEnumerable<FoodItem> foods, DateTime today) =>
        foods.Where(f => f.Jumlah > 0 && f.TanggalKedaluwarsa.Date >= today.Date)
            .OrderBy(f => f.TanggalKedaluwarsa.Date)
            .ThenBy(f => f.NamaMakanan, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(f => f.FoodID)
            .ToArray();

    public async Task<Recipe?> FetchRecipeAsync(string id, IEnumerable<string> available)
    {
        if (string.IsNullOrWhiteSpace(id) || !id.All(char.IsDigit) || id.Length > 30) return null;
        using var document = await GetAsync("lookup.php?i=" + Uri.EscapeDataString(id));
        if (!document.RootElement.TryGetProperty("meals", out var meals) || meals.ValueKind != JsonValueKind.Array || meals.GetArrayLength() == 0) return null;
        return ParseRecipe(meals[0], available);
    }

    internal static Recipe ParseRecipe(JsonElement meal, IEnumerable<string> available)
    {
        var stock = available.Select(a => Singular(Normalize(a))).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var details = new List<RecipeIngredient>();
        for (var n = 1; n <= 20; n++)
        {
            var ingredient = Value(meal, "strIngredient" + n).Trim();
            if (ingredient.Length == 0) continue;
            details.Add(new RecipeIngredient(ingredient, Value(meal, "strMeasure" + n).Trim(),
                stock.Contains(Singular(Normalize(ingredient)))));
        }
        return new Recipe
        {
            ApiID = Value(meal, "idMeal"), NamaResep = Value(meal, "strMeal"),
            ImageURL = Value(meal, "strMealThumb"), Instructions = Value(meal, "strInstructions"),
            Ingredients = details.Select(i => i.Name).ToArray(),
            MatchedIngredients = details.Where(i => i.InStock).Select(i => i.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            MissingIngredients = details.Where(i => !i.InStock).Select(i => i.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            IngredientDetails = details
        };
    }

    /// <summary>
    /// Nama bahan → nama Inggris untuk TheMealDB. Kamus lokal dipakai lebih dulu;
    /// nama yang tidak ada di kamus diterjemahkan lewat MyMemory (Modul 10).
    /// </summary>
    private async Task<string> ToIngredientAsync(string name)
    {
        var key = name.Trim().ToLowerInvariant();
        if (IngredientNames.TryGetValue(key, out var known) || _translator == null) return Normalize(key);
        var translated = (await _translator.ToEnglishAsync(name)).Trim().ToLowerInvariant();
        if (!string.Equals(translated, key, StringComparison.OrdinalIgnoreCase)) LastTranslations[name] = translated;
        return translated;
    }

    private static async Task<List<string>> FindMealIdsAsync(string ingredient)
    {
        var result = new List<string>();
        using var document = await GetAsync("filter.php?i=" + Uri.EscapeDataString(ingredient.Replace(' ', '_')));
        if (document.RootElement.TryGetProperty("meals", out var meals) && meals.ValueKind == JsonValueKind.Array)
        {
            foreach (var meal in meals.EnumerateArray())
                if (meal.TryGetProperty("idMeal", out var id) && id.GetString() is { } value) result.Add(value);
        }
        return result;
    }

    /// <summary>Bentuk tunggal sederhana agar "egg" cocok dengan "Eggs" dan "shallot" dengan "Shallots".</summary>
    public static string Singular(string value)
    {
        var v = value.Trim().ToLowerInvariant();
        if (v.EndsWith("oes") || v.EndsWith("ches") || v.EndsWith("shes")) return v[..^2];
        if (v.EndsWith('s') && !v.EndsWith("ss") && v.Length > 3) return v[..^1];
        return v;
    }

    private static string Normalize(string value)
    {
        var key = value.Trim().ToLowerInvariant();
        return IngredientNames.TryGetValue(key, out var translated) ? translated : key;
    }

    private static string Value(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";

    private static async Task<JsonDocument> GetAsync(string path)
    {
        using var response = await Client.GetAsync(BaseUrl + path);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync();
        return await JsonDocument.ParseAsync(stream);
    }
}
