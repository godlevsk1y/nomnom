using System.Windows;
using Desktop.ViewModels;

namespace Desktop.Views;

public partial class MainWindow : Window
{
    internal MainWindow(MainViewModel model)
    {
        InitializeComponent();
        DataContext = model;
    }
}
