using System.Windows;
using FoodSave.Models;

namespace FoodSave.Views;

public partial class ArchivedFoodsDialog : Window
{
    public FoodItem? SelectedFood => Foods.SelectedItem as FoodItem;

    public ArchivedFoodsDialog(IReadOnlyList<FoodItem> items)
    {
        InitializeComponent();
        Foods.ItemsSource = items;
    }

    private void Restore_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedFood is not null) DialogResult = true;
    }
}
