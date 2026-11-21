using System.Windows.Threading;

namespace Desktop;

internal static class UiThread
{
    public static void Run(Dispatcher dispatcher, Action action)
    {
        dispatcher.VerifyAccess();
        var previous = SynchronizationContext.Current;
        try
        {
            // LibreWPF can deliver native input without a dispatcher synchronization context.
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            action();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }
}
