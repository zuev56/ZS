using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;
using Zs.Home.WebApi.Features.Ping;
using Zs.Home.WebApi.Features.Ping.Models;

namespace Zs.Home.WebApi.UnitTests;

/// <summary>
/// Тесты <see cref="PingHandler"/>: выбор таргетов (запрос vs настройки) и прокидывание
/// Attempts/Timeout в IPingChecker. Реальный PingChecker не используется (реальная сеть).
/// </summary>
public sealed class PingHandlerTests
{
    private static readonly Target RouterTarget = new() { Host = "192.168.1.1", Description = "Роутер" };
    private static readonly Target PiTarget = new() { Host = "192.168.1.104", Port = 22 };

    private static PingCheckerSettings Settings(params Target[] targets) =>
        new() { Attempts = 3, Timeout = TimeSpan.FromSeconds(2), Targets = targets };

    private static PingHandler CreateHandler(Mock<IPingChecker> pingChecker, PingCheckerSettings settings) =>
        new(pingChecker.Object, Options.Create(settings));

    private static void SetupPing(Mock<IPingChecker> pingChecker, Target target, IPStatus status)
    {
        pingChecker
            .Setup(c => c.PingAsync(target, It.IsAny<int>(), It.IsAny<TimeSpan>()))
            .Returns(Task.FromResult(new PingResult
            {
                Host = target.Host,
                Port = target.Port,
                Description = target.Description,
                Status = status
            }));
    }

    [Fact]
    public async Task Handle_ShouldPingAllSettingsTargets_When_RequestTargetNull()
    {
        // arrange
        var settings = Settings(RouterTarget, PiTarget);
        var pingChecker = new Mock<IPingChecker>();
        SetupPing(pingChecker, RouterTarget, IPStatus.Success);
        SetupPing(pingChecker, PiTarget, IPStatus.TimedOut);
        var handler = CreateHandler(pingChecker, settings);

        // act
        var response = await handler.Handle(new PingRequest(), CancellationToken.None);

        // assert
        response.PingResults.Should().HaveCount(2, "при пустом Target опрашиваются все таргеты из настроек");
        response.PingResults[0].Host.Should().Be("192.168.1.1");
        response.PingResults[1].Host.Should().Be("192.168.1.104");
    }

    [Fact]
    public async Task Handle_ShouldPingOnlyRequestTarget_When_RequestTargetSet()
    {
        // arrange
        var settings = Settings(RouterTarget, PiTarget);
        var pingChecker = new Mock<IPingChecker>();
        SetupPing(pingChecker, PiTarget, IPStatus.Success);
        var handler = CreateHandler(pingChecker, settings);

        // act
        var response = await handler.Handle(new PingRequest { Target = PiTarget }, CancellationToken.None);

        // assert
        response.PingResults.Should().ContainSingle().Which.Host.Should().Be("192.168.1.104");
        pingChecker.Verify(c => c.PingAsync(RouterTarget, It.IsAny<int>(), It.IsAny<TimeSpan>()), Times.Never,
            "таргеты из настроек не опрашиваются, когда Target задан в запросе");
    }

    [Fact]
    public async Task Handle_ShouldPassAttemptsAndTimeoutFromSettings_When_Pinging()
    {
        // arrange
        var settings = Settings(RouterTarget);
        var pingChecker = new Mock<IPingChecker>();
        SetupPing(pingChecker, RouterTarget, IPStatus.Success);
        var handler = CreateHandler(pingChecker, settings);

        // act
        await handler.Handle(new PingRequest(), CancellationToken.None);

        // assert
        pingChecker.Verify(c => c.PingAsync(RouterTarget, 3, TimeSpan.FromSeconds(2)), Times.Once,
            "Attempts и Timeout прокидываются из настроек PingCheckerSettings");
    }

    [Fact]
    public async Task Handle_ShouldPreserveTargetOrder_When_MultipleTargets()
    {
        // arrange — порядок таргетов в настройках: Pi, затем Router
        var settings = Settings(PiTarget, RouterTarget);
        var pingChecker = new Mock<IPingChecker>();
        SetupPing(pingChecker, PiTarget, IPStatus.Success);
        SetupPing(pingChecker, RouterTarget, IPStatus.Success);
        var handler = CreateHandler(pingChecker, settings);

        // act
        var response = await handler.Handle(new PingRequest(), CancellationToken.None);

        // assert
        response.PingResults.Select(r => r.Host).Should().ContainInOrder("192.168.1.104", "192.168.1.1");
    }
}
