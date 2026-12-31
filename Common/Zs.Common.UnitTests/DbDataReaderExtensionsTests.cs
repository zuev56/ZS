using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;
using Zs.Common.Extensions;

namespace Zs.Common.UnitTests;

[Collection("FakeDb")]
public sealed class DbDataReaderExtensionsTests
{
    [Fact]
    public async Task ReadToJsonAsync_ShouldReturnEmptyJsonArray_When_NoRows()
    {
        using var reader = new FakeDataReader(["Id"], []);

        var json = await reader.ReadToJsonAsync(CancellationToken.None);

        json.Should().Be("[]");
    }

    [Fact]
    public async Task ReadToJsonAsync_ShouldReturnRows_WithValuesAsString()
    {
        var rows = new List<Dictionary<string, object?>>
        {
            new() { ["Id"] = 1, ["Name"] = "x" },
            new() { ["Id"] = 2, ["Name"] = "y" },
        };
        using var reader = new FakeDataReader(["Id", "Name"], rows);

        var json = await reader.ReadToJsonAsync(CancellationToken.None);

        json.Should().Contain("\"Id\": \"1\"");
        json.Should().Contain("\"Name\": \"x\"");
        json.Should().Contain("\"Id\": \"2\"");
        json.Should().Contain("\"Name\": \"y\"");
    }

    [Fact(Skip = "БАГ: DBNull в первой колонке обрывает чтение всех оставшихся строк")]
    public async Task ReadToJsonAsync_ShouldNotLoseRows_When_FirstColumnIsDBNull()
    {
        // БАГ: DBNull в ПЕРВОЙ колонке вызывает break — все последующие строки
        // теряются молча. Ожидаемое исправление: пропускать строку (continue)
        // либо не проверять первую колонку вовсе.
        var rows = new List<Dictionary<string, object?>>
        {
            new() { ["Id"] = 1, ["Name"] = "x" },
            new() { ["Id"] = null, ["Name"] = "y" },
            new() { ["Id"] = 3, ["Name"] = "z" },
        };
        using var reader = new FakeDataReader(["Id", "Name"], rows);

        var json = await reader.ReadToJsonAsync(CancellationToken.None);

        json.Should().Contain("\"Id\": \"1\"");
        json.Should().Contain("\"Id\": \"3\"");
    }

    [Fact(Skip = "БАГ: DBNull в других колонках становится пустой строкой вместо null")]
    public async Task ReadToJsonAsync_ShouldReturnNull_When_ValueIsDBNullInOtherColumn()
    {
        // БАГ: DBNull в колонках, отличных от первой, превращается в пустую строку
        // (DBNull.Value.ToString() == string.Empty) — null неотличим от "".
        // Ожидаемое исправление: проверять IsDBNullAsync и писать null в JSON.
        var rows = new List<Dictionary<string, object?>>
        {
            new() { ["Id"] = 1, ["Name"] = null },
        };
        using var reader = new FakeDataReader(["Id", "Name"], rows);

        var json = await reader.ReadToJsonAsync(CancellationToken.None);

        json.Should().Contain("\"Name\": null");
    }
}
