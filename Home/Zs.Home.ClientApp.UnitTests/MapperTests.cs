using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Xunit;
using Zs.Home.Application.Features.Weather.Data.Models;
using Zs.Home.ClientApp.Pages.Dashboard;
using Zs.Home.ClientApp.Pages.Dashboard.Weather;
using Zs.Home.WebApi;
using ModelPlace = Zs.Home.Application.Features.Weather.Data.Models.Place;
using ClientPlace = Zs.Home.ClientApp.Pages.Dashboard.Weather.Place;

namespace Zs.Home.ClientApp.UnitTests;

/// <summary>
/// Тесты <see cref="Mapper"/> (internal static, IVT): маппинг WeatherData + настроек
/// в WeatherDashboard — сопоставление по Alias == Place.Name, фильтр параметров
/// по настройкам, пропуск null-значений, статусы в ValueLog.
/// </summary>
public sealed class MapperTests
{
    private static readonly DateTime T0 = new(2026, 12, 30, 10, 0, 0);

    // --- фикстуры БД ---

    private static ModelPlace DbPlace(short id = 1, string name = "Кухня") =>
        new() { Id = id, Name = name, CreatedAt = T0 };

    private static Source DbSource(short id, short placeId, string name = "s") =>
        new() { Id = id, PlaceId = placeId, Name = name, CreatedAt = T0 };

    private static WeatherData DbData(short sourceId, double? temperature, double? humidity = null,
        double? pressure = null, DateTime? createdAt = null) =>
        new()
        {
            SourceId = sourceId,
            CreatedAt = createdAt ?? T0,
            Temperature = temperature,
            Humidity = humidity,
            Pressure = pressure
        };

    // --- фикстуры настроек ---

    private static ParameterSettings Param(string name, float? loLo = null, float? lo = null,
        float? hi = null, float? hiHi = null) => new(hi, hiHi, lo, loLo, name);

    private static SensorSettings Sensor(string? alias, params ParameterSettings[] parameters) =>
        new(alias, "sensor", parameters);

    private static GetWeatherAnalysisSettingsResponse Settings(params DeviceSettings[] devices) =>
        new(devices);

    private static DeviceSettings Device(string? name, params SensorSettings[] sensors) =>
        new(name, sensors, new Uri("http://localhost"));

    private static WeatherDashboard Map(IReadOnlyList<WeatherData> data, GetWeatherAnalysisSettingsResponse settings) =>
        data.ToWeatherDashboard(settings);

    // --- тесты ---

    [Fact]
    public void ToWeatherDashboard_ShouldReturnEmptyPlaces_When_NoWeatherData()
    {
        // arrange
        var settings = Settings(Device("d", Sensor("Кухня", Param("Temperature"))));

        // act
        var dashboard = Map(Array.Empty<WeatherData>(), settings);

        // assert
        dashboard.Places.Should().BeEmpty();
    }

    [Fact]
    public void ToWeatherDashboard_ShouldMapParameters_When_SensorAliasMatchesPlaceName()
    {
        // arrange — Alias сенсора == Name места
        var place = DbPlace();
        var source = DbSource(10, place.Id);
        place.Sources = [source];
        source.Place = place; // Mapper строит places из s.Place — навигация обязательна
        var data = DbData(source.Id, 22.5, 50, 750, T0);
        data.Source = source;
        var settings = Settings(Device("d", Sensor("Кухня",
            Param("Temperature", 0, 10, 30, 40),
            Param("Humidity", 0, 20, 80, 100),
            Param("Pressure"))));

        // act
        var dashboard = Map([data], settings);

        // assert
        var clientPlace = dashboard.Places.Should().ContainSingle().Subject;
        clientPlace.Name.Should().Be("Кухня");
        clientPlace.Parameters.Select(p => p.Name).Should().BeEquivalentTo("Temperature", "Humidity", "Pressure");

        var temperature = clientPlace.Parameters.Single(p => p.Name == "Temperature");
        temperature.ValueLog.Should().ContainKey(T0);
        temperature.ValueLog[T0].Value.Should().Be(22.5);
        temperature.Unit.Should().Be(Constants.TemperatureUnit);
    }

    [Fact]
    public void ToWeatherDashboard_ShouldSkipPlace_When_SensorAliasDoesNotMatch()
    {
        // arrange — Alias сенсора не совпадает с именем места
        var place = DbPlace(name: "Спальня");
        var source = DbSource(10, place.Id);
        place.Sources = [source];
        source.Place = place; // Mapper строит places из s.Place — навигация обязательна
        var data = DbData(source.Id, 22.5);
        data.Source = source;
        var settings = Settings(Device("d", Sensor("Кухня", Param("Temperature"))));

        // act
        var dashboard = Map([data], settings);

        // assert — место есть, но без параметров (настройки не найдены)
        var clientPlace = dashboard.Places.Should().ContainSingle().Subject;
        clientPlace.Name.Should().Be("Спальня");
        clientPlace.Parameters.Should().BeEmpty();
    }

    [Fact]
    public void ToWeatherDashboard_ShouldFilterParameters_When_NotInSettings()
    {
        // arrange — данные содержат три параметра, в настройках только Temperature
        var place = DbPlace();
        var source = DbSource(10, place.Id);
        place.Sources = [source];
        source.Place = place; // Mapper строит places из s.Place — навигация обязательна
        var data = DbData(source.Id, 22.5, 50, 750, T0);
        data.Source = source;
        var settings = Settings(Device("d", Sensor("Кухня", Param("Temperature"))));

        // act
        var dashboard = Map([data], settings);

        // assert
        dashboard.Places.Single().Parameters.Select(p => p.Name).Should().Equal("Temperature");
    }

    [Fact]
    public void ToWeatherDashboard_ShouldSkipNullValues_When_ParameterNotMeasured()
    {
        // arrange — измерена только температура, влажность и давление null
        var place = DbPlace();
        var source = DbSource(10, place.Id);
        place.Sources = [source];
        source.Place = place; // Mapper строит places из s.Place — навигация обязательна
        var data = DbData(source.Id, 22.5, humidity: null, pressure: null, createdAt: T0);
        data.Source = source;
        var settings = Settings(Device("d", Sensor("Кухня",
            Param("Temperature"), Param("Humidity"), Param("Pressure"))));

        // act
        var dashboard = Map([data], settings);

        // assert
        dashboard.Places.Single().Parameters.Select(p => p.Name).Should().Equal("Temperature");
    }

    [Fact]
    public void ToWeatherDashboard_ShouldGroupByParameter_When_MultipleDataPoints()
    {
        // arrange — две записи с разными CreatedAt по одному источнику
        var place = DbPlace();
        var source = DbSource(10, place.Id);
        place.Sources = [source];
        source.Place = place; // Mapper строит places из s.Place — навигация обязательна
        var data1 = DbData(source.Id, 20, createdAt: T0.AddHours(-1));
        data1.Source = source;
        var data2 = DbData(source.Id, 25, createdAt: T0);
        data2.Source = source;
        var settings = Settings(Device("d", Sensor("Кухня", Param("Temperature", 0, 10, 30, 40))));

        // act
        var dashboard = Map([data1, data2], settings);

        // assert
        var temperature = dashboard.Places.Single().Parameters.Should().ContainSingle().Subject;
        temperature.ValueLog.Should().HaveCount(2);
        temperature.CurrentValue.Should().Be(25, "самая поздняя запись");
        temperature.PreviousValue.Should().Be(20);
    }

    [Theory]
    [InlineData(-5, Status.DangerLoLo)]     // ниже LoLo(0)
    [InlineData(5, Status.WarningLo)]       // LoLo(0) < 5 < Lo(10)
    [InlineData(20, Status.Normal)]
    [InlineData(35, Status.WarningHi)]      // Hi(30) < 35 < HiHi(40)
    [InlineData(45, Status.DangerHiHi)]     // выше HiHi(40)
    public void ToWeatherDashboard_ShouldSetStatus_When_ValueAgainstThresholds(double value, Status expected)
    {
        // arrange — пороги Temperature: LoLo=0, Lo=10, Hi=30, HiHi=40
        var place = DbPlace();
        var source = DbSource(10, place.Id);
        place.Sources = [source];
        source.Place = place; // Mapper строит places из s.Place — навигация обязательна
        var data = DbData(source.Id, value, createdAt: T0);
        data.Source = source;
        var settings = Settings(Device("d", Sensor("Кухня", Param("Temperature", 0, 10, 30, 40))));

        // act
        var dashboard = Map([data], settings);

        // assert
        dashboard.Places.Single().Parameters.Single().ValueLog[T0].Status.Should().Be(expected);
    }

    [Fact]
    public void ToWeatherDashboard_ShouldHandleMultiplePlacesAndSources_When_DataSpread()
    {
        // arrange — два места, у каждого свой источник
        var kitchen = DbPlace(1, "Кухня");
        var bedroom = DbPlace(2, "Спальня");
        var kitchenSource = DbSource(10, 1, "kitchen-sensor");
        var bedroomSource = DbSource(20, 2, "bedroom-sensor");
        kitchen.Sources = [kitchenSource];
        kitchenSource.Place = kitchen;
        bedroom.Sources = [bedroomSource];
        bedroomSource.Place = bedroom;
        var kitchenData = DbData(10, 22, createdAt: T0);
        kitchenData.Source = kitchenSource;
        var bedroomData = DbData(20, 19, createdAt: T0);
        bedroomData.Source = bedroomSource;
        var settings = Settings(Device("d", Sensor("Кухня", Param("Temperature")), Sensor("Спальня", Param("Temperature"))));

        // act
        var dashboard = Map([kitchenData, bedroomData], settings);

        // assert
        dashboard.Places.Should().HaveCount(2);
        dashboard.Places.Should().Contain(p => p.Name == "Кухня" && p.Parameters.Single().CurrentValue == 22);
        dashboard.Places.Should().Contain(p => p.Name == "Спальня" && p.Parameters.Single().CurrentValue == 19);
    }

    [Fact]
    public void ToWeatherDashboard_ShouldDeduplicateSources_When_SameSourceInMultipleData()
    {
        // arrange — две записи WeatherData с одним SourceId
        var place = DbPlace();
        var source = DbSource(10, place.Id);
        place.Sources = [source];
        source.Place = place; // Mapper строит places из s.Place — навигация обязательна
        var data1 = DbData(10, 20, createdAt: T0.AddHours(-1));
        data1.Source = source;
        var data2 = DbData(10, 21, createdAt: T0);
        data2.Source = source;
        var settings = Settings(Device("d", Sensor("Кухня", Param("Temperature"))));

        // act
        var dashboard = Map([data1, data2], settings);

        // assert — один параметр с двумя точками лога (DistinctBy по Id источника)
        var temperature = dashboard.Places.Single().Parameters.Should().ContainSingle().Subject;
        temperature.ValueLog.Should().HaveCount(2);
    }
}
