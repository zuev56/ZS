using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Xunit;
using Zs.Home.WebApi.Features.Weather;
using Zs.Parser.EspMeteo.Models;

namespace Zs.Home.WebApi.UnitTests;

/// <summary>
/// Тесты <see cref="EspMeteoAnalysisResult"/>: валидация входных данных в конструкторе
/// и расчёт отклонений (Deviations). Входы — POCO Zs.Parser.EspMeteo.Models, моки не нужны.
/// </summary>
public sealed class EspMeteoAnalysisResultTests
{
    private const string Uri = "http://esp1.local/";

    private static Parameter Parameter(string name, float? value = null, string unit = "°") =>
        value.HasValue ? new Parameter(name, value.Value, unit) : new Parameter(name, unit);

    private static Sensor Sensor(string name, params Parameter[] parameters) =>
        new() { Name = name, Parameters = parameters };

    private static ParameterSettings ParameterSettings(string name, float? loLo = null, float? lo = null, float? hi = null, float? hiHi = null) =>
        new() { Name = name, LoLo = loLo, Lo = lo, Hi = hi, HiHi = hiHi };

    private static SensorSettings SensorSettings(string name, string? alias, params ParameterSettings[] parameters) =>
        new() { Name = name, Alias = alias, Parameters = parameters };

    private static DeviceSettings DeviceSettings(string? name = null, params SensorSettings[] sensors) =>
        new() { Uri = Uri, Name = name, Sensors = sensors };

    private static EspMeteo EspMeteo(params Sensor[] sensors) => new(Uri, sensors);

    [Fact]
    public void Constructor_ShouldThrowArgumentException_When_UrisDoNotMatch()
    {
        // arrange
        var espMeteo = new EspMeteo("http://other.local/", [Sensor("s1", Parameter("p1", 1))]);
        var settings = DeviceSettings(sensors: [SensorSettings("s1", null, ParameterSettings("p1"))]);

        // act + assert
        ((Func<EspMeteoAnalysisResult>)(() => new EspMeteoAnalysisResult(espMeteo, settings)))
            .Should().Throw<ArgumentException>("URI ESP Meteo и настроек не совпадают");
    }

    [Fact]
    public void Constructor_ShouldThrowArgumentException_When_SettingsSensorMissingInEspMeteo()
    {
        // arrange
        var espMeteo = EspMeteo(Sensor("s1", Parameter("p1", 1)));
        var settings = DeviceSettings(sensors: [SensorSettings("s1", null), SensorSettings("s2", null)]);

        // act + assert
        ((Func<EspMeteoAnalysisResult>)(() => new EspMeteoAnalysisResult(espMeteo, settings)))
            .Should().Throw<ArgumentException>("сенсор из настроек отсутствует в ESP Meteo");
    }

    [Fact]
    public void Constructor_ShouldThrowArgumentException_When_SettingsParameterMissingInSensor()
    {
        // arrange
        var espMeteo = EspMeteo(Sensor("s1", Parameter("p1", 1)));
        var settings = DeviceSettings(
            sensors: [SensorSettings("s1", null, ParameterSettings("p1"), ParameterSettings("p2"))]);

        // act + assert
        ((Func<EspMeteoAnalysisResult>)(() => new EspMeteoAnalysisResult(espMeteo, settings)))
            .Should().Throw<ArgumentException>("параметр из настроек отсутствует в сенсоре ESP Meteo");
    }

    [Fact]
    public void Constructor_ShouldCreateResult_When_DataValid()
    {
        // arrange
        var espMeteo = EspMeteo(Sensor("s1", Parameter("p1", 21.5f)));
        var settings = DeviceSettings("Кухня", SensorSettings("s1", "Сенсор 1", ParameterSettings("p1")));

        // act
        var result = new EspMeteoAnalysisResult(espMeteo, settings);

        // assert
        result.Name.Should().Be("Кухня");
        result.Uri.Should().Be(Uri);
        result.Deviations.Should().BeEmpty("значения в норме");
    }

    [Fact]
    public void Deviations_ShouldContainHiHi_When_ValueAboveHiHi()
    {
        // arrange — пороги LoLo=0, Lo=10, Hi=30, HiHi=40; значение 45 > HiHi
        var espMeteo = EspMeteo(Sensor("s1", Parameter("t", 45f)));
        var settings = DeviceSettings("Улица", SensorSettings("s1", "Термо",
            ParameterSettings("t", loLo: 0, lo: 10, hi: 30, hiHi: 40)));

        // act
        var result = new EspMeteoAnalysisResult(espMeteo, settings);

        // assert
        var deviation = result.Deviations.Should().ContainSingle().Subject;
        deviation.Type.Should().Be(DeviationType.HiHi,
            "значение выше HiHi — максимальное отклонение; приоритет ветвей: HiHi проверяется первым");
        deviation.DeviceName.Should().Be("Улица");
        deviation.SensorAlias.Should().Be("Термо");
        deviation.SensorName.Should().Be("s1");
        deviation.Parameter.Name.Should().Be("t");
        deviation.Settings.HiHi.Should().Be(40f);
    }

    [Fact]
    public void Deviations_ShouldContainHi_When_ValueBetweenHiAndHiHi()
    {
        // arrange — значение 35: > Hi(30), но не > HiHi(40)
        var espMeteo = EspMeteo(Sensor("s1", Parameter("t", 35f)));
        var settings = DeviceSettings("Улица", SensorSettings("s1", null,
            ParameterSettings("t", loLo: 0, lo: 10, hi: 30, hiHi: 40)));

        // act
        var result = new EspMeteoAnalysisResult(espMeteo, settings);

        // assert
        var deviation = result.Deviations.Should().ContainSingle().Subject;
        deviation.Type.Should().Be(DeviationType.Hi);
        deviation.SensorAlias.Should().BeNull("Alias не задан в настройках");
    }

    [Fact]
    public void Deviations_ShouldBeEmpty_When_ValueOnHiBoundary()
    {
        // arrange — значение ровно Hi: строгое сравнение «>» не даёт отклонения
        var espMeteo = EspMeteo(Sensor("s1", Parameter("t", 30f)));
        var settings = DeviceSettings("Улица", SensorSettings("s1", null,
            ParameterSettings("t", loLo: 0, lo: 10, hi: 30, hiHi: 40)));

        // act
        var result = new EspMeteoAnalysisResult(espMeteo, settings);

        // assert
        result.Deviations.Should().BeEmpty("значение равно порогу Hi — не отклонение");
    }

    [Fact]
    public void Deviations_ShouldBeHi_When_ValueOnHiHiBoundary()
    {
        // arrange — значение ровно HiHi: не «> HiHi», но «> Hi» → отклонение типа Hi
        var espMeteo = EspMeteo(Sensor("s1", Parameter("t", 40f)));
        var settings = DeviceSettings("Улица", SensorSettings("s1", null,
            ParameterSettings("t", loLo: 0, lo: 10, hi: 30, hiHi: 40)));

        // act
        var result = new EspMeteoAnalysisResult(espMeteo, settings);

        // assert
        var deviation = result.Deviations.Should().ContainSingle().Subject;
        deviation.Type.Should().Be(DeviationType.Hi);
    }

    [Fact]
    public void Deviations_ShouldContainLo_When_ValueBelowLo()
    {
        // arrange — значение 5: < Lo(10)
        var espMeteo = EspMeteo(Sensor("s1", Parameter("t", 5f)));
        var settings = DeviceSettings("Улица", SensorSettings("s1", null,
            ParameterSettings("t", loLo: 0, lo: 10, hi: 30, hiHi: 40)));

        // act
        var result = new EspMeteoAnalysisResult(espMeteo, settings);

        // assert
        var deviation = result.Deviations.Should().ContainSingle().Subject;
        deviation.Type.Should().Be(DeviationType.Lo);
    }

    [Fact]
    public void Deviations_ShouldBeEmpty_When_ValueOnLoBoundary()
    {
        // arrange — значение ровно Lo(10): строгое «<» не даёт отклонения
        var espMeteo = EspMeteo(Sensor("s1", Parameter("t", 10f)));
        var settings = DeviceSettings("Улица", SensorSettings("s1", null,
            ParameterSettings("t", loLo: 0, lo: 10, hi: 30, hiHi: 40)));

        // act
        var result = new EspMeteoAnalysisResult(espMeteo, settings);

        // assert
        result.Deviations.Should().BeEmpty();
    }

    [Fact]
    public void Deviations_ShouldReturnLo_When_ValueBelowLoLo()
    {
        // ИЗВЕСТНЫЙ БАГ (задача 021, код не менялся): в CreateDeviations ветка Lo проверяется
        // ДО ветки LoLo. Любое значение ниже LoLo (при LoLo < Lo) одновременно ниже Lo,
        // поэтому первым срабатывает Lo и тип LoLo НЕДОСТИЖИМ.
        // Тест фиксирует фактическое поведение.
        // arrange — значение -5 ниже и Lo(10), и LoLo(0)
        var espMeteo = EspMeteo(Sensor("s1", Parameter("t", -5f)));
        var settings = DeviceSettings("Улица", SensorSettings("s1", null,
            ParameterSettings("t", loLo: 0, lo: 10, hi: 30, hiHi: 40)));

        // act
        var result = new EspMeteoAnalysisResult(espMeteo, settings);

        // assert — фактически Lo, хотя «правильно» был бы LoLo
        var deviation = result.Deviations.Should().ContainSingle().Subject;
        deviation.Type.Should().Be(DeviationType.Lo,
            "БАГ: ветка LoLo недостижима, т.к. Lo проверяется раньше");
    }

    [Fact]
    public void Deviations_ShouldBeEmpty_When_AllThresholdsNull()
    {
        // arrange — пороги не заданы: сравнения с null дают false, отклонений нет
        var espMeteo = EspMeteo(Sensor("s1", Parameter("t", 1000f)));
        var settings = DeviceSettings("Улица", SensorSettings("s1", null, ParameterSettings("t")));

        // act
        var result = new EspMeteoAnalysisResult(espMeteo, settings);

        // assert
        result.Deviations.Should().BeEmpty("null-пороги трактуются как «контроль не нужен»");
    }

    [Fact]
    public void Deviations_ShouldBeEmpty_When_ParameterValueNull()
    {
        // arrange — у параметра нет значения (Value == null): все сравнения false
        var espMeteo = EspMeteo(Sensor("s1", Parameter("t")));
        var settings = DeviceSettings("Улица", SensorSettings("s1", null,
            ParameterSettings("t", loLo: 0, lo: 10, hi: 30, hiHi: 40)));

        // act
        var result = new EspMeteoAnalysisResult(espMeteo, settings);

        // assert
        result.Deviations.Should().BeEmpty();
    }

    [Fact]
    public void Deviations_ShouldUseUriAsDeviceName_When_DeviceNameNull()
    {
        // arrange — Name у настроек не задан → DeviceName = Uri
        var espMeteo = EspMeteo(Sensor("s1", Parameter("t", 45f)));
        var settings = DeviceSettings(name: null, SensorSettings("s1", null,
            ParameterSettings("t", hi: 30, hiHi: 40)));

        // act
        var result = new EspMeteoAnalysisResult(espMeteo, settings);

        // assert
        result.Deviations.Should().ContainSingle().Which.DeviceName.Should().Be(Uri);
    }

    [Fact]
    public void Deviations_ShouldContainOnePerParameter_When_MultipleParametersDeviated()
    {
        // arrange — два отклонившихся параметра и один в норме
        var espMeteo = EspMeteo(Sensor("s1",
            Parameter("t", 45f),   // > HiHi
            Parameter("h", 95f),   // > Hi(90)
            Parameter("p", 760f)   // норма (700–800)
        ));
        var settings = DeviceSettings("Улица", SensorSettings("s1", null,
            ParameterSettings("t", hi: 30, hiHi: 40),
            ParameterSettings("h", loLo: 20, lo: 30, hi: 90, hiHi: 99),
            ParameterSettings("p", loLo: 700, lo: 720, hi: 780, hiHi: 800)));

        // act
        var result = new EspMeteoAnalysisResult(espMeteo, settings);

        // assert
        result.Deviations.Should().HaveCount(2, "одно отклонение на каждый отклонившийся параметр");
        result.Deviations.Select(d => d.Parameter.Name).Should().BeEquivalentTo(new[] { "t", "h" });
    }
}
