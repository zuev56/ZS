using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;
using Zs.Common.Services.Logging.DelayedLogger;
using Zs.VkActivity.Common.Abstractions;
using Zs.VkActivity.Common.Models.VkApi;
using Zs.VkActivity.Data.Abstractions;
using Zs.VkActivity.Data.Models;
using Zs.VkActivity.Worker.Abstractions;
using Zs.VkActivity.Worker.Services;
using Zs.VkActivity.Worker.UnitTests.Data;

namespace Zs.VkActivity.Worker.UnitTests;

/// <summary>
/// Unit-тесты <see cref="ActivityLogger"/>.
/// Репозитории мокаются (Moq), а не EF InMemory: <see cref="IActivityLogItemsRepository.FindLastUsersActivityAsync"/>
/// использует сырой SQL (WITH RECURSIVE), который EF InMemory не поддерживает
/// (InvalidOperationException: FromSqlQueryRootExpression wasn't handled by provider code).
/// </summary>
public sealed class ActivityLoggerTests
{
    private const int UserId = 42;
    private const int OtherUserId = 77;

    private readonly Mock<IActivityLogItemsRepository> _activityLogRepo = new();
    private readonly Mock<IUsersRepository> _usersRepo = new();
    private readonly Mock<IVkIntegration> _vkIntegration = new();
    private readonly Mock<IDelayedLogger<ActivityLogger>> _delayedLogger = new();

    // ---------- SaveUsersActivityAsync ----------

    [Fact]
    public async Task SaveUsersActivityAsync_ShouldFail_When_NoUsersInDatabase()
    {
        var activityLogger = CreateActivityLogger();
        _usersRepo.Setup(m => m.FindAllIdsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<int>());

        var result = await activityLogger.SaveUsersActivityAsync();

        result.Successful.Should().BeFalse();
        result.Fault!.Code.Should().Be("NoUsersInDatabase");
        _activityLogRepo.Verify(m => m.SaveRangeAsync(It.IsAny<IEnumerable<ActivityLogItem>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SaveUsersActivityAsync_ShouldSaveOnlyChangedUsers_When_ActivityChanged()
    {
        // user1 сменил платформу, user2 не изменился, user3 — last_seen == null (удалён/забанен)
        var apiLastSeenTime = 1_700_000_000;
        var loggedLastSeen = apiLastSeenTime - 100;

        var activityLogger = CreateActivityLogger();
        _usersRepo.Setup(m => m.FindAllIdsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { UserId, OtherUserId, 999 });

        var lastItems = new List<ActivityLogItem>
        {
            // user1: другая платформа -> будет новая запись
            new() { UserId = UserId, IsOnline = true, Platform = Platform.IPhoneApp, LastSeen = loggedLastSeen },
            // user2: состояние совпадает с текущим -> записи не будет
            new() { UserId = OtherUserId, IsOnline = false, Platform = Platform.AndroidApp, LastSeen = apiLastSeenTime }
        };
        _activityLogRepo.Setup(m => m.FindLastUsersActivityAsync(It.IsAny<int[]>()))
            .ReturnsAsync(lastItems);

        _vkIntegration.Setup(m => m.GetUsersWithActivityInfoAsync(It.IsAny<string[]>()))
            .ReturnsAsync(new List<UserResponse>
            {
                new() { Id = UserId, IsOnline = 0, LastSeen = new LastSeenResponse { UnixTime = apiLastSeenTime, Platform = Platform.AndroidApp } },
                new() { Id = OtherUserId, IsOnline = 0, LastSeen = new LastSeenResponse { UnixTime = apiLastSeenTime, Platform = Platform.AndroidApp } },
                new() { Id = 999, IsOnline = 0, LastSeen = null }
            });

        List<ActivityLogItem>? savedItems = null;
        _activityLogRepo.Setup(m => m.SaveRangeAsync(It.IsAny<IEnumerable<ActivityLogItem>>(), It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<ActivityLogItem>, CancellationToken>((items, _) => savedItems = items.ToList())
            .ReturnsAsync(true);

        var result = await activityLogger.SaveUsersActivityAsync();

        result.Successful.Should().BeTrue();
        savedItems.Should().ContainSingle().Which.Should().BeEquivalentTo(new ActivityLogItem
        {
            UserId = UserId,
            IsOnline = false,
            Platform = Platform.AndroidApp,
            LastSeen = apiLastSeenTime,
            InsertDate = savedItems![0].InsertDate
        }, options => options.Excluding(i => i.Id).Excluding(i => i.User));
    }

    [Fact]
    public async Task SaveUsersActivityAsync_ShouldKeepLoggedLastSeen_When_ApiLastSeenIsOlder()
    {
        // VK корректирует last_seen: должно сохраняться максимальное из уже записанного и текущего
        const int apiLastSeenTime = 1_700_000_000;
        const int loggedLastSeen = apiLastSeenTime + 500;

        var activityLogger = CreateActivityLogger();
        _usersRepo.Setup(m => m.FindAllIdsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { UserId });

        _activityLogRepo.Setup(m => m.FindLastUsersActivityAsync(It.IsAny<int[]>()))
            .ReturnsAsync(new List<ActivityLogItem>
            {
                new() { UserId = UserId, IsOnline = false, Platform = Platform.AndroidApp, LastSeen = loggedLastSeen }
            });

        _vkIntegration.Setup(m => m.GetUsersWithActivityInfoAsync(It.IsAny<string[]>()))
            .ReturnsAsync(new List<UserResponse>
            {
                new() { Id = UserId, IsOnline = 1, LastSeen = new LastSeenResponse { UnixTime = apiLastSeenTime, Platform = Platform.AndroidApp } }
            });

        List<ActivityLogItem>? savedItems = null;
        _activityLogRepo.Setup(m => m.SaveRangeAsync(It.IsAny<IEnumerable<ActivityLogItem>>(), It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<ActivityLogItem>, CancellationToken>((items, _) => savedItems = items.ToList())
            .ReturnsAsync(true);

        var result = await activityLogger.SaveUsersActivityAsync();

        result.Successful.Should().BeTrue();
        savedItems.Should().ContainSingle().Which.LastSeen.Should().Be(loggedLastSeen);
        savedItems![0].IsOnline.Should().BeTrue();
    }

    [Fact]
    public async Task SaveUsersActivityAsync_ShouldNotSave_When_NothingChanged()
    {
        var activityLogger = CreateActivityLogger();
        _usersRepo.Setup(m => m.FindAllIdsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { UserId });

        _activityLogRepo.Setup(m => m.FindLastUsersActivityAsync(It.IsAny<int[]>()))
            .ReturnsAsync(new List<ActivityLogItem>
            {
                new() { UserId = UserId, IsOnline = true, Platform = Platform.AndroidApp, LastSeen = 1_700_000_000 }
            });

        _vkIntegration.Setup(m => m.GetUsersWithActivityInfoAsync(It.IsAny<string[]>()))
            .ReturnsAsync(new List<UserResponse>
            {
                new() { Id = UserId, IsOnline = 1, LastSeen = new LastSeenResponse { UnixTime = 1_699_999_000, Platform = Platform.AndroidApp } }
            });

        var result = await activityLogger.SaveUsersActivityAsync();

        result.Successful.Should().BeTrue();
        _activityLogRepo.Verify(m => m.SaveRangeAsync(It.IsAny<IEnumerable<ActivityLogItem>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SaveUsersActivityAsync_ShouldStillSucceed_When_SaveRangeFailed()
    {
        // Особенности: при сбое сохранения (SaveRangeAsync == false) LogVkUsersActivityAsync возвращает -1,
        // но общий результат всё равно остаётся успехом
        var activityLogger = CreateActivityLogger();
        _usersRepo.Setup(m => m.FindAllIdsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { UserId });

        _activityLogRepo.Setup(m => m.FindLastUsersActivityAsync(It.IsAny<int[]>()))
            .ReturnsAsync(new List<ActivityLogItem>());

        _vkIntegration.Setup(m => m.GetUsersWithActivityInfoAsync(It.IsAny<string[]>()))
            .ReturnsAsync(new List<UserResponse>
            {
                new() { Id = UserId, IsOnline = 1, LastSeen = new LastSeenResponse { UnixTime = 1_700_000_000, Platform = Platform.AndroidApp } }
            });

        _activityLogRepo.Setup(m => m.SaveRangeAsync(It.IsAny<IEnumerable<ActivityLogItem>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await activityLogger.SaveUsersActivityAsync();

        result.Successful.Should().BeTrue();
    }

    [Fact]
    public async Task SaveUsersActivityAsync_ShouldFailAndSetUndefined_When_VkIntegrationThrows()
    {
        var activityLogger = CreateActivityLogger();
        _usersRepo.Setup(m => m.FindAllIdsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { UserId });

        _vkIntegration.Setup(m => m.GetUsersWithActivityInfoAsync(It.IsAny<string[]>()))
            .ThrowsAsync(new InvalidOperationException("VK API unavailable"));

        // Для обработчика исключения (ChangeAllUserActivitiesToUndefinedAsync): база пользователей есть, журнал активностей пуст
        _usersRepo.Setup(m => m.FindAllAsync(
                It.IsAny<Expression<Func<User, bool>>>(),
                It.IsAny<Func<IQueryable<User>, IOrderedQueryable<User>>>(),
                It.IsAny<int?>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<User> { new() { Id = UserId } });
        _activityLogRepo.Setup(m => m.FindLastUsersActivityAsync(It.IsAny<int[]>()))
            .ReturnsAsync(new List<ActivityLogItem>());

        var result = await activityLogger.SaveUsersActivityAsync();

        result.Successful.Should().BeFalse();
        result.Fault!.Code.Should().Be("SaveUsersActivityError");

        // Исключение залогировано в DelayedLogger и запущена установка "неопределённой" активности
        _delayedLogger.Verify(m => m.LogError(It.IsAny<string>()), Times.Once);
        _usersRepo.Verify(m => m.FindAllAsync(
            It.IsAny<Expression<Func<User, bool>>>(),
            It.IsAny<Func<IQueryable<User>, IOrderedQueryable<User>>>(),
            It.IsAny<int?>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    // ---------- ChangeAllUserActivitiesToUndefinedAsync ----------

    [Fact]
    public async Task ChangeAllUserActivitiesToUndefinedAsync_ShouldFail_When_ActivityLogIsEmpty()
    {
        var activityLogger = CreateActivityLogger();
        _usersRepo.Setup(m => m.FindAllAsync(
                It.IsAny<Expression<Func<User, bool>>>(),
                It.IsAny<Func<IQueryable<User>, IOrderedQueryable<User>>>(),
                It.IsAny<int?>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<User> { new() { Id = UserId } });
        _activityLogRepo.Setup(m => m.FindLastUsersActivityAsync(It.IsAny<int[]>()))
            .ReturnsAsync(new List<ActivityLogItem>());

        var result = await activityLogger.ChangeAllUserActivitiesToUndefinedAsync();

        result.Successful.Should().BeFalse();
        // Особенности: Result.Fail(string) -> Fault с Code "Unknown" и текстом-константой
        result.Fault!.Message.Should().Be("ActivityLogIsEmpty");
        _activityLogRepo.Verify(m => m.SaveRangeAsync(It.IsAny<IEnumerable<ActivityLogItem>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ChangeAllUserActivitiesToUndefinedAsync_ShouldSaveUndefinedOnlyForUsersWithLastActivity()
    {
        var activityLogger = CreateActivityLogger();
        _usersRepo.Setup(m => m.FindAllAsync(
                It.IsAny<Expression<Func<User, bool>>>(),
                It.IsAny<Func<IQueryable<User>, IOrderedQueryable<User>>>(),
                It.IsAny<int?>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<User> { new() { Id = UserId }, new() { Id = OtherUserId }, new() { Id = 999 } });

        var lastItems = new List<ActivityLogItem>
        {
            // user1: последняя активность определена -> будет запись IsOnline = null
            new() { UserId = UserId, IsOnline = true, Platform = Platform.AndroidApp, LastSeen = 1_700_000_000 },
            // user2: последняя активность уже не определена -> пропускается (условие userActivityItem?.IsOnline != null)
            new() { UserId = OtherUserId, IsOnline = null, Platform = Platform.Undefined, LastSeen = 1_699_999_000 }
            // user3: записей активностей нет вовсе -> пропускается
        };
        _activityLogRepo.Setup(m => m.FindLastUsersActivityAsync(It.IsAny<int[]>()))
            .ReturnsAsync(lastItems);

        List<ActivityLogItem>? savedItems = null;
        _activityLogRepo.Setup(m => m.SaveRangeAsync(It.IsAny<IEnumerable<ActivityLogItem>>(), It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<ActivityLogItem>, CancellationToken>((items, _) => savedItems = items.ToList())
            .ReturnsAsync(true);

        var result = await activityLogger.ChangeAllUserActivitiesToUndefinedAsync();

        result.Successful.Should().BeTrue();
        savedItems.Should().ContainSingle().Which.Should().BeEquivalentTo(new ActivityLogItem
        {
            UserId = UserId,
            IsOnline = null,
            Platform = Platform.Undefined,
            LastSeen = 1_700_000_000
        }, options => options.Excluding(i => i.Id).Excluding(i => i.User).Excluding(i => i.InsertDate));
        savedItems![0].InsertDate.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task ChangeAllUserActivitiesToUndefinedAsync_ShouldFail_When_RepositoryThrows()
    {
        var activityLogger = CreateActivityLogger();
        _usersRepo.Setup(m => m.FindAllAsync(
                It.IsAny<Expression<Func<User, bool>>>(),
                It.IsAny<Func<IQueryable<User>, IOrderedQueryable<User>>>(),
                It.IsAny<int?>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("db down"));

        var result = await activityLogger.ChangeAllUserActivitiesToUndefinedAsync();

        result.Successful.Should().BeFalse();
        result.Fault!.Message.Should().Be(nameof(ActivityLogger.ChangeAllUserActivitiesToUndefinedAsync));
    }

    private ActivityLogger CreateActivityLogger()
        => new(
            _activityLogRepo.Object,
            _usersRepo.Object,
            _vkIntegration.Object,
            Mock.Of<ILogger<ActivityLogger>>(),
            _delayedLogger.Object);
}
