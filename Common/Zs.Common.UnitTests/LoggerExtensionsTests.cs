using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Xunit;
using Zs.Common.Extensions;
using Zs.Common.Models;

namespace Zs.Common.UnitTests;

public sealed class LoggerExtensionsTests
{
    [Fact]
    public void LogIfNeed_ShouldNotLog_When_AllLevelsAreDisabled()
    {
        var logger = new FakeLogger();

        logger.LogTraceIfNeed("message");
        logger.LogDebugIfNeed("message");
        logger.LogInformationIfNeed("message");
        logger.LogWarningIfNeed("message");
        logger.LogErrorIfNeed("message");
        logger.LogCriticalIfNeed("message");

        logger.Entries.Should().BeEmpty();
    }

    [Fact]
    public void LogIfNeed_ShouldLog_When_LevelIsEnabled()
    {
        var logger = new FakeLogger();
        logger.EnabledLevels.UnionWith(Enum.GetValues<LogLevel>());

        logger.LogTraceIfNeed("trace message");
        logger.LogDebugIfNeed("debug message");
        logger.LogInformationIfNeed("info message");
        logger.LogWarningIfNeed("warning message");
        logger.LogErrorIfNeed("error message");
        logger.LogCriticalIfNeed("critical message");

        logger.Entries.Select(e => e.Message).Should().Equal(
            "trace message", "debug message", "info message",
            "warning message", "error message", "critical message");
    }

    [Fact]
    public void LogErrorIfNeed_ShouldLogException_When_ErrorIsEnabled()
    {
        var exception = new InvalidOperationException("Test error");
        exception.Data["key"] = "value";
        var logger = new FakeLogger();
        logger.EnabledLevels.Add(LogLevel.Error);

        logger.LogErrorIfNeed(exception, "Error happened");

        logger.Entries.Should().ContainSingle(e => e.LogLevel == LogLevel.Error);
    }

    [Fact]
    public void LogErrorIfNeed_ShouldNotLog_When_ErrorIsDisabled()
    {
        var logger = new FakeLogger();

        logger.LogErrorIfNeed(new InvalidOperationException(), "Error happened");

        logger.Entries.Should().BeEmpty();
    }

    [Fact]
    public void LogErrorIfNeed_ShouldLogFaultCodeAndMessage()
    {
        var logger = new FakeLogger();
        logger.EnabledLevels.Add(LogLevel.Error);
        var fault = new Fault("TestCode", "Test fault message");

        logger.LogErrorIfNeed(fault);

        var entry = logger.Entries.Should().ContainSingle().Which;
        entry.LogLevel.Should().Be(LogLevel.Error);
        entry.Message.Should().Be("Code: TestCode, Message: Test fault message");
    }

    [Fact]
    public void TraceMethod_ShouldLog_CallerInfo()
    {
        var logger = new FakeLogger();
        logger.EnabledLevels.Add(LogLevel.Trace);

        logger.TraceMethod();

        var entry = logger.Entries.Should().ContainSingle().Which;
        entry.Message.Should().Contain(nameof(LoggerExtensionsTests));
    }

    [Fact]
    public void LogProgramStartup_ShouldLogWarning()
    {
        var logger = new FakeLogger();

        logger.LogProgramStartup();

        var entry = logger.Entries.Should().ContainSingle().Which;
        entry.LogLevel.Should().Be(LogLevel.Warning);
        entry.Message.Should().Contain("Starting");
    }

    [Fact]
    public void LogProcessState_ShouldLogInformation_WithProcessData()
    {
        using var process = Process.GetCurrentProcess();
        var logger = new FakeLogger();

        logger.LogProcessState(process);

        var entry = logger.Entries.Should().ContainSingle().Which;
        entry.LogLevel.Should().Be(LogLevel.Information);
        entry.Message.Should().Contain("Process running time");
    }

    [Fact]
    public void LogProcessState_ShouldThrow_When_ArgumentsAreNull()
    {
        var act = () => ((FakeLogger)null!).LogProcessState(Process.GetCurrentProcess());
        act.Should().Throw<ArgumentNullException>();

        using var process = Process.GetCurrentProcess();
        var act2 = () => ((FakeLogger)null!).LogProcessState(null!);
        act2.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void LogAppliedConfigurationFiles_ShouldLogInformation_WithFileNames()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"appsettings_{Guid.NewGuid():N}.json");
        File.WriteAllText(tempFile, "{}");

        try
        {
            var builder = new ConfigurationBuilder()
                .AddJsonFile(tempFile);
            var logger = new FakeLogger();
            logger.EnabledLevels.Add(LogLevel.Information);

            logger.LogAppliedConfigurationFiles(builder);

            var entry = logger.Entries.Should().ContainSingle().Which;
            entry.LogLevel.Should().Be(LogLevel.Information);
            // В сообщение попадает только имя файла (см. ResolveFileProvider).
            entry.Message.Should().Contain(Path.GetFileName(tempFile));
        }
        finally
        {
            File.Delete(tempFile);
        }
    }
}
