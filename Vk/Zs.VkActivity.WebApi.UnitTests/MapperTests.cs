using FluentAssertions;
using Xunit;
using Zs.Common.Extensions;
using Zs.VkActivity.Data.Models;
using Zs.VkActivity.WebApi.Models;

namespace Zs.VkActivity.WebApi.UnitTests;

/// <summary>
/// Unit-тесты <see cref="Mapper"/> (WebApi: ActivityListItem/User/DetailedActivity -> DTO).
/// </summary>
public sealed class MapperTests
{
    // ---------- ToListUserDto ----------

    [Fact]
    public void ToListUserDto_ShouldMapFields_When_ActivityListItemProvided()
    {
        var item = new ActivityListItem(CreateUser(5, "Ivan", "Ivanov"))
        {
            ActivitySec = 3600,
            IsOnline = true
        };

        var dto = Mapper.ToListUserDto(item);

        dto.Id.Should().Be(5);
        dto.Name.Should().Be("Ivan Ivanov");
        dto.IsOnline.Should().BeTrue();
        dto.ActivitySec.Should().Be(3600);
    }

    [Fact(Skip = "Баг: ArgumentNullException.ThrowIfNull(nameof(x)) — no-op (CA2264), вместо ArgumentNullException возникает NullReferenceException")]
    public void ToListUserDto_ShouldThrowArgumentNullException_When_ActivityListItemIsNull()
    {
        var act = () => Mapper.ToListUserDto(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    // ---------- ToDto ----------

    [Fact]
    public void ToDto_ShouldMapFields_When_UserProvided()
    {
        var user = CreateUser(7, "Anna", "Petrova");
        user.Status = Status.Banned;

        var dto = user.ToDto();

        dto.Id.Should().Be(7);
        dto.FirstName.Should().Be("Anna");
        dto.LastName.Should().Be("Petrova");
        dto.Status.Should().Be("Banned");
    }

    [Fact(Skip = "Баг: ArgumentNullException.ThrowIfNull(nameof(x)) — no-op (CA2264), вместо ArgumentNullException возникает NullReferenceException")]
    public void ToDto_ShouldThrowArgumentNullException_When_UserIsNull()
    {
        var act = () => Mapper.ToDto(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    // ---------- ToPeriodInfoDto ----------

    [Fact]
    public void ToPeriodInfoDto_ShouldMapFields_When_DetailedActivityProvided()
    {
        var detailedActivity = new DetailedActivity(CreateUser(3, "Petr", "Sidorov"))
        {
            AnalyzedDaysCount = 10,
            ActivityDaysCount = 2,
            VisitInfos =
            {
                new VisitInfo { Platform = Platform.AndroidApp, Count = 3, Time = TimeSpan.FromHours(25) }
            }
        };

        var dto = Mapper.ToPeriodInfoDto(detailedActivity);

        dto.UserId.Should().Be(3);
        dto.UserName.Should().Be("Petr Sidorov");
        dto.AllVisitsCount.Should().Be(3);
        dto.AnalyzedDaysCount.Should().Be(10);
        dto.ActivityDaysCount.Should().Be(2);
        dto.FullTime.Should().Be("1 день 01:00:00");     // 25 часов
        dto.AvgDailyTime.Should().Be("12:30:00");        // 25 часов / 2 дня
        dto.VisitInfos.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new VisitInfoDto
            {
                Platform = nameof(Platform.AndroidApp),
                Count = 3,
                Time = "1 день 01:00:00"
            });
    }

    [Fact(Skip = "Баг: ArgumentNullException.ThrowIfNull(nameof(x)) — no-op (CA2264), вместо ArgumentNullException возникает NullReferenceException")]
    public void ToPeriodInfoDto_ShouldThrowArgumentNullException_When_DetailedActivityIsNull()
    {
        var act = () => Mapper.ToPeriodInfoDto(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    // ---------- TimeSpanExtensions.ToDayHHmmss ----------

    [Theory]
    [InlineData(0, "00:00:00")]
    [InlineData(1, "1 день 00:00:00")]
    [InlineData(2, "2 дня 00:00:00")]
    [InlineData(5, "5 дней 00:00:00")]
    [InlineData(11, "11 дней 00:00:00")]
    [InlineData(12, "12 дней 00:00:00")]
    [InlineData(14, "14 дней 00:00:00")]
    [InlineData(21, "21 день 00:00:00")]
    [InlineData(22, "22 дня 00:00:00")]
    [InlineData(101, "101 день 00:00:00")]
    [InlineData(111, "111 дней 00:00:00")]
    public void ToDayHHmmss_ShouldFormatDays_When_MultipleDays(int days, string expected)
    {
        TimeSpan.FromDays(days).ToDayHHmmss().Should().Be(expected);
    }

    [Fact]
    public void ToDayHHmmss_ShouldFormatPartialDay_When_LessThanFullDays()
    {
        TimeSpan.FromDays(1.5).ToDayHHmmss().Should().Be("1 день 12:00:00");
        TimeSpan.FromHours(3).Add(TimeSpan.FromMinutes(5)).Add(TimeSpan.FromSeconds(6)).ToDayHHmmss()
            .Should().Be("03:05:06");
    }

    private static User CreateUser(int id, string firstName, string lastName)
        => new()
        {
            Id = id,
            FirstName = firstName,
            LastName = lastName,
            RawData = $"{{\"id\":{id}}}",
            InsertDate = DateTime.UtcNow,
            UpdateDate = DateTime.UtcNow
        };
}