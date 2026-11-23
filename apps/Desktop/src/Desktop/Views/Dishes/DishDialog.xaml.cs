using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using CatalogService.Contracts.Dishes;
using Desktop.ViewModels.Dishes;

namespace Desktop.Views.Dishes;

public partial class DishDialog : Window
{
    private readonly DishEditorViewModel _viewModel;

    internal DishDialog(DishEditorViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
    }

    internal DishDto? CreatedDish { get; private set; }

    private async void Load_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.LoadAsync();

    private void Category_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        CategoryDescription.Text = GetTagDescription((ComboBox)sender);

    private void Base_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        BaseDescription.Text = GetTagDescription((ComboBox)sender);

    private string GetTagDescription(ComboBox input) =>
        input.SelectedItem is DishTagDto tag
            ? TryFindResource(tag.Id.ToString()) as string ?? string.Empty
            : string.Empty;

    private void AddIngredient_Click(object sender, RoutedEventArgs e) =>
        _viewModel.AddIngredient();

    private void RemoveIngredient_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: IngredientDto ingredient })
            _viewModel.RemoveIngredient(ingredient);
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        var lines = new List<string>
        {
            $"Название блюда: {_viewModel.Name}",
            $"Выход, г: {_viewModel.Yield}",
            $"Категория: {_viewModel.Category?.Name}",
            $"Основа: {_viewModel.Base?.Name}",
            "Состав"
        };
        var culture = CultureInfo.GetCultureInfo("ru-RU");
        lines.AddRange(_viewModel.Ingredients.Select(ingredient =>
            $"{ingredient.ProductName}: {ingredient.WeightGrams.ToString("0.##", culture)} г"));
        if (_viewModel.Product is not null || _viewModel.Weight.Length > 0)
            lines.Add($"Ингредиент в строке ввода: {_viewModel.Product?.Name}, вес в граммах: {_viewModel.Weight}");

        try
        {
            Clipboard.SetText(string.Join(Environment.NewLine, lines));
        }
        catch (ExternalException)
        {
            MessageBox.Show(this, "Не удалось скопировать данные. Повторите попытку.",
                "Создание блюда", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void Submit_Click(object sender, RoutedEventArgs e)
    {
        CreatedDish = await _viewModel.SaveAsync();
        if (CreatedDish is not null && IsVisible)
            DialogResult = true;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!_viewModel.IsReady)
            e.Cancel = true;
    }
}
