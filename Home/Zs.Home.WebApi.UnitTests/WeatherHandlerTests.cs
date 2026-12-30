using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;
using Zs.Home.WebApi.Features.Weather;
using Zs.Home.WebApi.Features.Weather.GetAnalysis;
using Zs.Home.WebApi.Features.Weather.GetAnalysisSettings;

namespace Zs.Home.WebApi.UnitTests;

/// <summary>
/// Тесты weather- handlers: фильтрация устройств по DeviceUri и прокидывание
/// отфильтрованного списка в IWeatherAnalyzer (мок — public-интерфейс).
/// GetCurrentWeatherHandler и WeatherAnalyzer не тестируются: зависимость EspMeteoParser
/// — sealed-класс без интерфейса (см. report.2.md).
/// </summary>
public sealed class WeatherHandlerTests
{
    private const string Uri1 = "http://esp1.local/";
    private const string Uri2 = "http://esp2.local/";

    private static DeviceSettings Device(string uri, string? name = null) =>
        new() { Uri = uri, Name = name, Sensors = [] };

    private static WeatherAnalyzerSettings Settings(params DeviceSettings[] devices) =>
        new() { Devices = devices };

    [Fact]
    public async Task Handle_ShouldPassAllDevices_When_DeviceUriNull()
    {
        // arrange
        IReadOnlyList<DeviceSettings>? capturedDevices = null;
        var weatherAnalyzer = new Mock<IWeatherAnalyzer>();
        weatherAnalyzer
            .Setup(a => a.AnalyseAsync(It.IsAny<IReadOnlyList<DeviceSettings>>(), It.IsAny<CancellationToken>()))
            .Callback<IReadOnlyList<DeviceSettings>, CancellationToken>((devices, _) => capturedDevices = devices)
            .Returns(Task.FromResult<IReadOnlyList<EspMeteoAnalysisResult>>([]));
        var settings = Settings(Device(Uri1, "Д1"), Device(Uri2, "Д2"));
        var handler = new GetWeatherAnalysisHandler(weatherAnalyzer.Object, Options.Create(settings));

        // act
        await handler.Handle(new GetWeatherAnalysisRequest(), CancellationToken.None);

        // assert
        capturedDevices!.Select(d => d.Uri).Should().BeEquivalentTo(new[] { Uri1, Uri2 },
            "при DeviceUri == null анализируются все устройства из настроек");
    }

    [Fact]
    public async Task Handle_ShouldPassFilteredDevice_When_DeviceUriSet()
    {
        // arrange
        IReadOnlyList<DeviceSettings>? capturedDevices = null;
        var weatherAnalyzer = new Mock<IWeatherAnalyzer>();
        weatherAnalyzer
            .Setup(a => a.AnalyseAsync(It.IsAny<IReadOnlyList<DeviceSettings>>(), It.IsAny<CancellationToken>()))
            .Callback<IReadOnlyList<DeviceSettings>, CancellationToken>((devices, _) => capturedDevices = devices)
            .Returns(Task.FromResult<IReadOnlyList<EspMeteoAnalysisResult>>([]));
        var settings = Settings(Device(Uri1, "Д1"), Device(Uri2, "Д2"));
        var handler = new GetWeatherAnalysisHandler(weatherAnalyzer.Object, Options.Create(settings));

        // act
        await handler.Handle(new GetWeatherAnalysisRequest(Uri2), CancellationToken.None);

        // assert
        capturedDevices!.Should().ContainSingle().Which.Uri.Should().Be(Uri2);
    }

    [Fact]
    public async Task Handle_ShouldPassEmptyList_When_DeviceUriMatchesNothing()
    {
        // arrange
        IReadOnlyList<DeviceSettings>? capturedDevices = null;
        var weatherAnalyzer = new Mock<IWeatherAnalyzer>();
        weatherAnalyzer
            .Setup(a => a.AnalyseAsync(It.IsAny<IReadOnlyList<DeviceSettings>>(), It.IsAny<CancellationToken>()))
            .Callback<IReadOnlyList<DeviceSettings>, CancellationToken>((devices, _) => capturedDevices = devices)
            .Returns(Task.FromResult<IReadOnlyList<EspMeteoAnalysisResult>>([]));
        var settings = Settings(Device(Uri1, "Д1"));
        var handler = new GetWeatherAnalysisHandler(weatherAnalyzer.Object, Options.Create(settings));

        // act
        var response = await handler.Handle(new GetWeatherAnalysisRequest("http://no-such.local/"), CancellationToken.None);

        // assert
        capturedDevices!.Should().BeEmpty("нетающий DeviceUri даёт пустой список устройств");
        response.EspMeteoAnalysisResults.Should().BeEmpty();
    }

    [Fact]
    public void Handle_ShouldReturnFilteredSettings_When_DeviceUriSet()
    {
        // arrange
        var settings = Settings(Device(Uri1, "Д1"), Device(Uri2, "Д2"));
        var handler = new GetWeatherAnalysisSettingsHandler(Options.Create(settings));

        // act
        var all = handler.Handle(new GetWeatherAnalysisSettingsRequest(), CancellationToken.None)
            .GetAwaiter().GetResult();
        var filtered = handler.Handle(new GetWeatherAnalysisSettingsRequest(Uri1), CancellationToken.None)
            .GetAwaiter().GetResult();

        // assert
        all.DeviceSettings.Should().HaveCount(2);
        filtered.DeviceSettings.Should().ContainSingle().Which.Uri.Should().Be(Uri1);
    }

    [Fact]
    public void Handle_ShouldReturnEmptySettings_When_DeviceUriMatchesNothing()
    {
        // arrange
        var settings = Settings(Device(Uri1, "Д1"));
        var handler = new GetWeatherAnalysisSettingsHandler(Options.Create(settings));

        // act
        var response = handler.Handle(new GetWeatherAnalysisSettingsRequest("http://no-such.local/"), CancellationToken.None)
            .GetAwaiter().GetResult();

        // assert
        response.DeviceSettings.Should().BeEmpty();
    }
}
