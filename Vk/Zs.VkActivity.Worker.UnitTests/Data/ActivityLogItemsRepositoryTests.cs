using System;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Zs.Common.Extensions;
using Zs.VkActivity.Data;
using Zs.VkActivity.Data.Models;
using Zs.VkActivity.Data.Repositories;

namespace Zs.VkActivity.Worker.UnitTests.Data;

/// <summary>
/// Unit-тесты <see cref="ActivityLogItemsRepository"/> на EF InMemory.
/// FindLastUsersActivityAsync здесь не тестируется: использует сырой SQL (WITH RECURSIVE),
/// который EF InMemory не поддерживает.
/// </summary>
public sealed class ActivityLogItemsRepositoryTests
{
    private static readonly DateTime FromDate = new(2023, 01, 01, 00, 00, 00, DateTimeKind.Utc);
    private static readonly DateTime ToDate = FromDate.AddDays(1);

    private static ActivityLogItem CreateItem(int id, int userId, DateTime lastSeen)
        => new()
        {
            Id = id,
            UserId = userId,
            IsOnline = true,
            Platform = Platform.AndroidApp,
            LastSeen = lastSeen.ToUnixEpoch(),
            InsertDate = DateTime.UtcNow
        };

    private static async Task<ActivityLogItemsRepository> CreateRepositoryWithItemsAsync(params ActivityLogItem[] items)
    {
        var options = new DbContextOptionsBuilder<VkActivityContext>()
            .UseInMemoryDatabase($"ActivityLogItemsRepositoryTests_{Guid.NewGuid()}")
            .Options;

        var repository = new ActivityLogItemsRepository(new VkActivityContextFactory(options));
        await repository.SaveRangeAsync(items);

        return repository;
    }

    [Fact]
    public async Task FindAllByIdsInDateRangeAsync_ShouldFilterByUserIdAndDateRange()
    {
        var repository = await CreateRepositoryWithItemsAsync(
            CreateItem(1, userId: 1, FromDate.AddHours(1)),      // в диапазоне, пользователь 1
            CreateItem(2, userId: 1, FromDate.AddHours(-1)),     // раньше диапазона
            CreateItem(3, userId: 1, ToDate.AddHours(1)),        // позже диапазона
            CreateItem(4, userId: 2, FromDate.AddHours(2)));     // в диапазоне, но другой пользователь

        var result = await repository.FindAllByIdsInDateRangeAsync(new[] { 1 }, FromDate, ToDate);

        result.Select(i => i.Id).Should().BeEquivalentTo(new[] { 1 });
    }

    [Fact]
    public async Task FindAllByIdsInDateRangeAsync_ShouldCheckBothUserIds_When_MultipleUserIdsPassed()
    {
        var repository = await CreateRepositoryWithItemsAsync(
            CreateItem(1, userId: 1, FromDate.AddHours(1)),
            CreateItem(2, userId: 2, FromDate.AddHours(2)),
            CreateItem(3, userId: 3, FromDate.AddHours(3)));

        var result = await repository.FindAllByIdsInDateRangeAsync(new[] { 1, 2 }, FromDate, ToDate);

        result.Select(i => i.Id).Should().BeEquivalentTo(new[] { 1, 2 });
    }

    [Fact]
    public async Task FindAllByIdsInDateRangeAsync_ShouldReturnEmpty_When_NoItemsInRange()
    {
        var repository = await CreateRepositoryWithItemsAsync(
            CreateItem(1, userId: 1, FromDate.AddHours(-5)));

        var result = await repository.FindAllByIdsInDateRangeAsync(new[] { 1 }, FromDate, ToDate);

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task FindAllByIdsInDateRangeAsync_ShouldIncludeBoundaryItems_When_LastSeenEqualsRangeBounds()
    {
        // Границы включительные: LastSeen >= fromDate.ToUnixEpoch() && LastSeen <= toDate.ToUnixEpoch()
        var repository = await CreateRepositoryWithItemsAsync(
            CreateItem(1, userId: 1, FromDate),
            CreateItem(2, userId: 1, ToDate));

        var result = await repository.FindAllByIdsInDateRangeAsync(new[] { 1 }, FromDate, ToDate);

        result.Select(i => i.Id).Should().BeEquivalentTo(new[] { 1, 2 });
    }
}