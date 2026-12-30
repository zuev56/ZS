using System;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;
using Zs.VkActivity.Common.Services;

namespace Zs.VkActivity.Worker.UnitTests;

/// <summary>
/// Unit-тесты <see cref="VkIntegration"/> — только валидация аргументов (до обращения к VK API).
/// Сам HTTP-взаимодействие недосягаемо для юнит-теста: класс sealed, HttpClient создаётся внутри,
/// а валидация происходит до первого сетевого вызова.
/// </summary>
public sealed class VkIntegrationTests
{
    private readonly VkIntegration _vkIntegration = new(token: "test-token", version: "5.131");

    [Fact]
    public async Task GetUsersWithActivityInfoAsync_ShouldThrow_When_UserScreenNamesIsNull()
    {
        var act = () => _vkIntegration.GetUsersWithActivityInfoAsync(null!);

        await act.Should().ThrowAsync<ArgumentNullException>().WithParameterName("userScreenNames");
    }

    [Fact]
    public async Task GetUsersWithActivityInfoAsync_ShouldThrow_When_UserScreenNamesIsEmpty()
    {
        var act = () => _vkIntegration.GetUsersWithActivityInfoAsync(Array.Empty<string>());

        await act.Should().ThrowAsync<ArgumentException>()
            .WithParameterName("userScreenNames")
            .WithMessage("UserIds array couldn't be empty*");
    }

    [Fact]
    public async Task GetUsersWithFullInfoAsync_ShouldThrow_When_UserScreenNamesIsNull()
    {
        var act = () => _vkIntegration.GetUsersWithFullInfoAsync(null!);

        await act.Should().ThrowAsync<ArgumentNullException>().WithParameterName("userScreenNames");
    }

    [Fact]
    public async Task GetUsersWithFullInfoAsync_ShouldThrow_When_UserScreenNamesIsEmpty()
    {
        var act = () => _vkIntegration.GetUsersWithFullInfoAsync(Array.Empty<string>());

        await act.Should().ThrowAsync<ArgumentException>()
            .WithParameterName("userScreenNames")
            .WithMessage("UserIds array couldn't be empty*");
    }

    // GetFriendIds не покрыт: у метода нет валидации аргументов, а сам он сразу выполняет HTTP-запрос
    // (HttpClient создаётся внутри sealed-класса, подменить его в юнит-тесте нельзя).
}