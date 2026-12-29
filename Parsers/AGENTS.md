# Parsers — парсеры

- **Zs.Parser.EspMeteo** (→ Zs.Common, NuGet `Zs.EspMeteo.Parser`) — парсит HTML-страницы веб-сервера метеостанций ESPMeteo (HttpClient + ручной разбор, без HtmlAgilityPack). Модели: `EspMeteo`, `Sensor`, `FloatParameter`, `FaultCodes`. Библиотечный, без Program.cs.
- **Zs.Parser.EspMeteo.UnitTests** — xUnit + FluentAssertions, HTML-фикстуры в `Assets/`.

## Связи и потребители

Используют `Zs.Home.WebApi` и `Zs.Home.Jobs.Hangfire` (регистрация погоды, WeatherAnalyzer/WeatherRegistrator).

## Примечание

По последним коммитам устройства ESPMeteo (192.168.1.120) временно отключены/недоступны.
