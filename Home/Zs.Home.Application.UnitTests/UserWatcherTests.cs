using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using Xunit;
using Zs.Home.Application.Features.VkUsers;
using Zs.VkActivity.WebApi;

namespace Zs.Home.Application.UnitTests;

/// <summary>
/// Тесты <see cref="UserWatcher"/>: маппинг UserDto → User и расчёт времени неактивности.
/// </summary>
public sealed class UserWatcherTests
{
    private static UserWatcher CreateWatcher(
        Mock<IActivityLogClient> activityLog,
        Mock<IUsersClient> users) =>
        new(activityLog.Object, users.Object);

    private static Mock<IActivityLogClient> ActivityLogWithLastVisit(int userId, DateTimeOffset lastSeen)
    {
        var mock = new Mock<IActivityLogClient>();
        mock.Setup(c => c.GetLastVisitDateAsync(userId, It.IsAny<CancellationToken>()))
            .Returns(Task.FromResult(lastSeen));
        return mock;
    }

    private static Mock<IUsersClient> UsersWithUser(int userId, string firstName, string lastName)
    {
        var mock = new Mock<IUsersClient>();
        mock.Setup(c => c.GetUserAsync(userId, It.IsAny<CancellationToken>()))
            .Returns(Task.FromResult(new UserDto(firstName, userId, lastName, string.Empty)));
        return mock;
    }

    [Fact]
    public async Task GetUsersWithInactiveTimeAsync_ShouldMapUsersAndInactiveTime_When_SingleUserExists()
    {
        // arrange
        var lastSeenUtc = DateTime.UtcNow.AddHours(-3);
        var activityLog = ActivityLogWithLastVisit(1, new DateTimeOffset(lastSeenUtc, TimeSpan.Zero));
        var users = UsersWithUser(1, "Иван", "Петров");
        var watcher = CreateWatcher(activityLog, users);

        // act
        var result = await watcher.GetUsersWithInactiveTimeAsync(new[] { 1 }, CancellationToken.None);

        // assert
        result.Should().HaveCount(1);
        var entry = result.Single();
        entry.Key.Id.Should().Be(1, "пользователь маппится из UserDto.Id");
        entry.Key.FirstName.Should().Be("Иван");
        entry.Key.LastName.Should().Be("Петров");
        entry.Value.Should().BeCloseTo(TimeSpan.FromHours(3), TimeSpan.FromSeconds(5),
            "неактивность = UtcNow - время последнего визита");
    }

    [Fact]
    public async Task GetUsersWithInactiveTimeAsync_ShouldMapAllUsers_When_MultipleUserIds()
    {
        // arrange
        var lastSeenUtc = DateTime.UtcNow.AddMinutes(-30);
        var seen = new DateTimeOffset(lastSeenUtc, TimeSpan.Zero);
        var activityLog = new Mock<IActivityLogClient>();
        activityLog.Setup(c => c.GetLastVisitDateAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(Task.FromResult(seen));
        var users = new Mock<IUsersClient>();
        users.Setup(c => c.GetUserAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns((int id, CancellationToken _) =>
                Task.FromResult(new UserDto("Имя" + id, id, "Фамилия" + id, string.Empty)));
        var watcher = CreateWatcher(activityLog, users);

        // act
        var result = await watcher.GetUsersWithInactiveTimeAsync(new[] { 1, 2, 3 }, CancellationToken.None);

        // assert
        result.Should().HaveCount(3);
        result.Keys.Select(u => u.Id).Should().BeEquivalentTo(new[] { 1, 2, 3 });
    }

    [Fact]
    public async Task GetUsersWithInactiveTimeAsync_ShouldReturnEmptyDictionary_When_NoUserIds()
    {
        // arrange
        var watcher = CreateWatcher(new Mock<IActivityLogClient>(), new Mock<IUsersClient>());

        // act
        var result = await watcher.GetUsersWithInactiveTimeAsync(Array.Empty<int>(), CancellationToken.None);

        // assert
        result.Should().BeEmpty("пустой список id не даёт записей");
    }

    [Fact]
    public async Task GetUsersWithInactiveTimeAsync_ShouldThrowNullReference_When_UsersClientReturnsNull()
    {
        // Известная особенность кода (баг-пометка): в GetUsersWithInactiveTimeAsync есть проверка
        // «userTask.Result != null», но приватный GetUserAsync ВСЕГДА возвращает новый User
        // (никогда не null), а при null от IUsersClient происходит NullReferenceException
        // при обращении к userDto.Id. Ветка «пропуск null-пользователя» — мёртвый код.
        // Тест фиксирует фактическое поведение; код не менялся (решение по задаче 021).
        // arrange
        var activityLog = new Mock<IActivityLogClient>();
        activityLog.Setup(c => c.GetLastVisitDateAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(Task.FromResult(DateTimeOffset.UtcNow));
        var users = new Mock<IUsersClient>();
        users.Setup(c => c.GetUserAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns((Task<UserDto>)null!);
        var watcher = CreateWatcher(activityLog, users);

        // act + assert
        await watcher.Invoking(w => w.GetUsersWithInactiveTimeAsync(new[] { 1 }, CancellationToken.None))
            .Should().ThrowAsync<NullReferenceException>();
    }
}
