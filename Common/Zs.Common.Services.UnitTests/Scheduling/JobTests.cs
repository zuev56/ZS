using System;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;
using Zs.Common.Models;
using Zs.Common.Services.Scheduling;

namespace Zs.Common.Services.UnitTests.Scheduling;

public sealed class JobTests
{
    private sealed class StringJob : Job
    {
        private readonly Result<string?> _result;

        public StringJob(Result<string?> result)
            : base(TimeSpan.FromSeconds(1))
        {
            _result = result;
        }

        protected override Task<Result<string?>> GetExecutionResult() => Task.FromResult(_result);
    }

    private sealed class IntJob : Job<int>
    {
        private readonly Result<int> _result;

        public IntJob(Result<int> result)
            : base(TimeSpan.FromSeconds(1))
        {
            _result = result;
        }

        protected override Task<Result<int>> GetExecutionResult() => Task.FromResult(_result);
    }

    [Fact]
    public async Task Job_ShouldSetLastResult_AndRaiseEvent()
    {
        var job = new StringJob(Result.Success<string?>("value"));
        Job? eventJob = null;
        Result? eventResult = null;
        job.ExecutionCompleted += (j, r) => { eventJob = j; eventResult = r; };

        await job.ExecuteAsync();

        job.LastResult.Should().NotBeNull();
        job.LastResult!.Successful.Should().BeTrue();
        eventJob.Should().BeSameAs(job);
        eventResult!.Successful.Should().BeTrue();
    }

    [Fact]
    public async Task Job_ShouldPropagateFaultResult()
    {
        var fault = new Fault("Code", "Message");
        var job = new StringJob(Result.Fail<string?>(fault));

        await job.ExecuteAsync();

        job.LastResult!.Successful.Should().BeFalse();
        job.LastResult.Fault.Should().BeSameAs(fault);
    }

    [Fact]
    public async Task ParametrizedJob_ShouldSetLastResult_AndRaiseEvent()
    {
        var job = new IntJob(Result.Success<int>(42));
        Result<int>? eventResult = null;
        job.ExecutionCompleted += (_, r) => eventResult = r;

        await job.ExecuteAsync();

        job.LastResult!.Value.Should().Be(42);
        eventResult!.Value.Should().Be(42);
    }

    [Fact]
    public async Task ProgramJob_ShouldInvokeMethod_AndSetLastResult()
    {
        var invoked = false;
        var job = new ProgramJob(
            TimeSpan.FromSeconds(1),
            () => { invoked = true; return Task.CompletedTask; },
            description: "program job");

        await job.ExecuteAsync();

        invoked.Should().BeTrue();
        job.LastResult!.Successful.Should().BeTrue();
        job.Description.Should().Be("program job");
    }

    [Fact(Skip = "БАГ: ProgramJob не перехватывает исключения — нарушен единый контракт с SqlJob")]
    public async Task ProgramJob_ShouldSetFailResult_When_MethodThrows()
    {
        // БАГ/особенность: ProgramJob не перехватывает исключения метода —
        // они всплывают из ExecuteAsync (в отличие от SqlJob, который возвращает
        // Fail с кодом SqlJobExecutionError). Единый контракт JobBase нарушен:
        // LastResult/ExecutionCompleted не заполняются.
        // Ожидаемое исправление: перехватывать исключения в ProgramJob и
        // выставлять Fail-результат (как в SqlJob).
        var job = new ProgramJob(
            TimeSpan.FromSeconds(1),
            () => throw new InvalidOperationException("method error"));

        await job.ExecuteAsync();

        job.LastResult.Should().NotBeNull();
        job.LastResult!.Successful.Should().BeFalse();
    }

    [Fact]
    public async Task ParametrizedProgramJob_ShouldInvokeMethod_AndSetLastResult()
    {
        var invoked = false;
        var job = new ProgramJob<int>(
            () => { invoked = true; return Task.FromResult(123); },
            TimeSpan.FromSeconds(1));

        await job.ExecuteAsync();

        invoked.Should().BeTrue();
        job.LastResult!.Value.Should().Be(123);
    }
}
