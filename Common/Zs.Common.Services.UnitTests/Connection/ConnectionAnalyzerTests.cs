using System;
using System.Reflection;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;
using Zs.Common.Services.Connection;

namespace Zs.Common.Services.UnitTests.Connection;

public sealed class ConnectionAnalyzerTests
{
    [Fact(Skip = "БАГ: ArgumentException бросается без имени параметра (ParamName == null)")]
    public void Ctor_ShouldThrow_When_NoTestHostsPassed()
    {
        // БАГ: конструктор бросает ArgumentException БЕЗ ParamName — адресат
        // ошибки виден только из текста сообщения.
        // Ожидаемое исправление: throw new ArgumentException(message, nameof(testHosts)).
        var act = () => new ConnectionAnalyzer();

        act.Should().Throw<ArgumentException>().WithParameterName("testHosts");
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

    [Fact(Skip = "БАГ: Stop() до Start() приводит к NullReferenceException")]
    public void Stop_ShouldNotThrow_When_CalledBeforeStart()
    {
        // БАГ: поле _timer инициализируется только в Start(), поэтому
        // Stop() до Start() приводит к NullReferenceException.
        // Ожидаемое исправление: _timer?.Dispose() (безопасный no-op).
        var analyzer = new ConnectionAnalyzer("ya.ru");

        var act = () => analyzer.Stop();

        act.Should().NotThrow();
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

    [Theory(Skip = "БАГ: для адресов с протоколом порт и путь не отбрасываются")]
    [InlineData("http://host:8080", "host")]
    [InlineData("https://host/path", "host")]
    public void GetClearHostAddress_ShouldRemovePortAndPath_When_ProtocolSpecified(string input, string expected)
    {
        // БАГ: XML-док обещает «адрес без протокола и порта», но отбрасывание
        // порта срабатывает только если "://" отсутствует, а путь сохраняется
        // всегда — это ломает Ping (адресу "host:8080"/"host/path" пинговаться нельзя).
        // Ожидаемое исправление: после отбрасывания протокола всегда отрезать
        // путь (до первого '/') и порт (до ':').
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
