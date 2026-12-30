using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;
using Zs.Bot.Data.Models;
using Zs.Bot.Services.Messaging;
using Zs.Home.Bot;
using Zs.Home.Application.Features.VkUsers;
using Zs.Home.Bot.Interaction;
using Zs.Home.WebApi;

namespace Zs.Home.Bot.UnitTests;

/// <summary>
/// Тесты <see cref="CommandHandler"/>: распознавание команд, ответ на /help,
/// делегирование статусов SystemStatusService и отправка через Notifier.
/// </summary>
public sealed class CommandHandlerTests
{
    private const long PrivilegedUserId = 11;

    private static readonly Mock<IBotClient> BotClientMock = CreateBotClientMock();

    private static Mock<IBotClient> CreateBotClientMock()
    {
        var mock = new Mock<IBotClient>();
        mock.Setup(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<long>()))
            .ReturnsAsync(new Message());
        return mock;
    }

    private static CommandHandler Handler(SystemStatusService? statusService = null)
    {
        BotClientMock.Invocations.Clear();
        var notifier = new Notifier(BotClientMock.Object,
            Options.Create(new NotifierSettings { FromHour = 0, ToHour = 24 }),
            Options.Create(new BotSettings
            {
                Token = "token",
                OwnerChatRawId = 1,
                CliPath = "cli",
                PrivilegedUserRawIds = [PrivilegedUserId]
            }),
            NullLogger<Notifier>.Instance);
        return new CommandHandler(notifier, statusService ?? EmptyStatusService());
    }

    private static SystemStatusService EmptyStatusService() =>
        new(new Mock<IHardwareClient>().Object,
            EmptyWatcher(), new Mock<IPingClient>().Object,
            EmptyWeather(), EmptyLogMonitor(),
            Options.Create(new UserWatcherSettings
            {
                VkActivityApiUri = "http://localhost",
                TrackedIds = [1],
                InactiveHoursLimit = 24
            }));

    private static IUserWatcher EmptyWatcher()
    {
        var mock = new Mock<IUserWatcher>();
        mock.Setup(w => w.GetUsersWithInactiveTimeAsync(It.IsAny<int[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Zs.Home.Application.Features.VkUsers.User, TimeSpan>());
        return mock.Object;
    }

    private static IWeatherClient EmptyWeather()
    {
        var mock = new Mock<IWeatherClient>();
        mock.Setup(c => c.GetCurrentAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GetCurrentWeatherResponse(Array.Empty<EspMeteo>()));
        mock.Setup(c => c.GetAllSettingsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GetWeatherAnalysisSettingsResponse(Array.Empty<DeviceSettings>()));
        return mock.Object;
    }

    private static IAppLogMonitorClient EmptyLogMonitor()
    {
        var mock = new Mock<IAppLogMonitorClient>();
        var summary = new LogSummary(new Dictionary<string, int>(), 0,
            new Dictionary<LogLevel, int>(), Array.Empty<LogMessageInfo>());
        mock.Setup(c => c.GetLogSummaryAsync(It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GetAppLogSummaryResponse(summary));
        return mock.Object;
    }

    [Fact]
    public async Task TryHandleAsync_ShouldThrow_When_CommandNull()
    {
        // arrange
        var handler = Handler();

        // act + assert
        await ((Func<Task>)(() => handler.TryHandleAsync(null))).Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task TryHandleAsync_ShouldReturnFalseAndNotNotify_When_CommandUnknown()
    {
        // arrange
        var handler = Handler();

        // act
        var handled = await handler.TryHandleAsync("/unknown");

        // assert
        handled.Should().BeFalse();
        BotClientMock.Verify(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public async Task TryHandleAsync_ShouldReturnFalse_When_TextNotACommand()
    {
        // arrange — без слэша команда не распознаётся (как и в MessageHandler)
        var handler = Handler();

        // act
        var handled = await handler.TryHandleAsync("помощь");

        // assert
        handled.Should().BeFalse();
    }

    [Fact]
    public async Task TryHandleAsync_ShouldSendHelp_When_HelpCommand()
    {
        // arrange
        var handler = Handler();
        string? sent = null;
        BotClientMock.Setup(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<long>()))
            .Callback((string t, long id) => sent = t);

        // act
        var handled = await handler.TryHandleAsync("/help");

        // assert — все команды кроме /help
        var expected = string.Join(Environment.NewLine, "/status", "/weather", "/hardware", "/users", "/ping", "/seq");
        handled.Should().BeTrue();
        sent.Should().Be(expected);
    }

    [Fact]
    public async Task TryHandleAsync_ShouldSendFullStatus_When_StatusCommand()
    {
        // arrange
        var handler = Handler();
        string? sent = null;
        BotClientMock.Setup(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<long>()))
            .Callback((string t, long id) => sent = t);

        // act
        var handled = await handler.TryHandleAsync("/status");

        // assert
        handled.Should().BeTrue();
        sent!.Should().Contain("Hardware:");
        sent.Should().Contain("Request time");
    }

    [Fact]
    public async Task TryHandleAsync_ShouldSendWeatherStatus_When_WeatherCommand()
    {
        // arrange — пустая погода → пустой ответ, но команда обработана
        var handler = Handler();

        // act
        var handled = await handler.TryHandleAsync("/weather");

        // assert
        handled.Should().BeTrue();
        BotClientMock.Verify(c => c.SendMessageAsync("", It.IsAny<long>()), Times.Once);
    }

    [Fact]
    public async Task TryHandleAsync_ShouldNotifyPrivilegedUser_When_KnownCommand()
    {
        // arrange
        var handler = Handler();

        // act
        await handler.TryHandleAsync("/help");

        // assert
        BotClientMock.Verify(c => c.SendMessageAsync(It.IsAny<string>(), PrivilegedUserId), Times.Once);
    }
}
