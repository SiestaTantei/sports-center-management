using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Infrastructure.Realtime;
using Xunit;

namespace SportsCenterManagement.Tests.Services;

public class RealtimeChangeCollectorTests
{
    private readonly IRealtimePublisher _publisher = Substitute.For<IRealtimePublisher>();
    private RealtimeChangeCollector NewCollector() => new(_publisher, NullLogger<RealtimeChangeCollector>.Instance);

    [Fact]
    public async Task Flush_PublishesPendingEntitiesOnce()
    {
        var sut = NewCollector();
        sut.MarkChanged("Subscription");
        sut.MarkChanged("Subscription");
        sut.MarkChanged("Payment");

        await sut.FlushAsync();
        await sut.FlushAsync(); // không còn gì ⇒ không gửi lại

        await _publisher.Received(1).PublishChangesAsync(
            Arg.Is<IReadOnlyCollection<string>>(e => e.Count == 2 && e.Contains("Subscription") && e.Contains("Payment")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DiscardAll_AfterRollback_PublishesNothing()
    {
        var sut = NewCollector();
        sut.MarkChanged("ClassBooking");

        sut.DiscardAll();
        await sut.FlushAsync();

        await _publisher.DidNotReceiveWithAnyArgs().PublishChangesAsync(default!, default);
    }

    [Fact]
    public async Task Flush_PublisherFails_DoesNotThrow()
    {
        var sut = NewCollector();
        _publisher.PublishChangesAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("hub down"));
        sut.MarkChanged("User");

        var act = () => sut.FlushAsync();

        await act.Should().NotThrowAsync();
    }
}
