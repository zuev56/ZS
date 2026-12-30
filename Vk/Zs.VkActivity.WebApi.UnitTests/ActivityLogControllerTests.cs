using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;
using Zs.Common.Exceptions;
using Zs.Common.Models;
using Zs.VkActivity.Data.Models;
using Zs.VkActivity.WebApi.Abstractions;
using Zs.VkActivity.WebApi.Controllers;
using Zs.VkActivity.WebApi.Models;

namespace Zs.VkActivity.WebApi.UnitTests;

/// <summary>
/// Unit-тесты <see cref="ActivityLogController"/>: аналитик мокается.
/// ВНИМАНИЕ: контроллер обращается к Result.Value, а Value при неуспехе бросает FaultException
/// (Result.EnsureSuccess). Исключение перехватывает ApiExceptionFilter -> 500 с JSON Fault.
/// </summary>
public sealed class ActivityLogControllerTests
{
    private readonly Mock<IActivityAnalyzer> _analyzer = new();
    private readonly ActivityLogController _controller;

    public ActivityLogControllerTests()
    {
        _controller = new ActivityLogController(_analyzer.Object);
    }

    // ---------- GetPeriodInfo ----------

    [Fact]
    public async Task GetPeriodInfo_ShouldReturnOk_When_AnalyzerSucceeds()
    {
        var user = CreateUser(1);
        var detailedActivity = new DetailedActivity(user);
        _analyzer.Setup(m => m.GetUserStatisticsForPeriodAsync(1, It.IsAny<DateTime>(), It.IsAny<DateTime>()))
            .ReturnsAsync(Result.Success(detailedActivity));

        var fromDate = new DateTime(2023, 06, 01, 0, 0, 0, DateTimeKind.Utc);
        var toDate = new DateTime(2023, 06, 30, 0, 0, 0, DateTimeKind.Utc);
        var result = await _controller.GetPeriodInfo(1, fromDate, toDate);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<PeriodInfoDto>();
        _analyzer.Verify(m => m.GetUserStatisticsForPeriodAsync(1, fromDate, toDate), Times.Once);
    }

    [Fact]
    public async Task GetPeriodInfo_ShouldThrowFaultException_When_AnalyzerFails()
    {
        // Баг/особенность: при неуспешном Result контроллер не проверяет Successful,
        // а читает .Value — тот бросает FaultException (спасает только ApiExceptionFilter -> 500)
        _analyzer.Setup(m => m.GetUserStatisticsForPeriodAsync(1, It.IsAny<DateTime>(), It.IsAny<DateTime>()))
            .ReturnsAsync(Result.Fail<DetailedActivity>(new Fault("TestFault", "test")));

        var act = () => _controller.GetPeriodInfo(1, DateTime.UtcNow.AddDays(-1), DateTime.UtcNow);

        await act.Should().ThrowAsync<FaultException>();
    }

    // ---------- GetDayInfo ----------

    [Fact]
    public async Task GetDayInfo_ShouldQueryFullCalendarDay_When_Called()
    {
        var detailedActivity = new DetailedActivity(CreateUser(2));
        _analyzer.Setup(m => m.GetUserStatisticsForPeriodAsync(2, It.IsAny<DateTime>(), It.IsAny<DateTime>()))
            .ReturnsAsync(Result.Success(detailedActivity));

        var date = new DateTime(2023, 06, 15, 14, 30, 0, DateTimeKind.Utc);
        var result = await _controller.GetDayInfo(2, date);

        result.Should().BeOfType<OkObjectResult>();
        // Границы дня: date.Date ... date.Date + 1 день - 1 миллисекунда
        _analyzer.Verify(m => m.GetUserStatisticsForPeriodAsync(
            2,
            date.Date,
            date.Date.AddDays(1).AddMilliseconds(-1)), Times.Once);
    }

    // ---------- GetFullTimeInfo ----------

    [Fact]
    public async Task GetFullTimeInfo_ShouldQueryFromMinLogDateToNow_When_Called()
    {
        var detailedActivity = new DetailedActivity(CreateUser(3));
        _analyzer.Setup(m => m.GetUserStatisticsForPeriodAsync(3, It.IsAny<DateTime>(), It.IsAny<DateTime>()))
            .ReturnsAsync(Result.Success(detailedActivity));

        var before = DateTime.UtcNow;
        var result = await _controller.GetFullTimeInfo(3);
        var after = DateTime.UtcNow;

        result.Should().BeOfType<OkObjectResult>();
        _analyzer.Verify(m => m.GetUserStatisticsForPeriodAsync(
            3,
            It.Is<DateTime>(d => d == new DateTime(2022, 09, 18)),
            It.Is<DateTime>(d => d >= before && d <= after)), Times.Once);
    }

    // ---------- GetLastVisitDate ----------

    [Fact]
    public async Task GetLastVisitDate_ShouldReturnOk_When_AnalyzerSucceeds()
    {
        var lastVisit = new DateTime(2023, 06, 15, 10, 0, 0, DateTimeKind.Utc);
        _analyzer.Setup(m => m.GetLastVisitDate(4)).ReturnsAsync(Result.Success(lastVisit));

        var result = await _controller.GetLastVisitDate(4);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().Be(lastVisit);
    }

    [Fact]
    public async Task GetLastVisitDate_ShouldThrowFaultException_When_AnalyzerFails()
    {
        _analyzer.Setup(m => m.GetLastVisitDate(4))
            .ReturnsAsync(Result.Fail<DateTime>(new Fault("TestFault")));

        var act = () => _controller.GetLastVisitDate(4);

        await act.Should().ThrowAsync<FaultException>();
    }

    // ---------- IsOnline ----------

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task IsOnline_ShouldReturnOk_When_AnalyzerSucceeds(bool isOnline)
    {
        _analyzer.Setup(m => m.IsOnline(5)).ReturnsAsync(Result.Success(isOnline));

        var result = await _controller.IsOnline(5);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().Be(isOnline);
    }

    [Fact]
    public async Task IsOnline_ShouldThrowFaultException_When_AnalyzerFails()
    {
        _analyzer.Setup(m => m.IsOnline(5)).ReturnsAsync(Result.Fail<bool>(new Fault("TestFault")));

        var act = () => _controller.IsOnline(5);

        await act.Should().ThrowAsync<FaultException>();
    }

    private static User CreateUser(int id)
        => new()
        {
            Id = id,
            FirstName = "Ivan",
            LastName = "Ivanov",
            RawData = $"{{\"id\":{id}}}",
            InsertDate = DateTime.UtcNow,
            UpdateDate = DateTime.UtcNow
        };
}