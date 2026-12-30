using System;
using System.Reflection;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;
using Zs.Common.Services.Connection;

namespace Zs.Common.Services.UnitTests.Connection;

public sealed class ConnectionAnalyzerTests
{
    [Fact]
    public void Ctor_ShouldThrow_When_NoTestHostsPassed()
    {
        var act = () => new ConnectionAnalyzer();

        // БАГ/особенность: ArgumentException бросается БЕЗ имени параметра —
        // ParamName == null, адресат виден только из текста сообщения.
        act.Should().Throw<ArgumentException>()
            .WithMessage("*testHosts*");
    }

    [Fact]
    public void Should_HaveUndefinedStatus_When_Created()
    {
        var analyzer = new ConnectionAnalyzer("ya.ru");

        analyzer.CurrentStatus.Should().Be(ConnectionStatus.Undefined);
        analyzer.InternetRepairDate.Should().BeNull();
        analyzer.WebProxy.Should().BeNull();
    }

    [Fact]
    public async Task PingHostAsync_ShouldThrow_When_HostIsNull()
    {
        var analyzer = new ConnectionAnalyzer("ya.ru");

        var act = () => analyzer.PingHostAsync(null!);

        await act.Should().ThrowAsync<ArgumentNullException>().WithParameterName("hostAddress");
    }

    [Fact]
    public void Stop_ShouldThrowNullReferenceException_When_CalledBeforeStart()
    {
        // БАГ: поле _timer инициализируется только в Start(),
        // поэтому Stop() до Start() приводит к NullReferenceException.
        var analyzer = new ConnectionAnalyzer("ya.ru");

        var act = () => analyzer.Stop();

        act.Should().Throw<NullReferenceException>();
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("host", "host")]
    [InlineData("host:8080", "host")]
    [InlineData("/host/", "host")]
    public void GetClearHostAddress_ShouldReturn_ExpectedValue(string input, string expected)
    {
        var result = InvokeGetClearHostAddress(input);

        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("http://host:8080", "host:8080")]
    [InlineData("https://host/path", "host/path")]
    public void GetClearHostAddress_ShouldKeepPortAndPath_When_ProtocolSpecified(string input, string expected)
    {
        // БАГ: для адресов с протоколом порт и путь НЕ отбрасываются —
        // отбрасывание порта срабатывает только если "://" отсутствует.
        var result = InvokeGetClearHostAddress(input);

        result.Should().Be(expected);
    }

    private static string InvokeGetClearHostAddress(string hostAddress)
    {
        var method = typeof(ConnectionAnalyzer).GetMethod(
            "GetClearHostAddress", BindingFlags.NonPublic | BindingFlags.Static);

        method.Should().NotBeNull();

        return (string)method!.Invoke(null, [hostAddress])!;
    }
}
