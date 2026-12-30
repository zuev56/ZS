using System;
using FluentAssertions;
using Xunit;
using Zs.Common.Models;

namespace Zs.Common.UnitTests;

public sealed class DateTimeRangeTests
{
    [Fact]
    public void Should_Set_OnlyStart_When_CreatedWithSingleArgument()
    {
        var start = new DateTime(2024, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        var range = new DateTimeRange(start);

        range.Start.Should().Be(start);
        range.End.Should().Be(default);
    }

    [Fact]
    public void Should_Set_StartAndEnd_When_CreatedWithTwoArguments()
    {
        var start = new DateTime(2024, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var end = new DateTime(2024, 1, 2, 12, 0, 0, DateTimeKind.Utc);

        var range = new DateTimeRange(start, end);

        range.Start.Should().Be(start);
        range.End.Should().Be(end);
    }

    [Fact]
    public void Should_Deconstruct_To_StartAndEnd()
    {
        var start = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var end = new DateTime(2024, 1, 2, 0, 0, 0, DateTimeKind.Utc);
        var range = new DateTimeRange(start, end);

        var (actualStart, actualEnd) = range;

        actualStart.Should().Be(start);
        actualEnd.Should().Be(end);
    }

    [Theory]
    [MemberData(nameof(Ranges))]
    public void LastRanges_ShouldReturn_ExpectedDuration(
        Func<DateTimeRange> rangeFactory, TimeSpan expectedDuration)
    {
        var before = DateTime.UtcNow;
        var range = rangeFactory();
        var after = DateTime.UtcNow;

        // Start и End вычисляются в разные моменты DateTime.UtcNow,
        // поэтому проверяем с допуском на время выполнения.
        range.End.Should().BeCloseTo(after, TimeSpan.FromSeconds(5));
        range.Start.Should().BeCloseTo(before.Subtract(expectedDuration), TimeSpan.FromSeconds(5));
        (range.End - range.Start).Should().BeCloseTo(expectedDuration, TimeSpan.FromSeconds(5));
    }

    public static TheoryData<Func<DateTimeRange>, TimeSpan> Ranges() => new()
    {
        { () => DateTimeRangeExtensions.LastHourUtc, TimeSpan.FromHours(1) },
        { () => DateTimeRangeExtensions.Last6HoursUtc, TimeSpan.FromHours(6) },
        { () => DateTimeRangeExtensions.Last12HoursUtc, TimeSpan.FromHours(12) },
        { () => DateTimeRangeExtensions.LastDayUtc, TimeSpan.FromDays(1) },
        { () => DateTimeRangeExtensions.LastWeekUtc, TimeSpan.FromDays(7) },
    };

    [Fact]
    public void LastMonthUtc_ShouldReturn_RangeOfOneMonth()
    {
        var before = DateTime.UtcNow;
        var range = DateTimeRangeExtensions.LastMonthUtc;

        range.End.Should().BeCloseTo(before, TimeSpan.FromSeconds(5));
        range.Start.Should().BeCloseTo(before.AddMonths(-1), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void LastYearUtc_ShouldReturn_RangeOfOneYear()
    {
        var before = DateTime.UtcNow;
        var range = DateTimeRangeExtensions.LastYearUtc;

        range.End.Should().BeCloseTo(before, TimeSpan.FromSeconds(5));
        range.Start.Should().BeCloseTo(before.AddYears(-1), TimeSpan.FromSeconds(5));
    }
}
