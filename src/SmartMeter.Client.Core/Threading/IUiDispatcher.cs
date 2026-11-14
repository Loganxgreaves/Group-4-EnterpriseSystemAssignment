namespace SmartMeter.Client.Core.Threading;

public interface IUiDispatcher
{
    void Post(Action action);
}