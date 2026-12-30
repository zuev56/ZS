using System;
using System.Diagnostics;
using FluentAssertions;
using Xunit;
using Zs.Common.Models;
using Zs.Common.Utilities;

namespace Zs.Common.UnitTests;

public sealed class RuntimeInformationWrapperTests
{
    [Fact]
    public void GetRuntimeInfo_ShouldContain_ExpectedSections()
    {
        var info = RuntimeInformationWrapper.GetRuntimeInfo();

        info.Should().NotBeNullOrWhiteSpace();
        info.Should().Contain("Host:");
        info.Should().Contain("OS:");
        info.Should().Contain("Framework:");
        info.Should().Contain("Process:");
        info.Should().Contain("RuntimeID:");
        info.Should().Contain("Time:");
        info.Should().Contain("Culture:");
    }
}

public sealed class HealthStatusTests
{
    [Fact]
    public void Get_ShouldReturn_StatusOfRunningProcess()
    {
        using var process = Process.GetCurrentProcess();
        var dbTables = new[] { new DbTableInfo("table1", 100, "1 KB") };

        var healthStatus = HealthStatus.Get(process, dbTables);

        healthStatus.ProcessRunningTime.Should().BeGreaterThanOrEqualTo(TimeSpan.Zero);
        healthStatus.CpuTime.Should().NotBeNull();
        healthStatus.CpuTime.Total.Should().BeGreaterThanOrEqualTo(TimeSpan.Zero);
        healthStatus.MemoryUsage.Should().NotBeNull();
        healthStatus.MemoryUsage.Current.Should().MatchRegex(@"^\d+(\.\d+)? (Bytes|KB|MB|GB|TB)$");
        healthStatus.MemoryUsage.Peak.Should().NotBeNullOrWhiteSpace();
        healthStatus.ActiveThreads.Should().BeGreaterThan(0);
        healthStatus.DbTableInfos.Should().BeSameAs(dbTables);
    }

    [Fact]
    public void Get_ShouldReturn_EmptyDbTableInfos_When_NoTablesPassed()
    {
        using var process = Process.GetCurrentProcess();

        var healthStatus = HealthStatus.Get(process, []);

        healthStatus.DbTableInfos.Should().BeEmpty();
    }

    [Fact]
    public void Records_ShouldSupport_ValueEquality()
    {
        var cpu1 = new CpuTime(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(3));
        var cpu2 = new CpuTime(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(3));
        var memory = new MemoryUsage("1 MB", "2 MB");
        var table = new DbTableInfo("t", 1, "1 KB");

        cpu1.Should().Be(cpu2);
        memory.Should().Be(new MemoryUsage("1 MB", "2 MB"));
        table.Should().Be(new DbTableInfo("t", 1, "1 KB"));
        cpu1.Total.Should().Be(TimeSpan.FromSeconds(1));
        memory.Current.Should().Be("1 MB");
        table.Table.Should().Be("t");
        table.Rows.Should().Be(1);
        table.Size.Should().Be("1 KB");
    }
}
