using System.Windows;
using System.Windows.Controls;
using Desktop.ViewModels.Accounts;
using Desktop.ViewModels.Main;
using Desktop.Views.Accounts;

namespace Desktop.Views.Main;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    private readonly CancellationTokenSource _windowClosed = new();
    private readonly AccountManagementViewModel? _accounts;

    internal MainWindow(MainWindowViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;

        if (viewModel.CanManageUsers)
        {
            _accounts = viewModel.CreateAccountManagement(_windowClosed.Token);
            _accounts.CurrentAccountChanged += viewModel.UpdateCurrentAccount;
            _accounts.SessionEnded += EndSession;
            UsersTab.Content = new AccountsView(_accounts);
        }
        else
        {
            MainTabs.Items.Remove(UsersTab);
        }
    }

    private async void MainTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.Source, MainTabs) || _accounts is null)
            return;

        if (MainTabs.SelectedItem == UsersTab)
        {
            if (_accounts.Page is null && _accounts.CanManage)
                await _accounts.LoadPageAsync(1);
        }
        else if (e.RemovedItems.Contains(UsersTab))
        {
            _accounts.CloseEditor();
            if (!_accounts.CanManage)
            {
                MainTabs.Items.Remove(UsersTab);
                UsersTab.Content = null;
            }
        }
    }

    private void EndSession(string message)
    {
        if (IsVisible)
            ((App)Application.Current).ShowLogin(message: _viewModel.EndSession(message));
    }

    private async void SignOut_Click(object sender, RoutedEventArgs e)
    {
        var message = await _viewModel.SignOutAsync();
        if (message is not null && IsVisible)
            ((App)Application.Current).ShowLogin(message: message);
    }

    protected override void OnClosed(EventArgs e)
    {
        _windowClosed.Cancel();
        _windowClosed.Dispose();
        base.OnClosed(e);
    }
}
