using System;
using System.Threading;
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
using Zs.Bot.Services.Pipeline;
using Zs.Home.Bot;
using Zs.Home.Application.Features.VkUsers;
using Zs.Home.Bot.Interaction;
using Zs.Home.Bot.Interaction.MessagePipeline;
using Zs.Home.WebApi;

namespace Zs.Home.Bot.UnitTests;

/// <summary>
/// Тесты <see cref="MessageHandler"/> (шаг пайплайна): извлечение текста из RawData,
/// распознавание команд, передача в CommandHandler.
/// </summary>
public sealed class MessageHandlerTests
{
    private static readonly Mock<IBotClient> BotClientMock = CreateBotClientMock();

    private static Mock<IBotClient> CreateBotClientMock()
    {
        var mock = new Mock<IBotClient>();
        mock.Setup(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<long>()))
            .ReturnsAsync(new Message());
        return mock;
    }

    private static MessageHandler Handler()
    {
        BotClientMock.Invocations.Clear();
        var notifier = new Notifier(BotClientMock.Object,
            Options.Create(new NotifierSettings { FromHour = 0, ToHour = 24 }),
            Options.Create(new BotSettings
            {
                Token = "token",
                OwnerChatRawId = 1,
                CliPath = "cli",
                PrivilegedUserRawIds = [11]
            }),
            NullLogger<Notifier>.Instance);
        var commandHandler = new CommandHandler(notifier, EmptyStatusService());
        return new MessageHandler(commandHandler);
    }

    private static MessageActionData Data(string? text, MessageAction action = MessageAction.Received) =>
        new()
        {
            Message = new Message
            {
                Id = 1,
                RawData = text is null ? "{}" : $"{{\"Text\": \"{text}\"}}"
            },
            Chat = new Chat { Id = 100, Name = "чат", Type = ChatType.Private },
            User = new Zs.Bot.Data.Models.User { Id = 11 },
            Action = action
        };

    [Fact]
    public async Task PerformAsync_ShouldNotify_When_BotCommand()
    {
        // arrange
        var handler = Handler();

        // act
        await handler.PerformAsync(Data("/help"), CancellationToken.None);

        // assert — /help обработан CommandHandler'ом, ответ ушёл привилегированному пользователю
        BotClientMock.Verify(c => c.SendMessageAsync(It.IsAny<string>(), 11), Times.Once);
    }

    [Fact]
    public async Task PerformAsync_ShouldNormalizeText_When_UpperCaseOrPadded()
    {
        // arrange — текст приводится к Trim().ToLower()
        var handler = Handler();

        // act
        await handler.PerformAsync(Data("  /HELP  "), CancellationToken.None);

        // assert
        BotClientMock.Verify(c => c.SendMessageAsync(It.IsAny<string>(), 11), Times.Once);
    }

    [Fact]
    public async Task PerformAsync_ShouldNotNotify_When_TextNotACommand()
    {
        // arrange
        var handler = Handler();

        // act
        await handler.PerformAsync(Data("привет"), CancellationToken.None);

        // assert
        BotClientMock.Verify(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public async Task PerformAsync_ShouldNotNotify_When_UnknownCommand()
    {
        // arrange — /unknown не из списка известных команд
        var handler = Handler();

        // act
        await handler.PerformAsync(Data("/unknown"), CancellationToken.None);

        // assert
        BotClientMock.Verify(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public async Task PerformAsync_ShouldNotNotify_When_TextMissingInRawData()
    {
        // arrange — RawData без свойства Text → GetText() == null
        var handler = Handler();

        // act
        await handler.PerformAsync(Data(null), CancellationToken.None);

        // assert
        BotClientMock.Verify(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<long>()), Times.Never);
    }

    [Theory]
    [InlineData(MessageAction.Sending)]
    [InlineData(MessageAction.Sent)]
    [InlineData(MessageAction.Edited)]
    [InlineData(MessageAction.Deleted)]
    public async Task PerformAsync_ShouldNotNotify_When_ActionNotReceived(MessageAction action)
    {
        // arrange
        var handler = Handler();

        // act
        await handler.PerformAsync(Data("/help", action), CancellationToken.None);

        // assert
        BotClientMock.Verify(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public async Task PerformAsync_ShouldThrow_When_CancellationTokenCanceled()
    {
        // arrange
        var handler = Handler();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // act + assert
        await ((Func<Task>)(() => handler.PerformAsync(Data("/help"), cts.Token)))
            .Should().ThrowAsync<OperationCanceledException>();
    }

    // --- вспомогательные заглушки статус-сервиса ---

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
}
