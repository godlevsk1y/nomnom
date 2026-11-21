using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace Desktop.ViewModels;

public abstract class ViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        Notify(name);
        return true;
    }

    protected void Notify([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

internal sealed class Command(Func<object?, Task> run, Predicate<object?>? canRun = null) : ICommand
{
    public event EventHandler? CanExecuteChanged;

    public static Command Create(Action run, Func<bool>? canRun = null) =>
        CreateAsync(() =>
        {
            run();
            return Task.CompletedTask;
        }, canRun);

    public static Command CreateAsync(Func<Task> run, Func<bool>? canRun = null) =>
        new(_ => run(), canRun is null ? null : _ => canRun());

    public bool CanExecute(object? parameter) => canRun?.Invoke(parameter) ?? true;

    public async void Execute(object? parameter)
    {
        if (CanExecute(parameter))
            await run(parameter);
    }

    public void Refresh() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
