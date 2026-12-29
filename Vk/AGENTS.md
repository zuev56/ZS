# Vk — учёт активности пользователей VK (VkActivityService)

`Vk/README.md` практически пуст — этот файл основной справочник. Стек: net11.0, EF Core + Npgsql, VK API 5.199.

## Проекты

- **Zs.VkActivity.Data** (→ Common/Zs.Common) — EF Core/Npgsql + встроенные SQL-скрипты (Privileges, StoredFunctions, Views), папка `Migrations`.
- **Zs.VkActivity.Common** (→ VkActivity.Data) — `UserManager`, `VkIntegration` (VK API v5.199, AccessToken, интервалы опроса активности 30 сек).
- **Zs.VkActivity.Worker** (→ Common.Services + Common + Data) — периодический сбор активности; `Hosting.WindowsServices` — умеет работать как служба Windows. Плюс ConnectionAnalyzer (пинг yandex/vk/google).
- **Zs.VkActivity.WebApi** (→ Common.Data.Postgres + Common.Services + Common + Data) — REST: ActivityLog, HealthCheck, ListUsers, Settings, Users; NSwag + Swashbuckle. Порт **6011**.
- **Zs.VkActivity.WebApi.Client** — пустой клиент-заглушка (без ссылок). ⚠️ На него ссылается Home.Application — связь Home↔Vk формально есть, но кода в клиенте нет.

## Связи

Home.Application → Zs.VkActivity.WebApi.Client (единственная межгрупповая связь Home↔Vk).

## Тесты

Единственная группа с полным набором: `WebApi.UnitTests`, `WebApi.IntegrationTests`, `Worker.UnitTests`, `Worker.IntegrationTests` (xUnit, Moq, FluentAssertions, EF InMemory).

## Деплой

`docker-compose.vk.yml`: vk-activity.worker (без портов), vk-activity.web-api (6011). Образы linux/arm64, PostgreSQL внешний.
