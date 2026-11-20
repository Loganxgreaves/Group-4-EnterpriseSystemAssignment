using Microsoft.Extensions.Logging.Abstractions;
using SmartMeter.Contracts;
using SmartMeter.Contracts.Messages;
using SmartMeter.Integration.Tests.Support;
using SmartMeter.Server;
using SmartMeter.Server.Configuration;
using SmartMeter.Server.Domain;
using SmartMeter.Server.Messaging;
using SmartMeter.Server.Storage;
using Xunit;

namespace SmartMeter.Integration.Tests;

public class StartupReadingsTests
{
    [Fact]
    public async Task StartupSeedsEveryMeterAndTheFirstLiveReadingProducesABill()
    {
        var port = PortFinder.GetFreePort();
        var configuration = new ServerConfiguration
        {
            Server = new ServerOptions { BindAddress = "127.0.0.1", Port = port },
            Meters = TestMeters.Credentials()
        };
        var store = new InMemoryRepositories();
        await using var server = ServerComposition.Create(configuration,
            publisher => [new MeterReadingHandler(publisher, new BillingService(TestBillingOptions()),
                store, store, store, NullLogger<MeterReadingHandler>.Instance)],
            NullLoggerFactory.Instance, store, store);
        await server.StartAsync(CancellationToken.None);
        try
        {
            foreach (var meter in configuration.Meters)
            {
                var history = await store.GetByMeterAsync(meter.MeterId);
                Assert.Equal(new long[] { -1, 0 }, history.Select(r => r.Sequence));
                Assert.True(history[0].ReadAtUtc < history[1].ReadAtUtc);
                Assert.True(history[1].ReadAtUtc < DateTimeOffset.UtcNow);
            }

            var id = configuration.Meters[0].MeterId;
            using var client = new RawMqttClient();
            Assert.True(await client.TryConnectAsync(port, id, TestMeters.KeyFor(id)));
            await client.SendAsync(MeterTopics.GetStringForReadingByMeterId(id),
                MeterJson.Serialize(new ReadingSubmit { Sequence = 1, RegisterKwh = 1000.01m,
                    InstantaneousWatts = 500m, ReadAtUtc = DateTimeOffset.UtcNow }));

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            Bill? bill;
            while ((bill = await store.GetLatestBillAsync(id, timeout.Token)) is null)
                await Task.Delay(20, timeout.Token);
            Assert.Equal(1000m, bill.OpeningRegisterKwh);
            Assert.Equal(0.01m, bill.PeriodKwh);
        }
        finally
        {
            await server.StopAsync(CancellationToken.None);
        }
    }

    private static BillingOptions TestBillingOptions() => new()
    {
        PricePencePerKwh = 28.5m,
        StandingChargePencePerDay = 53m,
        VatRate = 0.05m,
    };
}
