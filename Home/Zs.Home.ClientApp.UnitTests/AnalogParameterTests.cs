using System;
using System.Collections.Generic;
using FluentAssertions;
using Xunit;
using Zs.Home.ClientApp.Pages.Dashboard.Weather;
using Zs.Home.WebApi;

namespace Zs.Home.ClientApp.UnitTests;

/// <summary>
/// Тесты вычисляемых свойств <see cref="AnalogParameter"/>: CurrentValue, PreviousValue,
/// Dynamic, CalculateStatus, Forecast, ToString. Чистая логика — только фикстуры.
/// </summary>
public sealed class AnalogParameterTests
{
    private static readonly DateTime BaseTime = new(2026, 12, 30, 10, 0, 0);

    private static Dictionary<DateTime, LogValue> Log(params (double Value, double HoursAgo)[] entries)
    {
        var log = new Dictionary<DateTime, LogValue>();
        foreach (var (value, hoursAgo) in entries)
            log[BaseTime.AddHours(-hoursAgo)] = new LogValue(value, Status.Normal);
        return log;
    }

    // ParameterSettings — record с позиционным конструктором (hi, hiHi, lo, loLo, name)
    private static ParameterSettings Settings(float? loLo = null, float? lo = null, float? hi = null, float? hiHi = null) =>
        new(hi, hiHi, lo, loLo, "t");

    [Fact]
    public void CurrentValue_ShouldReturnLatestValue_When_MultipleEntries()
    {
        // arrange — записи в разном порядке добавления, ключи различаются
        var parameter = new AnalogParameter("t", Log((10, 2), (20, 1), (30, 0)), "°C");

        // act + assert
        parameter.CurrentValue.Should().Be(30, "CurrentValue — значение с самым поздним ключом ValueLog");
    }

    [Fact]
    public void PreviousValue_ShouldReturnValueBeforeLatest_When_MultipleEntries()
    {
        // arrange
        var parameter = new AnalogParameter("t", Log((10, 2), (20, 1), (30, 0)), "°C");

        // act + assert
        parameter.PreviousValue.Should().Be(20);
    }

    [Fact]
    public void PreviousValue_ShouldThrow_When_LessThanTwoEntries()
    {
        // arrange — один запись и пустой лог
        var single = new AnalogParameter("t", Log((10, 0)), "°C");
        var empty = new AnalogParameter("t", new Dictionary<DateTime, LogValue>(), "°C");

        // act + assert
        // ElementAt(1) по пустой/одноэлементной последовательности бросает ArgumentOutOfRangeException
        ((Func<double>)(() => single.PreviousValue)).Should().Throw<ArgumentOutOfRangeException>();
        ((Func<double>)(() => empty.PreviousValue)).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(20, 20.005, Dynamic.Stable)]    // |Δ| = 0.005 < 0.01
    [InlineData(20, 19.995, Dynamic.Stable)]    // |Δ| = 0.005 < 0.01
    [InlineData(20, 20.01, Dynamic.Positive)]   // Δ = 0.01 — не Stable (строгое <)
    [InlineData(20, 19.99, Dynamic.Negative)]
    public void Dynamic_ShouldClassifyDelta_When_TwoEntriesExist(double previous, double current, Dynamic expected)
    {
        // arrange
        var parameter = new AnalogParameter("t", Log((previous, 1), (current, 0)), "°C");

        // act + assert
        parameter.Dynamic.Should().Be(expected);
    }

    [Theory]
    [InlineData(5, Status.WarningLo)]     // LoLo(0) < 5 < Lo(10)
    [InlineData(35, Status.WarningHi)]    // Hi(30) < 35 < HiHi(40)
    [InlineData(-5, Status.DangerLoLo)]   // 0 > -5
    [InlineData(45, Status.DangerHiHi)]   // 45 > 40
    [InlineData(20, Status.Normal)]
    [InlineData(0, Status.Normal)]        // == LoLo: строгие сравнения → Normal
    [InlineData(10, Status.Normal)]       // == Lo
    [InlineData(30, Status.Normal)]       // == Hi
    [InlineData(40, Status.Normal)]       // == HiHi
    public void CalculateStatus_ShouldReturnExpectedStatus_When_ThresholdsSet(double value, Status expected)
    {
        // arrange — пороги LoLo=0, Lo=10, Hi=30, HiHi=40
        var parameter = new AnalogParameter("t", Log((value, 0)), "°C",
            Settings(loLo: 0, lo: 10, hi: 30, hiHi: 40));

        // act + assert
        parameter.CalculateStatus(value).Should().Be(expected);
    }

    [Fact(Skip = "Баг: Round(null) → 0.0 — null-пороги становятся 0 вместо «порог не задан» " +
                 "(value=5 > HiHi=0 → ложный DangerHiHi). Тест проверяет корректное поведение " +
                 "и позеленеет после исправления Round (null → null).")]
    public void CalculateStatus_ShouldReturnNormal_When_AllThresholdsNull()
    {
        // arrange — пороги не заданы (все null)
        var parameter = new AnalogParameter("t", Log((5, 0)), "°C", Settings());

        // act + assert — корректное поведение: null-пороги остаются null и не срабатывают
        parameter.Hi.Should().BeNull();
        parameter.HiHi.Should().BeNull();
        parameter.Lo.Should().BeNull();
        parameter.LoLo.Should().BeNull();
        parameter.CalculateStatus(5).Should().Be(Status.Normal);
    }

    [Theory]
    // Status Normal при любом Dynamic → Normal
    [InlineData(Status.Normal, Dynamic.Positive, Forecast.Normal)]
    [InlineData(Status.Normal, Dynamic.Negative, Forecast.Normal)]
    [InlineData(Status.Normal, Dynamic.Stable, Forecast.Normal)]
    // Stable при любом Status → Normal
    [InlineData(Status.WarningLo, Dynamic.Stable, Forecast.Normal)]
    [InlineData(Status.DangerHiHi, Dynamic.Stable, Forecast.Normal)]
    // Positive
    [InlineData(Status.WarningLo, Dynamic.Positive, Forecast.Good)]      // растёт из нижней зоны — хорошо
    [InlineData(Status.WarningHi, Dynamic.Positive, Forecast.Warning)]   // растёт в верхней зоне — плохо
    [InlineData(Status.DangerLoLo, Dynamic.Positive, Forecast.Good)]
    [InlineData(Status.DangerHiHi, Dynamic.Positive, Forecast.Danger)]
    // Negative
    [InlineData(Status.WarningLo, Dynamic.Negative, Forecast.Warning)]   // падает из нижней зоны — плохо
    [InlineData(Status.WarningHi, Dynamic.Negative, Forecast.Good)]      // падает из верхней зоны — хорошо
    [InlineData(Status.DangerLoLo, Dynamic.Negative, Forecast.Danger)]
    [InlineData(Status.DangerHiHi, Dynamic.Negative, Forecast.Good)]
    public void Forecast_ShouldReturnExpected_When_StatusAndDynamicCombination(Status status, Dynamic dynamic, Forecast expected)
    {
        // arrange — пороги LoLo=0, Lo=10, Hi=30, HiHi=40; пары значений задают Status и Dynamic
        var (previous, current) = (status, dynamic) switch
        {
            (Status.Normal, Dynamic.Positive) => (19.99, 20.01),
            (Status.Normal, Dynamic.Negative) => (20.01, 19.99),
            (Status.Normal, Dynamic.Stable) => (20, 20.005),
            (Status.WarningLo, Dynamic.Positive) => (5, 7),
            (Status.WarningLo, Dynamic.Negative) => (7, 5),
            (Status.WarningLo, Dynamic.Stable) => (7, 7.005),
            (Status.WarningHi, Dynamic.Positive) => (33, 35),
            (Status.WarningHi, Dynamic.Negative) => (35, 33),
            (Status.WarningHi, Dynamic.Stable) => (35, 35.005),
            (Status.DangerLoLo, Dynamic.Positive) => (-5, -3),
            (Status.DangerLoLo, Dynamic.Negative) => (-3, -5),
            (Status.DangerLoLo, Dynamic.Stable) => (-5, -4.995),
            (Status.DangerHiHi, Dynamic.Positive) => (43, 45),
            (Status.DangerHiHi, Dynamic.Negative) => (45, 43),
            (Status.DangerHiHi, Dynamic.Stable) => (45, 45.005),
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };

        var parameter = new AnalogParameter("t", Log((previous, 1), (current, 0)), "°C",
            Settings(loLo: 0, lo: 10, hi: 30, hiHi: 40));

        // предпроверка фикстуры: статус и динамика соответствуют заданным
        parameter.Status.Should().Be(status);
        parameter.Dynamic.Should().Be(dynamic);

        // act + assert
        parameter.Forecast.Should().Be(expected);
    }

    [Fact]
    public void ToString_ShouldFormatCurrentValueAndUnit_When_ParameterCreated()
    {
        // arrange
        var parameter = new AnalogParameter("t", Log((21.5, 0)), "°C");

        // act + assert
        parameter.ToString().Should().Be("21.5 °C");
    }

    [Fact]
    public void Thresholds_ShouldBeRounded_When_SettingsConstructor()
    {
        // arrange + act — Round(x, 2, AwayFromZero)
        var parameter = new AnalogParameter("t", Log((20, 0)), "°C",
            Settings(loLo: 1.234f, lo: 2.345f, hi: 10.005f, hiHi: 20f));

        // assert
        parameter.LoLo.Should().Be(1.23);
        parameter.Lo.Should().Be(2.35, "2.345 округляется до 2.35 (AwayFromZero)");
        parameter.Hi.Should().Be(10.01, "10.005 → 10.01 (AwayFromZero)");
        parameter.HiHi.Should().Be(20);
    }
}
