using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using CatalogService.Contracts.Dishes;
using Desktop.Models.Dishes;
using Desktop.ViewModels.Common;
using Desktop.ViewModels.Dishes;
using Microsoft.Win32;

namespace Desktop.Views.Dishes;

public partial class DishDialog : Window
{
    private const int MaxPhotoSize = 5 * 1024 * 1024;

    private readonly DishEditorViewModel _viewModel;

    internal DishDialog(DishEditorViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
    }

    internal DishSaveResult? SaveResult { get; private set; }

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
            using var file = File.OpenRead(picker.FileName);
            var length = file.Length;
            if (length > MaxPhotoSize)
            {
                MessageBox.Show(this, "Размер фотографии не должен превышать 5 МиБ.",
                    Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var content = new byte[length];
            file.ReadExactly(content);
            using var preview = new MemoryStream(content);
            PhotoPreview.Source = DishPhotoPreview.Load(preview, 480);
            PhotoPreview.Visibility = Visibility.Visible;
            _viewModel.Photo = new DishPhoto(picker.FileName, content);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FileFormatException
            or NotSupportedException or ArgumentException or InvalidOperationException)
        {
            MessageBox.Show(this, "Не удалось открыть выбранное изображение.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void RemovePhoto_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.Photo = null;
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
            $"Основа: {_viewModel.Base?.Name}"
        };
        if (_viewModel.Photo is { } photo)
            lines.Add($"Фотография: {photo.FilePath}");

        lines.Add("Состав");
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
        SaveResult = await _viewModel.SaveAsync();
        if (SaveResult is not null && IsVisible)
            DialogResult = true;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!_viewModel.IsReady)
            e.Cancel = true;
    }
}
