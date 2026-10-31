using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SmartMeter.Contracts;
using SmartMeter.Contracts.Messages;
using SmartMeter.Server.Messaging;
using Xunit;

namespace SmartMeter.Server.Tests.Messaging;

public class TopicRouterTests
{
    private sealed class RecordingHandler : IInboundHandler
    {
        public MeterTopicKind Kind { get; init; } = MeterTopicKind.Reading;

        public bool ThrowsOnHandle { get; init; }

        public List<(TopicContext Context, string Payload)> Calls { get; } = new();

        public Task HandleAsync(TopicContext context, string payload, CancellationToken cancellationToken = default)
        {
            if (ThrowsOnHandle)
            {
                throw new InvalidOperationException("handler failed");
            }

            Calls.Add((context, payload));
            return Task.CompletedTask;
        }
    }

    private static TopicRouter RouterFor(IMeterPublisher publisher, params IInboundHandler[] handlers) =>
        new(handlers, publisher, NullLogger<TopicRouter>.Instance);

    [Fact]
    public async Task RoutesAMessageToTheHandlerForItsKind()
    {
        var handler = new RecordingHandler { Kind = MeterTopicKind.Reading };
        var publisher = Substitute.For<IMeterPublisher>();
        var router = RouterFor(publisher, handler);

        await router.RouteAsync("MTR-0001", "meters/MTR-0001/reading", "{\"sequence\":1}");

        var call = Assert.Single(handler.Calls);
        Assert.Equal("MTR-0001", call.Context.MeterId);
        Assert.Equal(MeterTopicKind.Reading, call.Context.Kind);
        Assert.Equal("{\"sequence\":1}", call.Payload);
        await publisher.DidNotReceiveWithAnyArgs().PublishErrorAsync(default!, default!, default);
    }

    [Fact]
    public async Task AnswersUnknownTopicsWithUnknownTopic()
    {
        var handler = new RecordingHandler();
        var publisher = Substitute.For<IMeterPublisher>();
        var router = RouterFor(publisher, handler);

        await router.RouteAsync("MTR-0001", "meters/MTR-0001/nonsense", "{}");

        Assert.Empty(handler.Calls);
        await publisher.Received(1).PublishErrorAsync(
            "MTR-0001",
            Arg.Is<ErrorPayload>(error => error.Code == ErrorCodes.UnknownTopic),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AnswersAnotherMetersTopicWithNotAuthorisedOnTheSender()
    {
        var handler = new RecordingHandler();
        var publisher = Substitute.For<IMeterPublisher>();
        var router = RouterFor(publisher, handler);

        await router.RouteAsync("MTR-0001", "meters/MTR-0002/reading", "{}");

        Assert.Empty(handler.Calls);
        await publisher.Received(1).PublishErrorAsync(
            "MTR-0001",
            Arg.Is<ErrorPayload>(error => error.Code == ErrorCodes.NotAuthorized),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AnswersWithInternalWhenNoHandlerIsRegisteredForTheKind()
    {
        var publisher = Substitute.For<IMeterPublisher>();
        var router = RouterFor(publisher);

        await router.RouteAsync("MTR-0001", "meters/MTR-0001/reading", "{}");

        await publisher.Received(1).PublishErrorAsync(
            "MTR-0001",
            Arg.Is<ErrorPayload>(error => error.Code == ErrorCodes.Internal),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AnswersWithInternalWhenTheHandlerThrowsAndDoesNotRethrow()
    {
        var handler = new RecordingHandler { ThrowsOnHandle = true };
        var publisher = Substitute.For<IMeterPublisher>();
        var router = RouterFor(publisher, handler);

        await router.RouteAsync("MTR-0001", "meters/MTR-0001/reading", "{}");

        await publisher.Received(1).PublishErrorAsync(
            "MTR-0001",
            Arg.Is<ErrorPayload>(error => error.Code == ErrorCodes.Internal),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public void RefusesTwoHandlersForTheSameKind()
    {
        var publisher = Substitute.For<IMeterPublisher>();

        Assert.Throws<ArgumentException>(() => RouterFor(
            publisher,
            new RecordingHandler { Kind = MeterTopicKind.Reading },
            new RecordingHandler { Kind = MeterTopicKind.Reading }));
    }

    [Fact]
    public async Task DoesNotTryToReplyToAClientThatIsNotAMeter()
    {
        var publisher = Substitute.For<IMeterPublisher>();
        var router = RouterFor(publisher);

        await router.RouteAsync("not-a-meter", "not/a/topic", "{}");

        await publisher.DidNotReceiveWithAnyArgs().PublishErrorAsync(default!, default!, default);
    }

    [Fact]
    public void ReportsWhetherAKindCanBeRouted()
    {
        var publisher = Substitute.For<IMeterPublisher>();
        var router = RouterFor(publisher, new RecordingHandler { Kind = MeterTopicKind.Reading });

        Assert.True(router.CanRoute(MeterTopicKind.Reading));
        Assert.False(router.CanRoute(MeterTopicKind.BillRequest));
    }
}
