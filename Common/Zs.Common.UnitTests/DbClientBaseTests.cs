using System;
using System.Data.Common;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Xunit;
using Zs.Common.Abstractions;

namespace Zs.Common.UnitTests;

[CollectionDefinition("FakeDb", DisableParallelization = true)]
public class FakeDbCollection
{
}

[Collection("FakeDb")]
public sealed class DbClientBaseTests
{
    private const string ConnectionString = "Host=fake;Database=fake";

    private sealed class TestDbClient : DbClientBase<FakeSqlConnection, FakeSqlCommand>
    {
        public TestDbClient(string connectionString, ILogger<DbClientBase<FakeSqlConnection, FakeSqlCommand>>? logger = null)
            : base(connectionString, logger)
        {
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Ctor_ShouldThrow_When_ConnectionStringIsInvalid(string? connectionString)
    {
        var act = () => new TestDbClient(connectionString!);

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task GetQueryResultAsync_ShouldThrow_When_SqlQueryIsInvalid(string? sqlQuery)
    {
        FakeDbSetup.Reset();
        var dbClient = new TestDbClient(ConnectionString);

        var act = () => dbClient.GetQueryResultAsync(sqlQuery!);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task GetQueryResultAsync_ShouldReturnJson_When_RowsExist()
    {
        FakeDbSetup.SetupRows(["Id", "Name"], [1, "x"], [2, "y"]);
        var dbClient = new TestDbClient(ConnectionString);

        var result = await dbClient.GetQueryResultAsync("SELECT * FROM table");

        result.Should().NotBeNull();
        // Значения сериализуются как строки (reader[i].ToString()).
        result!.Should().Contain("\"Id\": \"1\"");
        result.Should().Contain("\"Name\": \"x\"");
        result.Should().Contain("\"Id\": \"2\"");
    }

    [Fact]
    public async Task GetQueryResultAsync_ShouldReturnEmptyJsonArray_When_NoRows()
    {
        FakeDbSetup.SetupRows(["Id"]);
        var dbClient = new TestDbClient(ConnectionString);

        var result = await dbClient.GetQueryResultAsync("SELECT * FROM table");

        result.Should().Be("[]");
    }

    [Fact]
    public async Task GetQueryResultAsync_ShouldUseConnectionStringAndCloseConnection()
    {
        FakeDbSetup.Reset();
        var dbClient = new TestDbClient(ConnectionString);

        await dbClient.GetQueryResultAsync("SELECT 1");

        FakeDbSetup.SetConnectionString.Should().Be(ConnectionString);
        FakeDbSetup.IsClosed.Should().BeTrue();
    }

    [Fact]
    public async Task GetQueryResultAsync_ShouldRethrow_When_InvalidCastException()
    {
        FakeDbSetup.Reset();
        FakeDbSetup.ExecuteReaderException = new InvalidCastException("Fake cast error");
        var dbClient = new TestDbClient(ConnectionString);

        var act = () => dbClient.GetQueryResultAsync("SELECT 1");

        await act.Should().ThrowAsync<InvalidCastException>();
    }

    [Fact]
    public async Task GetQueryResultAsync_ShouldLogDebug_When_QueryExecuted()
    {
        FakeDbSetup.Reset();
        var logger = new FakeLogger<DbClientBase<FakeSqlConnection, FakeSqlCommand>>();
        var dbClient = new TestDbClient(ConnectionString, logger);

        await dbClient.GetQueryResultAsync("SELECT 1");

        logger.Entries.Should().NotBeEmpty();
    }
}
