using System;
using System.Text.Json;
using FluentAssertions;
using Xunit;
using Zs.VkActivity.Common.Models;
using Zs.VkActivity.Common.Models.VkApi;
using Zs.VkActivity.Data.Models;

namespace Zs.VkActivity.Worker.UnitTests;

/// <summary>
/// Unit-тесты <see cref="Mapper.ToUser"/> (маппинг UserResponse VK -> User БД).
/// </summary>
public sealed class MapperTests
{
    [Fact]
    public void ToUser_ShouldMapFields_When_ValidUserResponse()
    {
        var apiUser = new UserResponse
        {
            Id = 42,
            FirstName = "Ivan",
            LastName = "Ivanov",
            LastSeen = new LastSeenResponse { UnixTime = 1_700_000_000, Platform = Platform.AndroidApp }
        };

        var before = DateTime.UtcNow;
        var user = Mapper.ToUser(apiUser);
        var after = DateTime.UtcNow;

        user.Id.Should().Be(42);
        user.FirstName.Should().Be("Ivan");
        user.LastName.Should().Be("Ivanov");
        user.Status.Should().Be(Status.Active);
        user.RawDataHistory.Should().BeNull();
        user.InsertDate.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
        user.UpdateDate.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
    }

    [Theory]
    [InlineData("deleted", Status.Deleted)]
    [InlineData("banned", Status.Banned)]
    [InlineData(null, Status.Active)]
    [InlineData("", Status.Active)]
    [InlineData("unknown", Status.Active)]
    public void ToUser_ShouldMapStatus_When_DeactivatedHasDifferentValues(string? deactivated, Status expectedStatus)
    {
        var apiUser = new UserResponse { Id = 1, Deactivated = deactivated };

        var user = Mapper.ToUser(apiUser);

        user.Status.Should().Be(expectedStatus);
    }

    [Fact]
    public void ToUser_ShouldSkipNullProperties_When_SerializingRawData()
    {
        // JsonSerializerOptions: DefaultIgnoreCondition = WhenWritingNull
        var apiUser = new UserResponse { Id = 1, FirstName = "Ivan" };

        var user = Mapper.ToUser(apiUser);

        using var document = JsonDocument.Parse(user.RawData);
        document.RootElement.TryGetProperty("last_seen", out _).Should().BeFalse();
        document.RootElement.TryGetProperty("deactivated", out _).Should().BeFalse();
        document.RootElement.TryGetProperty("deleted", out _).Should().BeFalse();
        document.RootElement.GetProperty("id").GetInt32().Should().Be(1);
    }

    [Fact]
    public void ToUser_ShouldWriteIndentedJsonWithoutUnicodeEscaping_When_RawDataContainsCyrillic()
    {
        // Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) + WriteIndented = true
        var apiUser = new UserResponse { Id = 1, FirstName = "Иван", LastName = "Петров" };

        var user = Mapper.ToUser(apiUser);

        user.RawData.Should().Contain("Иван");
        user.RawData.Should().NotContain("\\u");
        user.RawData.Should().Contain(Environment.NewLine);
    }

    [Fact]
    public void ToUser_ShouldThrow_When_UserResponseIsNull()
    {
        // Баг: ArgumentNullException.ThrowIfNull(nameof(apiVkUser)) — no-op (передаётся строка "apiVkUser",
        // а не сам аргумент; CA2264). Вместо ArgumentNullException возникает NullReferenceException
        // на первом обращении к apiVkUser.Id. Тест документирует текущее поведение.
        var act = () => Mapper.ToUser(null!);

        act.Should().Throw<NullReferenceException>();
    }
}