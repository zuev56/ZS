using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using Xunit;
using Zs.Common.Models;
using Zs.Common.Services.Scheduling;
using Zs.Home.Bot;

namespace Zs.Home.Bot.UnitTests;

/// <summary>
/// Тесты <see cref="SchedulerExtensions.SetDefaultExecutionCompletedHandler"/>:
/// подписка только на джобы нужного типа, дедупликация повторной подписки.
/// </summary>
public sealed class SchedulerExtensionsTests
{
    private sealed class TestStringJob : Job<string>
    {
        public TestStringJob() : base(TimeSpan.FromMinutes(1))
        {
        }

        protected override Task<Result<string>> GetExecutionResult() =>
            Task.FromResult(Result.Success("ok"));

        public Task RunAsync() => AfterExecution();
    }

    private sealed class TestIntJob : Job<int>
    {
        public TestIntJob() : base(TimeSpan.FromMinutes(1))
        {
        }

        protected override Task<Result<int>> GetExecutionResult() =>
            Task.FromResult(Result.Success(42));

        public Task RunAsync() => AfterExecution();
    }

    private static IScheduler SchedulerWith(params JobBase[] jobs)
    {
        var mock = new Mock<IScheduler>();
        mock.Setup(s => s.Jobs).Returns(new List<JobBase>(jobs));
        return mock.Object;
    }

    [Fact]
    public async Task SetDefaultExecutionCompletedHandler_ShouldInvokeHandler_When_JobExecutes()
    {
        // arrange
        var job = new TestStringJob();
        var scheduler = SchedulerWith(job);
        var calls = new List<(Job<string> Job, Result<string> Result)>();
        Action<Job<string>, Result<string>> handler = (j, r) => calls.Add((j, r));

        // act
        scheduler.SetDefaultExecutionCompletedHandler(handler);
        await job.RunAsync();

        // assert
        calls.Should().ContainSingle();
        calls[0].Job.Should().BeSameAs(job);
        calls[0].Result.Value.Should().Be("ok");
    }

    [Fact]
    public async Task SetDefaultExecutionCompletedHandler_ShouldSubscribeOnce_When_CalledTwice()
    {
        // arrange — повторный вызов должен отписывать предыдущую подписку (-= перед +=)
        var job = new TestStringJob();
        var scheduler = SchedulerWith(job);
        int callCount = 0;
        Action<Job<string>, Result<string>> handler = (_, _) => callCount++;

        // act
        scheduler.SetDefaultExecutionCompletedHandler(handler);
        scheduler.SetDefaultExecutionCompletedHandler(handler);
        await job.RunAsync();

        // assert
        callCount.Should().Be(1);
    }

    [Fact]
    public async Task SetDefaultExecutionCompletedHandler_ShouldIgnoreOtherJobTypes_When_MixedJobs()
    {
        // arrange — джоба другого типа (Job<int>) не должна получать обработчик
        var stringJob = new TestStringJob();
        var intJob = new TestIntJob();
        var scheduler = SchedulerWith(stringJob, intJob);
        int stringCalls = 0;
        int intManualCalls = 0;
        intJob.ExecutionCompleted += (_, _) => intManualCalls++;

        // act
        Action<Job<string>, Result<string>> handler = (_, _) => stringCalls++;
        scheduler.SetDefaultExecutionCompletedHandler(handler);
        await stringJob.RunAsync();
        await intJob.RunAsync();

        // assert
        stringCalls.Should().Be(1);
        intManualCalls.Should().Be(1, "собственная подписка на Job<int> не затронута");
    }

    [Fact]
    public void SetDefaultExecutionCompletedHandler_ShouldNotThrow_When_NoJobs()
    {
        // arrange
        var scheduler = SchedulerWith();

        // act + assert
        Action<Job<string>, Result<string>> handler = (_, _) => { };
        ((Action)(() => scheduler.SetDefaultExecutionCompletedHandler(handler)))
            .Should().NotThrow();
    }
}
