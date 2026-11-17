namespace SmartMeter.Server.Domain;

public interface IBillingService
{
    Bill CreateBill(Meter meter, MeterReading previousReading, MeterReading current);
}
