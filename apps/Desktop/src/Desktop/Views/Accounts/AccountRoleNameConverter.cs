using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Desktop.Models.Accounts;

namespace Desktop.Views.Accounts;

public sealed class AccountRoleNameConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is string role ? AccountRole.GetName(role) : DependencyProperty.UnsetValue;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;
}
