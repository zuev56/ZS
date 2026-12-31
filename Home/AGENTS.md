# Home — домашняя автоматизация

Самая связанная группа: умный дом + бот + погода + AI-агент. Стек: net11.0, EF Core 11.0.1, MediatR 15.0.0, NSwag 14.8.0, Serilog → Seq.

## Проекты

- **Zs.Home.Application** (→ Common.Services + Vk/Zs.VkActivity.WebApi.Client) — ядро домена: Features Hardware, RabbitMq, Seq, VkUsers, Weather. EF Core + Npgsql, RabbitMQ.Client, Seq.Api, snake_case.
- **Zs.Home.WebApi** (→ Parsers + Application) — REST API (MediatR, NSwag/Swagger, Serilog→Seq), мониторинг железа (privileged в compose). Порт **6024**.
- **Zs.Home.WebApi.Client** (→ Application) — клиент, генерируемый из OpenAPI через NSwag (`client.nswag`). ⚠️ NSwag-таргет GenerateClient в csproj закомментирован.
- **Zs.Home.ClientApp** (→ Application + WebApi.Client) — веб-UI: Razor Pages + ASP.NET Identity UI. EF: SQLite (локально `app.db`) + Npgsql; Identity-хранилище отдельно. ⚠️ Закоммичены SQLite-файлы `app.db*`.
- **Zs.Home.Bot** (→ Bot.Telegram, Bot.Vk, Bot.Data.PostgreSQL, Common.Data.Postgres, Application, WebApi.Client) — Telegram/VK-бот. Порт **6022**.
- **Zs.Home.Jobs.Hangfire** (→ Parsers + Application + WebApi.Client) — Hangfire + Hangfire.PostgreSql: HardwareAnalyzer, LogAnalyzer, Notification, Ping, UserWatcher, WeatherAnalyzer/WeatherRegistrator. Порт **6023**.
- **Zs.Home.Jobs.Quartz** (→ Application) — альтернативный планировщик на Quartz 4 (HelloWorldJob, UserWatcher, WeatherRegistrator).
- **Zs.Home.AIAgent.Worker** — AI-агент: Microsoft.SemanticKernel 1.83.0 + Connectors.OpenAI (localhost-эндпоинт llama.cpp, модель granite-4-tiny). Плагины Weather (OpenWeatherMap), Music (TagLibSharp), Devices. Доступ к БД: Dapper + Npgsql, миграции **DbUp** (`Plugins/Music/Migrations/01_music_schema_initial.sql`).

## Связи с другими группами

- → Bot: Bot.Telegram, Bot.Vk, Bot.Data.PostgreSQL (Home.Bot).
- → Parsers: Zs.Parser.EspMeteo (WebApi, Hangfire).
- → Vk: Zs.VkActivity.WebApi.Client — единственная межгрупповая связь; VkUsers-фича использует сгенерированные NSwag-клиенты `IActivityLogClient`/`IUsersClient`.

## Тесты

Unit-тест-проекты (xunit 2.9.3 + Moq 4.21.0 + FluentAssertions 8.12.1, net11.0):

- `Zs.Home.Application.UnitTests` (26) — UserWatcher, SeqLogAnalyzer, LogEntry, HardwareMonitorStub.
- `Zs.Home.WebApi.UnitTests` (43) — EspMeteoAnalysisResult, TimeRange, Ping-модели, MediatR-хендлеры.
- `Zs.Home.ClientApp.UnitTests` (73) — Mapper, TimeSpanExtensions, AnalogParameter, Ping/Vk-хендлеры.
- `Zs.Home.Bot.UnitTests` (49) — Notifier, CommandHandler, SystemStatusService, шаги пайплайна, SchedulerExtensions.

Запуск: `dotnet test Home/<Проект>.UnitTests`. Во всех 4 боевые csproj добавлен только
`InternalsVisibleTo` на соответствующий тест-проект (internal sealed классы бота не мокаются —
реальные экземпляры с мок-зависимостями).

Известные баги (код не менялся). Тесты, проверяющие корректное поведение после исправления,
помечены `[Fact(Skip = ...)]` (6 шт.) — после правки бага они позеленеют:

- недостижимый `DeviationType.LoLo` в EspMeteoAnalysisResult (ветка Lo проверяется раньше LoLo);
- fire-and-forget в Notifier.ForceNotifyAsync (SendMessageAsync не ожидается, исключения ненаблюдаемы);
- мёртвая null-проверка в UserWatcher.GetUserAsync (NRE при null от IUsersClient; ветка
  «пропуск null-пользователя» недостижима);
- `Time.Milliseconds` вместо `TotalMilliseconds` и висячий пробел при `Time == null`
  в GetPingStatusAsync;
- `Round(null) → 0.0` в AnalogParameter (null-порог становится 0 → ложный DangerHiHi);
- висячий пробел в LogEntry.ToString при AdditionalData == null.

Особенности (тесты фиксируют фактическое поведение; корректное поведение неочевидно —
нужно решение владельца): Mapper требует заполненную навигацию `Source.Place`; SeqLogAnalyzer
теряет MessagePattern на диагностических токенах и ветка RawText почти недостижима;
PreviousValue бросает ArgumentOutOfRangeException при < 2 записях; GetFullStatus глотает
ошибки клиентов (Console.WriteLine) и помечает секцию «ERROR!».

## Деплой

`docker-compose.home.yml` (linux/arm64): web-api 6024 (privileged, pid=host, /proc /sys /dev /run + smartctl), bot 6022, jobs 6023, client-app 6021. Конфиги из `/opt/configs`.
