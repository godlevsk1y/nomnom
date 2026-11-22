using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using AuthService.Contracts.Accounts;
using Desktop.ViewModels.Accounts;

namespace Desktop.Views.Accounts;

public partial class AccountDialog : Window
{
    private readonly AccountManagementViewModel _viewModel;
    private readonly AccountFieldsViewModel _fields = new();
    private readonly AccountDto? _account;

    internal AccountDialog(AccountManagementViewModel viewModel, AccountDto? account = null)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _account = account;
        DataContext = viewModel;
        _viewModel.PropertyChanged += ViewModel_PropertyChanged;

        if (account is null)
        {
            Title = "Создание аккаунта";
            SubmitButton.Content = "Создать";
            Fields.DataContext = _fields;
            AccountCaption.Visibility = Visibility.Collapsed;
        }
        else
        {
            Title = "Смена пароля";
            SubmitButton.Content = "Сменить пароль";
            Fields.Visibility = Visibility.Collapsed;
            PasswordLabel.Content = "_Новый пароль";
            AccountCaption.Text = $"{account.FirstName} {account.LastName} · {account.Login}";
            SubmitButton.SetBinding(IsEnabledProperty, new Binding(nameof(AccountManagementViewModel.CanEditAccount)));
            FocusManager.SetFocusedElement(this, PasswordInput);
        }
    }

    private async void Submit_Click(object sender, RoutedEventArgs e)
    {
        var password = PasswordInput.Password;
        var confirmation = ConfirmationInput.Password;

        var saved = _account is null
            ? await _viewModel.CreateAsync(_fields.ToCreate(password, confirmation))
            : await _viewModel.ReplacePasswordAsync(_account, new ReplaceAccountPasswordRequest(password, confirmation));

        if (saved && IsVisible)
            DialogResult = true;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!_viewModel.IsReady)
            e.Cancel = true;
    }

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
        ClearPasswords();
        base.OnClosed(e);
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AccountManagementViewModel.CanManage) && !_viewModel.CanManage)
            ClearPasswords();
    }

    private void ClearPasswords()
    {
        PasswordInput.Clear();
        ConfirmationInput.Clear();
    }
}
