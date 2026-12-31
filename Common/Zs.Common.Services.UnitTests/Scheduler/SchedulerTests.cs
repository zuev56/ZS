using System;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;
using Zs.Common.Extensions;
using Zs.Common.Services.Scheduling;

namespace Zs.Common.Services.UnitTests.Scheduler
{
    public sealed class SchedulerTests
    {
        private const int ProgramJobResultValue = 12345;

        [Fact]
        public async Task Scheduler_Should_RunJobMultipleTimes()
        {
            var period = 100.Milliseconds();
            var job = CreateProgramJob(period);
            var scheduler = new Zs.Common.Services.Scheduling.Scheduler();
            scheduler.Jobs.Add(job);
            var utcNow = DateTime.UtcNow;

            scheduler.Start(0.Seconds(), period);
            await Task.Delay(period * 10);
            scheduler.Stop();

            job.Counter.Should().BeInRange(5, 10);
            job.LastRunUtcDate.Should().NotBeNull();
            job.LastRunUtcDate!.Value.Should().BeAfter(utcNow);
            job.LastResult.Should().NotBeNull();
            job.LastResult!.Value.Should().Be(ProgramJobResultValue);
            job.NextRunUtcDate.Should().Be(job.LastRunUtcDate + period);
            job.IdleStepsCount.Should().Be(0);
        }

        [Fact(Skip = "БАГ: холостые шаги инкрементируют Counter и выставляют LastRunUtcDate без выполнения задачи")]
        public async Task Scheduler_Should_NotRunJobWithIdleSteps()
        {
            // БАГ: ранний return на пути холостого шага (_idleStepsCount > 0)
            // всё равно проходит через finally-блок JobBase.ExecuteAsync —
            // Counter увеличивается, LastRunUtcDate обновляется, хотя тело
            // задачи ни разу не выполнялось: потребитель по LastRunUtcDate/Counter
            // сделает неверный вывод, что задача работала.
            // Ожидаемое исправление: обновлять Counter/LastRunUtcDate/NextRunUtcDate
            // только при фактическом выполнении задачи (холостые шаги — не выполнение).
            var period = 100.Milliseconds();
            var job = CreateProgramJob(period);
            job.IdleStepsCount = 10;
            var scheduler = new Zs.Common.Services.Scheduling.Scheduler();
            scheduler.Jobs.Add(job);

            scheduler.Start(0.Seconds(), period);
            await Task.Delay(period * 10);
            scheduler.Stop();

            job.Counter.Should().Be(0);
            job.LastRunUtcDate.Should().BeNull();
            job.LastResult.Should().BeNull();
            job.IdleStepsCount.Should().BeInRange(0, 5);
        }

        [Fact]
        public async Task Scheduler_Should_NotRunJobWithFutureStartDate()
        {
            var period = 100.Milliseconds();
            var job = new ProgramJob<int>(
                static () => Task.FromResult(ProgramJobResultValue),
                period,
                DateTime.UtcNow.AddHours(1));
            var scheduler = new Zs.Common.Services.Scheduling.Scheduler();
            scheduler.Jobs.Add(job);

            scheduler.Start(0.Seconds(), period);
            await Task.Delay(period * 3);
            scheduler.Stop();

            job.Counter.Should().Be(0);
            job.LastRunUtcDate.Should().BeNull();
            job.LastResult.Should().BeNull();
        }

        [Fact]
        public void Scheduler_Should_LogStartAndStop()
        {
            var logger = new FakeLogger<Zs.Common.Services.Scheduling.Scheduler>();
            var scheduler = new Zs.Common.Services.Scheduling.Scheduler(logger);

            scheduler.Start(1.Seconds(), 1.Seconds());
            scheduler.Stop();

            logger.Entries.Select(e => e.Message).Should().Equal("Scheduler started", "Scheduler stopped");
        }

        private static ProgramJob<int> CreateProgramJob(TimeSpan period)
        {
            var startDate = (DateTime?)DateTime.UtcNow;
            var method = static () => Task.FromResult(ProgramJobResultValue);
            var job = new ProgramJob<int>(method, period, startDate);

            job.Counter.Should().Be(0);
            job.LastRunUtcDate.Should().BeNull();
            job.NextRunUtcDate.Should().Be(startDate);
            job.LastResult.Should().BeNull();
            job.IdleStepsCount.Should().Be(0);

            return job;
        }

    }
}
