using System.ComponentModel;
using System.Windows;
using Desktop.ViewModels.Recipes;

namespace Desktop.Views.Recipes;

public partial class RecipeDialog : Window
{
    private readonly RecipeEditorViewModel _viewModel;

    internal RecipeDialog(RecipeEditorViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
    }

    internal Guid? SavedRecipeId { get; private set; }

    private async void LoadDishes_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.LoadDishesAsync();

    private async void PreviewDish_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.PreviewDishAsync();

    private void ChooseDish_Click(object sender, RoutedEventArgs e) =>
        _viewModel.ChooseDish();

    private void ChangeDish_Click(object sender, RoutedEventArgs e) =>
        _viewModel.ChangeDish();

    private async void Submit_Click(object sender, RoutedEventArgs e)
    {
        var saved = await _viewModel.SaveAsync(() =>
            MessageBox.Show(this, "Сохранить изменения рецепта?", Title, MessageBoxButton.YesNo,
                MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes);
        if (saved is not null && IsVisible)
        {
            SavedRecipeId = saved.Id;
            DialogResult = true;
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!_viewModel.IsReady)
            e.Cancel = true;
    }
}
