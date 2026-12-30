using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;
using Zs.Common.Models;
using Zs.Home.Application.Features.Seq;
using Zs.Home.WebApi.Common;
using Zs.Home.WebApi.Features.AppLogMonitor.GetAppEvents;
using Zs.Home.WebApi.Features.AppLogMonitor.GetAppLogSummary;

namespace Zs.Home.WebApi.UnitTests;

/// <summary>
/// Тесты handlers монитора логов приложения: прокидывание диапазона в ILogAnalyzer
/// и упаковка результата. Мок — public-интерфейс ILogAnalyzer.
/// </summary>
public sealed class AppLogMonitorHandlerTests
{
    private static readonly DateTime From = new(2026, 12, 29, 10, 0, 0);
    private static readonly DateTime To = new(2026, 12, 30, 10, 0, 0);

    private static LogEntry CreateEntry(string message) => new()
    {
        Timestamp = To,
        Level = "ERROR",
        ApplicationName = "Home.WebApi",
        Message = message,
        MessagePattern = message
    };

    [Fact]
    public async Task Handle_ShouldPassRequestRangeToLogAnalyzer_When_GetAppEvents()
    {
        // arrange
        DateTimeRange? capturedRange = null;
        var logAnalyzer = new Mock<ILogAnalyzer>();
        logAnalyzer
            .Setup(a => a.GetLogEntriesAsync(It.IsAny<DateTimeRange>(), It.IsAny<CancellationToken>()))
            .Callback<DateTimeRange, CancellationToken>((range, _) => capturedRange = range)
            .Returns(Task.FromResult<IReadOnlyList<LogEntry>>([CreateEntry("запись 1")]));
        var handler = new GetAppEventsHandler(logAnalyzer.Object);

        // act
        var response = await handler.Handle(new GetAppEventsRequest(From, To), CancellationToken.None);

        // assert
        capturedRange!.Start.Should().Be(From);
        capturedRange.End.Should().Be(To);
        response.LogEntries.Should().ContainSingle().Which.Message.Should().Be("запись 1");
    }

    [Fact]
    public async Task Handle_ShouldUseTimeRangeConversion_When_RequestCreatedFromTimeRange()
    {
        // arrange — конструктор GetAppEventsRequest(TimeRange) переводит диапазон через ToDateTimeRange
        DateTimeRange? capturedRange = null;
        var logAnalyzer = new Mock<ILogAnalyzer>();
        logAnalyzer
            .Setup(a => a.GetLogEntriesAsync(It.IsAny<DateTimeRange>(), It.IsAny<CancellationToken>()))
            .Callback<DateTimeRange, CancellationToken>((range, _) => capturedRange = range)
            .Returns(Task.FromResult<IReadOnlyList<LogEntry>>([]));
        var handler = new GetAppEventsHandler(logAnalyzer.Object);

        // act
        await handler.Handle(new GetAppEventsRequest(TimeRange.OneDay), CancellationToken.None);

        // assert
        capturedRange!.Should().NotBeNull();
        (capturedRange.End - capturedRange.Start).Should()
            .BeCloseTo(TimeSpan.FromDays(1), TimeSpan.FromSeconds(10),
                "TimeRange.OneDay даёт диапазон длительностью сутки");
    }

    [Fact]
    public void ToDateTimeRange_ShouldWrapFromTo_When_RequestHasExplicitRange()
    {
        // arrange + act — internal-метод запроса (через InternalsVisibleTo)
        var range = new GetAppEventsRequest(From, To).ToDateTimeRange();

        // assert
        range.Start.Should().Be(From);
        range.End.Should().Be(To);
    }

    [Fact]
    public async Task Handle_ShouldPassRequestRangeToLogAnalyzer_When_GetAppLogSummary()
    {
        // arrange
        DateTimeRange? capturedRange = null;
        var expectedSummary = new LogSummary
        {
            Count = 5,
            LogLevelToCountMap = new Dictionary<LogLevel, int>(),
            ApplicationToCountMap = new Dictionary<string, int>(),
            MessageInfos = []
        };
        var logAnalyzer = new Mock<ILogAnalyzer>();
        logAnalyzer
            .Setup(a => a.GetSummaryAsync(It.IsAny<DateTimeRange>(), It.IsAny<CancellationToken>()))
            .Callback<DateTimeRange, CancellationToken>((range, _) => capturedRange = range)
            .Returns(Task.FromResult(expectedSummary));
        var handler = new GetAppLogSummaryHandler(logAnalyzer.Object);

        // act
        var response = await handler.Handle(new GetAppLogSummaryRequest(From, To), CancellationToken.None);

        // assert
        capturedRange!.Start.Should().Be(From);
        capturedRange.End.Should().Be(To);
        response.LogSummary.Should().BeSameAs(expectedSummary, "сводка возвращается как есть из ILogAnalyzer");
    }
}
