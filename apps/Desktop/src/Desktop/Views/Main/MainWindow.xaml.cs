using System.Windows;
using Desktop.ViewModels.Main;

namespace Desktop.Views.Main;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;

    internal MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    private async void SignOut_Click(object sender, RoutedEventArgs e)
    {
        var message = await _viewModel.SignOutAsync();
        if (message is not null && IsVisible)
            ((App)Application.Current).ShowLogin(message: message);
    }
}
