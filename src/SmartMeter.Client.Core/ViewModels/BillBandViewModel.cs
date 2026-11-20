using System.Globalization;
using SmartMeter.Contracts.Messages;

namespace SmartMeter.Client.Core.ViewModels;


/// Formats one server bill band for display in a meter panel.

public sealed class BillBandViewModel
{
    public BillBandViewModel(BillBandPayload band)
    {
        ArgumentNullException.ThrowIfNull(band);

        DisplayName = band.DisplayName;
        Window = band.Window;
        Usage = $"{band.PeriodKwh.ToString("N2", CultureInfo.GetCultureInfo("en-GB"))} kWh";
        UnitRate = $"{(band.PricePencePerKwh / 100m).ToString("C2", CultureInfo.GetCultureInfo("en-GB"))} / kWh";
        EnergyCost = (band.EnergyPence / 100m).ToString("C2", CultureInfo.GetCultureInfo("en-GB"));
    }

    public string DisplayName { get; }
    public string Window { get; }
    public string Usage { get; }
    public string UnitRate { get; }
    public string EnergyCost { get; }
}
