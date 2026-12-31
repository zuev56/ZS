using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Xunit;
using Zs.VkActivity.WebApi.Controllers;

namespace Zs.VkActivity.WebApi.UnitTests;

/// <summary>
/// Unit-тесты <see cref="HealthCheckController"/>.
/// ВНИМАНИЕ: ветка GET (реальная проверка БД через DbInfoService.GetInfoAsync) покрыта только skipped-тестом —
/// требует работающего PostgreSQL. Полноценно покрыта ветка HEAD.
/// </summary>
public sealed class HealthCheckControllerTests
{
    [Fact]
    public async Task GetHealthInfo_ShouldReturnOk_When_RequestIsHead()
    {
        var controller = CreateController();
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { Request = { Method = "HEAD" } }
        };

        var result = await controller.GetHealthInfo();

        result.Should().BeOfType<OkResult>();
    }

    [Fact(Skip = "Требует реальный PostgreSQL: GET-ветка вызывает DbInfoService.GetInfoAsync (реальная проверка БД)")]
    public async Task GetHealthInfo_ShouldReturnOkWithHealthStatus_When_RequestIsGet()
    {
        var controller = CreateController();
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { Request = { Method = "GET" } }
        };

        var result = await controller.GetHealthInfo();

        result.Should().BeOfType<OkObjectResult>();
    }

    private static HealthCheckController CreateController()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = "Host=localhost;Database=test"
            })
            .Build();

        return new HealthCheckController(configuration);
    }
}