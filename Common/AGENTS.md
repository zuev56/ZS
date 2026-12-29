# Common — общие библиотеки

Базовые компоненты для всех групп. Публикуются как NuGet-пакеты (Version 9.0.0, TFM net11.0, PackageId = имя проекта, репозитории-«дочки» на GitHub zuev56).

## Проекты

- **Zs.Common** — модели (`Result`, `Fault`, `HealthStatus`, `DateTimeRange`), расширения (String/DateTime/TimeSpan/Long/Enumerable/Configuration/Logger/HostBuilder/Startup), исключения, абстракции `IDbClient`/`DbClientBase`. Зависимости: только Microsoft.Extensions.* 11.0.1.
- **Zs.Common.Services** (→ Zs.Common) — `ConnectionAnalyzer` (проверка доступности, прокси), `Http/Request`, планировщик (`IScheduler`/`Scheduler`/`Job`/`ProgramJob`/`SqlJob`), `ShellLauncher` + коды сбоев, `DelayedLogger`.
- **Zs.Common.Data.Postgres** (→ Zs.Common) — Npgsql 11.0.0, `DbInfoService`.

## Связи

Зависят от Common практически все проекты репозитория: Bot.Data, Parsers, Vk.Data, VideoStreaming (все 3); Common.Services — Bot.Services, Vk.Worker, Vk.WebApi, Home.Application; Common.Data.Postgres — Vk.WebApi, Home.Bot.

## Тесты

- `Zs.Common.UnitTests`, `Zs.Common.Services.UnitTests` (xUnit) — юнит-тесты.
- `Zs.Common.Services.IntegrationTests` — интеграционные, включая тесты Seq.
