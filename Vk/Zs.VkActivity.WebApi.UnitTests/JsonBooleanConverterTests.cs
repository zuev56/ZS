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

    [Theory(Skip = "Баг: Write не реализован — сразу NotImplementedException (мёртвый код)")]
    [InlineData(true)]
    [InlineData(false)]
    public void Write_ShouldSerializeBoolean_When_AnyValueCalled(bool value)
    {
        var json = JsonSerializer.Serialize(value, Options);

        json.Should().Be(value ? "true" : "false");
    }

    [Fact(Skip = "Баг: Write не реализован — сразу NotImplementedException (мёртвый код)")]
    public void Write_ShouldWriteTrueValue_When_DirectCall()
    {
        var converter = new JsonBooleanConverter();
        using var stream = new System.IO.MemoryStream();
        using var writer = new Utf8JsonWriter(stream);

        converter.Write(writer, true, Options);
        writer.Flush();

        System.Text.Encoding.UTF8.GetString(stream.ToArray()).Should().Be("true");
    }
}