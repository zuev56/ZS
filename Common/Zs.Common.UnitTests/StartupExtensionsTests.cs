using System;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Xunit;
using Zs.Common.Extensions;

namespace Zs.Common.UnitTests;

public sealed class StartupExtensionsTests
{
    private static readonly TimeSpan SmallDelay = TimeSpan.FromMilliseconds(1);

    [Fact]
    public async Task RunUntilSuccessAsync_ShouldNotRetry_When_OperationSucceeds()
    {
        var logger = new FakeLogger();
        var calls = 0;

        await logger.RunUntilSuccessAsync("TestOperation", () =>
        {
            calls++;
            return Task.CompletedTask;
        }, SmallDelay);

        calls.Should().Be(1);
        logger.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task RunUntilSuccessAsync_ShouldRetryUntilSuccess()
    {
        var logger = new FakeLogger();
        logger.EnabledLevels.Add(LogLevel.Warning);
        var calls = 0;

        await logger.RunUntilSuccessAsync("TestOperation", () =>
        {
            calls++;

            return calls < 3
                ? throw new InvalidOperationException($"Failure #{calls}")
                : Task.CompletedTask;
        }, SmallDelay);

        calls.Should().Be(3);
        logger.Entries.Should().HaveCount(2);
        logger.Entries.Should().OnlyContain(e => e.LogLevel == LogLevel.Warning);
        logger.Entries[0].Message.Should().Contain("TestOperation").And.Contain("Failure #1");
    }

    [Fact]
    public async Task RunUntilSuccessAsync_ShouldThrow_When_CancellationTokenAlreadyCancelled()
    {
        var logger = new FakeLogger();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var calls = 0;

        var act = () => logger.RunUntilSuccessAsync("TestOperation", () =>
        {
            calls++;
            return Task.CompletedTask;
        }, SmallDelay, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        calls.Should().Be(0);
    }

    [Fact]
    public async Task RunUntilSuccessAsync_ShouldThrow_When_LoggerIsNull()
    {
        var act = () => ((FakeLogger)null!).RunUntilSuccessAsync("op", () => Task.CompletedTask, SmallDelay);

        await act.Should().ThrowAsync<ArgumentNullException>().WithParameterName("logger");
    }

    [Fact]
    public async Task RunUntilSuccessAsync_ShouldThrow_When_OperationIsNull()
    {
        var logger = new FakeLogger();

        var act = () => logger.RunUntilSuccessAsync("op", null!, SmallDelay);

        await act.Should().ThrowAsync<ArgumentNullException>().WithParameterName("operation");
    }
}
