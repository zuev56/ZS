using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Text.Json;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Zs.VkActivity.Data;
using Zs.VkActivity.Data.Models;
using Zs.VkActivity.Data.Repositories;

namespace Zs.VkActivity.Worker.UnitTests.Data;

/// <summary>
/// Unit-тесты <see cref="UsersRepository"/> на EF InMemory.
/// FindLastUsersActivityAsync здесь не тестируется: использует сырой SQL (WITH RECURSIVE),
/// который EF InMemory не поддерживает.
/// </summary>
public sealed class UsersRepositoryTests
{
    private static User CreateUser(int id, string firstName, string lastName, string rawData = "{}")
        => new()
        {
            Id = id,
            FirstName = firstName,
            LastName = lastName,
            RawData = rawData,
            InsertDate = DateTime.UtcNow,
            UpdateDate = DateTime.UtcNow
        };

    private static async Task<UsersRepository> CreateRepositoryWithUsersAsync(params User[] users)
    {
        var options = new DbContextOptionsBuilder<VkActivityContext>()
            .UseInMemoryDatabase($"UsersRepositoryTests_{Guid.NewGuid()}")
            .Options;

        var repository = new UsersRepository(new VkActivityContextFactory(options));
        await repository.SaveRangeAsync(users);

        return repository;
    }

    // ---------- FindAllWhereNameLikeValueAsync ----------

    [Fact]
    public async Task FindAllWhereNameLikeValueAsync_ShouldFindCaseInsensitive_When_SearchingByPartOfName()
    {
        var repository = await CreateRepositoryWithUsersAsync(
            CreateUser(1, "Ivan", "Ivanov"),
            CreateUser(2, "Anna", "Petrova"),
            CreateUser(3, "ivan", "Sidorov"));

        var result = await repository.FindAllWhereNameLikeValueAsync("ivan", skip: null, take: null);

        result.Select(u => u.Id).Should().BeEquivalentTo(new[] { 1, 3 },
            "поиск нечувствителен к регистру и ищет по части имени/фамилии");
    }

    [Fact]
    public async Task FindAllWhereNameLikeValueAsync_ShouldApplySkipAndTake()
    {
        var repository = await CreateRepositoryWithUsersAsync(
            CreateUser(1, "Ivan", "Ivanov"),
            CreateUser(2, "Anna", "Petrova"),
            CreateUser(3, "ivan", "Sidorov"),
            CreateUser(4, "Ivan", "Petrov"));

        var result = await repository.FindAllWhereNameLikeValueAsync("ivan", skip: 1, take: 2);

        result.Should().HaveCount(2);
        result.Should().OnlyContain(u => u.FirstName.Contains("ivan", StringComparison.InvariantCultureIgnoreCase)
                                         || u.LastName.Contains("ivan", StringComparison.InvariantCultureIgnoreCase));
    }

    [Fact]
    public async Task FindAllWhereNameLikeValueAsync_ShouldReturnEmpty_When_NothingFound()
    {
        var repository = await CreateRepositoryWithUsersAsync(CreateUser(1, "Ivan", "Ivanov"));

        var result = await repository.FindAllWhereNameLikeValueAsync("nonexistent", skip: null, take: null);

        result.Should().BeEmpty();
    }

    // ---------- FindAllByIdsAsync / FindByIdAsync ----------

    [Fact]
    public async Task FindAllByIdsAsync_ShouldReturnOnlyExistingUsers()
    {
        var repository = await CreateRepositoryWithUsersAsync(
            CreateUser(1, "Ivan", "Ivanov"),
            CreateUser(2, "Anna", "Petrova"),
            CreateUser(3, "Petr", "Sidorov"));

        var result = await repository.FindAllByIdsAsync(new[] { 1, 3, 999 });

        result.Select(u => u.Id).Should().BeEquivalentTo(new[] { 1, 3 });
    }

    [Fact]
    public async Task FindByIdAsync_ShouldReturnUser_When_UserExists()
    {
        var repository = await CreateRepositoryWithUsersAsync(CreateUser(1, "Ivan", "Ivanov"));

        var result = await repository.FindByIdAsync(1);

        result.Should().NotBeNull();
        result!.FirstName.Should().Be("Ivan");
    }

    [Fact]
    public async Task FindByIdAsync_ShouldReturnNull_When_UserNotFound()
    {
        var repository = await CreateRepositoryWithUsersAsync(CreateUser(1, "Ivan", "Ivanov"));

        var result = await repository.FindByIdAsync(999);

        result.Should().BeNull();
    }

    // ---------- FindAllAsync / FindAllIdsAsync / FindExistingIdsAsync ----------

    [Fact]
    public async Task FindAllAsync_ShouldApplySkipAndTake()
    {
        var repository = await CreateRepositoryWithUsersAsync(
            CreateUser(1, "U1", "U1"),
            CreateUser(2, "U2", "U2"),
            CreateUser(3, "U3", "U3"),
            CreateUser(4, "U4", "U4"),
            CreateUser(5, "U5", "U5"));

        var result = await repository.FindAllAsync(skip: 1, take: 2);

        result.Should().HaveCount(2);
    }

    [Fact]
    public async Task FindAllIdsAsync_ShouldReturnAllUserIds()
    {
        var repository = await CreateRepositoryWithUsersAsync(
            CreateUser(1, "U1", "U1"),
            CreateUser(2, "U2", "U2"),
            CreateUser(7, "U7", "U7"));

        var result = await repository.FindAllIdsAsync();

        result.Should().BeEquivalentTo(new[] { 1, 2, 7 });
    }

    [Fact]
    public async Task FindExistingIdsAsync_ShouldReturnOnlyExistingIds()
    {
        var repository = await CreateRepositoryWithUsersAsync(
            CreateUser(1, "U1", "U1"),
            CreateUser(2, "U2", "U2"));

        var result = await repository.FindExistingIdsAsync(new[] { 1, 2, 999 });

        result.Should().BeEquivalentTo(new[] { 1, 2 });
    }

    // ---------- UpdateRangeAsync ----------

    [Fact]
    public async Task UpdateRangeAsync_ShouldUpdateFieldsAndSaveOldRawDataToHistory_When_UserChanged()
    {
        var repository = await CreateRepositoryWithUsersAsync(
            CreateUser(1, "Ivan", "Ivanov", rawData: "{\"id\":1,\"old\":true}"));

        var changedUser = CreateUser(1, "IvanChanged", "Ivanov", rawData: "{\"id\":1,\"new\":true}");

        var result = await repository.UpdateRangeAsync(new[] { changedUser }, CancellationToken.None);

        result.Successful.Should().BeTrue();

        var updatedUser = await repository.FindByIdAsync(1);
        updatedUser!.FirstName.Should().Be("IvanChanged");
        updatedUser.RawData.Should().Be("{\"id\":1,\"new\":true}");

        // Старый RawData сохранён в RawDataHistory с ключом "addedToHistory"
        updatedUser.RawDataHistory.Should().NotBeNull();
        using var historyDocument = JsonDocument.Parse(updatedUser.RawDataHistory!);
        var historyItem = historyDocument.RootElement.EnumerateArray().Should().ContainSingle().Subject;
        historyItem.GetProperty("id").GetInt32().Should().Be(1);
        historyItem.GetProperty("old").GetBoolean().Should().BeTrue("в истории должен быть старый RawData");
        historyItem.TryGetProperty("addedToHistory", out _).Should().BeTrue();
    }

    [Fact]
    public async Task UpdateRangeAsync_ShouldNotTouchUser_When_UserNotChanged()
    {
        var originalUser = CreateUser(1, "Ivan", "Ivanov", rawData: "{\"id\":1}");
        var repository = await CreateRepositoryWithUsersAsync(originalUser);

        var identicalUser = CreateUser(1, "Ivan", "Ivanov", rawData: "{\"id\":1}");

        var result = await repository.UpdateRangeAsync(new[] { identicalUser }, CancellationToken.None);

        result.Successful.Should().BeTrue();

        var unchangedUser = await repository.FindByIdAsync(1);
        unchangedUser!.RawDataHistory.Should().BeNull("пользователь не изменился — история не требуется");
        unchangedUser.UpdateDate.Should().Be(originalUser.UpdateDate);
    }

    [Fact]
    public async Task UpdateRangeAsync_ShouldAlwaysSucceed_When_NothingToUpdate()
    {
        // quirk: результат SaveChangesAsync (число изменений) присваивается в 'saved', но игнорируется —
        // метод всегда возвращает Success, даже если не обновил ни одной записи
        var repository = await CreateRepositoryWithUsersAsync(CreateUser(1, "Ivan", "Ivanov"));

        var unknownUser = CreateUser(999, "Unknown", "Unknown");

        var result = await repository.UpdateRangeAsync(new[] { unknownUser }, CancellationToken.None);

        result.Successful.Should().BeTrue();
    }
}