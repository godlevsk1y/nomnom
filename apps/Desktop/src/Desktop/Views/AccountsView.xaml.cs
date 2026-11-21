using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Desktop.ViewModels;

namespace Desktop.Views;

public partial class AccountsView : UserControl
{
    public AccountsView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is AccountsViewModel old)
            old.PropertyChanged -= OnViewModelChanged;
        if (e.NewValue is AccountsViewModel model)
            model.PropertyChanged += OnViewModelChanged;
        ClearPasswords();
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AccountsViewModel.ShowPasswordForm) &&
            sender is AccountsViewModel { ShowPasswordForm: false })
            ClearPasswords();
    }

    private void ClearPasswords()
    {
        NewPassword.Clear();
        Confirmation.Clear();
    }

    private void SavePasswordClicked(object sender, RoutedEventArgs e) =>
        ((AccountsViewModel)DataContext).ReplacePasswordCommand.Execute(new PasswordInput(NewPassword.Password, Confirmation.Password));
}
