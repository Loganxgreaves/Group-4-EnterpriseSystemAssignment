namespace SmartMeter.Client.Core.Tests.Support;

// A pretend Random that returns the numbers the test chooses,
// so a test gives the same result every time it runs.
public sealed class ScriptedRandom : Random
{
    private readonly Func<int, int, int> _pickWholeNumber;
    private readonly Func<double> _pickDecimal;

    // With no arguments it always returns the lowest allowed number, and 0.0 for decimals.
    public ScriptedRandom(Func<int, int, int>? pickWholeNumber = null, Func<double>? pickDecimal = null)
    {
        if (pickWholeNumber == null)
        {
            pickWholeNumber = (min, max) => min;
        }

        if (pickDecimal == null)
        {
            pickDecimal = () => 0.0;
        }

        _pickWholeNumber = pickWholeNumber;
        _pickDecimal = pickDecimal;
    }

    public override int Next(int minValue, int maxValue)
    {
        int value = _pickWholeNumber(minValue, maxValue);

        // Catch a test that picks a number the real Random could never return.
        bool tooLow = value < minValue;
        bool tooHigh = maxValue > minValue && value >= maxValue;
        if (tooLow || tooHigh)
        {
            throw new ArgumentOutOfRangeException(
                nameof(minValue),
                "Scripted value " + value + " is outside the range " + minValue + " to " + (maxValue - 1) + ".");
        }

        return value;
    }

    public override int Next(int maxValue)
    {
        return Next(0, maxValue);
    }

    public override int Next()
    {
        return Next(0, int.MaxValue);
    }

    public override double NextDouble()
    {
        return _pickDecimal();
    }

    protected override double Sample()
    {
        return _pickDecimal();
    }
}
