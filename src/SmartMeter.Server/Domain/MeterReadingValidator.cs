using SmartMeter.Contracts;

namespace SmartMeter.Server.Domain;

public static class MeterReadingValidator
{
    public static string? GetErrorCode(MeterReading current, MeterReading? previous)
    {
        if (previous is null)
            return null;

        if (current.Sequence <= previous.Sequence || current.RegisterKwh < previous.RegisterKwh)
            return ErrorCodes.StaleRegister;

        return null;
    }
}
