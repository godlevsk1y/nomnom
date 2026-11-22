using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AuthService.Contracts.Accounts;
using Desktop.ViewModels.Accounts;

namespace Desktop.Views.Accounts;

public partial class AccountsView : UserControl
{
    private readonly AccountManagementViewModel _viewModel;

    internal AccountsView(AccountManagementViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
    }

    private void Layout_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var sideBySide = e.NewSize.Width >= 680;
        ListColumn.Width = sideBySide ? new GridLength(300) : new GridLength(1, GridUnitType.Star);
        DetailsColumn.Width = sideBySide ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        if (sideBySide)
            DetailsRow.Height = new GridLength(0);
        else
            DetailsRow.ClearValue(RowDefinition.HeightProperty);

        Grid.SetColumn(DetailsPanel, sideBySide ? 1 : 0);
        Grid.SetRow(DetailsPanel, sideBySide ? 0 : 1);
        DetailsPanel.Margin = sideBySide ? new Thickness(20, 0, 0, 0) : new Thickness(0, 16, 0, 0);
    }

    private async void AccountList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_viewModel.IsReady && AccountList.SelectedItem is AccountDto row)
            await _viewModel.SelectAsync(row);
    }

    private async void PreviousPage_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.LoadPageAsync(_viewModel.Page!.Page - 1);

    private async void NextPage_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.LoadPageAsync(_viewModel.Page!.Page + 1);

    private async void Refresh_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.RefreshAsync();

    private async void Search_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.ApplyFiltersAsync();

    private async void SearchInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        e.Handled = true;
        await _viewModel.ApplyFiltersAsync();
    }

    private async void Save_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.SaveAsync();

    private async void Create_Click(object sender, RoutedEventArgs e)
    {
        if (ShowAccountDialog() && IsVisible)
            await _viewModel.RefreshAfterCreationAsync();
    }

    private void ChangePassword_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedAccount is { } account)
            ShowAccountDialog(account);
    }

    private bool ShowAccountDialog(AccountDto? account = null)
    {
        _viewModel.ClearMessage();
        var dialog = new AccountDialog(_viewModel, account) { Owner = Window.GetWindow(this) };
        var saved = dialog.ShowDialog() == true;
        if (!saved && _viewModel.CanManage && (account is null || _viewModel.CanEditAccount))
            _viewModel.ClearMessage();

        return saved;
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedAccount is not { } account)
            return;

        var answer = MessageBox.Show(Window.GetWindow(this),
            $"Удалить аккаунт «{account.Login}» ({account.FirstName} {account.LastName})?",
            "Удаление аккаунта", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);

        if (answer == MessageBoxResult.Yes)
            await _viewModel.DeleteAsync(account);
    }
}
