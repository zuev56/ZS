using System;
using FluentAssertions;
using Xunit;
using Zs.Common.Extensions;
using Zs.Common.Models;

namespace Zs.Common.UnitTests;

public sealed class FaultExtensionsTests
{
    [Fact]
    public void WithMessage_ShouldReturn_NewFaultWithSameCodeAndDetails()
    {
        var details = new Fault("InnerCode");
        var fault = new Fault("Code", "Original message", details);

        var newFault = fault.WithMessage("New message");

        newFault.Should().NotBeSameAs(fault);
        newFault.Code.Should().Be(fault.Code);
        newFault.Message.Should().Be("New message");
        newFault.Details.Should().ContainSingle().Which.Should().BeSameAs(details);
    }

    [Fact]
    public void WithMessage_ShouldThrow_When_MessageIsNull()
    {
        var fault = Fault.Unknown;

        var act = () => fault.WithMessage(null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("message");
    }
}
