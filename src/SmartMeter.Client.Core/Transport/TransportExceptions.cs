namespace SmartMeter.Client.Core.Transport;

/// <summary>A broker permanently refused the connection; credentials or client identity must change.</summary>
public sealed class PermanentConnectionRefusedException : Exception
{
    public PermanentConnectionRefusedException(string message)
        : base(message)
    {
    }

    public PermanentConnectionRefusedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>A temporary network or broker problem; the runner may retry after backoff.</summary>
public sealed class TemporaryTransportException : Exception
{
    public TemporaryTransportException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
