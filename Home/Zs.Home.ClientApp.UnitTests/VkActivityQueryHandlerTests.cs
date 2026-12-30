using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;
using Zs.Home.Application.Features.VkUsers;
using WatcherUser = Zs.Home.Application.Features.VkUsers.User;
using Zs.Home.ClientApp.Pages.Dashboard.Vk;

namespace Zs.Home.ClientApp.UnitTests;

/// <summary>
/// Тесты <see cref="VkActivityQueryHandler"/>: классификация времени неактивности
/// по порогам InactiveHoursLimit и InactiveHoursLimit × 2, формат имени пользователя.
/// </summary>
public sealed class VkActivityQueryHandlerTests
{
    private const double LimitHours = 24;

    private static UserWatcherSettings Settings() => new()
    {
        VkActivityApiUri = "http://localhost",
        TrackedIds = [1, 2],
        InactiveHoursLimit = LimitHours
    };

    private static VkActivityQueryHandler Handler(Mock<IUserWatcher> watcherMock) =>
        new(watcherMock.Object, Options.Create(Settings()));

    private static Mock<IUserWatcher> MockWatcher(IReadOnlyDictionary<WatcherUser, TimeSpan> users)
    {
        var mock = new Mock<IUserWatcher>();
        mock.Setup(w => w.GetUsersWithInactiveTimeAsync(It.IsAny<int[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(users);
        return mock;
    }

    private static WatcherUser User(int id = 1) => new() { Id = id, FirstName = "Иван", LastName = "Петров" };

    private static Dictionary<WatcherUser, TimeSpan> OneUser(double hours) =>
        new() { [User()] = TimeSpan.FromHours(hours) };

    [Theory]
    [InlineData(0, LastActivity.Recent)]        // ровно сейчас
    [InlineData(23.99, LastActivity.Recent)]    // чуть меньше порога
    [InlineData(24, LastActivity.LongAgo)]      // граница: == limit → уже LongAgo (строгое <)
    [InlineData(47.99, LastActivity.LongAgo)]   // чуть меньше удвоенного порога
    [InlineData(48, LastActivity.TooLongAgo)]   // граница: == 2 × limit → TooLongAgo
    [InlineData(1000, LastActivity.TooLongAgo)]
    public void Handle_ShouldClassifyLastActivity_When_InactiveTimeGiven(double hours, LastActivity expected)
    {
        // arrange
        var handler = Handler(MockWatcher(OneUser(hours)));

        // act
        var result = handler.Handle(new VkActivityQuery(), CancellationToken.None).Result;

        // assert
        result.Users.Should().ContainSingle();
        result.Users[0].LastActivity.Should().Be(expected);
        result.Users[0].InactiveTime.Should().Be(TimeSpan.FromHours(hours));
    }

    [Fact]
    public void Handle_ShouldFormatFullName_When_UserGiven()
    {
        // arrange
        var handler = Handler(MockWatcher(OneUser(1)));

        // act
        var result = handler.Handle(new VkActivityQuery(), CancellationToken.None).Result;

        // assert
        result.Users.Should().ContainSingle(u => u.Name == "Иван Петров");
    }

    [Fact]
    public void Handle_ShouldReturnEmptyUsers_When_NoUsersTracked()
    {
        // arrange
        var handler = Handler(MockWatcher(new Dictionary<WatcherUser, TimeSpan>()));

        // act
        var result = handler.Handle(new VkActivityQuery(), CancellationToken.None).Result;

        // assert
        result.Users.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ShouldPassTrackedIdsAndToken_When_WatcherCalled()
    {
        // arrange
        var mock = new Mock<IUserWatcher>();
        int[]? capturedIds = null;
        CancellationToken capturedToken = default;
        mock.Setup(w => w.GetUsersWithInactiveTimeAsync(It.IsAny<int[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int[] ids, CancellationToken ct) =>
            {
                capturedIds = ids;
                capturedToken = ct;
                return new Dictionary<WatcherUser, TimeSpan>();
            });
        var handler = Handler(mock);
        using var cts = new CancellationTokenSource();

        // act
        await handler.Handle(new VkActivityQuery(), cts.Token);

        // assert
        // TrackedIds из настроек прокидываются в IUserWatcher
        capturedIds.Should().Equal(1, 2);
        capturedToken.Should().Be(cts.Token);
    }
}
