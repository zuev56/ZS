using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;
using Zs.Common.Exceptions;
using Zs.Common.Models;
using Zs.VkActivity.Data.Models;
using Zs.VkActivity.WebApi.Abstractions;
using Zs.VkActivity.WebApi.Controllers;
using Zs.VkActivity.WebApi.Models;

namespace Zs.VkActivity.WebApi.UnitTests;

/// <summary>
/// Unit-тесты <see cref="ListUsersController"/>: аналитик активности мокается.
/// </summary>
public sealed class ListUsersControllerTests
{
    private readonly Mock<IActivityAnalyzer> _analyzer = new();
    private readonly ListUsersController _controller;

    public ListUsersControllerTests()
    {
        _controller = new ListUsersController(_analyzer.Object);
    }

    [Fact]
    public void Constructor_ShouldThrow_When_AnalyzerIsNull()
    {
        var act = () => new ListUsersController(null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("activityAnalyzer");
    }

    [Fact]
    public async Task GetUsersWithActivity_ShouldReturnOk_When_AnalyzerSucceeds()
    {
        var items = new List<ActivityListItem>
        {
            new(CreateUser(1)) { ActivitySec = 100, IsOnline = true },
            new(CreateUser(2)) { ActivitySec = 50, IsOnline = false }
        };
        _analyzer.Setup(m => m.GetUsersWithActivityAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<string?>()))
            .ReturnsAsync(Result.Success(items));

        var fromDate = new DateTime(2023, 06, 01, 0, 0, 0, DateTimeKind.Utc);
        var toDate = new DateTime(2023, 06, 30, 0, 0, 0, DateTimeKind.Utc);
        var result = await _controller.GetUsersWithActivity(fromDate, toDate, "ivan");

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var dtos = ok.Value.Should().BeOfType<ListUserDto[]>().Subject;
        dtos.Should().HaveCount(2);
        dtos[0].Id.Should().Be(1);
        dtos[0].Name.Should().Be("Ivan Ivanov");
        dtos[0].IsOnline.Should().BeTrue();
        dtos[0].ActivitySec.Should().Be(100); // у ActivitySec internal set — сравниваем по полям
        _analyzer.Verify(m => m.GetUsersWithActivityAsync(fromDate, toDate, "ivan"), Times.Once);
    }

    [Fact]
    public async Task GetUsersWithActivity_ShouldThrowFaultException_When_AnalyzerFails()
    {
        // Особенность: при неуспешном Result контроллер читает .Value — бросается FaultException
        _analyzer.Setup(m => m.GetUsersWithActivityAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<string?>()))
            .ReturnsAsync(Result.Fail<List<ActivityListItem>>(new Fault("TestFault")));

        var act = () => _controller.GetUsersWithActivity(DateTime.UtcNow.AddDays(-1), DateTime.UtcNow, null);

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