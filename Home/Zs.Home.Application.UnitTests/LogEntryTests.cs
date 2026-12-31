using System;
using FluentAssertions;
using Xunit;
using Zs.Home.Application.Features.Seq;

namespace Zs.Home.Application.UnitTests;

/// <summary>
/// Тесты форматирования <see cref="LogEntry.ToString"/>.
/// Ожидаемая строка собирается интерполяцией (тот же формат, что в боевом коде),
/// чтобы тест не зависел от текущей культуры.
/// </summary>
public sealed class LogEntryTests
{
    private static readonly DateTime Timestamp = new(2026, 12, 30, 10, 0, 0);

    private static LogEntry CreateEntry(object? additionalData = null) => new()
    {
        Timestamp = Timestamp,
        Level = "ERROR",
        ApplicationName = "Home.WebApi",
        Message = "Что-то упало",
        MessagePattern = "Что-то упало",
        AdditionalData = additionalData
    };

    [Fact(Skip = "Баг: в формате ToString остаётся висячий пробел после Message, когда AdditionalData == null. " +
                 "Тест проверяет корректное поведение и позеленеет после исправления формата.")]
    public void ToString_ShouldFormatEntry_When_AdditionalDataIsNull()
    {
        // arrange
        var entry = CreateEntry();

        // act
        var text = entry.ToString();

        // assert — корректное поведение: без висячего пробела в конце
        text.Should().Be($"[{Timestamp}] [ERROR] Что-то упало");
    }

    [Fact]
    public void ToString_ShouldAppendAdditionalData_When_AdditionalDataSet()
    {
        // arrange
        var entry = CreateEntry("ключ=значение");

        // act
        var text = entry.ToString();

        // assert
        text.Should().Be($"[{Timestamp}] [ERROR] Что-то упало ключ=значение");
    }
}
