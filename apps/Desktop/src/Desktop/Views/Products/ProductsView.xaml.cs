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
        if (ProductList.SelectedItem is ProductDto row)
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
}
