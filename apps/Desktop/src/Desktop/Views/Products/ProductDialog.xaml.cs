using System.ComponentModel;
using System.Windows;
using CatalogService.Contracts.Products;
using Desktop.ViewModels.Products;

namespace Desktop.Views.Products;

public partial class ProductDialog : Window
{
    private readonly ProductsViewModel _viewModel;
    private readonly ProductFieldsViewModel _fields = new();

    internal ProductDialog(ProductsViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        Fields.DataContext = _fields;
    }

    internal ProductDto? CreatedProduct { get; private set; }

    private async void Submit_Click(object sender, RoutedEventArgs e)
    {
        CreatedProduct = await _viewModel.CreateAsync(_fields);
        if (CreatedProduct is not null && IsVisible)
            DialogResult = true;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!_viewModel.IsReady)
            e.Cancel = true;
    }
}
