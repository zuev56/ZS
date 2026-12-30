using System;
using FluentAssertions;
using Xunit;
using Zs.Home.ClientApp.Common;

namespace Zs.Home.ClientApp.UnitTests;

/// <summary>
/// Тесты <see cref="TimeSpanExtensions.ToTimeAgo"/>: пороги «now» / минуты / часы / дни
/// и граничные значения.
/// </summary>
public sealed class TimeSpanExtensionsTests
{
    [Theory]
    [InlineData(0, "now")]
    [InlineData(59, "now")]                    // меньше минуты
    [InlineData(60, "1m ago")]                 // ровно минута
    [InlineData(90 * 60, "90m ago")]
    [InlineData(99 * 60L, "99m ago")]          // граница минутной ветки (не > 99)
    [InlineData(100 * 60L, "2h ago")]          // 1.67 ч округляется до 2 ч
    [InlineData(84960, "24h ago")]       // 23.6 ч < 23.7 → часовая ветка, Round(23.6)=24
    [InlineData(85320, "1d ago")]        // граница: ровно 23.7 ч → дневная ветка
    [InlineData(169200, "2d ago")]       // 47 ч
    public void ToTimeAgo_ShouldFormatAsExpected_When_TimeSpanGiven(long seconds, string expected)
    {
        // act
        var result = TimeSpan.FromSeconds(seconds).ToTimeAgo();

        // assert
        result.Should().Be(expected);
    }

    [Fact]
    public void ToTimeAgo_ShouldUseHoursBranch_When_JustBelowDayThreshold()
    {
        // arrange — 23.69 ч: ещё часовая ветка (TotalHours < 23.7)
        var time = TimeSpan.FromHours(23.69);

        // act
        var result = time.ToTimeAgo();

        // assert
        result.Should().Be("24h ago", "Math.Round(23.69) = 24");
    }
}
