using Avalonia.Threading;
using SmartMeter.Client.Core.Threading;

namespace SmartMeter.Client.Threading;


/// Posts asynchronous meter events onto Avalonia's UI synchronization context.

public sealed class AvaloniaUiDispatcher : IUiDispatcher
{
    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        Dispatcher.UIThread.Post(action);
    }
}
