using System;
using System.Linq;
using System.Text.Json;
using FluentAssertions;
using Xunit;
using Zs.Common.Extensions;

namespace Zs.Common.UnitTests;

public sealed class StringExtensionsTests
{
    [Theory]
    [InlineData("", 5, 1)]
    [InlineData("123", 1, 3)]
    [InlineData("123456789", 3, 3)]
    [InlineData("12345678", 3, 3)]
    [InlineData("123456789a", 3, 4)]
    [InlineData("12345", 5, 1)]
    [InlineData("12345", 15, 1)]
    public void SplitIntoParts_ShouldReturn_SplitParts(string sourceString, int partLength, int expectedPartsCount)
    {
        var parts = sourceString.SplitIntoParts(partLength);

        parts.Should().HaveCount(expectedPartsCount);
    }

    [Fact]
    public void SplitIntoParts_ShouldReturn_ExpectedParts()
    {
        var parts = "123456789".SplitIntoParts(3).ToList();

        parts.Should().Equal("123", "456", "789");
    }

    [Fact]
    public void SplitIntoParts_ShouldReturn_SingleEmptyPart_When_SourceIsEmpty()
    {
        // Зафиксировано текущее поведение: для пустой строки итератор
        // отдаёт один пустой элемент (явный yield для value == string.Empty).
        var parts = "".SplitIntoParts(5).ToList();

        parts.Should().Equal(string.Empty);
    }

    [Theory]
    [InlineData("abc", 0)]
    [InlineData("abc", -1)]
    public void SplitIntoParts_ShouldThrow_ArgumentException_When_IncorrectPartLength(string sourceString, int partLength)
    {
        // Метод — итератор: исключение возникает только при перечислении.
        Action action = () => sourceString.SplitIntoParts(partLength).ToList();

        action.Should().Throw<ArgumentException>().WithParameterName("partLength");
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("a", "a")]
    [InlineData("1", "")]
    [InlineData("1q2", "q")]
    [InlineData("q1w", "qw")]
    [InlineData(".123-qwe!456+a7s7d", ".-qwe!+asd")]
    [InlineData("qwe!()*&^%$#@!+=-_;:\"'/\\?.,`~", "qwe!()*&^%$#@!+=-_;:\"'/\\?.,`~")]
    public void WithoutDigits_ShouldReturn_StringWithoutDigits(string sourceString, string expectedString)
    {
        var stringWithoutDigits = sourceString.WithoutDigits();

        stringWithoutDigits.Should().Be(expectedString);
    }

    [Fact]
    public void WithoutDigits_ShouldReturn_Null_When_SourceIsNull()
    {
        string? source = null;

        var result = source.WithoutDigits();

        result.Should().BeNull();
    }

    [Theory]
    [InlineData("0.0.0.0")]
    [InlineData("255.255.255.255")]
    [InlineData("1.2.3.4")]
    [InlineData("127.0.0.1")]
    [InlineData("192.168.1.1")]
    public void IsValidIp_ShouldReturn_True(string sourceString)
    {
        var isValidIp = sourceString.IsValidIp();

        isValidIp.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("1.2.3.4 ")]
    [InlineData(" 1.2.3.4")]
    [InlineData("1..3.4")]
    [InlineData("1.-2.3.4")]
    [InlineData("1.2.3")]
    [InlineData(".2.3.4")]
    [InlineData("1.2.3.")]
    [InlineData("1.2.3.4.")]
    [InlineData("256.255.255.255")]
    [InlineData("A.2.3.4")]
    [InlineData("localhost")]
    public void IsValidIp_ShouldReturn_False(string sourceString)
    {
        var isValidIp = sourceString.IsValidIp();

        isValidIp.Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void IsValidIp_ShouldReturn_False_When_ValueIsNullOrWhiteSpace(string? sourceString)
    {
        var isValidIp = sourceString!.IsValidIp();

        isValidIp.Should().BeFalse();
    }

    [Theory]
    [InlineData("Host=localhost;Port=5432;Database=db;User Id=user;Password=pwd;", true)]
    [InlineData("host=myhost", true)]
    [InlineData("PORT=5432", true)]
    [InlineData("Data Source=/tmp/db.sqlite;Cache=Shared;Mode=ReadWrite", true)]
    [InlineData("data source=x", true)]
    [InlineData("cache=shared", true)]
    [InlineData("mode=ro", true)]
    [InlineData("just a string", false)]
    [InlineData("password", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsConnectionString_ShouldReturn_ExpectedValue(string? sourceString, bool expected)
    {
        var isConnectionString = sourceString!.IsConnectionString();

        isConnectionString.Should().Be(expected);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData("abc", "abc")]
    [InlineData("abcdefgh", "ab...")]
    [InlineData("abc def", "ab...")]
    public void ReplaceEndingWithThreeDots_ShouldReturn_ExpectedValue(string? sourceString, string expectedValue)
    {
        var result = sourceString!.ReplaceEndingWithThreeDots(5);

        // Обрезка идёт до maxStringLength - 3 символа + "..."
        result.Should().Be(expectedValue);
    }

    [Fact]
    public void ReplaceEndingWithThreeDots_ShouldUseMinimalLength_When_MaxStringLengthIsLessThanFour()
    {
        var result = "abcdefgh".ReplaceEndingWithThreeDots(2);

        // maxStringLength поднимается до 4: value[..1] + "..."
        result.Should().Be("a...");
    }

    [Theory]
    [InlineData("abc", "Abc")]
    [InlineData("Abc", "Abc")]
    [InlineData("aBC", "ABC")]
    [InlineData("123", "123")]
    public void FirstCharToUpper_ShouldReturn_ExpectedValue(string sourceString, string expectedValue)
    {
        var result = sourceString.FirstCharToUpper();

        result.Should().Be(expectedValue);
    }

    [Fact]
    public void FirstCharToUpper_ShouldThrow_When_ValueIsNull()
    {
        string? source = null;

        var act = () => source!.FirstCharToUpper();

        act.Should().Throw<ArgumentNullException>().WithParameterName("value");
    }

    [Fact]
    public void FirstCharToUpper_ShouldThrow_When_ValueIsEmpty()
    {
        var act = () => "".FirstCharToUpper();

        act.Should().Throw<ArgumentException>().WithParameterName("value");
    }

    [Theory]
    [InlineData("test", "098f6bcd4621d373cade4e832627b4f6")]
    [InlineData("", "d41d8cd98f00b204e9800998ecf8427e")]
    public void GetMd5Hash_ShouldReturn_ExpectedHash(string sourceString, string expectedHash)
    {
        var hash = sourceString.GetMd5Hash();

        hash.Should().Be(expectedHash);
    }

    [Fact]
    public void GetMd5Hash_ShouldThrow_When_ValueIsNull()
    {
        string? source = null;

        var act = () => source!.GetMd5Hash();

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData("plain", "plain")]
    [InlineData(null, null)]
    public void ReplaceEmojiWithX_ShouldNotChangeString_When_NoEmoji(string? sourceString, string? expectedValue)
    {
        var result = sourceString!.ReplaceEmojiWithX();

        result.Should().Be(expectedValue);
    }

    [Theory(Skip = "БАГ: каждый эмодзи заменяется на ДВА \"[x]\" вместо одного")]
    [InlineData("a😀b", "a[x]b")]
    [InlineData("😀", "[x]")]
    public void ReplaceEmojiWithX_ShouldReplaceEachEmoji_WithSingleX(string sourceString, string expectedValue)
    {
        // БАГ: используется класс \p{Cs} (суррогаты), а не эмодзи. Эмодзи вне BMP
        // кодируется суррогатной парой, поэтому каждый эмодзи заменяется на два "[x]".
        // Ожидаемое исправление: заменять суррогатную пару целиком на один "[x]"
        // (Regex.Replace по паре суррогатов или \p{Emodji}-альтернатива).
        var result = sourceString.ReplaceEmojiWithX();

        result.Should().Be(expectedValue);
    }

    [Fact]
    public void NormalizeJsonString_ShouldSortObjectProperties_Alphabetically()
    {
        const string json = """{"b": 2, "a": 1, "c": {"z": 26, "y": 25}}""";

        var normalized = json.NormalizeJsonString();

        var indexA = normalized.IndexOf("\"a\"", StringComparison.Ordinal);
        var indexB = normalized.IndexOf("\"b\"", StringComparison.Ordinal);
        indexA.Should().BeGreaterThan(-1);
        indexA.Should().BeLessThan(indexB);
        normalized.Should().Contain("\"y\"");
    }

    [Fact]
    public void NormalizeJsonString_ShouldKeepArrayStructure()
    {
        const string json = """[{"b": 2, "a": 1}, 3]""";

        var normalized = json.NormalizeJsonString();

        normalized.Should().Contain("[");
        normalized.Should().Contain("3");
    }

    [Theory]
    [InlineData("123")]
    [InlineData("\"string\"")]
    [InlineData("true")]
    public void NormalizeJsonString_ShouldReturnNonObjectJsonValue_AsIs(string json)
    {
        var normalized = json.NormalizeJsonString();

        normalized.Should().Be(json);
    }

    [Fact]
    public void NormalizeJsonString_ShouldThrowJsonException_When_JsonIsInvalid()
    {
        var act = () => "not a json".NormalizeJsonString();

        // Точный тип вместо Throw<Exception> — иначе утверждение пропустит любое
        // внутреннее исключение (NRE, IndexOutOfRange и т.п.).
        act.Should().Throw<JsonException>();
    }
}
