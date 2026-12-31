using System;
using System.Collections.Generic;
using FluentAssertions;
using Xunit;
using Zs.Common.Exceptions;
using Zs.Common.Models;

namespace Zs.Common.UnitTests;

public sealed class ResultTests
{
    [Fact]
    public void Should_ImplicitlyConvert_FaultToResult()
    {
        var fault = Fault.Unknown;
        Func<Fault, Result> implicitConverter = static f => f;

        var result = implicitConverter.Invoke(fault);

        result.Should().NotBeNull();
        result.Successful.Should().BeFalse();
        fault.Should().NotBeNull();
        fault.Code.Should().Be(Fault.Unknown.Code);
    }

    [Fact]
    public void Should_ImplicitlyConvert_ValueToParametrizedResult()
    {
        const int value = 12345;
        Func<int, Result<int>> implicitConverter = static v => v;

        var result = implicitConverter.Invoke(value);

        result.Should().NotBeNull();
        result.Successful.Should().BeTrue();
        result.Value.Should().Be(value);
    }

    [Fact]
    public void Should_ImplicitlyConvert_FaultToParametrizedResult()
    {
        var fault = Fault.Unknown;
        Func<Fault, Result<int?>> implicitConverter = static f => f;

        var result = implicitConverter.Invoke(fault);

        result.Should().NotBeNull();
        result.Successful.Should().BeFalse();
        fault.Should().NotBeNull();
        fault.Code.Should().Be(Fault.Unknown.Code);
    }

    [Fact]
    public void Should_ReturnSuccessfulResult_When_SuccessFactoryUsed()
    {
        var result = Result.Success();

        result.Successful.Should().BeTrue();
        result.Fault.Should().BeNull();
    }

    [Fact]
    public void Should_ReturnSuccessfulResultWithValue_When_SuccessFactoryUsed()
    {
        var result = Result.Success(42);

        result.Successful.Should().BeTrue();
        result.Value.Should().Be(42);
    }

    [Fact]
    public void Should_ReturnFailedResult_When_FailFactoryUsed()
    {
        var fault = new Fault("Code");

        var result = Result.Fail(fault);

        result.Successful.Should().BeFalse();
        result.Fault.Should().BeSameAs(fault);
    }

    [Fact]
    public void Fail_ShouldThrow_When_FaultIsNull()
    {
        var act = () => Result.Fail<Fault>(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void EnsureSuccess_ShouldDoNothing_When_ResultIsSuccessful()
    {
        var result = Result.Success();

        var act = () => result.EnsureSuccess();

        act.Should().NotThrow();
    }

    [Fact]
    public void EnsureSuccess_ShouldThrowFaultException_When_ResultIsFailed()
    {
        var fault = new Fault("Code", "Message");
        var result = Result.Fail(fault);

        var act = () => result.EnsureSuccess();

        var exception = act.Should().Throw<FaultException>().Which;
        exception.Fault.Should().BeSameAs(fault);
    }

    [Fact]
    public void ParametrizedResult_Value_ShouldThrowFaultException_When_ResultIsFailed()
    {
        var fault = new Fault("Code", "Message");
        var result = Result.Fail<int>(fault);

        var act = () =>
        {
            var _ = result.Value;
            return _;
        };

        var exception = act.Should().Throw<FaultException>().Which;
        exception.Fault.Should().BeSameAs(fault);
    }

    [Fact(Skip = "БАГ: (Fault)null неявно приводится к УСПЕШНОМУ Result<T>")]
    public void Should_Throw_When_NullFaultImplicitlyConvertedToParametrizedResult()
    {
        // БАГ: implicit-оператор Result<TValue>(Fault) не проверяет fault на null,
        // поэтому (Fault)null молча даёт УСПЕШНЫЙ результат — ошибочные данные
        // невидимы для вызывающего кода.
        // Ожидаемое исправление: ArgumentNullException.ThrowIfNull(fault)
        // в операторе или в конструкторе Result<TValue>(TValue, Fault?).
        var act = () =>
        {
            Result<string> result = (Fault)null!;
            return result;
        };

        act.Should().Throw<ArgumentNullException>();
    }
}
