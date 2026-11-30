using System.Windows;
using System.Windows.Controls;
using Desktop.Services.Catalog;
using Desktop.ViewModels.Accounts;
using Desktop.ViewModels.Dishes;
using Desktop.ViewModels.Main;
using Desktop.ViewModels.Products;
using Desktop.ViewModels.Recipes;
using Desktop.Views.Accounts;
using Desktop.Views.Dishes;
using Desktop.Views.Products;
using Desktop.Views.Recipes;

namespace Desktop.Views.Main;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    private readonly CancellationTokenSource _windowClosed = new();
    private readonly CatalogApiClient _catalog;
    private readonly DishesViewModel _dishes;
    private readonly RecipesViewModel _recipes;
    private ProductsViewModel? _products;
    private AccountManagementViewModel? _accounts;

    internal MainWindow(MainWindowViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        (_catalog, var files) = _viewModel.CreateCatalogClients(_windowClosed.Token, EndSession);
        _dishes = new DishesViewModel(_catalog, files, _windowClosed.Token);
        DishesTab.Content = new DishesView(_dishes, files, _windowClosed.Token);
        _recipes = new RecipesViewModel(_catalog, _windowClosed.Token);
        RecipesTab.Content = new RecipesView(_recipes);
        UpdateTabs();

        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainWindowViewModel.RoleCode))
                UpdateTabs();
        };
    }

    private void UpdateTabs()
    {
        _dishes.UpdateAccess(_viewModel.CanManageCatalog);
        _recipes.UpdateAccess(_viewModel.CanManageRecipes);
        if (_viewModel.CanManageCatalog)
        {
            if (_products?.CanManage != true)
            {
                _products = new ProductsViewModel(_catalog, _windowClosed.Token);
                var view = new ProductsView(_products);
                view.EditorClosed += RemoveProductsTab;
                ProductsTab.Content = view;
            }

            if (!MainTabs.Items.Contains(ProductsTab))
                MainTabs.Items.Insert(0, ProductsTab);
        }
        else
        {
            _products?.RevokeAccess();
            if (_products?.Editor is null || MainTabs.SelectedItem != ProductsTab)
                RemoveProductsTab();
        }

        if (_viewModel.CanManageUsers)
        {
            if (_accounts is null)
            {
                _accounts = _viewModel.CreateAccountManagement(_windowClosed.Token);
                _accounts.CurrentAccountChanged += _viewModel.UpdateCurrentAccount;
                _accounts.SessionEnded += EndSession;
                UsersTab.Content = new AccountsView(_accounts);
                if (!MainTabs.Items.Contains(UsersTab))
                    MainTabs.Items.Add(UsersTab);
            }
        }
        else
        {
            _accounts?.RevokeAccess();
            if (MainTabs.SelectedItem != UsersTab)
                RemoveUsersTab();
        }
    }

    private void RemoveProductsTab()
    {
        _products = null;
        ProductsTab.Content = null;
        MainTabs.Items.Remove(ProductsTab);
    }

    private void RemoveUsersTab()
    {
        MainTabs.Items.Remove(UsersTab);
        UsersTab.Content = null;
        _accounts = null;
    }

    private async void MainTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.Source, MainTabs))
            return;

        if (_products is not null && !_viewModel.CanManageCatalog && e.RemovedItems.Contains(ProductsTab))
            RemoveProductsTab();

        if (_accounts is null)
            return;

        if (MainTabs.SelectedItem == UsersTab)
        {
            if (_accounts.Page is null && _accounts.CanManage)
                await _accounts.LoadPageAsync(1);
        }
        else if (e.RemovedItems.Contains(UsersTab))
        {
            _accounts.CloseEditor();
            if (!_viewModel.CanManageUsers)
                RemoveUsersTab();
        }
    }

    private void EndSession(string message)
    {
        var app = (App)Application.Current;
        if (ReferenceEquals(app.MainWindow, this))
            app.ShowLogin(message: _viewModel.EndSession(message));
    }

    private async void SignOut_Click(object sender, RoutedEventArgs e)
    {
        var message = await _viewModel.SignOutAsync();
        var app = (App)Application.Current;
        if (message is not null && ReferenceEquals(app.MainWindow, this))
            app.ShowLogin(message: message);
    }

    protected override void OnClosed(EventArgs e)
    {
        _windowClosed.Cancel();
        _windowClosed.Dispose();
        base.OnClosed(e);
    }
}
