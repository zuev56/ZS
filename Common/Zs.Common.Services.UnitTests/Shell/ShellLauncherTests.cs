using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;
using Zs.Common.Services.Shell;

namespace Zs.Common.Services.UnitTests.Shell;

public sealed class ShellLauncherTests
{
    private const string ShPath = "/bin/sh";

    [Fact]
    public async Task RunAsync_ShouldThrow_When_TokenAlreadyCancelled()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var act = () => ShellLauncher.RunAsync(ShPath, "echo hello", cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task RunAsync_ShouldReturnShellNotFound_When_ShellDoesNotExist()
    {
        const string missingShell = "/nonexistent/shell";

        var result = await ShellLauncher.RunAsync(missingShell, "echo hello");

        result.Successful.Should().BeFalse();
        result.Fault!.Code.Should().Be(FaultCodes.ShellNotFound);
        // Ключ контекста — имя параметра Faults.ShellNotFound: "path".
        result.Fault.Context!["path"].Should().Be(missingShell);
    }

    [Fact]
    public async Task RunAsync_ShouldCheckShellBeforeCommand_When_BothInvalid()
    {
        // Порядок проверок: сначала существование шелла, затем пустая команда.
        var result = await ShellLauncher.RunAsync("/nonexistent/shell", "");

        result.Successful.Should().BeFalse();
        result.Fault!.Code.Should().Be(FaultCodes.ShellNotFound);
    }

    [Fact]
    public async Task RunAsync_ShouldReturnCommandMustNotBeEmpty_When_CommandIsEmpty()
    {
        if (!File.Exists(ShPath))
        {
            return; // тест осмыслен только на системах с /bin/sh
        }

        var result = await ShellLauncher.RunAsync(ShPath, "   ");

        result.Successful.Should().BeFalse();
        result.Fault!.Code.Should().Be(FaultCodes.CommandMustNotBeEmpty);
    }

    [Fact]
    public async Task RunAsync_ShouldReturnOutput_When_CommandSucceeds()
    {
        if (!File.Exists(ShPath))
        {
            return;
        }

        var result = await ShellLauncher.RunAsync(ShPath, "echo hello");

        result.Successful.Should().BeTrue();
        result.Value.Should().Contain("hello");
    }

    [Fact]
    public async Task RunAsync_ShouldEscapeQuotes_When_CommandContainsQuotes()
    {
        if (!File.Exists(ShPath))
        {
            return;
        }

        var result = await ShellLauncher.RunAsync(ShPath, "echo \"quoted\"");

        result.Successful.Should().BeTrue();
        result.Value.Should().Contain("quoted");
    }

    [Fact]
    public async Task RunAsync_ShouldReturnErrorWithShellInfo_When_CommandFails()
    {
        if (!File.Exists(ShPath))
        {
            return;
        }

        var result = await ShellLauncher.RunAsync(ShPath, "ls /nonexistent_directory_xyz");

        result.Successful.Should().BeFalse();
        result.Fault!.Code.Should().Be("Unknown");
        result.Fault.Message.Should().Contain("ShellPath");
        result.Fault.Message.Should().Contain("Arguments");
    }
}
