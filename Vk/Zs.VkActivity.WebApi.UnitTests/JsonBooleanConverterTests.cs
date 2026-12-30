using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Xunit;

namespace Zs.VkActivity.WebApi.UnitTests;

/// <summary>
/// Unit-тесты <see cref="JsonBooleanConverter"/>.
/// Конвертер читает bool из JSON-строки ("true"/"yes"/"1" и т.п.) и выбрасывает JsonException
/// при неизвестном значении. Write — мёртвый код (сразу NotImplementedException).
/// </summary>
public sealed class JsonBooleanConverterTests
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonBooleanConverter() }
    };

    // ---------- Read (через JsonSerializer.Deserialize) ----------

    [Theory]
    [InlineData("\"true\"", true)]
    [InlineData("\"TRUE\"", true)]
    [InlineData("\"True\"", true)]
    [InlineData("\"yes\"", true)]
    [InlineData("\"YES\"", true)]
    [InlineData("\"1\"", true)]
    [InlineData("\"false\"", false)]
    [InlineData("\"FALSE\"", false)]
    [InlineData("\"no\"", false)]
    [InlineData("\"0\"", false)]
    [InlineData("\"\"", false)]      // пустая строка -> false
    [InlineData("\" \"", false)]     // пробелы -> false
    public void Read_ShouldParseStringValue_When_KnownValue(string jsonValue, bool expected)
    {
        var result = JsonSerializer.Deserialize<bool>(jsonValue, Options);

        result.Should().Be(expected);
    }

    [Fact]
    public void Read_ShouldThrowJsonException_When_UnknownValue()
    {
        var act = () => JsonSerializer.Deserialize<bool>("\"maybe\"", Options);

        act.Should().Throw<JsonException>();
    }

    [Fact]
    public void Read_ShouldThrow_When_JsonValueIsNotString()
    {
        // reader.GetString() на не-строковом токене (настоящий JSON-bool) бросает InvalidOperationException,
        // который JsonSerializer оборачивает в JsonException
        var act = () => JsonSerializer.Deserialize<bool>("true", Options);

        act.Should().Throw<JsonException>()
            .WithMessage("The JSON value could not be converted to System.Boolean*")
            .Which.InnerException.Should().BeOfType<InvalidOperationException>();
    }

    // ---------- Write (мёртвый код) ----------

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Write_ShouldThrowNotImplementedException_When_AnyValueCalled(bool value)
    {
        // Write — недореализованный: сразу NotImplementedException (код ниже — unreachable)
        var act = () => JsonSerializer.Serialize(value, Options);

        act.Should().Throw<NotImplementedException>();
    }

    [Fact]
    public void Write_ShouldThrowNotImplementedException_When_DirectCall()
    {
        var converter = new JsonBooleanConverter();
        using var stream = new System.IO.MemoryStream();
        using var writer = new Utf8JsonWriter(stream);

        var act = () => converter.Write(writer, true, Options);

        act.Should().Throw<NotImplementedException>();
    }
}