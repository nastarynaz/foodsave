using System.Collections;
using System.Globalization;
using System.Windows.Data;

namespace FoodSave.Views;

/// <summary>Menggabungkan daftar bahan menjadi teks "a, b, c" (dipakai di kartu resep).</summary>
public sealed class JoinListConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var prefix = parameter as string ?? "";
        if (value is not IEnumerable items) return "";
        var list = items.Cast<object>().Select(i => i?.ToString() ?? "").Where(s => s.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return list.Count == 0 ? prefix + "-" : prefix + string.Join(", ", list);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
