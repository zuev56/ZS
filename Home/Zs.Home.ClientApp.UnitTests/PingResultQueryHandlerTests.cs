using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using Xunit;
using Zs.Home.ClientApp.Pages.Dashboard.Ping;
using Zs.Home.WebApi;
using WebApiPingResult = Zs.Home.WebApi.PingResult;

namespace Zs.Home.ClientApp.UnitTests;

/// <summary>
/// Тесты <see cref="PingResultQueryHandler"/>: маппинг результатов пинга WebApi-клиента
/// в клиентскую модель <see cref="PingResult"/> (имя таргета, доступность).
/// </summary>
public sealed class PingResultQueryHandlerTests
{
    private static WebApiPingResult WebApiResult(string? description, string host, int? port, IPStatus status) =>
        new(description, host, port, status, TimeSpan.FromMilliseconds(5));

    private static PingResponse Response(params WebApiPingResult[] results) =>
        new(results, new Dictionary<string, string>());

    private static IPingClient MockClient(PingResponse response)
    {
        var mock = new Mock<IPingClient>();
        mock.Setup(c => c.PingAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(response);
        return mock.Object;
    }

    [Fact]
    public async Task Handle_ShouldUseDescription_When_DescriptionPresent()
    {
        // arrange
        var handler = new PingResultQueryHandler(
            MockClient(Response(WebApiResult("Роутер", "192.168.1.1", 80, IPStatus.Success))));

        // act
        var result = await handler.Handle(new PingResultQuery(), CancellationToken.None);

        // assert
        result.Targets.Should().ContainSingle(t => t.Name == "Роутер" && t.IsReachable);
    }

    [Fact]
    public async Task Handle_ShouldUseHostAndPort_When_DescriptionNull()
    {
        // arrange
        var handler = new PingResultQueryHandler(
            MockClient(Response(WebApiResult(null, "pi5.local", 22, IPStatus.Success))));

        // act
        var result = await handler.Handle(new PingResultQuery(), CancellationToken.None);

        // assert
        result.Targets.Should().ContainSingle(t => t.Name == "pi5.local:22");
    }

    [Fact]
    public async Task Handle_ShouldUseHostOnly_When_PortNull()
    {
        // arrange
        var handler = new PingResultQueryHandler(
            MockClient(Response(WebApiResult(null, "pi5.local", null, IPStatus.Success))));

        // act
        var result = await handler.Handle(new PingResultQuery(), CancellationToken.None);

        // assert
        result.Targets.Should().ContainSingle(t => t.Name == "pi5.local");
    }

    [Theory]
    [InlineData(IPStatus.Success, true)]
    [InlineData(IPStatus.DestinationHostUnreachable, false)]
    [InlineData(IPStatus.TimedOut, false)]
    public async Task Handle_ShouldMapIsReachable_When_StatusKnown(IPStatus status, bool expected)
    {
        // arrange
        var handler = new PingResultQueryHandler(
            MockClient(Response(WebApiResult(null, "host", 80, status))));

        // act
        var result = await handler.Handle(new PingResultQuery(), CancellationToken.None);

        // assert
        result.Targets.Should().ContainSingle(t => t.IsReachable == expected);
    }

    [Fact]
    public async Task Handle_ShouldPreserveOrder_When_MultipleResults()
    {
        // arrange
        var handler = new PingResultQueryHandler(MockClient(Response(
            WebApiResult("A", "host-a", null, IPStatus.Success),
            WebApiResult("B", "host-b", null, IPStatus.TimedOut),
            WebApiResult("C", "host-c", null, IPStatus.Success))));

        // act
        var result = await handler.Handle(new PingResultQuery(), CancellationToken.None);

        // assert
        result.Targets.Select(t => t.Name).Should().Equal("A", "B", "C");
        result.Targets.Select(t => t.IsReachable).Should().Equal(true, false, true);
    }

    [Fact]
    public async Task Handle_ShouldReturnEmptyTargets_When_NoResults()
    {
        // arrange
        var handler = new PingResultQueryHandler(MockClient(Response()));

        // act
        var result = await handler.Handle(new PingResultQuery(), CancellationToken.None);

        // assert
        result.Targets.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ShouldPassCancellationToken_When_ClientCalled()
    {
        // arrange
        var mock = new Mock<IPingClient>();
        PingResponse? captured = null;
        CancellationToken capturedToken = default;
        mock.Setup(c => c.PingAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((CancellationToken ct) => { capturedToken = ct; return Response(); });
        var handler = new PingResultQueryHandler(mock.Object);
        using var cts = new CancellationTokenSource();

        // act
        await handler.Handle(new PingResultQuery(), cts.Token);

        // assert
        capturedToken.Should().Be(cts.Token);
    }
}
