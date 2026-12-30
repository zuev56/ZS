using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Xunit;
using Zs.VkActivity.WebApi.Controllers;

namespace Zs.VkActivity.WebApi.UnitTests;

/// <summary>
/// Unit-тесты <see cref="SettingsController"/>: отдаёт конфигурацию приложения отформатированной строкой.
/// </summary>
public sealed class SettingsControllerTests
{
    private readonly SettingsController _controller = new();

    [Fact]
    public async Task GetAllSettings_ShouldReturnOk_WithFormattedConfiguration()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Vk:AccessToken"] = "token-value",
                ["ConnectionStrings:Default"] = "Host=localhost"
            })
            .Build();

        var result = await _controller.GetAllSettings(configuration);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var formatted = ok.Value.Should().BeOfType<string>().Subject;
        formatted.Should().Contain("Vk");
        formatted.Should().Contain("ConnectionStrings");
    }

    [Fact]
    public async Task GetAllSettings_ShouldReturnOk_When_ConfigurationIsEmpty()
    {
        var configuration = new ConfigurationBuilder().Build();

        var result = await _controller.GetAllSettings(configuration);

        result.Should().BeOfType<OkObjectResult>();
    }
}