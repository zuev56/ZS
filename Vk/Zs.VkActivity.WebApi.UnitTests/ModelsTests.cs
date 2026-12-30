using System.Text.Json;
using FluentAssertions;
using Xunit;
using Zs.VkActivity.Data.Models;
using Zs.VkActivity.WebApi.Models;

namespace Zs.VkActivity.WebApi.UnitTests;

/// <summary>
/// Unit-тесты моделей WebApi: <see cref="DetailedActivity"/>, <see cref="ActivityLogPage"/>,
/// вспомогательный класс TimeSpanExtensions (помечен комментарием "Tmp" в DetailedActivity.cs).
/// </summary>
public sealed class ModelsTests
{
    // ---------- DetailedActivity ----------

    [Fact]
    public void DetailedActivity_ShouldUseIdFromRawData_When_ConstructorCalled()
    {
        // quirk: Url строится из поля "id" внутри RawData, а не из User.Id
        var user = CreateUser(id: 5, rawDataId: 42);

        var activity = new DetailedActivity(user);

        activity.UserId.Should().Be(5);
        activity.Url.Should().Be("https://vk.ru/id42", "Url берёт id из RawData, а не из User.Id");
    }

    [Fact]
    public void DetailedActivity_ShouldSetNameFromFirstAndLastName()
    {
        var activity = new DetailedActivity(CreateUser(1, rawDataId: 1));

        activity.UserName.Should().Be("Ivan Ivanov");
    }

    [Fact]
    public void DetailedActivity_ShouldThrow_When_RawDataIsInvalidJson()
    {
        var user = CreateUser(1, rawDataId: 1, rawData: "not a json");

        var act = () => new DetailedActivity(user);

        act.Should().Throw<JsonException>();
    }

    [Fact]
    public void DetailedActivity_ShouldThrow_When_RawDataHasNoIdProperty()
    {
        var user = CreateUser(1, rawDataId: 1, rawData: "{}");

        var act = () => new DetailedActivity(user);

        act.Should().Throw<KeyNotFoundException>();
    }

    [Fact]
    public void DetailedActivity_ShouldCalculateFullTimeAndCounts_When_VisitInfosPresent()
    {
        var activity = new DetailedActivity(CreateUser(1, rawDataId: 1))
        {
            ActivityDaysCount = 2,
            VisitInfos =
            {
                new VisitInfo { Platform = Platform.AndroidApp, Count = 1, Time = TimeSpan.FromHours(1) },
                new VisitInfo { Platform = Platform.FullSiteVersion, Count = 2, Time = TimeSpan.FromHours(2) }
            }
        };

        activity.FullTime.Should().Be(TimeSpan.FromHours(3));
        activity.AllVisitsCount.Should().Be(3);
        activity.AvgDailyTime.Should().Be(TimeSpan.FromHours(1.5));
    }

    [Fact]
    public void DetailedActivity_ShouldHaveZeroAvgDailyTime_When_NoActivityDays()
    {
        var activity = new DetailedActivity(CreateUser(1, rawDataId: 1))
        {
            ActivityDaysCount = 0
        };

        activity.FullTime.Should().Be(TimeSpan.Zero);
        activity.AllVisitsCount.Should().Be(0);
        activity.AvgDailyTime.Should().Be(TimeSpan.Zero, "при ActivityDaysCount == 0 деления не происходит");
    }

    // ---------- ActivityLogPage ----------

    [Fact]
    public void ActivityLogPage_ShouldHaveEmptyItemsByDefault()
    {
        var page = new ActivityLogPage { Page = 2 };

        page.Page.Should().Be(2);
        page.Items.Should().NotBeNull().And.BeEmpty();
    }

    // ---------- TimeSpanExtensions.Sum (класс "Tmp") ----------

    [Fact]
    public void TimeSpanSum_ShouldSumAllTimeSpans()
    {
        var visits = new[]
        {
            new VisitInfo { Time = TimeSpan.FromHours(1) },
            new VisitInfo { Time = TimeSpan.FromHours(2.5) }
        };

        visits.Sum(v => v.Time).Should().Be(TimeSpan.FromHours(3.5));
    }

    [Fact]
    public void TimeSpanSum_ShouldReturnZero_When_EmptySequence()
    {
        Array.Empty<VisitInfo>().Sum(v => v.Time).Should().Be(TimeSpan.Zero);
    }

    private static User CreateUser(int id, int rawDataId, string? rawData = null)
        => new()
        {
            Id = id,
            FirstName = "Ivan",
            LastName = "Ivanov",
            RawData = rawData ?? $"{{\"id\":{rawDataId}}}",
            InsertDate = DateTime.UtcNow,
            UpdateDate = DateTime.UtcNow
        };
}