using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace FoodSave.Views;

// ══════════════════════════════════════════════════════════════════════
//  DaysLeftConverter
//  Input: int (DaysLeft from ExpiryReminder)
//  Output: human-readable string
// ══════════════════════════════════════════════════════════════════════
public sealed class DaysLeftConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not int d) return "";
        if (d < 0) return $"Lewat {-d} hari";
        if (d == 0) return "Hari ini";
        return $"{d} hari lagi";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => DependencyProperty.UnsetValue;
}

// ══════════════════════════════════════════════════════════════════════
//  DaysLeftColorConverter
//  Input: int (DaysLeft)
//  Output: SolidColorBrush keyed from app resources
// ══════════════════════════════════════════════════════════════════════
public sealed class DaysLeftColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not int d) return Brushes.Transparent;
        var key = d < 0 ? "Brush.Red"
                : d <= 3 ? "Brush.AmberInk"
                : "Brush.Green";
        return Application.Current.Resources[key] as SolidColorBrush ?? Brushes.Gray;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => DependencyProperty.UnsetValue;
}

// ══════════════════════════════════════════════════════════════════════
//  CategoryToIconConverter
//  Input: string (Kategori)
//  Output: Geometry (path data) from app resources
// ══════════════════════════════════════════════════════════════════════
public sealed class CategoryToIconConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var key = (value as string) switch
        {
            "Protein"         => "Icon.CheckCircle",
            "Susu dan olahan" => "Icon.Box",
            "Buah"            => "Icon.Globe",
            "Sayur"           => "Icon.Leaf",
            "Bahan pokok"     => "Icon.Box",
            _                 => "Icon.Box"
        };
        return Application.Current.Resources[key] as Geometry
               ?? Geometry.Empty;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => DependencyProperty.UnsetValue;
}

// ══════════════════════════════════════════════════════════════════════
//  CategoryToBgConverter
//  Input: string (Kategori)
//  Output: SolidColorBrush background tint for icon tile
// ══════════════════════════════════════════════════════════════════════
public sealed class CategoryToBgConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var key = (value as string) switch
        {
            "Protein"         => "Brush.RedSoft",
            "Susu dan olahan" => "Brush.AmberSoft",
            "Buah"            => "Brush.GreenSoft",
            "Sayur"           => "Brush.GreenSubtle",
            _                 => "Brush.IconBg"
        };
        return Application.Current.Resources[key] as SolidColorBrush ?? Brushes.Transparent;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => DependencyProperty.UnsetValue;
}

// ══════════════════════════════════════════════════════════════════════
//  CategoryToIconColorConverter
//  Input: string (Kategori)
//  Output: SolidColorBrush for the icon fill
// ══════════════════════════════════════════════════════════════════════
public sealed class CategoryToIconColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var key = (value as string) switch
        {
            "Protein"         => "Brush.Red",
            "Susu dan olahan" => "Brush.Amber",
            "Buah"            => "Brush.Green",
            "Sayur"           => "Brush.Primary",
            _                 => "Brush.Muted"
        };
        return Application.Current.Resources[key] as SolidColorBrush ?? Brushes.Gray;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => DependencyProperty.UnsetValue;
}
