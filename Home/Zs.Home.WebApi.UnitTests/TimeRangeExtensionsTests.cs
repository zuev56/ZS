using System;
using FluentAssertions;
using Xunit;
using Zs.Common.Models;
using Zs.Home.WebApi.Common;

namespace Zs.Home.WebApi.UnitTests;

/// <summary>
/// Тесты internal-расширения <see cref="TimeRangeExtensions"/> (через InternalsVisibleTo).
/// DateTime.UtcNow не мокать — проверка длительностей с допуском.
/// </summary>
public sealed class TimeRangeExtensionsTests
{
    private static readonly TimeSpan Tolerance = TimeSpan.FromSeconds(5);

    [Theory]
    [InlineData(TimeRange.OneHour, 1.0)]
    [InlineData(TimeRange.SixHours, 6.0)]
    [InlineData(TimeRange.TwelveHours, 12.0)]
    [InlineData(TimeRange.OneDay, 24.0)]
    [InlineData(TimeRange.OneWeek, 24.0 * 7)]
    public void ToDateTimeRange_ShouldReturnRangeOfExpectedDuration_When_TimeRangeGiven(TimeRange timeRange, double expectedHours)
    {
        // act
        var before = DateTime.UtcNow;
        var range = timeRange.ToDateTimeRange();
        var after = DateTime.UtcNow;

        // assert
        range.End.Should().BeCloseTo(after, Tolerance, "конец диапазона — текущее время UTC");
        range.Start.Should().BeCloseTo(before.AddHours(-expectedHours), Tolerance,
            "начало диапазона — UtcNow минус длительность, соответствующая значению enum");
        (range.End - range.Start).TotalHours.Should()
            .BeApproximately(expectedHours, 5.0 / 3600, "длительность диапазона");
    }

    [Fact]
    public void ToDateTimeRange_ShouldThrowArgumentOutOfRange_When_InvalidEnumValue()
    {
        // arrange
        var invalid = (TimeRange)99;

        // act + assert
        ((Func<DateTimeRange>)(() => invalid.ToDateTimeRange()))
            .Should().Throw<ArgumentOutOfRangeException>();
    }
}
