using System;
using FluentAssertions;
using Xunit;
using Zs.Common.Exceptions;
using Zs.Common.Models;

namespace Zs.Common.UnitTests;

public sealed class FaultExceptionTests
{
    [Fact]
    public void Should_Set_FaultAndMessage_When_CreatedWithFault()
    {
        var fault = new Fault("TestCode", "TestMessage");
        var innerException = new InvalidOperationException("Inner");

        var exception = new FaultException(fault, innerException);

        exception.Fault.Should().BeSameAs(fault);
        exception.Message.Should().Be("TestMessage");
        exception.InnerException.Should().BeSameAs(innerException);
    }

    [Fact]
    public void Should_UseUnknownFault_When_CreatedWithoutArguments()
    {
        var exception = new FaultException();

        exception.Fault.Should().BeSameAs(Fault.Unknown);
        exception.Message.Should().Be(Fault.Unknown.Message);
    }

    [Fact]
    public void Should_CreateUnknownFaultWithMessage_When_CreatedWithMessage()
    {
        const string message = "Some message";

        var exception = new FaultException(message);

        exception.Fault.Code.Should().Be(Fault.Unknown.Code);
        exception.Fault.Message.Should().Be(message);
        exception.Message.Should().Be(message);
    }
}
