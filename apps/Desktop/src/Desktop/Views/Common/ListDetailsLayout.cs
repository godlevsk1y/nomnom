using System.Windows;
using System.Windows.Controls;

namespace Desktop.Views.Common;

internal static class ListDetailsLayout
{
    public static void Arrange(double width, ColumnDefinition listColumn, ColumnDefinition detailsColumn,
        RowDefinition detailsRow, FrameworkElement detailsPanel)
    {
        var sideBySide = width >= 680;
        listColumn.Width = sideBySide ? new GridLength(300) : new GridLength(1, GridUnitType.Star);
        detailsColumn.Width = sideBySide ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        if (sideBySide)
            detailsRow.Height = new GridLength(0);
        else
            detailsRow.ClearValue(RowDefinition.HeightProperty);

        Grid.SetColumn(detailsPanel, sideBySide ? 1 : 0);
        Grid.SetRow(detailsPanel, sideBySide ? 0 : 1);
        detailsPanel.Margin = sideBySide ? new Thickness(20, 0, 0, 0) : new Thickness(0, 16, 0, 0);
    }
}
