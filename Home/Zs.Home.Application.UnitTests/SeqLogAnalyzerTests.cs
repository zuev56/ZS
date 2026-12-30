using System;
using System.Collections.Generic;
using System.Reflection;
using FluentAssertions;
using Seq.Api.Model.Events;
using Seq.Api.Model.Shared;
using Xunit;
using Zs.Home.Application.Features.Seq;

namespace Zs.Home.Application.UnitTests;

/// <summary>
/// Тесты приватных статических методов <see cref="SeqLogAnalyzer"/> через рефлексию
/// (прецедент: Common/AGENTS.md — приватные члены тестируются через рефлексию).
/// Публичные методы GetLogEntriesAsync/GetSummaryAsync создают SeqConnection внутри —
/// юнит-тестируемы лишь косвенно и в задаче 021 не покрываются (см. report.1.md).
/// </summary>
public sealed class SeqLogAnalyzerTests
{
    private static readonly MethodInfo HasOnlyOnePropertySetMethod =
        typeof(SeqLogAnalyzer).GetMethod("HasOnlyOnePropertySet",
            BindingFlags.NonPublic | BindingFlags.Static)!;

    private static readonly MethodInfo ToLogEntryMethod =
        typeof(SeqLogAnalyzer).GetMethod("ToLogEntry",
            BindingFlags.NonPublic | BindingFlags.Static)!;

    private static bool HasOnlyOnePropertySet(string? text, string? propertyName, string? rawText, string? formattedValue)
    {
        var token = new MessageTemplateTokenPart
        {
            Text = text,
            PropertyName = propertyName,
            RawText = rawText,
            FormattedValue = formattedValue
        };
        return (bool)HasOnlyOnePropertySetMethod.Invoke(null, new object?[] { token })!;
    }

    private static LogEntry ToLogEntry(EventEntity seqEvent) =>
        (LogEntry)ToLogEntryMethod.Invoke(null, new object?[] { seqEvent })!;

    private static EventEntity CreateEvent(
        string timestamp,
        string level,
        params MessageTemplateTokenPart[] tokens) =>
        new()
        {
            Timestamp = timestamp,
            Level = level,
            MessageTemplateTokens = new List<MessageTemplateTokenPart>(tokens),
            Properties = new List<EventPropertyPart>()
        };

    [Theory]
    [InlineData(null, null, null, null, false)] // все пусты
    [InlineData("text", null, null, null, true)]
    [InlineData(null, "Property", null, null, true)]
    [InlineData(null, null, "raw", null, true)]
    [InlineData(null, null, null, "formatted", true)]
    [InlineData("", "Property", null, null, true)] // пустая строка не считается установленной
    [InlineData("text", "Property", null, null, false)] // установлены два
    [InlineData("text", null, "raw", null, false)]
    [InlineData("text", null, null, "formatted", false)]
    [InlineData(null, "Property", "raw", "formatted", false)]
    [InlineData("text", "Property", "raw", "formatted", false)] // все четыре
    public void HasOnlyOnePropertySet_ShouldReturnTrue_When_ExactlyOnePropertySet(
        string? text, string? propertyName, string? rawText, string? formattedValue, bool expected)
    {
        // act
        var result = HasOnlyOnePropertySet(text, propertyName, rawText, formattedValue);

        // assert
        result.Should().Be(expected,
            "метод возвращает true только когда установлено ровно одно из четырёх свойств");
    }

    [Fact]
    public void ToLogEntry_ShouldMapTextToken_When_OnlyTextSet()
    {
        // arrange
        var seqEvent = CreateEvent("2026-12-30T10:00:00.0000000+00:00", "INFORMATION",
            new MessageTemplateTokenPart { Text = "Привет, мир" });

        // act
        var entry = ToLogEntry(seqEvent);

        // assert
        entry.Message.Should().Be("Привет, мир");
        entry.MessagePattern.Should().Be("Привет, мир", "для Text-токена паттерн совпадает с текстом");
        entry.Level.Should().Be("INFORMATION");
        entry.ApplicationName.Should().BeNull("свойство ApplicationName отсутствует в Properties");
        entry.Timestamp.Should().Be(DateTime.Parse(seqEvent.Timestamp));
    }

    [Fact]
    public void ToLogEntry_ShouldSubstitutePropertyValue_When_OnlyPropertyNameSet()
    {
        // arrange
        var seqEvent = CreateEvent("2026-12-30T10:00:00.0000000+00:00", "ERROR",
            new MessageTemplateTokenPart { PropertyName = "UserId" });
        seqEvent.Properties.Add(new EventPropertyPart("UserId", 42));

        // act
        var entry = ToLogEntry(seqEvent);

        // assert
        entry.Message.Should().Be("42", "значениеProperty берётся из Properties по имени токена");
        entry.MessagePattern.Should().Be("X", "для Property-токена паттерн — заглушка \"X\"");
    }

    [Fact]
    public void ToLogEntry_ShouldAppendRawText_When_OnlyRawTextSet()
    {
        // arrange — установлено ровно одно свойство (RawText); Text и PropertyName пусты,
        // поэтому propertyValue = null и дописывается только RawText.
        // Фактическое поведение: ветка дописывания RawText/FormattedValue достижима только
        // когда это единственное установленное свойство токена (иначе — диагностический формат).
        var seqEvent = CreateEvent("2026-12-30T10:00:00.0000000+00:00", "ERROR",
            new MessageTemplateTokenPart { RawText = "@user" });

        // act
        var entry = ToLogEntry(seqEvent);

        // assert — null-значение свойства склеивается как пустая строка, остаются два перевода строки
        entry.Message.Should().Be($"{Environment.NewLine}{Environment.NewLine}[RawText: @user]");
        entry.MessagePattern.Should().Be("X");
    }

    [Fact]
    public void ToLogEntry_ShouldUseDiagnosticFormat_When_MultiplePropertiesSet()
    {
        // arrange — установлены и Text, и PropertyName: токен «смешанный» (более одного свойства)
        var seqEvent = CreateEvent("2026-12-30T10:00:00.0000000+00:00", "WARNING",
            new MessageTemplateTokenPart { Text = "t", PropertyName = "p" });

        // act
        var entry = ToLogEntry(seqEvent);

        // assert — при более чем одном установленном свойстве выводится диагностический формат
        entry.Message.Should().Be("[Text: t, RawText: , PropertyName: p, FormattedValue: ]");
        // Фактическое поведение (особенность кода): в диагностической ветке часть паттерна — null,
        // и string.Join превращает её в пустую строку.
        entry.MessagePattern.Should().BeEmpty();
    }

    [Fact]
    public void ToLogEntry_ShouldUseEmptyMessage_When_PropertyTokenValueMissing()
    {
        // arrange — свойство токена установлено, но значения в Properties нет
        var seqEvent = CreateEvent("2026-12-30T10:00:00.0000000+00:00", "ERROR",
            new MessageTemplateTokenPart { PropertyName = "Missing" });

        // act
        var entry = ToLogEntry(seqEvent);

        // assert — фактическое поведение: null-значение склеивается как пустая строка
        entry.Message.Should().BeEmpty();
        entry.MessagePattern.Should().Be("X");
    }

    [Fact]
    public void ToLogEntry_ShouldJoinAllTokens_When_MultipleTokens()
    {
        // arrange
        var seqEvent = CreateEvent("2026-12-30T10:00:00.0000000+00:00", "INFORMATION",
            new MessageTemplateTokenPart { Text = "Пользователь" },
            new MessageTemplateTokenPart { PropertyName = "Id" },
            new MessageTemplateTokenPart { Text = "ушёл" });
        seqEvent.Properties.Add(new EventPropertyPart("Id", 7));

        // act
        var entry = ToLogEntry(seqEvent);

        // assert
        entry.Message.Should().Be("Пользователь 7 ушёл");
        entry.MessagePattern.Should().Be("Пользователь X ушёл");
    }

    [Fact]
    public void ToLogEntry_ShouldExtractApplicationName_When_ApplicationNamePropertyExists()
    {
        // arrange
        var seqEvent = CreateEvent("2026-12-30T10:00:00.0000000+00:00", "ERROR",
            new MessageTemplateTokenPart { Text = "упало" });
        seqEvent.Properties.Add(new EventPropertyPart("ApplicationName", "Home.WebApi"));

        // act
        var entry = ToLogEntry(seqEvent);

        // assert
        entry.ApplicationName.Should().Be("Home.WebApi");
    }

    [Fact]
    public void ToLogEntry_ShouldParseTimestamp_When_SeqTimestampGiven()
    {
        // arrange — Seq отдаёт timestamp в UTC; DateTime.Parse выполняет преобразование UTC → Local
        var seqEvent = CreateEvent("2026-12-30T10:00:00.0000000+00:00", "ERROR",
            new MessageTemplateTokenPart { Text = "x" });

        // act
        var entry = ToLogEntry(seqEvent);

        // assert
        entry.Timestamp.Should().Be(DateTime.Parse("2026-12-30T10:00:00.0000000+00:00"),
            "timestamp парсится тем же DateTime.Parse, что и в боевом коде");
        entry.Timestamp.Kind.Should().Be(DateTimeKind.Local);
    }
}
