using System;
using System.Collections.Generic;
using FluentAssertions;
using Xunit;
using Zs.Common.Models;

namespace Zs.Common.UnitTests;

public sealed class FaultTests
{
    [Fact]
    public void Should_ImplicitlyConvert_StringToFault()
    {
        const string faultMessage = "FaultMessage";
        Func<string, Fault> implicitConverter = static s => s;

        var fault = implicitConverter.Invoke(faultMessage);

        fault.Should().NotBeNull();
        fault.Code.Should().Be(Fault.Unknown.Code);
        fault.Message.Should().Be(faultMessage);
    }

    [Fact]
    public void Should_UseDefaultMessage_When_MessageNotSpecified()
    {
        // Опечатка "occured" — часть наблюдаемого API, фиксируем как есть.
        const string code = "TestCode";

        var fault = new Fault(code);

        fault.Code.Should().Be(code);
        fault.Message.Should().Be($"Fault '{code}' has occured");
        fault.Details.Should().BeNull();
    }

    [Fact]
    public void Should_ThrowArgumentNullException_When_CodeIsNull()
    {
        var act = () => new Fault(null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("code");
    }

    [Fact]
    public void Should_StoreDetails_When_CreatedWithDetailsCollection()
    {
        var details = new List<Fault> { new("Inner1"), new("Inner2") };

        var fault = new Fault("Code", message: null, details);

        fault.Details.Should().HaveCount(2);
    }

    [Fact]
    public void Should_StoreSingleDetail_When_CreatedWithSingleFault()
    {
        var innerFault = new Fault("Inner");

        var fault = new Fault("Code", "Message", innerFault);

        fault.Details.Should().ContainSingle().Which.Should().BeSameAs(innerFault);
    }

    [Fact]
    public void Should_StoreContext_When_Set()
    {
        var context = new Dictionary<string, object> { ["key"] = "value" };

        var fault = new Fault("Code") { Context = context };

        fault.Context.Should().BeSameAs(context);
    }

    [Fact]
    public void ToString_ShouldContain_CodeAndMessage()
    {
        var fault = new Fault("Code", "Message");

        var text = fault.ToString();

        text.Should().Contain("Code: Code");
        text.Should().Contain("Message: Message");
    }
}
