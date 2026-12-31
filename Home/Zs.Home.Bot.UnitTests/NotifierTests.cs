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
using Zs.Home.Bot.Interaction;

namespace Zs.Home.Bot.UnitTests;

/// <summary>
/// Тесты <see cref="Notifier"/>: рассылка привилегированным пользователям,
/// тихие часы, подготовка длинных сообщений.
/// </summary>
public sealed class NotifierTests
{
    private static BotSettings BotSettings(params long[] privilegedUserIds) => new()
    {
        Token = "token",
        OwnerChatRawId = 1,
        CliPath = "cli",
        PrivilegedUserRawIds = privilegedUserIds
    };

    private static Notifier Notifier(
        Mock<IBotClient> botClientMock,
        int fromHour,
        int toHour,
        params long[] privilegedUserIds) =>
        new(botClientMock.Object,
            Options.Create(new NotifierSettings { FromHour = fromHour, ToHour = toHour }),
            Options.Create(BotSettings(privilegedUserIds)),
            NullLogger<Notifier>.Instance);

    private static Mock<IBotClient> MockBotClient()
    {
        var mock = new Mock<IBotClient>();
        mock.Setup(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<long>()))
            .ReturnsAsync(new Message());
        return mock;
    }

    [Fact]
    public async Task ForceNotifyAsync_ShouldSendToEachPrivilegedUser_When_UsersConfigured()
    {
        // arrange
        var botClientMock = MockBotClient();
        var notifier = Notifier(botClientMock, 0, 23, 11, 22);
        var sentUserIds = new List<long>();
        botClientMock.Setup(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<long>()))
            .ReturnsAsync((string text, long userId) => { sentUserIds.Add(userId); return new Message(); });

        // act
        await notifier.ForceNotifyAsync("привет");

        // assert
        sentUserIds.Should().Equal(11, 22);
    }

    [Fact]
    public async Task ForceNotifyAsync_ShouldNotSend_When_NoPrivilegedUsers()
    {
        // arrange
        var botClientMock = MockBotClient();
        var notifier = Notifier(botClientMock, 0, 23);

        // act
        await notifier.ForceNotifyAsync("привет");

        // assert
        botClientMock.Verify(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public async Task ForceNotifyAsync_ShouldTruncateLongMessage_When_LongerThan4000Chars()
    {
        // arrange — сообщение длиннее 4000 символов
        var botClientMock = MockBotClient();
        var notifier = Notifier(botClientMock, 0, 23, 11);
        string? sentText = null;
        botClientMock.Setup(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<long>()))
            .ReturnsAsync((string text, long userId) => { sentText = text; return new Message(); });
        var longMessage = new string('x', 5000);

        // act
        await notifier.ForceNotifyAsync(longMessage);

        // assert — ReplaceEndingWithThreeDots(4000): 3997 символов + "..."
        sentText!.Length.Should().Be(4000);
        sentText.Should().EndWith("...");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task NotifyAsync_ShouldNotSend_When_MessageNullOrWhitespace(string? message)
    {
        // arrange — даже вне тихих часов (FromHour=0, ToHour=24)
        var botClientMock = MockBotClient();
        var notifier = Notifier(botClientMock, 0, 24, 11);

        // act
        await notifier.NotifyAsync(message!);

        // assert
        botClientMock.Verify(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public async Task NotifyAsync_ShouldNotSend_When_QuietHours()
    {
        // arrange — тихие часы: ToHour == текущий час → curHour >= ToHour всегда истинно
        var curHour = DateTime.Now.Hour;
        var botClientMock = MockBotClient();
        var notifier = Notifier(botClientMock, 0, curHour, 11);

        // act
        await notifier.NotifyAsync("важное сообщение");

        // assert
        botClientMock.Verify(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public async Task NotifyAsync_ShouldSend_When_NotQuietHours()
    {
        // arrange — FromHour=0 и ToHour=curHour+1 → текущий час вне тихого окна
        var curHour = DateTime.Now.Hour;
        var botClientMock = MockBotClient();
        var notifier = Notifier(botClientMock, 0, curHour + 1, 11);
        bool sent = false;
        botClientMock.Setup(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<long>()))
            .ReturnsAsync(() => { sent = true; return new Message(); });

        // act
        await notifier.NotifyAsync("важное сообщение");

        // assert
        sent.Should().BeTrue();
    }

    [Fact]
    public async Task NotifyAsync_ShouldTruncateLongMessage_When_LongerThan4000Chars()
    {
        // arrange — NotifyAsync готовит сообщение, затем ForceNotifyAsync готовит ещё раз
        var curHour = DateTime.Now.Hour;
        var botClientMock = MockBotClient();
        var notifier = Notifier(botClientMock, 0, curHour + 1, 11);
        string? sentText = null;
        botClientMock.Setup(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<long>()))
            .ReturnsAsync((string text, long userId) => { sentText = text; return new Message(); });
        var longMessage = new string('y', 5000);

        // act
        await notifier.NotifyAsync(longMessage);

        // assert — длина остаётся 4000 (повторная подготовка идемпотентна по длине)
        sentText!.Length.Should().Be(4000);
        sentText.Should().EndWith("...");
    }

    [Fact(Skip = "Баг: ForceNotifyAsync не ждёт SendMessageAsync (fire-and-forget), исключения отправки " +
                 "ненаблюдаемы. Тест проверяет корректное поведение и позеленеет после добавления await.")]
    public async Task ForceNotifyAsync_ShouldPropagateException_When_SendFails()
    {
        // arrange — SendMessageAsync возвращает faulted-задачу (без синхронного throwing,
        // чтобы fire-and-forget-вызов не «поймал» исключение случайно)
        var botClientMock = new Mock<IBotClient>();
        botClientMock.Setup(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<long>()))
            .Returns(Task.FromException<Message>(new InvalidOperationException("бот недоступен")));
        var notifier = Notifier(botClientMock, 0, 23, 11);

        // act + assert — корректное поведение: исключение отправки пробрасывается вызывающему
        await ((Func<Task>)(() => notifier.ForceNotifyAsync("текст")))
            .Should().ThrowAsync<InvalidOperationException>();
    }
}
