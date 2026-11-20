using SmartMeter.Client.Core.Configuration;
using Xunit;

namespace SmartMeter.Client.Core.Tests.Configuration;

public class CommandLineOptionsTests
{
    [Fact]
    public void ParseReadsMeterCountAndBrokerSettings()
    {
        var options = CommandLineOptions.Parse(
        [
            "--meters", "12",
            "--broker-host", "broker.example.test",
            "--broker-port", "1883",
            "--api-key", "test-key"
        ]);

        Assert.Equal(12, options.MeterCount);
        Assert.Equal("broker.example.test", options.BrokerHost);
        Assert.Equal(1883, options.BrokerPort);
        Assert.Equal("test-key", options.ApiKey);
    }

    [Theory]
    [InlineData("--meters", "0")]
    [InlineData("--meters", "13")]
    [InlineData("--broker-port", "0")]
    [InlineData("--broker-port", "65536")]
    [InlineData("--meters", "many")]
    public void ParseRejectsInvalidNumericOptions(string option, string value)
    {
        Assert.ThrowsAny<ArgumentException>(() => CommandLineOptions.Parse([option, value]));
    }

    [Fact]
    public void ParseRejectsUnknownAndMissingOptions()
    {
        Assert.Throws<ArgumentException>(() => CommandLineOptions.Parse(["--unknown"]));
        Assert.Throws<ArgumentException>(() => CommandLineOptions.Parse(["--meters"]));
    }

    [Fact]
    public void PerMeterEnvironmentKeyOverridesSharedFallback()
    {
        const string variableName = "SMARTMETER_API_KEY_MTR_0001";
        var originalValue = Environment.GetEnvironmentVariable(variableName);
        try
        {
            Environment.SetEnvironmentVariable(variableName, "meter-specific-key");
            var options = new CommandLineOptions
            {
                ApiKey = "shared-fallback",
                ApiKeys = new Dictionary<string, string>
                {
                    ["MTR-0001"] = "configured-meter-key"
                }
            };

            Assert.Equal("meter-specific-key", options.GetApiKeyForMeter("MTR-0001"));
            Assert.Equal("shared-fallback", options.GetApiKeyForMeter("MTR-0002"));
        }
        finally
        {
            Environment.SetEnvironmentVariable(variableName, originalValue);
        }
    }

    [Fact]
    public void PerMeterConfiguredKeyIsUsedWhenSharedFallbackIsEmpty()
    {
        var options = new CommandLineOptions
        {
            ApiKeys = new Dictionary<string, string>
            {
                ["MTR-0001"] = "meter-one-key"
            }
        };

        Assert.Equal("meter-one-key", options.GetApiKeyForMeter("MTR-0001"));
        Assert.Equal(string.Empty, options.GetApiKeyForMeter("MTR-0002"));
    }
}
