using System;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;
using Zs.Common.Services.Scheduling;

namespace Zs.Common.Services.UnitTests.Scheduling;

public sealed class JobBaseTests
{
    private sealed class TestJob : JobBase
    {
        public int AfterExecutionCount { get; private set; }
        public TaskCompletionSource? Gate { get; set; }

        public TestJob(TimeSpan period, DateTime? startDate = null)
            : base(period, startDate)
        {
        }

        protected override async Task AfterExecution()
        {
            AfterExecutionCount++;

            if (Gate != null)
            {
                await Gate.Task;
            }
        }
    }

    private sealed class ReentrantJob : JobBase
    {
        public int AfterExecutionCount { get; private set; }
        public bool ReentrantCallSkipped { get; private set; }

        public ReentrantJob(TimeSpan period)
            : base(period)
        {
        }

        protected override Task AfterExecution()
        {
            AfterExecutionCount++;

            // Синхронный реентери: IsRunning == Running, вызов должен быть пропущен
            // и вернуть уже завершённую задачу.
            var inner = ExecuteAsync();
            ReentrantCallSkipped = inner.IsCompleted;

            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task ExecuteAsync_ShouldRunOperation_AndUpdateState()
    {
        var period = TimeSpan.FromSeconds(1);
        var job = new TestJob(period);

        await job.ExecuteAsync();

        job.AfterExecutionCount.Should().Be(1);
        job.Counter.Should().Be(1);
        job.IsRunning.Should().BeFalse();
        job.LastRunUtcDate.Should().NotBeNull();
        job.NextRunUtcDate.Should().BeCloseTo(job.LastRunUtcDate!.Value + period, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task ExecuteAsync_ShouldSkipOperation_When_IdleStepsCountIsPositive()
    {
        var job = new TestJob(TimeSpan.FromSeconds(1)) { IdleStepsCount = 2 };

        await job.ExecuteAsync();

        job.AfterExecutionCount.Should().Be(0);
        job.IdleStepsCount.Should().Be(1);
        // finally-блок всё равно выполняется: счётчик и даты обновляются.
        job.Counter.Should().Be(1);
        job.LastRunUtcDate.Should().NotBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_ShouldSkipReentrantCall_When_CalledFromInsideAfterExecution()
    {
        // Защита от повторного входа срабатывает ТОЛЬКО при синхронном реентери:
        // ExecuteAsync — обычный синхронный метод, finally-блок сбрасывает
        // IsRunning сразу после возврата AfterExecution(), не дожидаясь её завершения.
        var job = new ReentrantJob(TimeSpan.FromSeconds(1));

        await job.ExecuteAsync();

        job.AfterExecutionCount.Should().Be(1);
        job.ReentrantCallSkipped.Should().BeTrue();
    }

    [Fact]
    public async Task ExecuteAsync_ShouldResetState_BeforeOperationCompletes()
    {
        // ОСОБЕННОСТЬ: состояние задачи обновляется в finally-блоке до завершения
        // асинхронной операции — IsRunning уже false, Counter уже увеличен,
        // хотя AfterExecution всё ещё выполняется.
        var job = new TestJob(TimeSpan.FromSeconds(1))
        {
            Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously),
        };

        var call = job.ExecuteAsync();
        job.AfterExecutionCount.Should().Be(1); // операция началась
        job.IsRunning.Should().BeFalse();
        job.Counter.Should().Be(1);
        job.LastRunUtcDate.Should().NotBeNull();

        job.Gate.SetResult();
        await call;

        job.IsRunning.Should().BeFalse();
    }

    [Fact]
    public async Task ExecuteAsync_ShouldThrow_When_PeriodIsZero()
    {
        // БАГ: ветка Period == default выставляет NextRunUtcDate = LastRunUtcDate = DateTime.MaxValue
        // и Period = TimeSpan.MaxValue, затем бросает ArgumentException.
        // Но finally-блок перезаписывает LastRunUtcDate текущим временем и
        // пытается вычислить NextRunUtcDate = utcNow + TimeSpan.MaxValue — переполнение DateTime,
        // итоговое ArgumentOutOfRangeException замещает исходное ArgumentException,
        // счётчик не увеличивается, а IsRunning навсегда остаётся Running.
        var job = new TestJob(TimeSpan.Zero);

        var act = () => job.ExecuteAsync();

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
        job.LastRunUtcDate.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
        job.NextRunUtcDate.Should().Be(DateTime.MaxValue);
        job.Counter.Should().Be(0);
        job.IsRunning.Should().BeTrue();
    }

    [Fact]
    public void Should_HaveInitialValues_When_Created()
    {
        var startDate = DateTime.UtcNow;
        var job = new TestJob(TimeSpan.FromSeconds(5), startDate) { Description = "test job" };

        job.Counter.Should().Be(0);
        job.IsRunning.Should().BeFalse();
        job.IdleStepsCount.Should().Be(0);
        job.LastRunUtcDate.Should().BeNull();
        job.NextRunUtcDate.Should().Be(startDate);
        job.Period.Should().Be(TimeSpan.FromSeconds(5));
        job.Description.Should().Be("test job");
    }
}
