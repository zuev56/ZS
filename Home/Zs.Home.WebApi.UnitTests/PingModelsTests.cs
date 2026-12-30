using System.Linq;
using System.Net.NetworkInformation;
using FluentAssertions;
using Xunit;
using Zs.Home.WebApi.Features.Ping.Models;

namespace Zs.Home.WebApi.UnitTests;

/// <summary>
/// Тесты моделей Ping: <see cref="PingResponse.StatusCodeToNameMap"/> и <see cref="Target"/>.
/// </summary>
public sealed class PingModelsTests
{
    [Fact]
    public void StatusCodeToNameMap_ShouldContainDistinctStatuses_When_MultipleResults()
    {
        // arrange — Success дважды и один TimedOut: в карте один ключ на статус
        var response = new PingResponse([
            new PingResult { Host = "a", Status = IPStatus.Success },
            new PingResult { Host = "b", Status = IPStatus.TimedOut },
            new PingResult { Host = "c", Status = IPStatus.Success }
        ]);

        // act
        var map = response.StatusCodeToNameMap;

        // assert
        map.Should().HaveCount(2);
        map[(int)IPStatus.Success].Should().Be(nameof(IPStatus.Success));
        map[(int)IPStatus.TimedOut].Should().Be(nameof(IPStatus.TimedOut));
    }

    [Fact]
    public void StatusCodeToNameMap_ShouldBeEmpty_When_NoResults()
    {
        // act
        var map = new PingResponse([]).StatusCodeToNameMap;

        // assert
        map.Should().BeEmpty();
    }

    [Theory]
    [InlineData("host.local", null, null, "host.local", "host.local")]
    [InlineData("host.local", 80, null, "host.local:80", "host.local:80")]
    [InlineData("host.local", 80, "Роутер", "host.local:80", "host.local:80 (Роутер)")]
    [InlineData("host.local", null, "Роутер", "host.local", "host.local (Роутер)")]
    [InlineData("host.local", 443, "   ", "host.local:443", "host.local:443")] // пробельное Description игнорируется
    public void ToString_ShouldFormatHostPortAndDescription_When_TargetCreated(
        string host, int? port, string? description, string expectedSocket, string expectedToString)
    {
        // arrange — InlineData даёт int?, а Port — short?: явное приведение
        var target = new Target { Host = host, Port = port.HasValue ? (short)port.Value : (short?)null, Description = description };

        // act + assert
        target.Socket.Should().Be(expectedSocket);
        target.ToString().Should().Be(expectedToString);
    }
}
