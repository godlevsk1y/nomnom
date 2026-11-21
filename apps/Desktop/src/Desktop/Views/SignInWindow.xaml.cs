using System.Windows;
using Desktop.ViewModels;

namespace Desktop.Views;

public partial class SignInWindow : Window
{
    internal SignInWindow(SignInViewModel model)
    {
        InitializeComponent();
        DataContext = model;
        Closed += (_, _) => Password.Clear();
    }

    private void SignInClicked(object sender, RoutedEventArgs e)
    {
        var password = Password.Password;
        Password.Clear();
        ((SignInViewModel)DataContext).SignInCommand.Execute(password);
    }
}
