using System;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Zs.Common.Extensions;
using Zs.Common.Services.Connection;

namespace Zs.Common.Services.IntegrationTests;

public sealed class ConnectionAnalyserTests : TestBase
{
    [Fact]
    public async Task ConnectionAnalyser_Should_UpdateStatus()
    {
        var connectionAnalyzer = ServiceProvider.GetRequiredService<IConnectionAnalyzer>();
        connectionAnalyzer.CurrentStatus.Should().Be(ConnectionStatus.Undefined);

        connectionAnalyzer.Start(0.Seconds(), 1.Seconds());

        try
        {
            // Статус обновляется таймером в фоне — дожидаемся изменения,
            // а не фиксированной паузы (фиксированная пауза приводила к
            // периодическим падениям теста при медленном ответе сети).
            await WaitForStatusUpdateAsync(connectionAnalyzer);
        }
        finally
        {
            connectionAnalyzer.Stop();
        }

        connectionAnalyzer.CurrentStatus.Should()
            .BeOneOf(ConnectionStatus.Ok, ConnectionStatus.NoInternetConnection);
    }

    private static async Task WaitForStatusUpdateAsync(IConnectionAnalyzer connectionAnalyzer)
    {
        var timeout = DateTime.UtcNow.AddSeconds(30);

        while (connectionAnalyzer.CurrentStatus == ConnectionStatus.Undefined
               && DateTime.UtcNow < timeout)
        {
            await Task.Delay(250);
        }

        connectionAnalyzer.CurrentStatus.Should().NotBe(ConnectionStatus.Undefined);
    }
}