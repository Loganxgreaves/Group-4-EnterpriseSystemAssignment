using Avalonia.Threading;
using SmartMeter.Client.Core.Threading;

namespace SmartMeter.Client.Threading;

public sealed class AvaloniaUiDispatcher : IUiDispatcher
{
    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        Dispatcher.UIThread.Post(action);
    }
}
