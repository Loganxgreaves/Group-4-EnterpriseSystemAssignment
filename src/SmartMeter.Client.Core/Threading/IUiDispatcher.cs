namespace SmartMeter.Client.Core.Threading;

/// <summary>
/// Defines UI-thread marshaling used by view models receiving asynchronous transport events.
/// </summary>
public interface IUiDispatcher
{
    void Post(Action action);
}