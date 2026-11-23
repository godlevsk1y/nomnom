using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using CatalogService.Contracts.Dishes;
using Desktop.ViewModels.Common;
using Desktop.ViewModels.Dishes;
using Microsoft.Win32;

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

    internal DishDto? SavedDish { get; private set; }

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

    private void ChoosePhoto_Click(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog
        {
            Title = "Выбор фотографии",
            Filter = "Изображения JPEG и PNG|*.jpg;*.jpeg;*.png"
        };
        if (picker.ShowDialog(this) != true)
            return;

        try
        {
            using var stream = File.OpenRead(picker.FileName);
            PhotoPreview.Source = DishPhotoPreview.Load(stream, 480);
            PhotoPreview.Visibility = Visibility.Visible;
            _viewModel.PhotoPath = picker.FileName;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FileFormatException
            or NotSupportedException or ArgumentException or InvalidOperationException)
        {
            MessageBox.Show(this, "Не удалось открыть выбранное изображение.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void RemovePhoto_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.PhotoPath = null;
        PhotoPreview.Source = null;
        PhotoPreview.Visibility = Visibility.Collapsed;
    }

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
        lines.AddRange(_viewModel.Ingredients.Select(ingredient =>
            $"{ingredient.ProductName}: {AmountInput.Format(ingredient.WeightGrams)} г"));
        if (_viewModel.Product is not null || _viewModel.Weight.Length > 0)
            lines.Add($"Ингредиент в строке ввода: {_viewModel.Product?.Name}, вес в граммах: {_viewModel.Weight}");

        try
        {
            Clipboard.SetText(string.Join(Environment.NewLine, lines));
        }
        catch (ExternalException)
        {
            MessageBox.Show(this, "Не удалось скопировать данные. Повторите попытку.",
                Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void Submit_Click(object sender, RoutedEventArgs e)
    {
        SavedDish = await _viewModel.SaveAsync();
        if (SavedDish is not null && IsVisible)
            DialogResult = true;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!_viewModel.IsReady)
            e.Cancel = true;
    }
}
