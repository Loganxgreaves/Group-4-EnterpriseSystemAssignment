using SmartMeter.Contracts.Messages;
using SmartMeter.Server.Domain;

namespace SmartMeter.Server.Messaging;

public static class BillPayloadMapper
{
    public static BillPayload ToBillPayload(Bill bill) => new()
    {
        MeterId = bill.MeterId,
        TariffPlanId = bill.TariffPlanId,
        OpeningRegisterKwh = bill.OpeningRegisterKwh,
        ClosingRegisterKwh = bill.ClosingRegisterKwh,
        PeriodKwh = bill.PeriodKwh,
        EffectivePencePerKwh = bill.EffectivePencePerKwh,
        EnergyPence = bill.EnergyPence,
        StandingChargePence = bill.StandingChargePence,
        NetAmountPence = bill.NetAmountPence,
        VatRate = bill.VatRate,
        VatPence = bill.VatPence,
        AmountDue = bill.AmountDue,
        Currency = bill.Currency,
        Bands = [.. bill.Bands.Select(b => new BillBandPayload
        {
            DisplayName = b.DisplayName,
            Window = b.Window,
            PricePencePerKwh = b.PricePencePerKwh,
            PeriodKwh = b.PeriodKwh,
            EnergyPence = b.EnergyPence,
        })],
        PeriodStartUtc = bill.PeriodStartUtc,
        GeneratedAtUtc = bill.GeneratedAtUtc,
    };
}
