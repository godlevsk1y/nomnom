using System.Windows;
using Desktop.ViewModels.Authentication;

namespace Desktop.Views.Authentication;

public partial class LoginWindow : Window
{
    private readonly LoginViewModel _viewModel;

    internal LoginWindow(LoginViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    private async void SignIn_Click(object sender, RoutedEventArgs e)
    {
        var session = await _viewModel.SignInAsync(PasswordInput.Password);
        if (session is not null && IsVisible)
        {
            PasswordInput.Clear();
            ((App)Application.Current).ShowMain(session);
        }
    }

    private async void Retry_Click(object sender, RoutedEventArgs e)
    {
        var session = await _viewModel.RestoreAsync();
        if (session is not null && IsVisible)
        {
            PasswordInput.Clear();
            ((App)Application.Current).ShowMain(session);
        }
    }

    private void Registration_Click(object sender, RoutedEventArgs e) =>
        ((App)Application.Current).ShowRegistration(_viewModel.Login);
}
