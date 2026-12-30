using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;
using Zs.Common.Models;
using Zs.VkActivity.Common.Abstractions;
using Zs.VkActivity.Common.Models.VkApi;
using Zs.VkActivity.Common.Services;
using Zs.VkActivity.Data.Abstractions;
using Zs.VkActivity.Data.Models;
using Zs.VkActivity.Worker.UnitTests.Data;

namespace Zs.VkActivity.Worker.UnitTests;

/// <summary>
/// Unit-тесты <see cref="UserManager"/>.
/// Часть тестов использует EF InMemory (через StubFactory.GetUserManager), часть — Moq-моки репозиториев.
/// </summary>
public sealed class UserManagerTests
{
    private const int DbEntitiesAmount = 1000;
    private const int SublistAmountDivider = 10;
    private readonly int _newUsersCount = DbEntitiesAmount / SublistAmountDivider;
    private readonly UserIdSet _userIdSet = UserIdSet.Create(DbEntitiesAmount, SublistAmountDivider);

    // ---------- AddUsersAsync (EF InMemory через StubFactory) ----------

    [Fact]
    public async Task AddUsersAsync_ShouldAddAll_When_NewUserIds()
    {
        var userManager = StubFactory.GetUserManager(_userIdSet);

        var addUsersResult = await userManager.AddUsersAsync(_userIdSet.NewUserStringIds);

        addUsersResult.Successful.Should().BeTrue();
        addUsersResult.Value.Should().HaveCount(_newUsersCount);
    }

    [Fact]
    public async Task AddUsersAsync_ShouldAddOnlyNew_When_NewAndExistingUserIds()
    {
        var userManager = StubFactory.GetUserManager(_userIdSet);

        var addUsersResult = await userManager.AddUsersAsync(_userIdSet.NewAndExistingUserStringIds);

        addUsersResult.Successful.Should().BeTrue();
        addUsersResult.Value.Should().HaveCount(_newUsersCount);
    }

    [Fact]
    public async Task AddUsersAsync_ShouldFail_When_VkIntegrationNotWorks()
    {
        var userManager = StubFactory.GetUserManager(_userIdSet, vkIntergationWorks: false);

        var addUsersResult = await userManager.AddUsersAsync(_userIdSet.NewUserStringIds);

        addUsersResult.Successful.Should().BeFalse();
        addUsersResult.Fault!.Message.Should().Be("New users saving failed");
    }

    // ---------- UpdateUsersAsync (EF InMemory через StubFactory) ----------

    [Fact]
    public async Task UpdateUsersAsync_ShouldSucceed_When_ExistingUsersChanged()
    {
        var userManager = StubFactory.GetUserManager(_userIdSet);

        var updateUsersResult = await userManager.UpdateUsersAsync(_userIdSet.ChangedExistingUserIds);

        updateUsersResult.Successful.Should().BeTrue();
    }

    [Fact]
    public async Task UpdateUsersAsync_ShouldFail_When_ExistingAndUnknownUsers()
    {
        // Известное поведение: обновление с неизвестными id — это Fail, а не Success с предупреждениями
        var userManager = StubFactory.GetUserManager(_userIdSet);
        var userIdsToUpdate = _userIdSet.ChangedExistingUserIds.Union(_userIdSet.NewUserIds).ToArray();

        var updateUsersResult = await userManager.UpdateUsersAsync(userIdsToUpdate);

        updateUsersResult.Successful.Should().BeFalse();
        updateUsersResult.Fault!.Message
            .Should().StartWith("Unable to update users that are not exist in database. IDs: ");
        // Неизвестные id перечислены в сообщении
        updateUsersResult.Fault.Message.Should().Contain(_userIdSet.NewUserIds.First().ToString());
    }

    [Fact]
    public async Task UpdateUsersAsync_ShouldThrow_When_UserIdsArrayIsNull()
    {
        // Баг: в отличие от AddUsersAsync (ArgumentNullException.ThrowIfNull), здесь нет null-проверки —
        // NullReferenceException на userIds.Length (UserManager.cs:78). Тест документирует текущее поведение.
        var userManager = StubFactory.GetUserManager(_userIdSet);

        var act = () => userManager.UpdateUsersAsync((int[])null!);

        await act.Should().ThrowAsync<NullReferenceException>();
    }

    [Fact]
    public async Task UpdateUsersAsync_ShouldFail_When_UserIdsArrayIsEmpty()
    {
        var userManager = StubFactory.GetUserManager(_userIdSet);

        var updateUsersResult = await userManager.UpdateUsersAsync(Array.Empty<int>());

        updateUsersResult.Successful.Should().BeFalse();
        updateUsersResult.Fault!.Message.Should().Be("userIds is null or empty");
    }

    // ---------- AddUsersAsync (Moq) ----------

    [Fact]
    public async Task AddUsersAsync_ShouldThrow_When_ScreenNamesIsNull()
    {
        var (userManager, _, _, _) = CreateUserManagerWithMocks();

        var act = () => userManager.AddUsersAsync((string[])null!);

        await act.Should().ThrowAsync<ArgumentNullException>().WithParameterName("screenNames");
    }

    [Fact]
    public async Task AddUsersAsync_ShouldFail_When_AllUsersAlreadyExist()
    {
        var (userManager, usersRepo, vkIntegration, _) = CreateUserManagerWithMocks();
        var apiUsers = new[] { CreateApiUser(1), CreateApiUser(2) };
        vkIntegration.Setup(m => m.GetUsersWithActivityInfoAsync(It.IsAny<string[]>()))
            .ReturnsAsync(apiUsers.ToList());
        usersRepo.Setup(m => m.FindAllByIdsAsync(It.IsAny<int[]>()))
            .ReturnsAsync(new List<User> { new() { Id = 1 }, new() { Id = 2 } });

        var result = await userManager.AddUsersAsync("1", "2");

        result.Successful.Should().BeFalse();
        result.Fault!.Message.Should().Be("Users already exist in DB");
        usersRepo.Verify(m => m.SaveRangeAsync(It.IsAny<IEnumerable<User>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AddUsersAsync_ShouldFailWithConfusingMessage_When_VkReturnsEmptyList()
    {
        // Особенность: пустой ответ VK даёт то же сообщение "Users already exist in DB",
        // хотя пользователи не существуют — сообщение вводит в заблуждение
        var (userManager, usersRepo, vkIntegration, _) = CreateUserManagerWithMocks();
        vkIntegration.Setup(m => m.GetUsersWithActivityInfoAsync(It.IsAny<string[]>()))
            .ReturnsAsync(new List<UserResponse>());
        usersRepo.Setup(m => m.FindAllByIdsAsync(It.IsAny<int[]>()))
            .ReturnsAsync(new List<User>());

        var result = await userManager.AddUsersAsync("1", "2");

        result.Successful.Should().BeFalse();
        result.Fault!.Message.Should().Be("Users already exist in DB");
    }

    [Fact]
    public async Task AddUsersAsync_ShouldFail_When_SaveRangeFailed()
    {
        var (userManager, usersRepo, vkIntegration, _) = CreateUserManagerWithMocks();
        SetupAddUsersFlow(vkIntegration, usersRepo, new[] { 5 });
        usersRepo.Setup(m => m.SaveRangeAsync(It.IsAny<IEnumerable<User>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await userManager.AddUsersAsync("5");

        result.Successful.Should().BeFalse();
        result.Fault!.Message.Should().Be("User saving failed");
    }

    [Fact]
    public async Task AddUsersAsync_ShouldSucceed_When_NewUsers()
    {
        var (userManager, usersRepo, vkIntegration, _) = CreateUserManagerWithMocks();
        SetupAddUsersFlow(vkIntegration, usersRepo, new[] { 5 });

        var result = await userManager.AddUsersAsync("5");

        result.Successful.Should().BeTrue();
        result.Value.Should().ContainSingle().Which.Id.Should().Be(5);
        usersRepo.Verify(m => m.SaveRangeAsync(It.IsAny<IEnumerable<User>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    // ---------- UpdateUsersAsync (Moq) ----------

    [Fact]
    public async Task UpdateUsersAsync_ShouldFail_When_VkReturnsEmptyList()
    {
        var (userManager, usersRepo, vkIntegration, _) = CreateUserManagerWithMocks();
        usersRepo.Setup(m => m.FindExistingIdsAsync(It.IsAny<int[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { 1 });
        vkIntegration.Setup(m => m.GetUsersWithFullInfoAsync(It.IsAny<string[]>()))
            .ReturnsAsync(new List<UserResponse>());

        var result = await userManager.UpdateUsersAsync(1);

        result.Successful.Should().BeFalse();
        result.Fault!.Message.Should().Be("Vk API error: cannot get users by IDs");
        usersRepo.Verify(m => m.UpdateRangeAsync(It.IsAny<IEnumerable<User>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateUsersAsync_ShouldSucceed_When_AllUsersExist()
    {
        var (userManager, usersRepo, vkIntegration, _) = CreateUserManagerWithMocks();
        usersRepo.Setup(m => m.FindExistingIdsAsync(It.IsAny<int[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { 1, 2 });
        vkIntegration.Setup(m => m.GetUsersWithFullInfoAsync(It.IsAny<string[]>()))
            .ReturnsAsync(new List<UserResponse> { CreateApiUser(1), CreateApiUser(2) });
        usersRepo.Setup(m => m.UpdateRangeAsync(It.IsAny<IEnumerable<User>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var result = await userManager.UpdateUsersAsync(1, 2);

        result.Successful.Should().BeTrue();
        usersRepo.Verify(m => m.UpdateRangeAsync(It.IsAny<IEnumerable<User>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateUsersAsync_ShouldReturnFault_When_UpdateRangeFailed()
    {
        var (userManager, usersRepo, vkIntegration, _) = CreateUserManagerWithMocks();
        usersRepo.Setup(m => m.FindExistingIdsAsync(It.IsAny<int[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { 1 });
        vkIntegration.Setup(m => m.GetUsersWithFullInfoAsync(It.IsAny<string[]>()))
            .ReturnsAsync(new List<UserResponse> { CreateApiUser(1) });
        usersRepo.Setup(m => m.UpdateRangeAsync(It.IsAny<IEnumerable<User>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Fail("db update error"));

        var result = await userManager.UpdateUsersAsync(1);

        result.Successful.Should().BeFalse();
        result.Fault!.Message.Should().Be("db update error");
    }

    // ---------- AddFriendsOf ----------

    [Fact]
    public async Task AddFriendsOf_ShouldSucceed_When_FriendsAdded()
    {
        var (userManager, usersRepo, vkIntegration, _) = CreateUserManagerWithMocks();
        vkIntegration.Setup(m => m.GetFriendIds(5))
            .ReturnsAsync(new[] { 101, 102 });
        SetupAddUsersFlow(vkIntegration, usersRepo, new[] { 101, 102 });

        var result = await userManager.AddFriendsOf(5);

        result.Successful.Should().BeTrue();
        result.Value.Should().HaveCount(2);
    }

    [Fact]
    public async Task AddFriendsOf_ShouldFail_When_VkIntegrationThrows()
    {
        var (userManager, _, vkIntegration, _) = CreateUserManagerWithMocks();
        vkIntegration.Setup(m => m.GetFriendIds(5))
            .ThrowsAsync(new InvalidOperationException("VK API unavailable"));

        var result = await userManager.AddFriendsOf(5);

        result.Successful.Should().BeFalse();
        result.Fault!.Message.Should().Be("Add friends failed");
    }

    // ---------- GetUserAsync ----------

    [Fact]
    public async Task GetUserAsync_ShouldSucceed_When_UserFound()
    {
        var (userManager, usersRepo, _, _) = CreateUserManagerWithMocks();
        var user = new User { Id = 5, FirstName = "Ivan", LastName = "Ivanov", RawData = "{}" };
        usersRepo.Setup(m => m.FindByIdAsync(5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        var result = await userManager.GetUserAsync(5);

        result.Successful.Should().BeTrue();
        result.Value.Id.Should().Be(5);
    }

    [Fact]
    public async Task GetUserAsync_ShouldFail_When_UserNotFound()
    {
        var (userManager, usersRepo, _, _) = CreateUserManagerWithMocks();
        usersRepo.Setup(m => m.FindByIdAsync(5, It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);

        var result = await userManager.GetUserAsync(5);

        result.Successful.Should().BeFalse();
        result.Fault!.Message.Should().Be("Not Found");
    }

    // ---------- Helpers ----------

    private static (UserManager UserManager, Mock<IUsersRepository> UsersRepo, Mock<IVkIntegration> VkIntegration, Mock<ILogger<UserManager>> Logger)
        CreateUserManagerWithMocks()
    {
        var usersRepo = new Mock<IUsersRepository>();
        var vkIntegration = new Mock<IVkIntegration>();
        var logger = new Mock<ILogger<UserManager>>();

        var userManager = new UserManager(usersRepo.Object, vkIntegration.Object, logger.Object);

        return (userManager, usersRepo, vkIntegration, logger);
    }

    /// <summary>
    /// Настраивает полный успешный поток AddUsersAsync: VK возвращает пользователей с указанными id,
    /// в БД их нет, сохранение проходит успешно.
    /// </summary>
    private static void SetupAddUsersFlow(Mock<IVkIntegration> vkIntegration, Mock<IUsersRepository> usersRepo, int[] newUserIds)
    {
        var apiUsers = newUserIds.Select(CreateApiUser).ToList();
        vkIntegration.Setup(m => m.GetUsersWithActivityInfoAsync(It.IsAny<string[]>()))
            .ReturnsAsync(apiUsers);
        usersRepo.Setup(m => m.FindAllByIdsAsync(It.IsAny<int[]>()))
            .ReturnsAsync(new List<User>());
        vkIntegration.Setup(m => m.GetUsersWithFullInfoAsync(It.IsAny<string[]>()))
            .ReturnsAsync(apiUsers);
        usersRepo.Setup(m => m.SaveRangeAsync(It.IsAny<IEnumerable<User>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
    }

    private static UserResponse CreateApiUser(int id) => new()
    {
        Id = id,
        FirstName = $"FirstName_{id}",
        LastName = $"LastName_{id}"
    };
}