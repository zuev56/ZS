using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;
using Zs.Home.Application.Features.Hardware;

namespace Zs.Home.Application.UnitTests;

/// <summary>
/// Тесты заглушки мониторинга оборудования <see cref="HardwareMonitorStub"/>:
/// формулы процентов и диапазоны случайных значений.
/// </summary>
public sealed class HardwareMonitorStubTests
{
    private const int Iterations = 50;

    [Fact]
    public async Task GetHardwareStatusAsync_ShouldCalculateUsagePercent_When_StatusRequested()
    {
        // arrange
        var monitor = new HardwareMonitorStub();

        // act + assert — несколько итераций из-за Random.Shared
        for (var i = 0; i < Iterations; i++)
        {
            var status = await monitor.GetHardwareStatusAsync(CancellationToken.None);

            ((float?)status.MemoryUsagePercent).Should()
                .BeApproximately(status.MemoryAvailableGb / status.MemoryAmountGb * 100, 1e-4f,
                    "MemoryUsagePercent = Available / Amount * 100");
            ((float?)status.StorageUsagePercent).Should()
                .BeApproximately(status.StorageAvailableGb / status.StorageAmountGb * 100, 1e-4f,
                    "StorageUsagePercent = Available / Amount * 100");

            status.MemoryAmountGb.Should().BeInRange(8, 15);
            status.MemoryAvailableGb.Should().BeInRange(1, 2);
            status.StorageAmountGb.Should().BeInRange(8, 15);
            status.StorageAvailableGb.Should().BeInRange(1, 2);
            status.CpuTemperatureC.Should().BeInRange(30, 99);
            status.Cpu15MinUsagePercent.Should().BeInRange(1, 99);
            status.StorageTemperatureC.Should().BeInRange(20, 99);
        }
    }
}
