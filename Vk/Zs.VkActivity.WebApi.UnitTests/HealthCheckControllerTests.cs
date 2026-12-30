using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Xunit;
using Zs.VkActivity.WebApi.Controllers;

namespace Zs.VkActivity.WebApi.UnitTests;

/// <summary>
/// Unit-тесты <see cref="HealthCheckController"/>.
/// ВНИМАНИЕ: ветка GET (реальная проверка БД через DbInfoService.GetInfoAsync) НЕ покрыта —
/// требует работающего PostgreSQL и не является юнит-тестом. Покрыт только ветка HEAD.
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