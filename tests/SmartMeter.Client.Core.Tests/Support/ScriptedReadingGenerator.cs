using SmartMeter.Client.Core.Generation;

namespace SmartMeter.Client.Core.Tests.Support;

// Builds a real ReadingGenerator, but with a ScriptedRandom inside it,
// so the test chooses the gap between readings and the power used.
public static class ScriptedReadingGenerator
{
    // ReadingGenerator asks for the gap with Random.Next(15, 61),
    // so a request with 61 as the top value is a request for a gap.
    private const int GapRequestTopValue = 61;

    public static ReadingGenerator Create(TimeProvider clock, int[] gapsInSeconds, int[]? watts = null)
    {
        if (gapsInSeconds.Length == 0)
        {
            throw new ArgumentException("Give at least one gap.", nameof(gapsInSeconds));
        }

        if (watts == null || watts.Length == 0)
        {
            watts = new int[] { 450 };
        }

        int gapIndex = 0;
        int wattsIndex = 0;

        ScriptedRandom random = new ScriptedRandom((min, max) =>
        {
            if (max == GapRequestTopValue)
            {
                int gap = gapsInSeconds[gapIndex % gapsInSeconds.Length];
                gapIndex = gapIndex + 1;
                return gap;
            }

            int power = watts[wattsIndex % watts.Length];
            wattsIndex = wattsIndex + 1;
            return power;
        });

        return new ReadingGenerator(random, clock);
    }
}
