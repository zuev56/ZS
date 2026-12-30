using System;
using System.Threading.Tasks;
using FluentAssertions;
using Npgsql;
using Xunit;
using Xunit.Abstractions;
using Zs.Common.Data.Postgres.Services;

namespace Zs.Common.Services.IntegrationTests;

/// <summary>
/// Интеграционный тест DbInfoService, требующий реального PostgreSQL.
/// Строка подключения берётся из переменной окружения POSTGRES_CONNECTION_STRING;
/// если она не задана, тест считается пропущенным (xunit 2.x не поддерживает
/// динамический Skip, поэтому используется ранний выход с пометкой в выводе).
/// Схема берётся из POSTGRES_SCHEMA, по умолчанию — "public".
/// </summary>
public sealed class DbInfoServiceTests
{
    private const string ConnectionStringEnvVar = "POSTGRES_CONNECTION_STRING";
    private const string SchemaEnvVar = "POSTGRES_SCHEMA";

    private readonly ITestOutputHelper _output;

    public DbInfoServiceTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task GetInfoAsync_ShouldReturnTablesInfo_When_ConnectionAvailable()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionStringEnvVar);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            _output.WriteLine($"SKIPPED: переменная окружения {ConnectionStringEnvVar} не задана.");
            return;
        }

        var schema = Environment.GetEnvironmentVariable(SchemaEnvVar) ?? "public";

        var tablesInfo = await DbInfoService.GetInfoAsync(connectionString, schema);

        tablesInfo.Should().NotBeNull();

        foreach (var table in tablesInfo)
        {
            table.Table.Should().NotBeNullOrWhiteSpace();
            table.Rows.Should().BeGreaterThanOrEqualTo(0);
            table.Size.Should().NotBeNullOrWhiteSpace();
        }
    }

    [Fact]
    public async Task GetInfoAsync_ShouldThrow_When_ConnectionStringIsInvalid()
    {
        // Сервис не перехватывает исключения подключения —
        // при недостижимой БД NpgsqlException всплывает вызывающему коду.
        const string invalidConnectionString =
            "Host=localhost;Port=1;Database=nonexistent;Username=nonexistent;Password=nonexistent;Timeout=2";

        var act = () => DbInfoService.GetInfoAsync(invalidConnectionString, "public");

        await act.Should().ThrowAsync<NpgsqlException>();
    }
}