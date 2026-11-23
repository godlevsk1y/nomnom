using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using CatalogService.Contracts.Dishes;
using Desktop.Services.Files;
using Desktop.ViewModels.Dishes;

namespace Desktop.Views.Dishes;

public partial class DishesView : UserControl
{
    private readonly DishesViewModel _viewModel;
    private readonly FileApiClient _files;
    private readonly CancellationToken _windowClosed;

    internal DishesView(DishesViewModel viewModel, FileApiClient files, CancellationToken windowClosed)
    {
        _viewModel = viewModel;
        _files = files;
        _windowClosed = windowClosed;
        InitializeComponent();
        DataContext = viewModel;
    }

    private async void DishesView_Loaded(object sender, RoutedEventArgs e) =>
        await _viewModel.LoadAsync();

    private async void SearchInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        ((TextBox)sender).GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        await _viewModel.SearchAsync();
    }

    private async void Category_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { DataContext: DishCategoryViewModel category } checkBox)
        {
            category.IsSelected = checkBox.IsChecked == true;
            await _viewModel.SearchAsync();
        }
    }

    private async void Dish_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: DishDto dish })
            await _viewModel.SelectAsync(dish);
    }

    private async void Create_Click(object sender, RoutedEventArgs e) =>
        await ShowEditorAsync(null);

    private async void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.Details is { } dish)
            await ShowEditorAsync(dish);
    }

    private async Task ShowEditorAsync(DishDetailsDto? dish)
    {
        if (_viewModel.OpenEditor(dish) is not { } editor)
            return;

        var dialog = new DishDialog(editor) { Owner = Window.GetWindow(this) };
        try
        {
            if (dialog.ShowDialog() == true && dialog.SavedDish is { } saved && IsVisible)
                await _viewModel.RefreshAfterSaveAsync(saved, isNew: dish is null);
        }
        finally
        {
            _viewModel.CloseEditor();
        }
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.Details is not { } dish)
            return;

        var answer = MessageBox.Show(Window.GetWindow(this), $"Удалить блюдо «{dish.Name}»?",
            "Удаление блюда", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);

        if (answer == MessageBoxResult.Yes)
            await _viewModel.DeleteAsync(dish);
    }

    private async void Retry_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.RetryAsync();

    private void Back_Click(object sender, RoutedEventArgs e) =>
        _viewModel.Back();

    private async void Photo_Loaded(object sender, RoutedEventArgs e) =>
        await LoadPhotoAsync((Image)sender);

    private async void Photo_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        var image = (Image)sender;
        image.Source = null;
        if (image.IsLoaded)
            await LoadPhotoAsync(image);
    }

    private async Task LoadPhotoAsync(Image image)
    {
        if (image.Source is not null || image.DataContext is not DishDto { PhotoId: { } photoId } dish)
            return;

        using var load = CancellationTokenSource.CreateLinkedTokenSource(_windowClosed);
        RoutedEventHandler cancelLoad = (_, _) => load.Cancel();
        DependencyPropertyChangedEventHandler cancelOnChange = (_, _) => load.Cancel();
        image.Unloaded += cancelLoad;
        image.DataContextChanged += cancelOnChange;
        try
        {
            var photo = await _files.GetPhotoAsync(photoId, load.Token);
            if (photo is null || load.IsCancellationRequested || !ReferenceEquals(image.DataContext, dish))
                return;

            using var stream = new MemoryStream(photo);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = image.ActualWidth > 0 ? (int)image.ActualWidth * 2 : 640;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            image.Source = bitmap;
        }
        catch (OperationCanceledException) when (load.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (exception is IOException or FileFormatException or NotSupportedException
            or ArgumentException or InvalidOperationException)
        {
        }
        finally
        {
            image.Unloaded -= cancelLoad;
            image.DataContextChanged -= cancelOnChange;
        }
    }
}
