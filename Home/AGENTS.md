# Home — домашняя автоматизация

Самая связанная группа: умный дом + бот + погода + AI-агент. Стек: net11.0, EF Core 11.0.1, MediatR 15.0.0, NSwag 14.8.0, Serilog → Seq. Тестов нет.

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
- → Vk: Zs.VkActivity.WebApi.Client — единственная межгрупповая связь, но клиент пуст (без кода).

## Деплой

`docker-compose.home.yml` (linux/arm64): web-api 6024 (privileged, pid=host, /proc /sys /dev /run + smartctl), bot 6022, jobs 6023, client-app 6021. Конфиги из `/opt/configs`.
