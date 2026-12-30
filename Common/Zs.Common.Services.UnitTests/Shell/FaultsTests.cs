using FluentAssertions;
using Xunit;
using Zs.Common.Services.Shell;

namespace Zs.Common.Services.UnitTests.Shell;

public sealed class FaultsTests
{
    [Fact]
    public void ShellNotFound_ShouldReturnFault_WithContext()
    {
        const string path = "/some/shell";

        var fault = Faults.ShellNotFound(path);

        fault.Code.Should().Be(FaultCodes.ShellNotFound);
        fault.Context.Should().NotBeNull();
        fault.Context!["path"].Should().Be(path);
    }
}
