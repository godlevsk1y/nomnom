using System.Windows;
using System.Windows.Controls;
using CatalogService.Contracts.Recipes;
using Desktop.ViewModels.Recipes;

namespace Desktop.Views.Recipes;

public partial class RecipesView : UserControl
{
    private readonly RecipesViewModel _viewModel;

    internal RecipesView(RecipesViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
    }

    private async void RecipesView_Loaded(object sender, RoutedEventArgs e) =>
        await _viewModel.LoadAsync();

    private async void Search_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.SearchAsync();

    private async void Retry_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.RetryAsync();

    private async void Recipe_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: RecipeListItemDto recipe })
            await _viewModel.SelectAsync(recipe.Id);
    }

    private void Back_Click(object sender, RoutedEventArgs e) =>
        _viewModel.Back();

    private async void Create_Click(object sender, RoutedEventArgs e) =>
        await ShowEditorAsync(null);

    private async void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.Details is { } recipe)
            await ShowEditorAsync(recipe);
    }

    private async Task ShowEditorAsync(RecipeDetailsDto? recipe)
    {
        if (_viewModel.OpenEditor(recipe) is not { } editor)
            return;

        var dialog = new RecipeDialog(editor) { Owner = Window.GetWindow(this) };
        try
        {
            if (dialog.ShowDialog() == true && dialog.SavedRecipeId is { } id && IsVisible)
                await _viewModel.RefreshAfterSaveAsync(id);
        }
        finally
        {
            _viewModel.CloseEditor();
        }
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.Details is not { } recipe)
            return;

        var answer = MessageBox.Show(Window.GetWindow(this), $"Удалить рецепт «{recipe.Name}»?",
            "Удаление рецепта", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);

        if (answer == MessageBoxResult.Yes)
            await _viewModel.DeleteAsync(recipe);
    }
}
