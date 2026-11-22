using System.Windows;
using Desktop.ViewModels.Authentication;

namespace Desktop.Views.Authentication;

public partial class RegistrationWindow : Window
{
    private readonly RegistrationViewModel _viewModel;

    internal RegistrationWindow(RegistrationViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    private async void Register_Click(object sender, RoutedEventArgs e)
    {
        var account = await _viewModel.RegisterAsync(PasswordInput.Password, ConfirmationInput.Password);
        if (account is not null && IsVisible)
        {
            PasswordInput.Clear();
            ConfirmationInput.Clear();
            ((App)Application.Current).ShowLogin(account.Login, "Аккаунт создан. Войдите с вашим паролем.");
        }
    }

    private void Back_Click(object sender, RoutedEventArgs e) =>
        ((App)Application.Current).ShowLogin(_viewModel.Login);
}
