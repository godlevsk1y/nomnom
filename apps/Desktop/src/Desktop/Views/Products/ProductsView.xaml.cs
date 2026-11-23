using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CatalogService.Contracts.Products;
using Desktop.ViewModels.Products;
using Desktop.Views.Common;

namespace Desktop.Views.Products;

public partial class ProductsView : UserControl
{
    private readonly ProductsViewModel _viewModel;

    internal event Action? EditorClosed;

    internal ProductsView(ProductsViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
    }

    private async void ProductsView_Loaded(object sender, RoutedEventArgs e) =>
        await _viewModel.LoadAsync();

    private void Layout_SizeChanged(object sender, SizeChangedEventArgs e) =>
        ListDetailsLayout.Arrange(e.NewSize.Width, ListColumn, DetailsColumn, DetailsRow, DetailsPanel);

    private async void ProductList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_viewModel.IsReady && ProductList.SelectedItem is ProductDto row)
            await _viewModel.SelectAsync(row);
    }

    private async void Search_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.SearchAsync();

    private async void SearchInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        e.Handled = true;
        await _viewModel.SearchAsync();
    }

    private async void Retry_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.RetryAsync();

    private async void Create_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.ClearMessage();
        var dialog = new ProductDialog(_viewModel) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true && dialog.CreatedProduct is { } product && IsVisible)
            await _viewModel.RefreshAfterCreationAsync(product);
        else if (_viewModel.CanManage)
            _viewModel.ClearMessage();
    }

    private async void Save_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.SaveAsync();

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedProduct is not { } product)
            return;

        var answer = MessageBox.Show(Window.GetWindow(this), $"Удалить продукт «{product.Name}»?",
            "Удаление продукта", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);

        if (answer == MessageBoxResult.Yes)
            await _viewModel.DeleteAsync(product);
    }

    private void Close_Click(object sender, RoutedEventArgs e) =>
        EditorClosed?.Invoke();
}
