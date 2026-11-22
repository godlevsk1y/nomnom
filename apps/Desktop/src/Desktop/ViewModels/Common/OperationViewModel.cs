using System.ComponentModel;
using System.Runtime.CompilerServices;
using Desktop.Services.Authentication;
using Desktop.Services.Sessions;

namespace Desktop.ViewModels.Common;

internal abstract class OperationViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public bool IsReady
    {
        get;
        private set => Change(ref field, value);
    } = true;

    public string Message
    {
        get;
        protected set => Change(ref field, value);
    } = string.Empty;

    protected void Change<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    protected async Task<T?> RunAsync<T>(Func<Task<T?>> operation) where T : class
    {
        if (!IsReady)
            return null;

        IsReady = false;
        Message = string.Empty;
        try
        {
            return await operation();
        }
        catch (Exception exception) when (exception is AuthApiException or SessionStorageException)
        {
            Message = exception.Message;
            return null;
        }
        finally
        {
            IsReady = true;
        }
    }
}
