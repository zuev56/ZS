using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;
using Zs.Home.Application.Features.Hardware;
using Zs.Home.WebApi.Features.HardwareStatus.GetCurrent;
using Zs.Home.WebApi.Features.HardwareStatus.GetStatusLimits;

namespace Zs.Home.WebApi.UnitTests;

/// <summary>
/// Тесты handlers статуса оборудования: прокидывание CancellationToken в IHardwareMonitor
/// и возврат Limits из настроек.
/// </summary>
public sealed class HardwareStatusHandlerTests
{
    [Fact]
    public async Task Handle_ShouldPassCancellationTokenToMonitor_When_GetCurrentHardwareStatus()
    {
        // arrange
        var expectedStatus = new HardwareStatus { CpuTemperatureC = 55, MemoryUsagePercent = 42 };
        CancellationToken capturedToken = default;
        var hardwareMonitor = new Mock<IHardwareMonitor>();
        hardwareMonitor
            .Setup(m => m.GetHardwareStatusAsync(It.IsAny<CancellationToken>()))
            .Callback<CancellationToken>(token => capturedToken = token)
            .Returns(Task.FromResult(expectedStatus));
        var handler = new GetCurrentHardwareStatusHandler(hardwareMonitor.Object);
        using var cts = new CancellationTokenSource();

        // act
        var response = await handler.Handle(new GetCurrentHardwareStatusRequest(), cts.Token);

        // assert
        capturedToken.Should().Be(cts.Token, "CancellationToken прокидывается в IHardwareMonitor");
        response.HardwareStatus.Should().BeSameAs(expectedStatus);
    }

    [Fact]
    public void Handle_ShouldReturnLimitsFromSettings_When_GetHardwareStatusLimits()
    {
        // arrange
        var limits = new Limits
        {
            CpuUsagePercent = 90,
            CpuTemperatureC = 80,
            MemoryUsagePercent = 95,
            StorageTemperatureC = 70,
            StorageUsagePercent = 95
        };
        var settings = new HardwareMonitorSettings
        {
            ShellPath = "/bin/sh",
            Scripts = new Scripts
            {
                MemoryAmountGb = "s1", MemoryAvailableGb = "s2", Cpu15MinUsage = "s3",
                CpuTemperatureC = "s4", StorageTemperatureC = "s5", StorageAmountGb = "s6",
                StorageAvailableGb = "s7"
            },
            Limits = limits
        };
        var handler = new GetHardwareStatusLimitsHandler(Options.Create(settings));

        // act
        var response = handler.Handle(new GetHardwareStatusLimitsRequest(), CancellationToken.None)
            .GetAwaiter().GetResult();

        // assert
        response.Limits.Should().BeSameAs(limits, "лимиты возвращаются из IOptions<HardwareMonitorSettings>");
    }
}
