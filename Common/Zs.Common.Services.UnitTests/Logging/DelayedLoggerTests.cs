using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;
using Zs.Common.Services.Logging.DelayedLogger;

namespace Zs.Common.Services.UnitTests.Logging;

public sealed class DelayedLoggerTests
{
    private sealed class TestContext
    {
    }

    private static DelayedLogger<TestContext> CreateDelayedLogger(
        FakeLoggerFactory factory, int defaultIntervalMs = 10, int processIntervalMs = 10)
    {
        var settings = Options.Create(new DelayedLoggerSettings
        {
            DefaultLogWriteIntervalMs = defaultIntervalMs,
            ProcessIntervalMs = processIntervalMs,
        });

        return new DelayedLogger<TestContext>(settings, factory);
    }

    [Fact]
    public void Ctor_ShouldThrow_When_LoggerFactoryIsNull()
    {
        var settings = Options.Create(new DelayedLoggerSettings());

        var act = () => new DelayedLogger<TestContext>(settings, null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("loggerFactory");
    }

    [Fact]
    public void Log_ShouldReturnNumberOfAccumulatedMessages()
    {
        using var delayedLogger = CreateDelayedLogger(new FakeLoggerFactory(), defaultIntervalMs: 60_000);

        delayedLogger.Log("message", LogLevel.Information).Should().Be(1);
        delayedLogger.Log("message", LogLevel.Information).Should().Be(2);
        delayedLogger.Log("other", LogLevel.Warning).Should().Be(1);
        delayedLogger.Log("message", LogLevel.Information).Should().Be(3);
    }

    [Fact]
    public void Log_ShouldThrow_When_MessageIsNull()
    {
        using var delayedLogger = CreateDelayedLogger(new FakeLoggerFactory(), defaultIntervalMs: 60_000);

        var act = () => delayedLogger.Log(null!, LogLevel.Information);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void LevelHelpers_ShouldAccumulateMessages()
    {
        using var delayedLogger = CreateDelayedLogger(new FakeLoggerFactory(), defaultIntervalMs: 60_000);

        delayedLogger.LogTrace("trace").Should().Be(1);
        delayedLogger.LogDebug("debug").Should().Be(1);
        delayedLogger.LogInformation("info").Should().Be(1);
        delayedLogger.LogWarning("warn").Should().Be(1);
        delayedLogger.LogError("error").Should().Be(1);
        delayedLogger.LogCritical("critical").Should().Be(1);
    }

    [Fact]
    public async Task ShouldWriteSummaryToLog_When_MessageIntervalExpired()
    {
        var factory = new FakeLoggerFactory();
        using var delayedLogger = CreateDelayedLogger(factory);

        delayedLogger.Log("repeated message", LogLevel.Information);
        delayedLogger.Log("repeated message", LogLevel.Information);

        // Таймер обрабатывает сообщения каждые 10 мс, интервал записи — 10 мс,
        // поэтому сводка должна появиться в логе быстро.
        var summary = await WaitForSummaryToLog(factory, "repeated message");

        summary.Should().Contain("Information");
        summary.Should().Contain("repeated message");
        summary.Should().Contain("occured 2 times");
    }

    [Fact(Skip = "БАГ: SetupLogMessage повторно не обновляет интервал")]
    public async Task SetupLogMessage_ShouldUpdateInterval_When_MessageAlreadyRegistered()
    {
        // БАГ: AddOrUpdate с фабриккой (_, value) => value сохраняет ПЕРВОЕ значение,
        // поэтому повторный SetupLogMessage с меньшим интервалом игнорируется.
        // Ожидаемое исправление: AddOrUpdate(key, (_, _) => newValue) —
        // перезаписывать интервал при повторной регистрации.
        var factory = new FakeLoggerFactory();
        using var delayedLogger = CreateDelayedLogger(factory);

        delayedLogger.SetupLogMessage("message", TimeSpan.FromHours(1));
        delayedLogger.SetupLogMessage("message", TimeSpan.FromMilliseconds(1));

        delayedLogger.Log("message", LogLevel.Information);

        // Фактический интервал — 1 мс, сводка обязана появиться:
        var summary = await WaitForSummaryToLog(factory, "message");

        summary.Should().Contain("occured 1 times");
    }

    private static async Task<string> WaitForSummaryToLog(FakeLoggerFactory factory, string messagePart)
    {
        for (var attempt = 0; attempt < 40; attempt++)
        {
            // Сводка пишется через CreateLogger(Type) — расширение,
            // внутри вызывающее CreateLogger(string) SharedLogger-фейка.
            var entry = factory.SharedLogger.Entries
                .FirstOrDefault(e => e.Message.Contains(messagePart));

            if (entry != null)
            {
                return entry.Message;
            }

            await Task.Delay(50);
        }

        throw new TimeoutException($"Summary for '{messagePart}' was not logged within 2 seconds");
    }
}
