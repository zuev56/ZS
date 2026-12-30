using System;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using Xunit;
using Zs.Bot.Data.Models;
using Zs.Bot.Services.Messaging;
using Zs.Bot.Services.Pipeline;
using Zs.Home.Bot;
using Zs.Home.Bot.Interaction.MessagePipeline;

namespace Zs.Home.Bot.UnitTests;

/// <summary>
/// Тесты <see cref="Authorization"/> (шаг пайплайна): привилегированные пользователи
/// проходят дальше, остальные получают ответ с кодом ошибки.
/// </summary>
public sealed class AuthorizationTests
{
    private static readonly long[] PrivilegedUserIds = [42];

    private static Message Message(string text = "текст") => new() { Id = 1, RawData = $"{{\"Text\": \"{text}\"}}" };

    private static MessageActionData Data(MessageAction action = MessageAction.Received, Zs.Bot.Data.Models.User? user = null) =>
        new()
        {
            Message = Message(),
            Chat = new Chat { Id = 100, Name = "чат", Type = ChatType.Private },
            User = user ?? new Zs.Bot.Data.Models.User { Id = 43, UserName = "user" },
            Action = action
        };

    private static (Authorization Authorization, Mock<IBotClient> BotClientMock) Create()
    {
        var botClientMock = new Mock<IBotClient>();
        botClientMock.Setup(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<Chat>(),
                It.IsAny<Message?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Message());
        return (new Authorization(botClientMock.Object, PrivilegedUserIds), botClientMock);
    }

    [Fact]
    public async Task PerformAsync_ShouldNotSend_When_UserPrivileged()
    {
        // arrange
        var (authorization, botClientMock) = Create();

        // act
        await authorization.PerformAsync(
            Data(user: new Zs.Bot.Data.Models.User { Id = 42, UserName = "priv" }), CancellationToken.None);

        // assert
        botClientMock.Verify(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<Chat>(),
            It.IsAny<Message?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task PerformAsync_ShouldSendUnauthorizedCode_When_UserNotPrivileged()
    {
        // arrange
        var (authorization, botClientMock) = Create();
        var data = Data(user: new Zs.Bot.Data.Models.User { Id = 43, UserName = "intruder" });
        string? sentText = null;
        Chat? sentChat = null;
        Message? sentReply = null;
        botClientMock.Setup(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<Chat>(),
                It.IsAny<Message?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string text, Chat chat, Message? reply, CancellationToken ct) =>
            {
                sentText = text;
                sentChat = chat;
                sentReply = reply;
                return new Message();
            });

        // act
        await authorization.PerformAsync(data, CancellationToken.None);

        // assert — код ошибки Faults.Unauthorized, ответ на исходное сообщение
        sentText.Should().Be(Faults.Unauthorized.Code);
        sentChat!.Id.Should().Be(100);
        sentReply!.Id.Should().Be(1);
    }

    [Fact]
    public async Task PerformAsync_ShouldSendUnauthorizedCode_When_UserNull()
    {
        // arrange — user == null → userId.HasValue == false → ошибка
        var (authorization, botClientMock) = Create();

        // act
        await authorization.PerformAsync(Data(user: null), CancellationToken.None);

        // assert
        botClientMock.Verify(c => c.SendMessageAsync(Faults.Unauthorized.Code, It.IsAny<Chat>(),
            It.IsAny<Message?>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(MessageAction.Sending)]
    [InlineData(MessageAction.Sent)]
    [InlineData(MessageAction.Edited)]
    [InlineData(MessageAction.Deleted)]
    [InlineData(MessageAction.Undefined)]
    public async Task PerformAsync_ShouldNotSend_When_ActionNotReceived(MessageAction action)
    {
        // arrange
        var (authorization, botClientMock) = Create();

        // act
        await authorization.PerformAsync(Data(action: action), CancellationToken.None);

        // assert
        botClientMock.Verify(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<Chat>(),
            It.IsAny<Message?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task PerformAsync_ShouldThrow_When_CancellationTokenCanceled()
    {
        // arrange
        var (authorization, botClientMock) = Create();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // act + assert
        await ((Func<Task>)(() => authorization.PerformAsync(Data(), cts.Token)))
            .Should().ThrowAsync<OperationCanceledException>();
        botClientMock.Verify(c => c.SendMessageAsync(It.IsAny<string>(), It.IsAny<Chat>(),
            It.IsAny<Message?>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
