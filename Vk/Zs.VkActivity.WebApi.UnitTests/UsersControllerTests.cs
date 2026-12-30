using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;
using Zs.Common.Exceptions;
using Zs.Common.Models;
using Zs.VkActivity.Common.Abstractions;
using Zs.VkActivity.Data.Models;
using Zs.VkActivity.WebApi.Controllers;
using Zs.VkActivity.WebApi.Models;

namespace Zs.VkActivity.WebApi.UnitTests;

/// <summary>
/// Unit-тесты <see cref="UsersController"/>: менеджер пользователей мокается.
/// ВНИМАНИЕ: контроллер обращается к Result.Value, а Value при неуспехе бросает FaultException
/// (Result.EnsureSuccess). Исключение перехватывает ApiExceptionFilter -> 500 с JSON Fault.
/// </summary>
public sealed class UsersControllerTests
{
    private readonly Mock<IUserManager> _userManager = new();
    private readonly UsersController _controller;

    public UsersControllerTests()
    {
        _controller = new UsersController(_userManager.Object);
    }

    [Fact]
    public void Constructor_ShouldThrow_When_UserManagerIsNull()
    {
        var act = () => new UsersController(null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("userManager");
    }

    // ---------- GetUser ----------

    [Fact]
    public async Task GetUser_ShouldReturnOk_When_UserManagerSucceeds()
    {
        var user = CreateUser(1);
        _userManager.Setup(m => m.GetUserAsync(1)).ReturnsAsync(Result.Success(user));

        var result = await _controller.GetUser(1);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var dto = ok.Value.Should().BeOfType<UserDto>().Subject;
        dto.Id.Should().Be(1);
        dto.FirstName.Should().Be("Ivan");
        dto.LastName.Should().Be("Ivanov");
        _userManager.Verify(m => m.GetUserAsync(1), Times.Once);
    }

    [Fact]
    public async Task GetUser_ShouldThrowFaultException_When_UserManagerFails()
    {
        _userManager.Setup(m => m.GetUserAsync(1))
            .ReturnsAsync(Result.Fail<User>(new Fault("User_1_NotFound")));

        var act = () => _controller.GetUser(1);

        await act.Should().ThrowAsync<FaultException>();
    }

    // ---------- AddNewUsers ----------

    [Fact]
    public async Task AddNewUsers_ShouldReturnBadRequest_When_ScreenNamesIsEmpty()
    {
        var result = await _controller.AddNewUsers(Array.Empty<string>());

        var badRequest = result.Should().BeOfType<BadRequestObjectResult>().Subject;
        badRequest.Value.Should().Be("No VK user IDs to add");
        _userManager.Verify(m => m.AddUsersAsync(It.IsAny<string[]>()), Times.Never);
    }

    [Fact]
    public async Task AddNewUsers_ShouldReturnOk_When_UserManagerSucceeds()
    {
        var users = new List<User> { CreateUser(1), CreateUser(2) };
        _userManager.Setup(m => m.AddUsersAsync(It.IsAny<string[]>())).ReturnsAsync(Result.Success(users));

        var result = await _controller.AddNewUsers(new[] { "ivan", "anna" });

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var dtos = ok.Value.Should().BeOfType<UserDto[]>().Subject;
        dtos.Should().HaveCount(2);
        _userManager.Verify(m => m.AddUsersAsync(It.Is<string[]>(s => s.Length == 2)), Times.Once);
    }

    [Fact]
    public async Task AddNewUsers_ShouldThrowFaultException_When_UserManagerFails()
    {
        _userManager.Setup(m => m.AddUsersAsync(It.IsAny<string[]>()))
            .ReturnsAsync(Result.Fail<List<User>>(new Fault("TestFault")));

        var act = () => _controller.AddNewUsers(new[] { "ivan" });

        await act.Should().ThrowAsync<FaultException>();
    }

    // ---------- AddFriendsOf ----------

    [Fact]
    public async Task AddFriendsOf_ShouldReturnBadRequest_When_UserIdIsZero()
    {
        var result = await _controller.AddFriendsOf(0);

        var badRequest = result.Should().BeOfType<BadRequestObjectResult>().Subject;
        badRequest.Value.Should().Be("userId must be present");
        _userManager.Verify(m => m.AddFriendsOf(It.IsAny<int>()), Times.Never);
    }

    [Fact]
    public async Task AddFriendsOf_ShouldReturnOk_When_UserManagerSucceeds()
    {
        var users = new List<User> { CreateUser(2) };
        _userManager.Setup(m => m.AddFriendsOf(1)).ReturnsAsync(Result.Success(users));

        var result = await _controller.AddFriendsOf(1);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var dtos = ok.Value.Should().BeOfType<UserDto[]>().Subject;
        dtos.Should().ContainSingle().Which.Id.Should().Be(2);
    }

    [Fact]
    public async Task AddFriendsOf_ShouldThrowFaultException_When_UserManagerFails()
    {
        _userManager.Setup(m => m.AddFriendsOf(1))
            .ReturnsAsync(Result.Fail<List<User>>(new Fault("TestFault")));

        var act = () => _controller.AddFriendsOf(1);

        await act.Should().ThrowAsync<FaultException>();
    }

    private static User CreateUser(int id)
        => new()
        {
            Id = id,
            FirstName = "Ivan",
            LastName = "Ivanov",
            RawData = $"{{\"id\":{id}}}",
            InsertDate = DateTime.UtcNow,
            UpdateDate = DateTime.UtcNow
        };
}