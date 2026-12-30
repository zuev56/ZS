using System;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;
using Zs.Common.Abstractions;
using Zs.Common.Services.Scheduling;

namespace Zs.Common.Services.UnitTests.Scheduling;

public sealed class SqlJobTests
{
    private sealed class FakeDbClient : IDbClient
    {
        public string? QueryResult { get; set; }
        public Exception? Error { get; set; }
        public string? LastQuery { get; private set; }

        public Task<string?> GetQueryResultAsync(string sqlQuery, CancellationToken cancellationToken = default)
        {
            LastQuery = sqlQuery;

            return Error != null
                ? Task.FromException<string?>(Error)
                : Task.FromResult(QueryResult);
        }
    }

    [Fact]
    public async Task Should_SetSuccessResult_When_QueryExecuted()
    {
        var dbClient = new FakeDbClient { QueryResult = "query result" };
        var job = new SqlJob("SELECT 1", dbClient, TimeSpan.FromSeconds(1), description: "sql job");

        await job.ExecuteAsync();

        dbClient.LastQuery.Should().Be("SELECT 1");
        job.LastResult!.Successful.Should().BeTrue();
        job.LastResult.Value.Should().Be("query result");
    }

    [Fact]
    public async Task Should_SetFailResult_When_QueryThrows()
    {
        var dbClient = new FakeDbClient { Error = new InvalidOperationException("db error") };
        var job = new SqlJob("SELECT 1", dbClient, TimeSpan.FromSeconds(1), description: "sql job");

        await job.ExecuteAsync();

        job.LastResult!.Successful.Should().BeFalse();
        job.LastResult.Fault!.Code.Should().Be("SqlJobExecutionError");
        job.LastResult.Fault.Message.Should().Contain("sql job");
    }

    [Fact]
    public async Task Should_RaiseExecutionCompleted_When_Executed()
    {
        var dbClient = new FakeDbClient { QueryResult = null };
        var job = new SqlJob("SELECT 1", dbClient, TimeSpan.FromSeconds(1));
        var eventRaised = false;
        job.ExecutionCompleted += (_, _) => eventRaised = true;

        await job.ExecuteAsync();

        eventRaised.Should().BeTrue();
    }
}
