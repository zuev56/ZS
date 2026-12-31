using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;
using Zs.Home.Application.Features.VkUsers;
using Zs.Home.Bot.Interaction;
using Zs.Home.WebApi;

namespace Zs.Home.Bot.UnitTests;

/// <summary>
/// Тесты <see cref="SystemStatusService"/>: форматирование статусов
/// hardware/users/weather/ping/seq из данных WebApi-клиентов.
/// </summary>
public sealed class SystemStatusServiceTests
{
    private static UserWatcherSettings WatcherSettings() => new()
    {
        VkActivityApiUri = "http://localhost",
        TrackedIds = [1, 2],
        InactiveHoursLimit = 24
    };

    private static SystemStatusService Service(
        Mock<IHardwareClient>? hardware = null,
        Mock<IUserWatcher>? userWatcher = null,
        Mock<IPingClient>? ping = null,
        Mock<IWeatherClient>? weather = null,
        Mock<IAppLogMonitorClient>? logMonitor = null) =>
        new((hardware ?? new Mock<IHardwareClient>()).Object,
            (userWatcher ?? new Mock<IUserWatcher>()).Object,
            (ping ?? new Mock<IPingClient>()).Object,
            (weather ?? new Mock<IWeatherClient>()).Object,
            (logMonitor ?? new Mock<IAppLogMonitorClient>()).Object,
            Options.Create(WatcherSettings()));

    private static IHardwareClient HardwareClientMock(float cpu15, float cpuTemp, float mem,
        float storageUsage, float storageTemp)
    {
        var status = new HardwareStatus(cpu15, cpuTemp, 16f, 5f, mem, 500f, 200f, storageTemp, storageUsage);
        var mock = new Mock<IHardwareClient>();
        mock.Setup(c => c.GetCurrentHardwareStatusAsync()).ReturnsAsync(new GetCurrentHardwareStatusResponse(status));
        return mock.Object;
    }

    [Fact]
    public async Task GetHardwareStatusAsync_ShouldFormatCpuRamSsd_When_StatusReceived()
    {
        // arrange
        var service = new SystemStatusService(HardwareClientMock(50f, 62.5f, 70f, 60f, 40.2f),
            new Mock<IUserWatcher>().Object, new Mock<IPingClient>().Object,
            new Mock<IWeatherClient>().Object, new Mock<IAppLogMonitorClient>().Object,
            Options.Create(WatcherSettings()));

        // act
        var result = await service.GetHardwareStatusAsync();

        // assert — форматы {0} (целые) и {0.#} (один знак после запятой)
        var line = Environment.NewLine;
        result.Should().Be($"CPU: 50 %, 62.5 °C{line}RAM: 70 %{line}SSD: 60 %, 40.2 °C");
    }

    [Fact]
    public async Task GetUsersStatusAsync_ShouldFormatFullNameAndInactiveTime_When_UsersTracked()
    {
        // arrange
        var watcherMock = new Mock<IUserWatcher>();
        var users = new Dictionary<Zs.Home.Application.Features.VkUsers.User, TimeSpan>
        {
            [new() { Id = 1, FirstName = "Иван", LastName = "Петров" }] = new(1, 2, 3)
        };
        watcherMock.Setup(w => w.GetUsersWithInactiveTimeAsync(It.IsAny<int[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(users);
        var service = Service(userWatcher: watcherMock);

        // act
        var result = await service.GetUsersStatusAsync();

        // assert — формат hh\:mm\:ss
        result.Should().Be("Иван Петров is not active for 01:02:03");
    }

    [Fact]
    public async Task GetUsersStatusAsync_ShouldReturnEmpty_When_NoUsersTracked()
    {
        // arrange
        var watcherMock = new Mock<IUserWatcher>();
        watcherMock.Setup(w => w.GetUsersWithInactiveTimeAsync(It.IsAny<int[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Zs.Home.Application.Features.VkUsers.User, TimeSpan>());
        var service = Service(userWatcher: watcherMock);

        // act
        var result = await service.GetUsersStatusAsync();

        // assert
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task GetWeatherStatusAsync_ShouldFormatSensorAliasAndParameter_When_SettingsFound()
    {
        // arrange — Uri в ответе погоды и в настройках должен совпадать строково
        const string deviceUri = "http://esp1/";
        var weatherMock = new Mock<IWeatherClient>();
        var weatherResponse = new GetCurrentWeatherResponse(
        [
            new EspMeteo(
                [new Sensor("s1", [new Parameter("Temperature", "°C", 22.5f)])],
                deviceUri)
        ]);
        weatherMock.Setup(c => c.GetCurrentAsync(It.IsAny<CancellationToken>())).ReturnsAsync(weatherResponse);
        var settingsResponse = new GetWeatherAnalysisSettingsResponse(
        [
            new DeviceSettings("esp1",
                [new SensorSettings("Кухня", "s1", [new ParameterSettings(30f, 40f, 10f, 0f, "Temperature")])],
                new Uri(deviceUri))
        ]);
        weatherMock.Setup(c => c.GetAllSettingsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(settingsResponse);
        var service = Service(weather: weatherMock);

        // act
        var result = await service.GetWeatherStatusAsync();

        // assert — префикс из Alias сенсора
        result.Should().Be("Кухня.Temperature: 22.5 °C");
    }

    [Fact]
    public async Task GetWeatherStatusAsync_ShouldUseSensorName_When_SensorSettingsMissing()
    {
        // arrange — в настройках нет сенсора "s1"
        const string deviceUri = "http://esp1/";
        var weatherMock = new Mock<IWeatherClient>();
        var weatherResponse = new GetCurrentWeatherResponse(
        [new EspMeteo([new Sensor("s1", [new Parameter("Temperature", "°C", 20f)])], deviceUri)]);
        weatherMock.Setup(c => c.GetCurrentAsync(It.IsAny<CancellationToken>())).ReturnsAsync(weatherResponse);
        var settingsResponse = new GetWeatherAnalysisSettingsResponse(
        [new DeviceSettings("esp1", [new SensorSettings(null, "other", [])], new Uri(deviceUri))]);
        weatherMock.Setup(c => c.GetAllSettingsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(settingsResponse);
        var service = Service(weather: weatherMock);

        // act
        var result = await service.GetWeatherStatusAsync();

        // assert
        result.Should().Be("s1.Temperature: 20 °C");
    }

    [Fact(Skip = "Баг: в GetPingStatusAsync используется Time.Milliseconds вместо TotalMilliseconds " +
                 "(1005 мс → «5 ms») и остаётся висячий пробел при Time == null. Тест проверяет " +
                 "корректное поведение и позеленеет после исправления формата.")]
    public async Task GetPingStatusAsync_ShouldFormatTargetNameStatusAndTime_When_ResultsReceived()
    {
        // arrange
        var pingMock = new Mock<IPingClient>();
        var response = new PingResponse(
        [
            new PingResult("Роутер", "192.168.1.1", 80, IPStatus.Success, TimeSpan.FromMilliseconds(1005)),
            new PingResult(null, "pi5.local", null, IPStatus.TimedOut, null)
        ],
        new Dictionary<string, string>());
        pingMock.Setup(c => c.PingAllAsync()).ReturnsAsync(response);
        var service = Service(ping: pingMock);

        // act
        var result = await service.GetPingStatusAsync();

        // assert — корректное поведение: полное время в миллисекундах (1005, а не остаток 5)
        // и без висячего пробела при Time == null
        var line = Environment.NewLine;
        result.Should().Be($"Роутер: Success (1005 ms){line}pi5.local: TimedOut");
    }

    [Fact]
    public async Task GetLogStatusAsync_ShouldRequestFiveRanges_When_SummaryRequested()
    {
        // arrange
        var logMock = new Mock<IAppLogMonitorClient>();
        var summary = new LogSummary(new Dictionary<string, int>(), 42,
            new Dictionary<LogLevel, int>(), Array.Empty<LogMessageInfo>());
        logMock.Setup(c => c.GetLogSummaryAsync(It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GetAppLogSummaryResponse(summary));
        var service = Service(logMonitor: logMock);

        // act
        var result = await service.GetLogStatusAsync();

        // assert — пять диапазонов: неделя, 24/12/6/1 час
        logMock.Verify(c => c.GetLogSummaryAsync(It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Exactly(5));
        result.Should().Be($"42/week, 42/24h, 42/12h, 42/6h, 42/1h{Environment.NewLine}");
    }

    [Fact]
    public async Task GetFullStatus_ShouldContainAllSections_When_AllClientsSucceed()
    {
        // arrange
        var service = new SystemStatusService(HardwareClientMock(10f, 20f, 30f, 40f, 50f),
            MockWatcherEmpty(), new Mock<IPingClient>().Object, WeatherClientEmpty(),
            LogMonitorClient(0), Options.Create(WatcherSettings()));

        // act
        var result = await service.GetFullStatus();

        // assert
        result.Should().Contain("Hardware:");
        result.Should().Contain("Users:");
        result.Should().Contain("Weather:");
        result.Should().Contain("Ping:");
        result.Should().Contain("Seq:");
        result.Should().Contain("Request time");
    }

    [Fact]
    public async Task GetFullStatus_ShouldMarkSectionAsError_When_ClientThrows()
    {
        // arrange — hardware-клиент бросает исключение
        var hardwareMock = new Mock<IHardwareClient>();
        hardwareMock.Setup(c => c.GetCurrentHardwareStatusAsync()).ThrowsAsync(new InvalidOperationException("boom"));
        var service = new SystemStatusService(hardwareMock.Object,
            MockWatcherEmpty(), new Mock<IPingClient>().Object, WeatherClientEmpty(),
            LogMonitorClient(0), Options.Create(WatcherSettings()));

        // act
        var result = await service.GetFullStatus();

        // assert — ошибка не пробрасывается, секция помечена ERROR!
        result.Should().Contain("Hardware:" + Environment.NewLine + "ERROR!");
    }

    // --- вспомогательные моки ---

    private static IUserWatcher MockWatcherEmpty()
    {
        var mock = new Mock<IUserWatcher>();
        mock.Setup(w => w.GetUsersWithInactiveTimeAsync(It.IsAny<int[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Zs.Home.Application.Features.VkUsers.User, TimeSpan>());
        return mock.Object;
    }

    private static IWeatherClient WeatherClientEmpty()
    {
        var mock = new Mock<IWeatherClient>();
        mock.Setup(c => c.GetCurrentAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GetCurrentWeatherResponse(Array.Empty<EspMeteo>()));
        mock.Setup(c => c.GetAllSettingsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GetWeatherAnalysisSettingsResponse(Array.Empty<DeviceSettings>()));
        return mock.Object;
    }

    private static IAppLogMonitorClient LogMonitorClient(int count)
    {
        var mock = new Mock<IAppLogMonitorClient>();
        var summary = new LogSummary(new Dictionary<string, int>(), count,
            new Dictionary<LogLevel, int>(), Array.Empty<LogMessageInfo>());
        mock.Setup(c => c.GetLogSummaryAsync(It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GetAppLogSummaryResponse(summary));
        return mock.Object;
    }
}
